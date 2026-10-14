# 프로젝트 작업 규칙

## Git

- 유형: `feat` 기능·콘텐츠, `fix` 버그, `balance` 밸런스, `perf` 성능, `refactor` 구조 개선, `chore` 설정·패키지, `docs` 문서.
- 브랜치명: `유형/짧은-작업명`. 작업명은 영문 소문자와 `-` 사용. 예: `feat/player-dash`.
- 커밋·MR 제목: `유형(범위): 한국어 변경 내용`. 범위는 선택. 예: `feat(audio): 피격 효과음 추가`.
- 최신 `develop`에서 작업 브랜치를 생성한다. 한 브랜치·커밋·MR에는 하나의 목적을 담는다.
- `develop`은 개발 통합, `master`는 버전별 배포용이다. 두 브랜치에 직접 푸시하거나 강제 푸시하지 않는다.
- 작업 브랜치 → `develop`: 다른 팀원 1명 이상 리뷰 후 Squash 머지하고 작업 브랜치를 삭제한다.
- `develop` → `master`: Maintainer가 출발 브랜치와 배포 검증을 확인하고 머지한다. Squash하지 않고 두 브랜치를 유지한다.
- `master`에는 `develop` MR만 반영한다. 배포 때마다 `docs/development/release-workflow.md`의 절차 또는 `tools/gitlab/release_master.py`를 사용해 Squash 강제를 잠깐 해제하고 병합 후 원복한다. 전역 `Require` 상태에서 배포 MR을 바로 병합하지 않는다.
- MR 본문에 변경 내용, 확인 방법·테스트 씬, 관련 씬·프리팹·설정을 적는다. 시각적 변경은 이미지·영상 첨부.
- 머지 전 대상 브랜치의 최신 변경을 반영하고 컴파일·플레이를 확인한다. 충돌 해결 후 다시 검증한다. 실행하지 못한 검증은 미검증으로 명시한다.
- 릴리즈는 검증된 `master` 커밋에 `v0.1.0` 형식의 태그로 기록한다.

## Unity

- 팀의 Unity 버전을 유지한다. 에디터·패키지·공통 설정 변경은 먼저 공유한다.
- 에셋·폴더와 `.meta`를 함께 관리한다. 이동·이름 변경은 Unity Project 창에서 수행한다.
- 같은 씬·프리팹의 동시 편집을 피하고 작업 시작·종료를 공유한다.
- 커밋 전 씬·프로젝트 저장과 변경 파일을 확인한다.
- Unity용 `.gitignore`를 적용하고 `Library`, `Temp`, `Logs`, `UserSettings`, 빌드 결과물은 제외한다.
- 대용량 모델·PSD·음원은 추가 전 공유하고 Git LFS 사용 여부를 정한다.

## Jira

- Epic·Story·Task만 사용한다. 버그 수정은 새 Task로 등록한다.
- Epic은 큰 기능 단위다. 예: `전투 시스템`.
- Story 제목은 동사형이며 상위 Epic이 필수다. 예: `근접 공격하기`. 설명·스토리 포인트·담당자는 작성하지 않고 관련 Task를 연결한다.
- Task는 한 사람이 수행하는 작업 단위다. 설명(작업 내용·완료 조건), 스토리 포인트, 담당자 1명을 반드시 입력한다.
- Task는 관련 Story와 같은 Epic 아래에 두고, Linked issues의 `relates to`로 Story와 연결한다.
- 예: `전투 시스템` Epic 아래 `근접 공격하기` Story와 `공격 판정 구현` Task를 생성·연결한다. Task 설명: 범위 안의 적에게만 피해 적용 / 포인트: 3 / 담당자: 실제 작업자 1명.
- 필수 값이 없으면 임의로 채우지 않고 사용자에게 확인한다.

## 응답 스타일
- 작업 시작 시 `docs/ai/attention-kind.md`를 읽고 응답 스타일을 따른다.
- 사용자에게 한국어로 답한다.

## 코딩 지침
- 작업 시작 시 `docs/ai/karpathy-guidelines.md`를 읽고 코딩 지침을 따른다.
- Unity C# 작성·수정 및 커밋·푸시 준비 시 `.agents/skills/unity-code-quality/SKILL.md`를 읽고 해당 스킬을 따른다.
- 완료·수정 완료·검증 통과를 보고하거나 커밋·MR을 준비하기 전에 `.agents/skills/verification-before-completion/SKILL.md`를 읽고 실제 검증 결과를 확인한다.
