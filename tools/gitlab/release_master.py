"""Check or merge this project's develop -> master MR without losing history."""

import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import urllib.error
import urllib.request


ROOT = Path(__file__).resolve().parents[2]
HOST = "lab.ssafy.com"
PROJECT = "s15-final%2FS15P31E107"
API_URL = f"https://{HOST}/api/v4/projects/{PROJECT}"


class ReleaseError(Exception):
    pass


def git(*args):
    result = subprocess.run(
        ["git", *args], cwd=ROOT, capture_output=True, text=True, encoding="utf-8"
    )
    if result.returncode:
        raise ReleaseError(f"Git 검사 실패: {' '.join(args)}")
    return result.stdout.strip()


def token():
    if os.environ.get("GITLAB_TOKEN"):
        return os.environ["GITLAB_TOKEN"]
    credentials = subprocess.run(
        ["git", "credential", "fill"],
        input=f"protocol=https\nhost={HOST}\npath=s15-final/S15P31E107.git\n\n",
        cwd=ROOT,
        capture_output=True,
        text=True,
        timeout=15,
        env={**os.environ, "GIT_TERMINAL_PROMPT": "0", "GCM_INTERACTIVE": "never"},
    )
    values = dict(line.split("=", 1) for line in credentials.stdout.splitlines() if "=" in line)
    if credentials.returncode or not values.get("password"):
        raise ReleaseError("GitLab API 권한이 있는 기존 인증 또는 GITLAB_TOKEN이 필요합니다.")
    return values["password"]


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


class GitLab:
    def __init__(self, access_token):
        self.access_token = access_token
        self.opener = urllib.request.build_opener(NoRedirect())

    def request(self, method, path="", data=None):
        request = urllib.request.Request(
            API_URL + path,
            data=json.dumps(data).encode() if data is not None else None,
            headers={"PRIVATE-TOKEN": self.access_token, "Content-Type": "application/json"},
            method=method,
        )
        try:
            with self.opener.open(request, timeout=30) as response:
                return json.load(response)
        except urllib.error.HTTPError as error:
            raise ReleaseError(f"GitLab {method} {path or '/project'}: HTTP {error.code}") from None
        except urllib.error.URLError:
            raise ReleaseError("GitLab 연결 실패. 네트워크와 인증을 확인하세요.") from None


def inspect_release(api, iid):
    project = api.request("GET")
    if project.get("merge_method") != "merge":
        raise ReleaseError("Merge commit 방식이 필요합니다. 설정을 임의로 바꾸지 않습니다.")
    for branch in ("develop", "master"):
        protection = api.request("GET", f"/protected_branches/{branch}")
        push = protection.get("push_access_levels", [])
        if not push or any(
            entry.get("access_level") != 0 or entry.get("user_id") or entry.get("group_id")
            or entry.get("deploy_key_id") for entry in push
        ) or protection.get("allow_force_push"):
            raise ReleaseError(f"{branch}의 직접 푸시 또는 강제 푸시가 허용돼 있습니다.")
    mr = api.request("GET", f"/merge_requests/{iid}")
    if (mr.get("source_branch"), mr.get("target_branch")) != ("develop", "master"):
        raise ReleaseError("develop -> master MR만 처리합니다.")
    if mr.get("source_project_id") != project["id"] or mr.get("target_project_id") != project["id"]:
        raise ReleaseError("같은 프로젝트의 develop -> master MR만 처리합니다.")
    if mr.get("state") != "opened" or mr.get("draft") or mr.get("work_in_progress"):
        raise ReleaseError("병합 준비가 끝난 열린 MR이 필요합니다.")
    if mr.get("has_conflicts") or mr.get("blocking_discussions_resolved") is False:
        raise ReleaseError("충돌 또는 미해결 논의를 먼저 해결하세요.")
    git("fetch", "origin", "develop", "master")
    source = git("rev-parse", "origin/develop")
    target = git("rev-parse", "origin/master")
    if mr.get("sha") != source:
        raise ReleaseError("MR과 최신 develop의 SHA가 다릅니다. 다시 확인하세요.")
    parents = git("rev-list", "--parents", "-n", "1", target).split()
    if len(parents) != 3:
        raise ReleaseError("master에 일반 커밋이 있습니다. 병합 이력을 먼저 복구하세요.")
    git("merge-base", "--is-ancestor", parents[2], source)
    if git("rev-parse", f"{target}^{{tree}}") != git("rev-parse", f"{parents[2]}^{{tree}}"):
        raise ReleaseError("master 내용이 마지막으로 병합한 개발 내용과 다릅니다.")
    merged_tree = git("merge-tree", "--write-tree", target, source)
    if merged_tree != git("rev-parse", f"{source}^{{tree}}"):
        raise ReleaseError("병합 결과에 develop 이외의 변경이 있습니다.")
    return project, mr, source, target


