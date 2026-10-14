import copy
import importlib.util
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch


spec = importlib.util.spec_from_file_location("release_master", Path(__file__).parents[1] / "release_master.py")
release = importlib.util.module_from_spec(spec)
spec.loader.exec_module(release)


class FakeGitLab:
    def __init__(self, option="always"):
        self.project = {"id": 1, "merge_method": "merge", "squash_option": option}
        self.mr = {"source_branch": "develop", "target_branch": "master", "source_project_id": 1,
                   "target_project_id": 1, "state": "opened", "sha": "source", "squash": True}
        self.protection = {"push_access_levels": [{"access_level": 0}], "allow_force_push": False}
        self.target = "target"
        self.calls = []
        self.fail_merge = False
        self.fail_setting_response = False
        self.fail_restore = False

    def request(self, method, path="", data=None):
        self.calls.append((method, path, copy.deepcopy(data)))
        if not path:
            if method == "PUT":
                if self.fail_restore and data["squash_option"] == "always":
                    raise release.ReleaseError("Restore failed")
                self.project.update(data)
                if self.fail_setting_response and data["squash_option"] == "default_on":
                    raise release.ReleaseError("Setting response lost")
            return copy.deepcopy(self.project)
        if path.startswith("/protected_branches/"):
            return self.protection
        if path == "/repository/branches/master":
            return {"commit": {"id": self.target}}
        if path.endswith("/merge"):
            if self.fail_merge:
                raise release.ReleaseError("Merge failed")
            self.mr.update(state="merged", squash_commit_sha=None)
            return copy.deepcopy(self.mr)
        if method == "PUT":
            self.mr.update(data)
        result = copy.deepcopy(self.mr)
        result["squash_on_merge"] = self.project["squash_option"] == "always" or self.mr["squash"]
        return result


def fake_git(*args):
    return {
        ("rev-parse", "origin/develop"): "source",
        ("rev-parse", "origin/master"): "target",
        ("rev-list", "--parents", "-n", "1", "target"): "target previous develop-old",
        ("rev-parse", "target^{tree}"): "old-tree",
        ("rev-parse", "develop-old^{tree}"): "old-tree",
        ("rev-parse", "source^{tree}"): "source-tree",
        ("merge-tree", "--write-tree", "target", "source"): "source-tree",
    }.get(args, "")


