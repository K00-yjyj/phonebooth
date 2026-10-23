# 프로젝트 작업 규칙

## Git

- 유형: `feat` 기능·콘텐츠, `fix` 버그, `balance` 밸런스, `perf` 성능, `refactor` 구조 개선, `chore` 설정·패키지, `docs` 문서.
- 브랜치명: `유형/티켓키-짧은-작업명`. 작업명은 영문 소문자와 `-` 사용. 예: `feat/S15P31E107-123-player-dash`.
- 커밋·MR 제목: `유형(범위): 한국어 변경 내용`. 범위는 선택. 예: `feat(audio): 피격 효과음 추가`.
- 최신 `develop`에서 작업 브랜치를 생성한다. 한 브랜치·커밋·MR에는 하나의 목적을 담는다.
- `develop`은 개발 통합, `master`는 버전별 배포용이다. 두 브랜치에 직접 푸시하거나 강제 푸시하지 않는다.
- 작업 브랜치 → `develop`: 다른 팀원 1명 이상 리뷰 후 Squash 머지하고 작업 브랜치를 삭제한다.
- `develop` → `master`: Maintainer가 출발 브랜치와 배포 검증을 확인하고 머지한다. Squash하지 않고 두 브랜치를 유지한다.
- `master`에는 `develop` MR만 반영한다. 배포 때마다 `docs/development/release-workflow.md`의 절차 또는 `tools/gitlab/release_master.py`를 사용해 Squash 강제를 잠깐 해제하고 병합 후 원복한다. 전역 `Require` 상태에서 배포 MR을 바로 병합하지 않는다.
- MR 본문은 기본 템플릿(`.gitlab/merge_request_templates/Default.md`)을 따라 변경 내용, 확인 방법·테스트 씬, 관련 씬·프리팹·설정을 적는다. 시각적 변경은 이미지·영상 첨부.
- 머지 전 대상 브랜치의 최신 변경을 반영하고 컴파일·플레이를 확인한다. 충돌 해결 후 다시 검증한다. 실행하지 못한 검증은 미검증으로 명시한다.
- 릴리즈는 검증된 `master` 커밋에 `v0.1.0` 형식의 태그로 기록한다.

## Unity

- 팀의 Unity 버전을 유지한다. 에디터·패키지·공통 설정 변경은 먼저 공유한다.
- 에셋·폴더와 `.meta`를 함께 관리한다. 이동·이름 변경은 Unity Project 창에서 수행한다.
- 같은 씬·프리팹의 동시 편집을 피하고 작업 시작·종료를 공유한다.
- 커밋 전 씬·프로젝트 저장과 변경 파일을 확인한다.
- Unity용 `.gitignore`를 적용하고 `Library`, `Temp`, `Logs`, `UserSettings`, 빌드 결과물은 제외한다.
- 대용량 모델·PSD·음원은 추가 전 공유하고 Git LFS 사용 여부를 정한다.

## 상호작용 입력과 안내