def merge_release(api, iid, project, source, target):
    previous = project["squash_option"]
    if previous not in ("always", "never", "default_on", "default_off"):
        raise ReleaseError("알 수 없는 Squash 설정입니다.")
    changed = previous == "always"
    try:
        if changed:
            # A failed response can still mean the setting was applied on the server.
            api.request("PUT", data={"squash_option": "default_on"})
        api.request("PUT", f"/merge_requests/{iid}", {"squash": False, "remove_source_branch": False})
        if api.request("GET", "/repository/branches/master")["commit"]["id"] != target:
            raise ReleaseError("검사 후 master가 변경됐습니다. 배포는 한 명씩 실행하세요.")
        mr = api.request("GET", f"/merge_requests/{iid}")
        if (mr.get("source_branch"), mr.get("target_branch")) != ("develop", "master"):
            raise ReleaseError("검사 후 MR의 브랜치가 변경됐습니다. 병합을 중단합니다.")
        if mr.get("squash_on_merge") is not False or mr.get("sha") != source:
            raise ReleaseError("Squash가 강제되거나 develop이 변경됐습니다. 병합을 중단합니다.")
        api.request("PUT", f"/merge_requests/{iid}/merge", {
            "sha": source, "squash": False, "should_remove_source_branch": False,
        })
        mr = api.request("GET", f"/merge_requests/{iid}")
        if mr.get("state") != "merged" or mr.get("squash_commit_sha"):
            raise ReleaseError("Squash 없는 병합 완료를 확인하지 못했습니다. MR 상태를 확인하세요.")
    finally:
        if changed:
            try:
                api.request("PUT", data={"squash_option": previous})
                if api.request("GET").get("squash_option") != previous:
                    raise ReleaseError("복원 결과가 원래 설정과 다릅니다.")
            except Exception as error:
                raise ReleaseError("Squash Require 복원 실패. Settings > Merge requests에서 즉시 복원하세요.") from error
    git("fetch", "origin", "develop", "master")
    git("merge-base", "--is-ancestor", source, "origin/master")
    git("diff", "--quiet", "origin/master", source)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mr", type=int, required=True, help="develop -> master MR 번호")
    parser.add_argument("--merge", action="store_true", help="검증 완료된 MR을 병합하고 Squash 설정 복원")
    args = parser.parse_args()
    try:
        remote = git("remote", "get-url", "origin")
        if remote not in (f"https://{HOST}/s15-final/S15P31E107.git", f"git@{HOST}:s15-final/S15P31E107.git"):
            raise ReleaseError("이 도구는 S15P31E107 저장소 전용입니다.")
        api = GitLab(token())
        project, mr, source, target = inspect_release(api, args.mr)
        print(f"PASS: !{args.mr}, develop -> master, 충돌 없음, develop SHA {source[:8]}")
        if args.merge:
            merge_release(api, args.mr, project, source, target)
            print("PASS: Squash 없이 병합, 두 브랜치 유지, 원래 Squash 설정 확인 완료.")
        else:
            print("읽기 전용 검사입니다. Unity 검증 후 --merge로 배포하세요.")
        return 0
    except (ReleaseError, subprocess.TimeoutExpired) as error:
        print(f"ERROR: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
