# develop → master 배포 MR

`master`에는 `develop`에서 오는 MR만 병합한다. 직접 커밋·푸시, 다른 작업 브랜치의 MR,
Squash, Rebase 병합을 하지 않는다. 두 브랜치를 계속 유지하고 Merge commit으로 병합한다.
그러면 마지막 배포의 개발 커밋이 두 브랜치의 공통 이력에 남는다.
`master`의 병합 커밋 때문에 `develop`이 몇 커밋 뒤처져 보이는 것은 내용 충돌과 다르다.

## 현재 GitLab 설정

- 전역 `Squash commits when merging`: 평소 `Require`.
- 병합 방식: `Merge commit`.
- `develop`·`master` 직접 푸시: `No one`, 강제 푸시: 금지.
- `master` MR 병합 권한: `Maintainers`.
- 작업 브랜치 → `develop`: 다른 팀원 1명 이상 리뷰, Squash, 작업 브랜치 삭제.

현재 서버에서는 개별 브랜치의 Squash 설정을 편집할 수 없다.
전역 `Require`를 그대로 둔 채 배포 MR에서만 Squash를 해제할 수 없으므로,
배포 중에만 `Encourage`로 바꾸고 완료·실패 후 `Require`를 복원한다.
기능이 제공되는 GitLab 환경으로 변경하면 전역 `Require`, `master` 규칙 `Do not allow`를 설정한다.

## 배포 도구

Python 3.9 이상과 Git 2.38 이상이 필요하다. 프로젝트 최상위에서 실행한다.
GitLab API를 사용할 수 있는 Maintainer의 기존 인증 또는 `GITLAB_TOKEN` 환경 변수가 필요하다.
Git fetch 인증만 가능하고 API 요청은 401/403이면 API 권한이 있는 인증을 별도로 준비한다.
토큰을 파일·커밋·명령 인자에 넣지 않는다.

```powershell
# MR 번호만 바꾸면 된다. 설정·MR을 수정하지 않는 사전 검사.
python tools/gitlab/release_master.py --mr 7

# Maintainer가 해당 develop SHA의 Unity 컴파일·플레이와 배포 검증을 마친 뒤 실행.
python tools/gitlab/release_master.py --mr 7 --merge
```

도구는 같은 프로젝트의 열린 `develop → master` MR만 허용한다.
두 브랜치의 직접 푸시·강제 푸시 금지, master의 마지막 병합 이력·내용,
최신 develop SHA와 병합 결과가 develop 내용과 같은지 검사한다.
검사 후 source SHA가 바뀌면 GitLab의 SHA 검증으로 병합을 거부한다.
GitLab의 기존 승인·파이프라인·논의 검사를 우회하지 않는다.

`--merge`는 필요한 경우에만 Squash 강제를 잠깐 풀고, `squash=false` 및
`should_remove_source_branch=false`로 즉시 병합한다. Auto merge는 예약하지 않는다.
이후 개발 커밋의 master 포함 여부·파일 내용 일치와 원래 Squash 설정을 확인한다.
실패할 때도 `finally`에서 원래 설정을 복원한다.

배포는 한 명씩 실행하고, 잠깐 설정이 풀린 동안 다른 MR을 병합하지 않는다.
프로세스 강제 종료·컴퓨터 종료·네트워크 장애로 서버 설정 복원까지 실패하면
`Settings → Merge requests → Squash commits when merging → Require`를 직접 복원한다.
로컬 도구이므로 GitLab 화면에서 다른 방식으로 병합하는 행위 자체를 서버에서 차단하지는 못한다.

## 도구 없이 배포하는 경우

1. Maintainer가 출발 브랜치 `develop`, 도착 브랜치 `master`, 검증한 source SHA를 확인한다.
2. 프로젝트의 Squash 설정을 잠깐 `Require → Encourage`로 변경한다.
3. 배포 MR의 `Squash commits`를 해제하고 `Delete source branch`도 해제한다.
4. MR을 병합한 뒤 개발 커밋이 master 이력에 포함되고 두 브랜치가 유지되는지 확인한다.
5. 성공·실패 여부와 관계없이 프로젝트 Squash 설정을 `Require`로 복원한다.

이 절차를 매 배포에 적용해야 한다. 복구 때 한 번 해제한 뒤 다음 배포를 Squash하면 이력이 다시 갈라진다.

## 검증

```powershell
python -m unittest discover -s tools/gitlab/tests -v
```

실제 Git 저장소로 연속 3회 배포가 충돌 없이 가능한지 검사하고,
Squash 배포 후 다음 개발 변경이 충돌하는 회귀 사례를 재현한다.
API 모의 테스트는 잘못된 출발 브랜치·fork·직접 푸시 허용·SHA 변경 거부,
병합 실패·설정 응답 유실 시 복원과 두 브랜치 유지 옵션을 검증한다.
이 검사는 Unity 컴파일·플레이 검증을 대신하지 않는다.

## 출처

- [GitLab Squash 설정](https://docs.gitlab.com/user/project/merge_requests/squash_and_merge/)
- [브랜치별 Squash 규칙과 제공 범위](https://docs.gitlab.com/user/project/repository/branches/branch_rules/#edit-squash-commits-option)
- [MR 병합 API와 SHA 검증](https://docs.gitlab.com/api/merge_requests/#merge-a-merge-request)