- 새 상호작용을 추가하거나 수정하기 전에 `docs/development/interaction-actions.md`를 읽고 공통 경로로 구현한다. 입력만 만들거나 안내만 별도로 구현한 상태를 완료로 처리하지 않는다.
- 기본 상호작용 키(기본 E)는 `IInteractable`로 구현하고 사용 가능 조건은 `CanInteract(player)`에서 제공한다. 필수 `Instruction`에 동작 이름의 한영 번역 키와 `Press`/`Hold`를 정의한다. HUD는 이 정보와 실제 설정 키로 안내 문장을 자동 생성한다. `Instruction`이 없는 새 구현은 컴파일되지 않으며, 기본 ‘상호작용’ 문구를 완성된 안내로 사용하지 않는다. 길게 누르는 기능은 같은 `Instruction.IsHeld`로 지속 입력을 확인한다. 전용 위치·시선 조건은 같은 GameObject의 `InteractionHint`로 지정한다.
- 새 키 행동은 `Resources/ControlActions`의 `GameKeyAction`과 대상의 `KeyInteraction`을 함께 등록한다. `Action Entry`에는 동작 이름만, `Input Mode`에는 `Press`/`Hold`를 지정한다. 키와 누르기 설명은 HUD가 조합하므로 별도 완성 문장을 만들지 않는다. `On Pressed`에 시작 동작을, Hold이면 `On Held`에 지속 동작과 `On Released`에 종료 동작을 연결한다. 사용 가능 상태는 `SetAvailable(bool)`로 입력과 안내에 함께 제공한다. 이미 공통 입력이 처리하는 행동을 다른 `Update`에서 다시 실행하지 않는다.
- 실제 입력과 안내는 같은 사용자 키 설정을 읽는다. 새 행동에 `Input.GetKeyDown(KeyCode.G)` 같은 고정 키 입력이나 `[G]` 같은 고정 키 안내를 추가하지 않는다. `Frontend` 한영 안내에는 `{key}`를 사용한다.
- 거리·시야·벽 가림·대상 선택은 `InteractionTargeting`의 공통 판정을 사용한다. 기능 코드나 HUD에 별도 거리·시선 판정을 복제하지 않는다. 서버 권한·거리·상태 검증은 해당 기능에서 유지한다.
- 검증에는 안내 대상과 실행 대상 일치, 키 변경 시 실제 입력·안내 동시 변경, 거리 이탈·벽·사용 불가 상태에서 두 경로 차단, 한영 문구를 포함한다.

## 미션(기믹) 추가

- 새 미션을 만들거나 수정하기 전에 `docs/development/missions.md`를 읽고 공통 경로로 구현한다.
- `Mission`을 상속해 조작만 구현하고 성공은 서버에서 `Complete()`로 알린다. 배치·완료 집계·탈출 목표를 기능 코드에서 따로 만들지 않는다.
- 프리팹을 `DefaultNetworkPrefabs`에 등록하고 `Data/Missions/MissionSettings.asset`의 `Missions` 목록에 추가해야 판마다 무작위 배치에 나온다. 씬에 직접 두지 않는다.
- 수치(스테이지별 최대 미션 수·탈출 목표, 정보 교환형 시간 공식)는 `MissionSettings.asset`에서만 조정하고 코드에 고정하지 않는다.
- 다른 위치가 필요한 미션은 `ExtraSpotCount`·`AcceptsExtraSpot`으로 자리를 요청하고, 정보 교환형 주기는 `InfoExchange.Period`를 쓴다.
- 검증에는 로컬 호스트 배치(`[MissionDirector]` 로그), 성공·실패, 완료 집계를 포함한다.

## Jira

- Epic·Story·Task만 사용한다. 버그 수정은 새 Task로 등록한다.
- Epic은 큰 기능 단위다. 예: `전투 시스템`.
- Story 제목은 동사형이며 상위 Epic이 필수다. 예: `근접 공격하기`. 설명·스토리 포인트·담당자는 작성하지 않고 관련 Task를 연결한다.
- Task는 한 사람이 수행하는 작업 단위다. 설명(작업 내용·완료 조건), 스토리 포인트, 담당자 1명을 반드시 입력한다.
- Task 제목은 `[분류] 작업 내용` 형식으로 쓴다. 분류는 기존 Task에서 쓰는 값을 따른다. 예: `[feat] 최소 HUD 구현`, `[기획] 사운드·BGM 구성 설계`, `[설계] 기술 스택 선정`.
- Task는 관련 Story와 같은 Epic 아래에 두고, Linked issues의 `relates to`로 Story와 연결한다.
- 예: `전투 시스템` Epic 아래 `근접 공격하기` Story와 `공격 판정 구현` Task를 생성·연결한다. Task 설명: 범위 안의 적에게만 피해 적용 / 포인트: 3 / 담당자: 실제 작업자 1명.
- 필수 값이 없으면 임의로 채우지 않고 사용자에게 확인한다.

### 스토리 포인트

1인당 주 50포인트를 기준으로, 하루 작업량을 10포인트로 계산한다. 구현뿐 아니라 리뷰 대응·테스트까지 포함한다.