class ReleaseTests(unittest.TestCase):
    def test_check_has_no_api_writes(self):
        api = FakeGitLab()
        with patch.object(release, "git", side_effect=fake_git):
            release.inspect_release(api, 7)
        self.assertTrue(all(method == "GET" for method, _, _ in api.calls))

    def test_rejects_another_source_and_fork(self):
        for change in ({"source_branch": "feat/example"}, {"source_project_id": 2}):
            with self.subTest(change=change):
                api = FakeGitLab()
                api.mr.update(change)
                with self.assertRaises(release.ReleaseError), patch.object(release, "git") as git:
                    release.inspect_release(api, 7)
                git.assert_not_called()

    def test_rejects_direct_push_and_force_push(self):
        for protection in (
            {"push_access_levels": [{"access_level": 40}]},
            {"push_access_levels": [{"access_level": 0, "user_id": 123}]},
            {"push_access_levels": [{"access_level": 0}], "allow_force_push": True},
        ):
            with self.subTest(protection=protection):
                api = FakeGitLab()
                api.protection = protection
                with self.assertRaises(release.ReleaseError):
                    release.inspect_release(api, 7)

    def test_rejects_stale_draft_conflicts_and_closed_mr(self):
        for change in ({"sha": "stale"}, {"draft": True}, {"has_conflicts": True}, {"state": "merged"}):
            with self.subTest(change=change):
                api = FakeGitLab()
                api.mr.update(change)
                with self.assertRaises(release.ReleaseError), patch.object(release, "git", side_effect=fake_git):
                    release.inspect_release(api, 7)

    def test_merge_pins_sha_keeps_branches_and_restores_require(self):
        api = FakeGitLab()
        with patch.object(release, "git") as git:
            release.merge_release(api, 7, copy.deepcopy(api.project), "source", "target")
        merge = [data for method, path, data in api.calls if path.endswith("/merge")]
        self.assertEqual(merge, [{"sha": "source", "squash": False, "should_remove_source_branch": False}])
        self.assertEqual(api.project["squash_option"], "always")
        git.assert_any_call("merge-base", "--is-ancestor", "source", "origin/master")

    def test_rejects_master_commit_and_extra_master_content(self):
        changes = (
            (("rev-list", "--parents", "-n", "1", "target"), "target previous"),
            (("rev-parse", "target^{tree}"), "manual-master-tree"),
            (("merge-tree", "--write-tree", "target", "source"), "extra-content-tree"),
        )
        for command, output in changes:
            with self.subTest(command=command):
                def changed_git(*args):
                    return output if args == command else fake_git(*args)
                with self.assertRaises(release.ReleaseError), patch.object(release, "git", side_effect=changed_git):
                    release.inspect_release(FakeGitLab(), 7)

    def test_failure_and_lost_setting_response_restore_require(self):
        for failure in ("fail_merge", "fail_setting_response"):
            with self.subTest(failure=failure):
                api = FakeGitLab()
                setattr(api, failure, True)
                with self.assertRaises(release.ReleaseError):
                    release.merge_release(api, 7, copy.deepcopy(api.project), "source", "target")
                self.assertEqual(api.project["squash_option"], "always")

    def test_target_change_does_not_merge(self):
        api = FakeGitLab()
        api.target = "new-target"
        with self.assertRaises(release.ReleaseError):
            release.merge_release(api, 7, copy.deepcopy(api.project), "source", "target")
        self.assertEqual(api.project["squash_option"], "always")
        self.assertFalse(any(path.endswith("/merge") for _, path, _ in api.calls))

    def test_reports_restore_failure(self):
        api = FakeGitLab()
        api.fail_restore = True
        with self.assertRaisesRegex(release.ReleaseError, "Require 복원 실패"):
            release.merge_release(api, 7, copy.deepcopy(api.project), "source", "target")

    def test_retargeted_mr_does_not_merge(self):
        api = FakeGitLab()
        api.mr["target_branch"] = "another-branch"
        with self.assertRaises(release.ReleaseError):
            release.merge_release(api, 7, copy.deepcopy(api.project), "source", "target")
        self.assertEqual(api.project["squash_option"], "always")
        self.assertFalse(any(path.endswith("/merge") for _, path, _ in api.calls))

    def test_existing_non_required_setting_is_not_overwritten(self):
        for option in ("never", "default_off", "default_on"):
            with self.subTest(option=option):
                api = FakeGitLab(option)
                with patch.object(release, "git"):
                    release.merge_release(api, 7, copy.deepcopy(api.project), "source", "target")
                self.assertFalse(any(method == "PUT" and not path for method, path, _ in api.calls))


class GitHistoryTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="release-history-")
        self.repo = Path(self.temp.name).resolve()
        self.assertTrue(self.repo.is_relative_to(Path(tempfile.gettempdir()).resolve()))
        self.addCleanup(self.temp.cleanup)
        self.git("init", "-b", "master")
        self.git("config", "user.name", "Release test")
        self.git("config", "user.email", "release-test@example.invalid")
        self.git("config", "core.autocrlf", "false")
        self.commit_content("initial")
        self.git("switch", "-c", "develop")

    def git(self, *args):
        result = subprocess.run(["git", *args], cwd=self.repo, capture_output=True, text=True)
        if result.returncode:
            raise AssertionError(result.stderr + result.stdout)
        return result.stdout.strip()

    def commit_content(self, content):
        (self.repo / "game.txt").write_text(content + "\n", encoding="utf-8")
        self.git("add", "game.txt")
        self.git("commit", "-m", content)

    def test_three_normal_releases_have_no_content_conflict(self):
        for index in range(3):
            self.git("switch", "develop")
            self.commit_content(f"version-{index}")
            tree = self.git("merge-tree", "--write-tree", "master", "develop")
            self.assertEqual(tree, self.git("rev-parse", "develop^{tree}"))
            self.git("switch", "master")
            self.git("merge", "--no-ff", "develop", "-m", f"release-{index}")
            self.git("merge-base", "--is-ancestor", "develop", "master")
            self.git("diff", "--quiet", "master", "develop")

    def test_squashed_release_reproduces_next_release_conflict(self):
        self.commit_content("version-1")
        self.git("switch", "master")
        self.git("merge", "--squash", "develop")
        self.git("commit", "-m", "squashed-release")
        self.git("switch", "develop")
        self.commit_content("version-2")
        with self.assertRaisesRegex(AssertionError, "CONFLICT"):
            self.git("merge-tree", "--write-tree", "master", "develop")


if __name__ == "__main__":
    unittest.main()
