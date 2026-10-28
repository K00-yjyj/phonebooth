"""Exercise real Git hooks in disposable repositories, never the user's index."""

import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


PROJECT = Path(__file__).resolve().parents[3]
TOOL = Path("tools/unity-lint")
GOOD = "public sealed class Player\n{\n    public int Health { get; } = 10;\n}\n"
BAD = "public sealed class Player{public int Health{get;}=10;}\n"
GOOD_JAVA = (
    "package com.ssafy.backend;\n\npublic class Player {\n    private int health = 10;\n\n"
    "    public int getHealth() {\n        return health;\n    }\n}\n"
)
UNFORMATTED_JAVA = (
    "package com.ssafy.backend;\n"
    "public class Player{private int health=10;public int getHealth(){return health;}}\n"
)
# 빈 catch는 Checkstyle이 자동으로 고치지 못한다.
BAD_JAVA = (
    "package com.ssafy.backend;\n\npublic class Player {\n    public void heal() {\n        try {\n"
    "            throw new IllegalStateException();\n        } catch (IllegalStateException error) {\n"
    "        }\n    }\n}\n"
)
JAVA_PATH = "backend/src/main/java/com/ssafy/backend/Player.java"
FAILING_JAVA_TEST = (
    "package com.ssafy.backend;\n\nimport static org.junit.jupiter.api.Assertions.assertEquals;\n\n"
    "import org.junit.jupiter.api.Test;\n\nclass PlayerTest {\n\n    @Test\n    void healthStartsAtTen() {\n"
    "        assertEquals(11, new Player().getHealth());\n    }\n}\n"
)
JAVA_TEST_PATH = "backend/src/test/java/com/ssafy/backend/PlayerTest.java"
GOOD_TS = "export const health = 10;\n"
UNFORMATTED_TS = "export const health = 10\n"
# `==`는 ESLint가 자동으로 고치지 못한다.
BAD_TS = "export const isAlive = (health: number) => health == 10;\n"
TS_PATH = "frontend/src/player.ts"


def hook_output(result):
    """Git은 훅의 stdout을 stderr로 돌리므로 두 출력을 합쳐 확인한다."""
    return result.stdout + result.stderr


class HookTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        subprocess.run(
            ["dotnet", "build", str(PROJECT / TOOL / "UnityLint.csproj"), "--no-restore"],
            cwd=PROJECT,
            check=True,
            capture_output=True,
        )

    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="unity-lint-tests-")
        self.addCleanup(self.temporary.cleanup)
        self.directory = Path(self.temporary.name).resolve()
        self.repository = self.directory / "repository"
        self.repository.mkdir()
        shutil.copytree(PROJECT / TOOL, self.repository / TOOL, ignore=shutil.ignore_patterns("tests"))
        shutil.copytree(PROJECT / "tools/git-hooks", self.repository / "tools/git-hooks")
        shutil.copytree(
            PROJECT / "backend", self.repository / "backend", ignore=shutil.ignore_patterns("build", ".gradle")
        )
        shutil.copytree(
            PROJECT / "frontend", self.repository / "frontend", ignore=shutil.ignore_patterns("node_modules")
        )
        for filename in (".editorconfig", ".gitattributes"):
            shutil.copy2(PROJECT / filename, self.repository / filename)
        (self.repository / ".gitignore").write_text(
            "tools/unity-lint/bin/\ntools/unity-lint/obj/\n", encoding="utf-8"
        )
        global_config = self.directory / "empty-git-config"
        global_config.touch()
        self.environment = {
            **os.environ,
            "GIT_CONFIG_GLOBAL": str(global_config),
            "GIT_CONFIG_NOSYSTEM": "1",
            "GIT_TERMINAL_PROMPT": "0",
            "DOTNET_NOLOGO": "1",
        }
        self.git("init", "--initial-branch=develop")
        self.git("config", "user.name", "Unity lint fixture")
        self.git("config", "user.email", "fixture@example.invalid")
        self.git("add", ".")
        self.git("commit", "-m", "fixture baseline")
        self.baseline = self.git("rev-parse", "HEAD").stdout.strip()
        self.lint("install")
        self.link_node_modules()

    def link_node_modules(self):
        """훅은 저장소의 frontend/node_modules를 쓴다. 복사 대신 실제 폴더를 링크한다."""
        link = self.repository / "frontend/node_modules"
        target = PROJECT / "frontend/node_modules"
        self.assertTrue(target.is_dir(), "먼저 `cd frontend && npm ci`를 실행하세요.")
        if os.name == "nt":
            subprocess.run(["cmd", "/c", "mklink", "/J", str(link), str(target)], check=True, capture_output=True)
            self.addCleanup(subprocess.run, ["cmd", "/c", "rmdir", str(link)], check=True, capture_output=True)
        else:
            link.symlink_to(target, target_is_directory=True)
            self.addCleanup(link.unlink)

    def execute(self, arguments, expected=0, input_text=None):
        result = subprocess.run(
            arguments,
            cwd=self.repository,
            env=self.environment,
            input=input_text,
            text=True,
            encoding="utf-8",
            errors="replace",
            capture_output=True,
            timeout=600,
        )
        if expected is not None:
            self.assertEqual(expected, result.returncode, result.stdout + result.stderr)
        return result

    def git(self, *arguments, expected=0):
        return self.execute(["git", *arguments], expected=expected)

    def lint(self, *arguments, expected=0, input_text=None):
        return self.execute(
            ["dotnet", str(self.repository / TOOL / "bin/Debug/net8.0/UnityLint.dll"), *arguments],
            expected=expected,
            input_text=input_text,
        )

    def write_code(self, source, filename="Player.cs"):
        path = self.repository / "Assets/Scripts" / filename
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(source, encoding="utf-8", newline="")
        return path.relative_to(self.repository).as_posix()

    def write_file(self, path, source):
        full = self.repository / path
        full.parent.mkdir(parents=True, exist_ok=True)
        full.write_text(source, encoding="utf-8", newline="")
        return path

    def seed_remote(self):
        self.remote = self.directory / "remote.git"
        self.git("init", "--bare", "--initial-branch=develop", str(self.remote))
        self.git("remote", "add", "origin", str(self.remote))
        self.git("push", "--set-upstream", "origin", "develop")

    def commit_without_hooks(self, message):
        empty_hooks = self.directory / "empty-hooks"
        empty_hooks.mkdir(exist_ok=True)
        self.git("-c", f"core.hooksPath={empty_hooks}", "commit", "-m", message)

    def test_commit_rejects_bad_index_even_when_working_file_is_fixed(self):
        path = self.write_code(BAD, "플레이어 이동.cs")
        self.git("add", path)
        self.write_code(GOOD, "플레이어 이동.cs")
        result = self.git("commit", "-m", "bad index", expected=None)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("UL001", result.stderr)
        self.assertEqual(self.baseline, self.git("rev-parse", "HEAD").stdout.strip())
        self.assertEqual(BAD, self.git("show", f":{path}").stdout)
        self.assertEqual(GOOD, (self.repository / path).read_text(encoding="utf-8"))

    def test_commit_accepts_good_index_without_staging_bad_working_changes(self):
        path = self.write_code(GOOD)
        self.git("add", path)
        self.write_code(BAD)
        self.git("commit", "-m", "good index")
        self.assertEqual(GOOD, self.git("show", f"HEAD:{path}").stdout)
        self.assertEqual(BAD, (self.repository / path).read_text(encoding="utf-8"))

    def test_formatter_is_idempotent_and_does_not_change_index(self):
        path = self.write_code(BAD)
        self.git("add", path)
        self.lint("format", path)
        first = (self.repository / path).read_bytes()
        self.lint("format", path)
        self.assertEqual(first, (self.repository / path).read_bytes())
        self.assertEqual(BAD, self.git("show", f":{path}").stdout)
        self.assertEqual(GOOD, first.decode("utf-8"))

    def test_unity_readability_rules_report_precise_locations(self):
        path = self.write_code("""using UnityEngine;
public class player : MonoBehaviour
{
    public int health;
    public int Choose(bool First, bool second)
    {
        if (First) return 1;
        try { return second ? 2 : First ? 3 : 4; } catch { }
        return 0;
    }
}
""")
        result = self.lint("check", path, expected=1)
        for rule in ("UL001", "UL002", "UL003", "UL004", "UL005", "UL006"):
            self.assertIn(f"error {rule}", result.stderr)
        self.assertIn(f"{path}(", result.stderr)

    def test_unity_serialized_private_field_is_allowed(self):
        path = self.write_code("""using UnityEngine;
public sealed class Player : MonoBehaviour
{
    [SerializeField] private float _moveSpeed = 4f;
    public float MoveSpeed => _moveSpeed;
    private void Update() { Move(); }
    private void Move() { transform.position += Vector3.right * (_moveSpeed * Time.deltaTime); }
}
""")
        self.lint("format", path)
        self.lint("check", path)

    def test_generated_code_is_skipped_but_marker_inside_string_is_not(self):
        generated = self.write_code("// <auto-generated/>\n" + BAD, "Generated.cs")
        suffix = self.write_code(BAD, "Generated.g.cs")
        self.git("add", generated, suffix)
        self.lint("staged")
        path = self.write_code('public class Player{public string Text=>"<auto-generated/>";}\n')
        self.lint("check", path, expected=1)

    def test_syntax_error_reports_path_and_blocks_commit(self):
        path = self.write_code("public class Player {\n")
        self.git("add", path)
        result = self.lint("staged", expected=1)
        self.assertIn(path, result.stderr)
        self.assertIn("error CS", result.stderr)

    def test_rule_configuration_exclusions_and_editor_symbols(self):
        path = self.write_code("""public class Player
{
#if UNITY_EDITOR
    private void Move() { if (true) return; }
#endif
}
""")
        result = self.lint("check", path, expected=1)
        self.assertIn("UL002", result.stderr)
        settings = self.repository / TOOL / "config/rules.json"
        policy = json.loads(settings.read_text(encoding="utf-8"))
        policy["disabledRules"] = ["UL001", "UL002"]
        settings.write_text(json.dumps(policy), encoding="utf-8")
        self.lint("check", path)
        policy["disabledRules"] = []
        policy["excludedPaths"] = ["Assets/Scripts/"]
        settings.write_text(json.dumps(policy), encoding="utf-8")
        self.lint("check")

    def test_push_checks_non_head_branch_commit_instead_of_working_files(self):
        self.seed_remote()
        self.git("switch", "-c", "feature/bad")
        path = self.write_code(BAD)
        self.git("add", path)
        self.commit_without_hooks("bad outgoing commit")
        self.git("switch", "develop")
        self.write_code(GOOD)
        result = self.git("push", "origin", "feature/bad", expected=None)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("UL001", result.stderr)
        self.assertEqual("", self.git("ls-remote", "origin", "refs/heads/feature/bad").stdout)

    def test_push_rejects_bad_intermediate_commit_even_after_fix(self):
        self.seed_remote()
        path = self.write_code(BAD)
        self.git("add", path)
        self.commit_without_hooks("bad intermediate")
        self.write_code(GOOD)
        self.git("add", path)
        self.git("commit", "-m", "fix latest snapshot")
        result = self.git("push", "origin", "develop", expected=None)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("UL001", result.stderr)

    def test_push_accepts_good_new_branch_tag_and_deletion(self):
        self.seed_remote()
        self.git("switch", "-c", "feature/good")
        path = self.write_code(GOOD)
        self.git("add", path)
        self.git("commit", "-m", "good outgoing commit")
        self.git("tag", "-a", "v0.0.1-fixture", "-m", "fixture tag")
        self.write_code(BAD)
        self.git("push", "origin", "HEAD:refs/heads/feature/good", "refs/tags/v0.0.1-fixture")
        self.git("push", "origin", "--delete", "feature/good")

    def test_multi_ref_push_rejects_bad_ref(self):
        self.seed_remote()
        self.git("switch", "-c", "feature/bad")
        path = self.write_code(BAD)
        self.git("add", path)
        self.commit_without_hooks("bad ref")
        self.git("switch", "-c", "feature/good", "develop")
        path = self.write_code(GOOD)
        self.git("add", path)
        self.git("commit", "-m", "good ref")
        result = self.git("push", "origin", "feature/bad", "feature/good", expected=None)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("UL001", result.stderr)
        self.assertEqual("", self.git("ls-remote", "origin", "refs/heads/feature/*").stdout)

    def test_installer_preserves_existing_hooks(self):
        self.git("config", "--unset", "core.hooksPath")
        old_hook = self.repository / ".git/hooks/pre-commit"
        old_hook.write_text("#!/bin/sh\necho existing hook\n", encoding="utf-8")
        original = old_hook.read_bytes()
        self.lint("install", expected=2)
        self.assertEqual(original, old_hook.read_bytes())
        result = self.git("config", "--get", "core.hooksPath", expected=None)
        self.assertNotEqual(0, result.returncode)

    def test_installer_migrates_previous_hook_location(self):
        self.git("config", "core.hooksPath", ".githooks")
        self.lint("install")
        self.assertEqual("tools/git-hooks", self.git("config", "--get", "core.hooksPath").stdout.strip())
        path = self.write_code(GOOD)
        self.git("add", path)
        self.git("commit", "-m", "commit after hook migration")

    def test_commit_auto_fixes_java_format_in_index_and_working_file(self):
        self.git("add", self.write_file(JAVA_PATH, UNFORMATTED_JAVA))
        result = self.git("commit", "-m", "unformatted java")
        self.assertIn("자동 수정: " + JAVA_PATH, hook_output(result))
        self.assertIn("Java lint: 커밋할 스테이징 코드, backend 검사 통과", hook_output(result))
        self.assertEqual(GOOD_JAVA, self.git("show", f"HEAD:{JAVA_PATH}").stdout)
        self.assertEqual(GOOD_JAVA, (self.repository / JAVA_PATH).read_text(encoding="utf-8"))
        self.assertEqual("", self.git("status", "--porcelain").stdout)

    def test_commit_blocks_unfixable_java_error_with_fix_hint(self):
        self.git("add", self.write_file(JAVA_PATH, BAD_JAVA))
        result = self.git("commit", "-m", "empty catch", expected=None)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("EmptyCatchBlock", result.stderr)
        self.assertIn("Java lint 실패", result.stderr)
        self.assertIn("gradlew spotlessApply", result.stderr)
        self.assertEqual(self.baseline, self.git("rev-parse", "HEAD").stdout.strip())

    def test_commit_fixes_partially_staged_java_in_index_only(self):
        self.git("add", self.write_file(JAVA_PATH, UNFORMATTED_JAVA))
        unstaged = UNFORMATTED_JAVA + "// 아직 stage 하지 않은 메모\n"
        self.write_file(JAVA_PATH, unstaged)
        result = self.git("commit", "-m", "partial staging")
        self.assertIn("자동 수정(index만): " + JAVA_PATH, hook_output(result))
        self.assertEqual(GOOD_JAVA, self.git("show", f"HEAD:{JAVA_PATH}").stdout)
        self.assertEqual(unstaged, (self.repository / JAVA_PATH).read_text(encoding="utf-8"))

    def test_commit_skips_java_and_typescript_tools_without_their_changes(self):
        self.git("add", self.write_code(GOOD), self.write_file("backend/README.md", "# 메모\n"))
        result = self.git("commit", "-m", "unity and readme only")
        self.assertIn("Unity lint:", hook_output(result))
        self.assertNotIn("Java lint", hook_output(result))
        self.assertNotIn("TypeScript lint", hook_output(result))

    def test_commit_auto_fixes_typescript_but_blocks_unfixable_rule(self):
        self.git("add", self.write_file(TS_PATH, BAD_TS))
        result = self.git("commit", "-m", "loose equality", expected=None)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("eqeqeq", result.stderr)
        self.assertIn("npm run lint:fix", result.stderr)
        self.assertEqual(self.baseline, self.git("rev-parse", "HEAD").stdout.strip())
        self.git("add", self.write_file(TS_PATH, UNFORMATTED_TS))
        result = self.git("commit", "-m", "unformatted typescript")
        self.assertIn("자동 수정: " + TS_PATH, hook_output(result))
        self.assertEqual(GOOD_TS, self.git("show", f"HEAD:{TS_PATH}").stdout)
        self.assertEqual(GOOD_TS, (self.repository / TS_PATH).read_text(encoding="utf-8"))

    def test_push_rejects_bad_intermediate_java_commit_without_rewriting(self):
        self.seed_remote()
        self.git("add", self.write_file(JAVA_PATH, BAD_JAVA))
        self.commit_without_hooks("bad java")
        bad_commit = self.git("rev-parse", "HEAD").stdout.strip()
        self.git("add", self.write_file(JAVA_PATH, GOOD_JAVA))
        self.commit_without_hooks("fixed java")
        head = self.git("rev-parse", "HEAD").stdout.strip()
        result = self.git("push", "origin", "develop", expected=None)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("EmptyCatchBlock", result.stderr)
        self.assertIn(f"푸시할 커밋 {bad_commit[:7]}", result.stderr)
        self.assertIn("rebase -i", result.stderr)
        self.assertEqual(self.baseline, self.git("ls-remote", "origin", "refs/heads/develop").stdout.split()[0])
        self.assertEqual(head, self.git("rev-parse", "HEAD").stdout.strip())
        self.assertEqual(bad_commit, self.git("rev-parse", "HEAD~1").stdout.strip())

    def test_push_rejects_failing_java_unit_test_but_commit_does_not_run_tests(self):
        self.seed_remote()
        self.git("add", self.write_file(JAVA_PATH, GOOD_JAVA), self.write_file(JAVA_TEST_PATH, FAILING_JAVA_TEST))
        result = self.git("commit", "-m", "failing unit test")
        self.assertIn("backend 검사 통과", hook_output(result))
        result = self.git("push", "origin", "develop", expected=None)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("healthStartsAtTen", result.stderr)
        self.assertIn("FAILED", result.stderr)
        self.assertEqual(self.baseline, self.git("ls-remote", "origin", "refs/heads/develop").stdout.split()[0])

    def test_push_skips_backend_and_frontend_when_commits_do_not_touch_them(self):
        self.seed_remote()
        self.git("add", self.write_code(GOOD))
        self.git("commit", "-m", "unity only")
        result = self.git("push", "origin", "develop")
        self.assertIn("검사할 backend 변경이 없습니다", hook_output(result))
        self.assertIn("검사할 frontend 변경이 없습니다", hook_output(result))

    def test_push_checks_typescript_of_non_head_branch_commit(self):
        self.seed_remote()
        self.git("switch", "-c", "feature/web")
        self.git("add", self.write_file(TS_PATH, BAD_TS))
        self.commit_without_hooks("bad typescript")
        self.git("switch", "develop")
        result = self.git("push", "origin", "feature/web", expected=None)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("eqeqeq", result.stderr)
        self.assertEqual("", self.git("ls-remote", "origin", "refs/heads/feature/web").stdout)
        self.git("switch", "feature/web")
        self.git("add", self.write_file(TS_PATH, GOOD_TS))
        self.git("commit", "--amend", "--no-edit")
        result = self.git("push", "origin", "feature/web")
        self.assertIn("frontend 검사 통과", hook_output(result))


if __name__ == "__main__":
    unittest.main()