| 포인트 | 예상 작업량 |
| --- | --- |
| 1~2 | 수치·문구·설정 변경 등 작은 작업 |
| 5 | 반나절 정도 필요한 작업 |
| 10 | 하루 정도 필요한 작업 |
| 20 | 이틀 정도 필요한 작업 |

### 브랜치 생성·커밋·푸시할 때

- Jira 사이트는 `ssafy.atlassian.net`, 프로젝트 키는 `S15P31E107`이다.
- `develop`에 머지된 MR 본문에 `Closes S15P31E107-123`이 있으면 GitLab Jira 연동이 해당 이슈를 자동으로 `Done` 처리한다. 제목에만 있는 티켓 키로는 전환되지 않는다. 따라서 모든 작업은 Jira Task 1개와 연결한다.
- 브랜치 생성 전 Jira MCP로 작업에 맞는 기존 Task를 검색한다. 담당자가 본인이고 `Done`이 아닌 Task 중 작업 내용이 맞는 것이 있으면 그 티켓을 사용한다.
- 맞는 Task가 없으면 Jira MCP로 새 Task를 생성한다. 위 Jira 규칙(같은 Epic, Story와 `relates to` 연결, 설명·스토리 포인트·담당자 1명)을 따르고, 필수 값이 없으면 생성 전에 사용자에게 확인한다.
- 후보 Task가 여러 개이거나 맞는지 애매하면 임의로 고르지 않고 사용자에게 확인한다.
- 브랜치를 생성할 때 사용할 Task를 Jira MCP로 현재 진행 중인 스프린트에 넣고 상태를 `In Progress`로 바꾼다. 새로 만든 Task와 기존 Task 모두 해당하며, 이미 진행 중인 스프린트에 있으면 상태만 바꾼다. 진행 중인 스프린트가 없거나 여러 개면 사용자에게 확인한다.
- 사용할 티켓 키를 사용자에게 알린 뒤 브랜치를 생성한다. 브랜치명에 티켓 키를 넣는다(위 Git 규칙). 예: `feat/S15P31E107-123-player-dash`.
- 이후 해당 브랜치의 모든 커밋 제목 끝에 티켓 키를 붙인다. 예: `feat(audio): 피격 효과음 추가 S15P31E107-123`.
- Squash 머지 시 MR 제목이 커밋 메시지가 되므로 MR 제목 끝에도 같은 티켓 키를 붙인다.
- MR을 만들면 GitLab이 브랜치명의 티켓 키로 본문 끝에 `Closes S15P31E107-123`을 자동으로 붙인다. 이 줄은 지우지 않으며, 없으면 직접 추가한다.
- 한 브랜치에는 하나의 티켓 키만 사용한다.
- `Done` 전환은 GitLab Jira 연동이 MR 머지 시 처리한다. `In Progress` 전환은 자동화되어 있지 않으므로 브랜치 생성 시 AI가 Jira MCP로 바꾼다(위 규칙). AI는 그 외의 상태 전환(`Done` 등)을 MCP로 직접 하지 않는다.

## 응답 스타일
- 작업 시작 시 `docs/ai/attention-kind.md`를 읽고 응답 스타일을 따른다.
- 사용자에게 한국어로 답한다.

## 코딩 지침
- 작업 시작 시 `docs/ai/karpathy-guidelines.md`를 읽고 코딩 지침을 따른다.
- Unity C# 작성·수정 및 커밋·푸시 준비 시 `.agents/skills/unity-code-quality/SKILL.md`를 읽고 해당 스킬을 따른다.
- 작업 시작 시 `docs/development/team-agreements.md`를 읽고, 기능 간 약속이나 임시 파일을 추가·변경·삭제하면 같은 MR에서 갱신한다.
- 작업 브랜치 생성, 씬·프리팹·공용 폴더 수정, 역할 변경, 작업 MR 준비 시 `.agents/skills/team-roles/SKILL.md`를 읽고 해당 스킬을 따른다.
- 완료·수정 완료·검증 통과를 보고하거나 커밋·MR을 준비하기 전에 `.agents/skills/verification-before-completion/SKILL.md`를 읽고 실제 검증 결과를 확인한다.
