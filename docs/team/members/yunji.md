# Yunji

## 1. 담당자 및 담당 영역

- 팀: Monster·Player
- Git 작성자: `kooyunji`
- 담당 방향: 플레이어 조작·상태·애니메이션과 해당 기능의 멀티플레이 연동

### 플레이어 조작

- WASD 이동 및 마우스 시점
- 달리기, 앉기, 이동 방향별 애니메이션
- 사용자 키 커스터마이징
- ESC 메뉴 입력 차단
- 이동 소음 이벤트
- E키 상호작용

### 플레이어 상태

- HP 및 스태미나
- 스태미나 소모·회복 및 달리기 제한
- 피격 상태 및 행동 제한
- 피격 후 쓰러짐과 기상
- 사망 상태와 조작 차단
- 플레이어 체력 설정과 구현: `Assets/_Project/Scripts/Player/PlayerHealth`, `Assets/_Project/Data/Player/PlayerHealthSettings`

### 플레이어 애니메이션

- 기본 대기 자세 교정
- 걷기, 달리기, 앉기
- 피격, 고통, 쓰러짐, 기상, 사망
- 기존 Mixamo 리소스 및 Animator 연동
- 1인칭 소유자 화면과 다른 플레이어에게 보이는 3인칭 표현 구분

### 멀티플레이

- 소유 플레이어의 입력 처리
- 서버 권한 체력·피격·사망 판정
- 위치·회전·애니메이션 동기화
- 플레이어 상태 동기화 및 Host/Client 검증

## 2. 담당 기능과 다른 팀원과의 경계

- 플레이어 입력·이동·시점·상태 전환과 플레이어 Animator 연동은 이 문서의 담당 범위다.
- 네트워크 세션, 스폰 흐름 및 공용 동기화 구조는 성웅 담당이다. 기존 계약을 변경할 때는 먼저 협의하고 `docs/development/team-agreements.md`를 같은 MR에서 갱신한다.
- HUD와 플레이어 상태 표시는 유정 담당이다. 플레이어 쪽은 합의된 읽기 값이나 이벤트를 제공하고, HUD 프리팹·씬·UI 스크립트는 승인 없이 수정하지 않는다.
- 괴물 공격을 플레이어 체력·피격 시스템과 연결할 인터페이스와 이동 소음 이벤트는 플레이어 쪽에서 제공한다.
- 괴물 AI 자체와 공격 판정은 봉민 담당이므로 협의 없이 구현하거나 변경하지 않는다.
- `PlayerHealth`, `PlayerHealthSettings`와 플레이어 피격·사망 상태는 윤지 담당이다. 괴물 공격 판정과의 연결 규격은 봉민 님과 협의한다.
- 다른 담당자의 Scene, Prefab, Script를 수정해야 하면 작업 시작 전에 담당자와 수정 범위를 확인한다.

## 3. Jira 작업 현황

Jira 상태와 코드 구현·Unity 검증 상태는 서로 다른 정보다. Jira가 완료여도 아래 검증 항목이 자동으로 완료되는 것은 아니다.

| Jira | 작업 | Jira 현황 | 코드·검증 현황 |
| --- | --- | --- | --- |
| S15P31E107-110 | 1인칭 이동·시점 컨트롤러 구현 | 완료 | 주요 코드가 존재한다. 최신 Unity 컴파일·Play 및 Host/Client 결과는 별도 확인이 필요하다. |
| S15P31E107-111 | 스태미나 소모·회복 구현 | 작업 중 | 코드 구현 및 UnityLint 완료. Host 시작·NetworkPlayer(Clone) 생성과 Inspector 설정값 반영을 확인했으며, Play 모드 실시간 확인용 Custom Inspector를 추가했다. 스태미나 동작·Host/Client 동기화 검증은 남아 있다. |
| S15P31E107-112 | 플레이어 이동 소음 이벤트 발생 | 진행 중 | 관련 코드가 존재한다. Unity와 멀티플레이 검증 완료 여부는 확인이 필요하다. |
| S15P31E107-113 | 상호작용 시스템 구현 | 진행 중 | 관련 코드가 존재한다. Unity와 멀티플레이 검증 완료 여부는 확인이 필요하다. |
| S15P31E107-319 | 플레이어 모션 수정 | 진행 중 | 앉아 걷기 8방향·서 있기 자세·손전등 꺼내기/넣기·원격 PDA 들기 구현. 컴파일·UnityLint·임시 씬 Play 캡처 확인. MPPM Host/Client 검증과 계단 모션은 남아 있다. |
| S15P31E107-321 | 플레이어 감정 표현(이모트) 구현 | 진행 중 | T 선택 휠·포즈 9종(쉿 댄스 포함)·3인칭 카메라·네트워크 동기화 구현. 컴파일·UnityLint·임시 씬 Play 캡처 확인. MPPM Host/Client 검증이 남아 있다. |
| S15P31E107-323 | 플레이어 사망 시 시체가 바닥에 파묻히는 문제 수정 | 진행 중 | 래그돌 중 모델 발 높이 보정 중단. 컴파일·UnityLint·임시 씬 Play 확인. |
| S15P31E107-351 | 1인칭 다리·신발 표시와 발 높이 보정 수정 | 진행 중 | 1인칭에서 발목 입구를 막은 안전화 복사본만 표시, 아래 시점 한계 70°, 발 높이 보정을 밑창 기준으로. UnityLint·LocalGameplay·MPPM Host/Client 확인. 키보드 직접 조작 미검증. |
| S15P31E107-368 | 관전 대상 플레이어 이동 애니메이션 동기화 오류 수정 | 진행 중 | 피격 모션이 끝나면 모든 피어에서 이동 상태로 복귀. 컴파일·UnityLint·MPPM Host/Client 양방향 관전 측정 확인. 피격 후 Run 복귀와 육안 확인은 미검증. |
| S15P31E107-406 | 게임 중 생존자 보고 안내방송 음성 재생 오류 수정 | 진행 중 | 생존 인원 안내(`AliveCount`) 1~4명 임시 TTS 음성 8개를 만들어 성우 에셋에 연결. 기존 음성 재생성 비교·GUID 연결·텍스트 일치 확인. Unity Play·Host/Client 미검증. |
| S15P31E107-429 | 시체 운반 시 Ragdoll 신체 늘어남 수정 | 진행 중 | 운반 중 몸통 회전 고정·관절 projection, 운반 중 걷기·달리기 모션과 팔 운반 레이어, 줍기 거리 1.375m. 컴파일·MPPM Host/Client 운반 상태·거리 판정 측정 확인. 늘어남·팔 자세 육안 확인은 사용자 확인. |
| S15P31E107-542 | 괴물 종류 및 모션 추가 | 진행 중 | 신규 괴물 6종 테스트 씬(`Sandbox/MonsterSixVariantsTest`)에 리깅 보정·전용 공격/추격 Clip 12개·괴물별 Controller 6개 추가. 컴파일·UnityLint·Play 모드 UI 경로·프레임별 자세 측정 확인. 실제 게임 적용 전(테스트 씬 전용). |
| S15P31E107-563 | 괴물 사망 점프스케어·신규 괴물 Gameplay 통합 | 진행 중 | 7종 Gameplay 등장(1라운드 Worker 100%, 2라운드부터 Worker 20%·6종 각 13.33%)·추격·공격 연결, 실제 괴물에서 이어지는 사망 점프스케어. Host 사망 7종·방향 재검증 PASS 5종, Client 사망은 Worker만 확인. TwistedHead 얼굴 미식별·FacilityStalker 얼굴 가림은 알려진 문제. |

## 4. 구현된 기능 및 검증 상태

### 코드에서 확인된 기능

- `FirstPersonPlayerController`: WASD 이동, 마우스 시점, 달리기, 앉기, 중력 및 충돌 이동
- `GameSettings`: 이동·달리기·앉기·상호작용 키와 마우스 감도 연결
- `InputBlocked`: ESC 메뉴가 열린 동안 시점·이동·상호작용 입력 차단
- 이동 방향과 대기·걷기·달리기·앉기 애니메이션 상태 전달
- `OwnerNetworkTransform`과 플레이어 소유권을 이용한 위치·회전 및 입력 권한 분리
- 걷기·달리기 이동 소음을 서버의 `NoiseEvents`로 전달하는 코드
- `IInteractable` 탐색과 E키 상호작용 코드
- `PlayerStart` 검색 및 `PlayerSpawner` 배치 흐름 대응
- `FirstPersonPlayerController`: 소유자 전용 스태미나 소모·회복, 고갈 후 달리기 제한 및 모든 피어가 읽을 수 있는 상태 동기화
- `FirstPersonPlayerControllerEditor`: Play 모드 Inspector에서 현재·최대 스태미나, 비율, 실제 달리기 상태를 읽기 전용으로 실시간 표시하는 Editor 전용 테스트 도구

### 검증 상태

- 코드 존재 여부만 확인한 항목은 Unity 검증 완료로 간주하지 않는다.
- PlayerControllerTest에서 Host 시작, `NetworkPlayer(Clone)` 생성 및 스태미나 설정값 100/20/15/10 반영을 확인했다.
- 실시간 스태미나 Custom Inspector의 표시와 값 변화는 추가 후 Play 모드에서 다시 확인해야 한다.
- 완료된 Jira 작업도 최신 브랜치에서 다시 검증할 때 수행 명령·씬·결과를 날짜별 작업 기록에 남긴다.

## 5. 앞으로 개발할 기능

### Jira가 있는 작업

- S15P31E107-111: Custom Inspector로 스태미나 소모·회복·달리기 제한을 확인하고 Host/Client 동기화 검증
- S15P31E107-112: 이동 소음 이벤트의 Unity Play 및 Host/Client 검증, 필요한 수정
- S15P31E107-113: 상호작용 기능의 Unity Play 및 Host/Client 검증, 필요한 수정

### Jira 번호 미정

- 플레이어 기본 대기 자세 교정
- 체력 및 피격 처리
- 피격·고통·쓰러짐·기상·사망 애니메이션
- 사망 상태와 조작 차단
- 멀티플레이 피격·사망 판정 및 동기화

Jira 번호 미정 항목은 Task가 생성되고 담당 범위가 확인되기 전까지 임의의 번호를 붙이지 않는다.

## 6. 플레이어 애니메이션 리소스

- 플레이어 애니메이션 기준 경로: `Assets/_Project/Art/Animations/Player/`
- 주 Animator Controller: `NetworkPlayer.controller`
- 앉기 리소스: `Crouch/Standing To Crouched.fbx`, `Crouch/Crouching Idle.fbx`, `Crouch/Crouch Walk.fbx`
- 손전등 상체 레이어 리소스: `FlashlightHold.anim`, `FlashlightArm.mask`
- 기존 `Idle.controller`, `walk.controller`와 Mixamo 기반 리소스는 중복 생성하지 않고 재사용 가능 여부를 먼저 확인한다.
- 1인칭 소유자는 카메라 가림과 입력 반응을 우선하고, 원격 플레이어는 3인칭 모델·Animator·네트워크 상태가 일치하는지 따로 검증한다.
- 애니메이션 에셋, Animator Controller, 플레이어 Prefab을 수정할 때는 같은 파일을 편집 중인 팀원이 없는지 먼저 확인한다.

## 7. 개발 및 협업 원칙

- Unity 6.3 LTS `6000.3.26f1`과 프로젝트의 기존 입력·Netcode 구조를 유지한다.
- 기존 기능을 확장하고 같은 역할의 컴포넌트를 중복 구현하지 않는다.
- 로컬 소유자만 입력을 읽고, 서버 권한이 필요한 체력·피격·사망 판정은 서버에서 처리한다.
- Inspector 설정은 `[SerializeField] private`를 우선하고 기존 직렬화 필드와 Unity 연결을 임의로 변경하지 않는다.
- Scene, Prefab, 공용 설정과 다른 담당자 파일은 사전 협의 없이 수정하지 않는다.
- 기능 간 공개 값·이벤트·호출 계약을 추가하거나 바꾸면 같은 MR에서 `docs/development/team-agreements.md`를 갱신하고 소비 담당자에게 알린다.
- 임시 파일을 추가하면 삭제 조건과 Jira 키를 팀 합의 문서에 기록한다.
- C# 변경 후 프로젝트 lint를 실행하고 Unity 컴파일·Play를 확인한다. 실행하지 못한 검증은 미검증으로 기록한다.
- Git add, commit, push와 MR 생성은 사용자가 직접 수행한다.
- 플레이어 관련 작업 완료 시 이 문서 전체를 다시 쓰지 않고 Jira 현황, 검증 상태, 체크리스트와 날짜별 작업 기록의 관련 부분만 갱신한다.
- 날짜별 기록에는 날짜와 Jira Task, 구현 기능, 변경 파일, 테스트와 결과, 미검증 사항·알려진 문제, 다음 작업을 남긴다.

## 8. 완료 조건 체크리스트

현재 문서 개편 시점에 새로 실행해 확인한 Unity 검증이 없으므로, 코드가 존재하는 항목도 완료 표시하지 않는다.

### 플레이어 조작

- [ ] WASD 이동과 대각선 속도 보정 Play 검증
- [ ] 마우스 시점과 상하 회전 제한 Play 검증
- [ ] 달리기·앉기 및 키 커스터마이징 Play 검증
- [ ] ESC 메뉴 입력 차단 후 정상 복귀 검증
- [ ] E키 상호작용과 안내 판정 검증
- [ ] 걷기·달리기 소음 이벤트 서버 발생 검증

### 플레이어 상태

- [ ] 스태미나 소모·회복·달리기 제한 검증
- [ ] HP와 피격 상태의 서버 권한 판정 검증
- [ ] 피격 행동 제한, 쓰러짐·기상 검증
- [ ] 사망 상태와 조작 차단 검증

### 애니메이션 및 멀티플레이

- [ ] 대기·걷기·달리기·앉기 애니메이션 전환 검증
- [ ] 피격·고통·쓰러짐·기상·사망 애니메이션 검증
- [ ] 소유 플레이어 입력과 원격 플레이어 입력 차단 검증
- [ ] 위치·회전·애니메이션 Host/Client 동기화 검증
- [ ] 체력·스태미나·피격·사망 상태 Host/Client 동기화 검증

## 9. 날짜별 작업 기록

### 2026-10-19, S15P31E107-110

- 구현한 기능: 1인칭 이동·시점, 달리기, 앉기, 설정 입력, PlayerStart 배치 대응, 이동·애니메이션 네트워크 동기화 기반
- 변경한 파일: 당시 작업 파일의 정확한 목록은 기존 기록에 남아 있지 않아 현재 코드 기준으로 임의 작성하지 않음
- 수행한 테스트와 결과: 기존 문서에는 완료 후 기록 예정으로만 남아 있어 확인 가능한 결과 없음
- 미검증 사항 및 알려진 문제: 최신 브랜치의 Unity 컴파일·Play와 Host/Client 동작을 다시 확인해야 함
- 다음 작업: S15P31E107-111 스태미나 기능 구현

### 2026-10-21, S15P31E107-111

- 구현한 기능: 최대 스태미나·초당 소모·초당 회복·재개 최소값 Inspector 설정, 실제 달리기 중 소모, 걷기·정지·앉기·ESC 메뉴 중 회복, 고갈 시 걷기 전환, 최소값 회복과 Shift 재입력 후 달리기 재개, 읽기 전용 현재값·최대값·비율 제공, 소유자 쓰기·전체 읽기 NetworkVariable 동기화
- 구현한 기능: Play 모드 Inspector에서 `CurrentStamina`, `MaximumStamina`, `StaminaRatio`, `IsSprinting`을 실시간으로 확인하는 Editor 전용 Custom Inspector 추가
- 변경한 파일: `Assets/_Project/Scripts/Player/FirstPersonPlayerController.cs`, `Assets/_Project/Scripts/Player/Editor/FirstPersonPlayerControllerEditor.cs`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: Custom Inspector 파일 포맷 검사 C# 1개 오류 0개, 프로젝트 전체 UnityLint C# 68개 오류 0개, Unity 6000.3.26f1 Editor 재컴파일 오류·경고 0개. PlayerControllerTest에서 Host 시작, `NetworkPlayer(Clone)` 생성 및 Inspector 설정값 최대 100·소모 20·회복 15·최소 재개 10 반영을 확인했다.
- 미검증 사항 및 알려진 문제: 새 Custom Inspector의 실시간 값 표시, 스태미나 소모·회복·고갈·재개, 기존 기능 회귀 및 Host/Client 상태 동기화는 Play 모드에서 추가 검증이 필요함
- 다음 작업: Custom Inspector를 보면서 PlayerControllerTest의 스태미나 동작과 Host/Client 동기화를 검증하고, 이후 HUD 담당자에게 `CurrentStamina`·`MaximumStamina`·`StaminaRatio` 연결 규격 전달

### 2026-10-23, S15P31E107-272

- 구현한 기능: 피격·사망·관전 전환, 물리 시체 유지, 플레이어 접촉 반응, E키 시체 운반과 운반 자세·속도 제한
- 변경한 파일: 플레이어 컨트롤러·체력·래그돌, 플레이어 Animator, 피격·사망·운반 애니메이션, 손전등 사망 입력 차단
- 수행한 테스트와 결과: UnityLint 오류 0개, Unity 컴파일 오류 0개, PlayerControllerTest Host/Client에서 피격·사망·관전·시체 표시 확인
- 미검증 사항 및 알려진 문제: 최신 물리 충돌체 보정과 E키 운반 안정성은 MR 전 최종 수동 확인 필요
- 다음 작업: 시체가 바닥에서 안정적으로 유지되고 E 운반 시 튕김 없이 가슴·골반이 팔 위치를 따라가는지 확인

### 2026-10-27, S15P31E107-319

- 구현한 기능: 앉기 클립 3개의 아바타 연결 복구, 앉아 걷기를 Kevin Iglesias 8방향(앞·뒤 Walk, 옆·대각선 Strafe) 블렌드 트리로 교체(재생 0.79배로 1.5 m/s에 맞춤), 앉은 대기 자세 교체, 서 있기(Idle) Foot IK로 뒤로 기운 자세 교정, 발끝 뼈를 포함한 모델 높이 보정
- 구현한 기능: F로 켜면 손전등을 꺼내 들고 끄면 넣기(0.25초). 다른 플레이어는 오른손에 쥐고 시선 방향으로 비추며 `Flashlight Arm` 레이어(FlashlightHold 좌우 반전·오른팔 마스크)로 팔을 든다. 내 1인칭은 화면 아래로 내려 넣는다.
- 구현한 기능: 다른 플레이어가 PDA를 열면 `PdaHoldPose`가 `PdaSocket`을 가슴 앞에 두고 왼손 IK로 본체를 쥔다.
- 변경한 파일: `NetworkPlayer.controller`, `FlashlightRightArm.mask`, 앉기 클립 메타 3개, `FirstPersonPlayerController.cs`, `PdaHoldPose.cs`, `Flashlights.cs`, `FlashlightModel.cs`, `docs/development/team-agreements.md`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: Unity 6000.3.26f1 재컴파일 오류·경고 0개, UnityLint C# 158개 오류 0개. 저장하지 않는 임시 씬 Play에서 손전등 꺼내기/넣기 레이어 가중치 1↔0과 표시·숨김, 왼손 PDA IK 가중치 1, 앉아 걷기 8방향 상태 전환과 머리 높이 흔들림(앞 약 3cm, 옆 최대 약 11cm)을 캡처·수치로 확인했다.
- 미검증 사항 및 알려진 문제: MPPM 2인 Host/Client 실제 게임 확인 전. 계단 오르기·내리기 모션은 프로젝트에 없어 미적용. 통화 중 오른손 수화기 IK와 손전등이 겹칠 수 있다. 컨트롤러의 기존 `OnAnimatorIK`(시체 운반)는 Animator와 다른 오브젝트에 있어 호출되지 않는다.
- 다음 작업: MPPM 2인 확인, Mixamo 계단 클립을 받으면 계단 상태 연결

### 2026-10-27, S15P31E107-321

- 구현한 기능: T(키 설정 가능)로 감정 표현 원형 선택 창을 열고 마우스로 선택. 포즈 9종: 손 흔들기(Kevin HandWave01), 가리키기·빨리 와(Kevin Idle01 위에 오른팔·손가락 근육 곡선을 덧씌워 생성), 환호(Kevin Cheer01 3회), 백플립·카포에라·회전 댄스·춤(Mixamo 4종, 수평 이동 제거), 쉿 댄스(참고 GIF 분석 기반: 0~2.5초 쉿 유지 좌우 흔들기·무릎 바운스·작은 스텝, 2.5~3.4초 작은 스텝 8번으로 제자리 한 바퀴, 3.5~4.6초 쉿을 풀고 마무리 율동·왼손 머리 옆, 4.6~5초 쉿 복귀. 근육 곡선으로 생성, 발 IK 고정). 다른 플레이어가 감정 표현 중이면 손에 든 손전등 모델을 넣어 둔다. 재생 중 3인칭 궤도 카메라, 이동·앉기·피격·사망 시 종료, 소유자 쓰기 NetworkVariable 동기화
- 변경한 파일: `PlayerEmotes.cs`·`EmoteWheel.cs`(신규), `FirstPersonPlayerController.cs`, `NetworkPlayer.controller`(Emote 레이어), `Flashlights.cs`, `Art/Animations/Player/Emotes/`(FBX 4개·생성 클립 4개), `ControlActions/EmoteWheel.asset`, `Frontend` 한영 문구 11개, `docs/development/team-agreements.md`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: Unity 재컴파일 오류 0개, UnityLint C# 160개 오류 0개. 저장하지 않는 임시 씬 Play에서 춤·손 흔들기·백플립 재생과 Emote 레이어 가중치 0↔1, 한 번 하는 동작의 자동 종료, 3인칭 카메라 전환·복귀와 몸 표시·숨김, 백플립 중 골반 수평 이동 약 5cm 이내, 선택 창 영어·한국어 표시와 마우스 방향 강조, 쉿 댄스의 회전 중 골반 중심 이동 6cm 이내·발 간격 유지·처음과 끝 자세 일치를 캡처·수치로 확인했다.
- 미검증 사항 및 알려진 문제: MPPM 2인 Host/Client에서 원격 플레이어 감정 표현 동기화 확인 전. 3인칭 카메라 중 내 손전등은 카메라 앞에 그대로 있다. 감정 표현 중 원격 손전등 숨김은 2인 확인 전. 괴물 Animator에는 연결하지 않았다.
- 다음 작업: MPPM 2인으로 원격 재생·중간 입장 확인

### 2026-10-27, S15P31E107-323

- 원인: 사망 후 래그돌이 Animator를 끄고 물리로 뼈를 움직이는데, `FirstPersonPlayerController.LateUpdate`의 모델 발 높이 보정이 계속 돌아 매 프레임 모델(래그돌 포함)을 아래로 옮겼다. 물리 반발과 싸우며 모델 높이가 +11 m·-310 m까지 튀고 골반이 바닥 아래(-0.57 m)로 들어갔다.
- 구현한 기능: Animator가 꺼져 있으면(래그돌) 발 높이 보정을 하지 않는다.
- 변경한 파일: `Assets/_Project/Scripts/Player/FirstPersonPlayerController.cs`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: UnityLint 오류 0개, 재컴파일 오류 0개. 저장하지 않는 임시 씬 Play에서 래그돌 전환 후 30초 이상 모델 위치 고정, 골반 바닥 위 12.6 cm, 가장 낮은 충돌체 바닥 -1 mm를 확인하고 누운 모습을 캡처했다.
- 미검증 사항 및 알려진 문제: 실제 게임에서 몸은 바닥 위에 눕지만 발이 아직 바닥에 파묻혀 보인다(사용자 확인, 후속 작업). Host/Client 원격 시체는 확인 전. 걷어차기(`Nudge`, 충격량 0.65)는 누운 시체를 1 mm 미만으로만 밀어 체감이 약하다(기존 수치, 이번 범위 밖).
- 다음 작업: Gameplay에서 사망 후 시체 위치와 E 운반 확인

### 2026-10-29, S15P31E107-351

- 구현한 기능: 1인칭에서 아래를 보면 내 안전화 앞코와 선 바닥이 보이도록, 발목 입구를 평평한 뚜껑으로 막은 안전화 복사본(`FirstPersonBoot_L/R`)만 내 화면에 표시. 원래 신발과 같은 종아리·발·발가락 관절에 스킨(바인드 포즈 동일)되어 실제 발 위치·애니메이션을 따르며, 3인칭·래그돌에서는 끄고 그림자도 끔. 아래쪽 시점 한계 85° → 70°(위쪽 -85° 유지). 모델 발 높이 보정이 발목 뼈 대신 신발 밑창을 바닥에 맞추도록 `_ankleAboveSole`(0.11 m, 양쪽 신발 메시로 측정) 추가
- 변경한 파일: `FirstPersonPlayerController.cs`, `NetworkPlayer.prefab`(설정값만), `BaseWorkerFullGearBootsCharacter.prefab`, `Art/Models/BaseWorkerFullGearBoots/FirstPersonBoots.fbx`, `docs/development/team-agreements.md`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: UnityLint 오류 0개. LocalGameplay에서 정면 시야에 몸 메시 없음, 65~70°에서 양쪽 앞코 표시·입구 구멍 없음, 서 있을 때 밑창-바닥 ±1 cm(이전 -12.5 cm), 걷기·달리기 애니메이션 중 신발이 발을 따라감, 손전등 켬 상태 검은 그림자 없음, 사망 시 1인칭 신발이 꺼지고 원래 전신 표시. MPPM Host/Client에서 각자 화면은 1인칭 신발 2개, 상대는 원래 전신
- 미검증 사항 및 알려진 문제: 키보드로 직접 걷기·달리기·앉기, 관전 화면. 앉았을 때(카메라 1.0 m) 앞코 표시는 계산으로만 확인. 아래 한계 70°라 발 바로 앞 약 0.5 m 안쪽 바닥은 화면 중앙 조준이 닿지 않음
- 다음 작업: 키보드 조작으로 걷기·달리기·앉기 화면 확인

### 2026-10-30, S15P31E107-368

- 원인: `NetworkPlayer.controller`의 `Hit Reaction` 상태에 나가는 전이가 없는데, 피격 0.45초 뒤 복귀 처리가 소유자에게만 있고 그마저 상태를 되돌리지 않았다. 다른 피어에서는 이동 동기화 값(`netAnim=Run`, `IsMoving=True`)을 받아도 피격 마지막 자세로 멈춘 채 위치만 따라가 미끄러졌다. 2회 피격 사망이라 한 번 맞은 관전 대상에서 주로 보였다.
- 구현한 기능: `UpdateHitReaction()`이 0.45초 뒤 현재 이동 상태(시체 운반 중이면 시체 운반 상태)로 CrossFade한다. 소유자는 `UpdateAnimationState`, 원격 피어는 `Update`에서 호출한다. Animator 전이·NetworkAnimator는 추가하지 않았다.
- 변경한 파일: `Assets/_Project/Scripts/Player/FirstPersonPlayerController.cs`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: 컴파일 오류 0개, UnityLint 오류 0개. 실제 로비 흐름으로 MPPM Host/Client를 Gameplay에 접속해 서버 `TakeHit`·`KillOnLateJoin`으로 측정했다. 일반 원격 플레이어, Host 사망 후 Client 관전, Client 사망 후 Host 관전에서 피격 후 Idle/Walk 복귀와 보이는 상태의 뼈 회전 갱신, 소유자 쪽 복귀를 확인했다.
- 미검증 사항 및 알려진 문제: 피격 후 Run 복귀, 0.45초 피격 모션 육안 확인, 손전등·감정 표현·시체 운반 중 피격, 관전 화면 육안 확인
- 다음 작업: 관전 화면에서 피격 후 달리기 육안 확인

### 2026-11-02, S15P31E107-406

- 원인: 생존 인원 안내(`AliveCount`, S15P31E107-385)는 성우 에셋(`NarrationVoice_TempTTS`)에 녹음이 없어 `Narrator`가 설계대로 안내음과 자막만 냈다. 코드·볼륨·네트워크 문제는 아니었다.
- 구현한 기능: 기존 임시 TTS(Heami·Zira, 속도 -2, `narration.md`의 기계음 처리)로 생존 1~4명 한영 음성 8개를 만들고 성우 에셋에 `AliveCount` Count 1~4 항목만 추가. 개발 테스트 전용(배포 라이선스 미확인)
- 변경한 파일: `Audio/Narration/TempTTS/{ko,en}_AliveCount_{1~4}.wav`(+`.meta`), `Audio/Narration/NarrationVoice_TempTTS.asset`(성웅 님 에셋, 항목 추가만), `docs/development/narration.md`, `docs/development/team-agreements.md`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: 기존 음성 3개를 같은 방식으로 재생성해 길이 차 0.04초 이내·형식·최고 음량 일치 확인. 새 음성 대사가 대본 자막과 문자 단위로 일치, GUID 8개가 새 파일과 연결, 기존 녹음 15개 항목·WAV 30개·코드·씬·프리팹 무변경을 git diff로 확인
- 미검증 사항 및 알려진 문제: Unity import·Play, Host/Client 재생, 한국어 숫자("1명") 발음 청취
- 다음 작업: Unity에서 생존 인원 안내 음성 청취와 Host/Client 확인

### 2026-11-03, S15P31E107-429

- 원인: 운반 중 Kinematic 가슴·골반이 위치만 운반자를 따라가고 회전은 잡은 순간에 멈춰, 운반자가 돌면 두 몸통 사이 척추 관절이 벌어졌다. 빠르게 이동하면 팔다리 관절도 끌려 벌어졌다(projection 꺼짐). 운반자는 1회 재생 `Carry Walk To Stop` 상태 하나로 고정돼 걷기 모션 없이 미끄러졌고 달리기는 막혀 있었다.
- 구현한 기능: 가슴·골반을 운반자 기준 상대 회전으로 `MoveRotation`, `CharacterJoint` projection(0.02m·10°). 운반 중 이동이면 일반 이동 모션(원격 피어 포함), 멈추면 운반 자세. `Corpse Carry` 팔 전용 레이어로 팔은 운반 클립 끝 자세 유지. 운반 중 달리기 허용(속도 70% 유지). 줍기 거리 `DragDistance` 2.75m → 1.375m.
- 변경한 파일: `Scripts/Player/PlayerRagdoll.cs`, `Scripts/Player/FirstPersonPlayerController.cs`, `Scripts/Player/PlayerHealth.cs`, `Art/Animations/Player/NetworkPlayer.controller`(레이어 추가만), `Art/Animations/Player/CorpseCarryArms.mask`, `docs/development/team-agreements.md`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: 컴파일 오류 0개. PlayerControllerTest MPPM Host/Client에서 사망 동기화, 운반 시 양쪽 피어 `Corpse Carry` 가중치 1, 줍기 거리 1.9·1.6m 차단, 1.2·0.9m 잡기·내려놓기·다시 잡기 성공을 측정했다.
- 미검증 사항 및 알려진 문제: 늘어남 해소와 팔 자세 육안 확인, 벽 근처 운반, 관전 화면 육안 확인. 래그돌을 피어마다 따로 시뮬레이션해 같은 위치에서도 서버·클라이언트 거리가 최대 약 0.3m 달라 1.375m 경계에서 안내와 서버 판정이 어긋날 수 있다.
- 다음 작업: Gameplay 씬에서 운반 육안 확인

### 2026-11-03, S15P31E107-441

- 구현한 기능: 제세동기로 사망 상태에서 생존 상태로 전환될 때 `Standing Up.fbx` 기상 모션을 한 번 재생하고, 모션이 끝나면 현재 이동 상태로 복귀
- 변경한 파일: `FirstPersonPlayerController.cs`, `NetworkPlayer.controller`, `Standing Up.fbx`(+`.meta`), `docs/development/team-agreements.md`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: `Standing Up.fbx`를 기존 플레이어 Avatar를 사용하는 Humanoid로 임포트하고 Animator의 `Revive Get Up` 상태가 해당 클립을 참조하는지 확인. Unity 재컴파일 실패 없음·콘솔 오류 0개, UnityLint C# 236개 오류 0개
- 미검증 사항 및 알려진 문제: Gameplay Host/Client에서 실제 제세동기 부활과 기상 모션의 원격 동기화·육안 확인 전
- 다음 작업: Gameplay Host/Client에서 제세동기로 부활시켜 기상 모션 재생과 종료 후 이동 복귀 확인

### 2026-11-04, S15P31E107-457

- 구현한 기능: 3라운드부터 추격이 시작될 때마다 서버가 기존 달리기와 HandCrawl(서 있다가 0.6초에 뒤집혀 허리를 꺾고 거꾸로 매달린 머리로 대상을 노려보며 손을 번갈아 짚고 기어옴)을 50:50으로 고르고 Host/Client에 동기화. 공격·문 열기·환풍구·추격 종료 시 즉시 Animator 자세로 복귀
- 변경한 파일: `Scripts/Monster/MonsterHandCrawl.cs`(+`.meta`), `Prefabs/Monsters/Monster.prefab`(컴포넌트 추가), `docs/development/team-agreements.md`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: MonsterSandbox Host에서 1·2라운드 Run 8/8, 3라운드 HandCrawl 3/8. 공격 시작 0.11초 안에 HandCrawl 종료·0.22초 Attack 재생. MPPM Host/Client에서 시작 13~58ms·종료 40ms 차이로 같은 모션, 같은 포즈 수치. 2층(9m) 뒤집기 시작 프레임 골반 높이 버그를 찾아 수정 후 Host/Client 확인. LocalGameplay 실제 맵에서 1·2라운드 Run만, 3라운드 HandCrawl 추격·계단 이동·공격 전환, 장갑·방독면·조끼 바닥 관통 없음, 실제 플레이어 시선 오차 중앙값 4°. 스태미나를 채운 같은 조건에서 Run·HandCrawl 모두 5.5m/s로 달리다 4.0초에 지친 속도 3m/s로 바뀌어 HandCrawl이 추격 속도를 바꾸지 않음을 확인. 컴파일·UnityLint C# 266개 오류 0개
- 미검증 사항 및 알려진 문제: 추격 속도 5.5m/s에서 딛은 손이 뒤쪽 한계에 닿으면 미끄러짐(p90 2.3~2.6m/s). 계단에서는 손을 루트 높이 평면에 짚어 손이 떠 보일 수 있음. 전화부스 문 열기 종료, 중간 참가 클라이언트, 실제 판 이어하기로 3라운드 진입(테스트는 CompletedRounds를 직접 설정), Windows 빌드는 미검증
- 다음 작업: 괴물 담당 리뷰 후 계단 손 접지·미끄러짐 개선 여부 결정

### 2026-11-05, S15P31E107-485
- 구현한 기능: HandCrawl 발동 기준을 라운드(`CompletedRounds + 1`)에서 `MonsterBrain.Stage`로 바꿔 단계별 강화와 통일(1·2단계 미발동, 3단계 이상 확률 발동). 손발 박자를 루트 이동 속도에 맞춰 올려(5.5m/s에서 6.3→8.6회/초) 딛은 손이 끌려가는 미끄러짐 제거. 추격 속도는 그대로
- 변경한 파일: `Scripts/Monster/MonsterHandCrawl.cs`, `docs/development/team-agreements.md`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: 실제 흐름(opening → Relay Host → Lobby → Gameplay)에서 확률 1로 1단계 0/1·2단계 0/2·3단계 매 추격·5단계 3/3 발동. 임시 측정 스크립트로 딛은 손 미끄러짐 7.5~9.3% → 0~0.2%(5회), 팔 최대 뻗음 0.999 → 0.83~0.86, 뼈 길이 변화 0, 속도 5.50m/s 유지, 머리-플레이어 각도 평균 4.7~6.8°. 공격 시 HandCrawl 종료 후 공격, 시야 상실 시 Search 복귀 확인. 컴파일·UnityLint 오류 0개
- 미검증 사항 및 알려진 문제: Host/Client 동기화(이번 변경은 포즈 계산만 바꿔 동기화 값은 그대로), 공격 자세 화면 캡처, 지친 추격(3m/s)에서의 모습(코드상 기본 박자 그대로)
- 다음 작업: MonsterCreepyCrawlTest 3·4번 기어오기를 실제 게임에 넣는 일은 별도 Jira

### 2026-11-05, S15P31E107-496
- 구현한 기능: 커밋되지 않았던 MonsterCreepyCrawlTest의 3번 Creepy Crawl(0.8m/s·팔다리 2.2배, 0.25~0.7초 멈칫 뒤 1.9배 몰아 기기, 고개 꺾기·카메라 쪽 고개 최대 60°·떨림·팔 지연)과 4번 Fast Creepy Crawl(1.5초 뒤 3.2m/s·팔다리 2.86배·±25% 흔들림 돌진)을 최신 develop 테스트 씬에 복구. 1·2번(Walk·Run)은 비교용으로 남기고 5~8번은 제외. 실제 게임 연결 없음
- 변경한 파일: `Sandbox/MonsterCreepyCrawl/`(테스트 씬·`MonsterCreepyCrawlTest.cs`·전용 Animator Controller·Head Mask와 `.meta`, 원본 GUID 유지), `docs/development/team-agreements.md`(임시 파일), `docs/team/members/yunji.md`
- 수행한 테스트와 결과: 테스트 씬 Play에서 3번 23초(평균 0.72m/s, 멈칫 9회, 고개 꺾기 10회), 4번 2회(1.5초 뒤 돌진, 이후 평균 2.54~2.63m/s·재생 2.8배). 루트 x 0·z ±6.05 안·높이 0.002m 이하로 누적 없음, 최저 접촉점 0.023m 이상, 뼈 길이 변화 0. 정면·측면·후면 캡처 확인. 컴파일·UnityLint 오류 0개
- 미검증 사항 및 알려진 문제: 실제 괴물 프리팹·Gameplay 추격 연결과 Host/Client(범위 밖). 테스트 씬 Ground는 원본 머티리얼 참조가 깨져 있어 `Concrete.mat`으로 바꿈
- 다음 작업: 3·4번을 실제 추격 선택(Run·HandCrawl과 함께)과 `Monster.controller`에 연결하는 별도 Jira

### 2026-11-05, S15P31E107-499
- 구현한 기능: 추격 시작마다 서버가 3단계 이상에서 Run 40%·3번 Creepy Crawl 20%·4번 Fast Creepy Crawl 20%·HandCrawl 20%(Inspector 비율, 1·2단계는 Run)를 골라 추격 끝까지 유지(`MonsterChasePicker`). 3·4번을 실제 괴물에 연결(`MonsterCreepyCrawl`, `Monster.controller`의 `Creepy Crawl` 상태·`CreepyCrawl` 파라미터·`Head Snap` 레이어). 추격 속도는 그대로 두고 팔다리 재생을 실제 이동 속도에 맞추며, 멈칫은 0.1~0.2초 경직 연출로. HandCrawl은 자체 선택을 빼고 `ServerBegin()`으로 시작
- 변경한 파일: `Scripts/Monster/MonsterChasePicker.cs`·`MonsterCreepyCrawl.cs`(새 파일), `MonsterHandCrawl.cs`, `Art/Animations/Monster/Monster.controller`, `MonsterCreepyCrawlHead.mask`(Sandbox 테스트용을 복사한 게임용, 테스트 씬 파일은 그대로), `Prefabs/Monsters/Monster.prefab`(컴포넌트 2개), `docs/development/team-agreements.md`, `docs/team/members/yunji.md`
- 수행한 테스트와 결과: `Roll()` 10만 회 Run 39.86%·Creepy 19.91%·Fast 20.17%·Hand 20.06%. 실제 흐름(Relay Host) Gameplay에서 1·2단계는 변형만 남긴 비율에서도 Run, 3단계 강제 선택으로 3번·4번·HandCrawl 각각 발동, 기본 비율 실제 추격 8회 Run 4·Hand 3·Creepy 1. 모든 모션 추격 속도 5.50m/s, 4번 1.5초 전 팔다리 2.47배→이후 3.29배, 뼈 길이 변화 0.0001 이하, 3·4번 최저 손발 높이 0.030m, HandCrawl 딛은 손 미끄러짐 2.2%. 공격 시 크롤 종료 후 공격, 시야 상실 시 Search 복귀. 컴파일·UnityLint 오류 0개
- 미검증 사항 및 알려진 문제: Host/Client 동기화. 3·4번 바닥 근처 손발의 미끄러짐 지표 0.62~0.70(Run 0.27)으로, 클립 자체와 원본의 몰아 기기·돌진 배율 때문에 남는다(재생 배율을 바꿔도 0.67~0.79로 비슷)
- 다음 작업: Host/Client 검증 후 MonsterCreepyCrawl 테스트 씬은 별도 정리 작업에서 삭제(비교 검증용으로 유지)

### 2026-11-10, S15P31E107-542
- 구현한 기능: 신규 괴물 6종(LongNeck·BigEyes·TwistedHead·SpiderCrab·FacilityStalker·OfficeGirl) 테스트 씬에서 리깅과 모션 정상화. 원본에 Armature가 없던 BigEyes·TwistedHead는 Blender 복사본에서 22 Bone Humanoid로 새로 리깅. 4종(LongNeck·OfficeGirl·SpiderCrab·TwistedHead)은 임포트 때 테스트 복사본의 Skin Weight를 보정(정점당 최대 4 Bone, 40회 확산, OfficeGirl 신발 좌우 교차 가중치·두 신발을 잇는 면 제거). Avatar 매핑 보정(LongNeck·FacilityStalker Head를 실제 머리 Bone으로, OfficeGirl 머리카락의 눈·턱 매핑 제거), LongNeck Avatar 기준 자세를 바인드 T-Pose로 복원(어깨 41°→21°), OfficeGirl 어깨 범위 70%. 괴물별 SpecialAttack·SpecialChase Clip과 `OfficeGirl_UncannyCapture`(직립·상체만 숙임·낮게 뻗은 손가락으로 포획·촉수 10° 이내)를 Idle/Walk/Crawl 원본 위에 상체 오프셋만 더해 생성. 척추를 숙일 때 골반·다리가 원본 자세를 유지하도록 몸통 회전·위치를 모델별로 실측 보정. 테스트 UI에 SpecialAttack·SpecialChase·미지원 사유·Clip 진행 표시, 전진 이동(Root Motion)·0.5m 격자 바닥 추가
- 변경한 파일: `Assets/_Project/Sandbox/MonsterSixVariantsTest/`(씬·`MonsterSixVariantsTestController.cs`·`Editor/` 빌더·임포터·`MonsterSixVariantsWeightSmoother.cs`·`MonsterSixVariantsMotionAuthoring.cs`·`Models/`·`Animations/` 12개·`Controllers/` 6개), `docs/development/team-agreements.md`, 이 파일
- 수행한 테스트와 결과: Unity 컴파일 오류 0·콘솔 경고 0, UnityLint 296개 오류 0. Play 모드에서 6종 선택·지원 동작 전부 재생(상태 진입·진행·Bone 회전 확인), 정면·측면·후면 카메라와 텍스처·단일 표시 캡처 확인. 41개 동작 프레임별 측정: OfficeGirl UncannyCapture 골반 회전 2° 이하·무릎 앞 방향·발 높이 0.094~0.107m·양발 간격 32cm 이상·찢어진 면 4개·촉수 10.0°. SpiderCrab 8개 다리 모두 회전(Walk 16°·Scuttle 36°)·다리별 들림 시점 상이, PincerStrike 앞다리 48°
- 미검증 사항 및 알려진 문제: 사람이 Game 창으로 본 최종 체감 확인, 실제 게임(Monster.prefab)·Host/Client 적용은 범위 밖. TwistedHead 손에 든 끈이 허벅지 쪽과 이어져 늘어남, LongNeck 기존 Zombie Attack 찢어진 면 95개, FacilityStalker 기존 Fast Run 발 3.8cm 침투, SpiderCrab 원본 Clip 자체의 바닥 침투 약 4~6cm·전진 이동값 없음. HandCrawl은 서버 절차형이라 테스트 씬 미지원, CreepyCrawl은 OfficeGirl·FacilityStalker BLOCKED
- 다음 작업: 사용자 Play 확인 결과 반영, 실제 게임 적용 여부 결정 후 정식 경로 이전

### 2026-11-12, S15P31E107-563
- 구현한 기능: 신규 괴물 6종을 실제 Gameplay에 통합(`MonsterRoster` 라운드별 등장 확률, `MonsterVariantMotion` 특수 추격 40%·특수 공격 35%, Worker 3단계 이상 추격 Run 60%·크롤 3종 40%). 괴물에게 죽은 플레이어 본인 화면에만 그 괴물의 점프스케어(실제 괴물 인스턴스 복사, 마지막 화면·공격 자세에서 이어짐, 측면·후면이면 시점 회전, 메시에서 구운 얼굴 기준점으로 얼굴 구도, LongNeck 목 늘이기·상체 펴기, OfficeGirl 전용 모델·머리카락 끌어오기). OfficeGirl 부드러운 노멀이 Play에서 Read/Write 오류로 적용되지 않던 문제를 GPU 정점 버퍼 쓰기로 수정
- 변경한 파일: `Scripts/Player/DeathJumpscare/`, `Scripts/Monster/`(`MonsterRoster`·`MonsterVariantMotion`·`Editor/`), `Scripts/Networking/MonsterSpawner.cs`, `Scripts/Player/FirstPersonPlayerController.cs`, `Data/Player/DeathJumpscare/`, `Data/Monster/Resources/`, `Prefabs/Monsters/`(Variants 6종·`Monster.prefab` 추격 비율), `Prefabs/Players/NetworkPlayer.prefab`, `Settings/Networking/DefaultNetworkPrefabs.asset`, `Art/`(Variants Controller·머티리얼·셰이더), `Sandbox/MonsterDeathJumpscare/`, `docs/development/team-agreements.md`, 이 파일
- 수행한 테스트와 결과: Unity 컴파일 오류 0·UnityLint 오류 0. 고정 시드 20만 회 확률(1라운드 Worker 100%, 2·5라운드 Worker 20.11%·6종 13.27~13.35%, 특수 추격 40.03%·특수 공격 35.06%, Worker 추격 Run 59.89%). Host/Client 2인 Gameplay 행동 16회(감지·추격 속도·공격 거리·타격 0.25초·체력 0→1, 콘솔 오류 0). Host 사망 7종 정면·TwistedHead 측면(90°)·후면(179°)·BigEyes 후면(-179°)·FacilityStalker 후면(-163°), 첫 프레임 위치·회전·크기·뼈 오차 0
- 미검증 사항 및 알려진 문제: Client 사망은 Worker만 PASS, 나머지 6종 미검증(테스트에서 괴물이 Client를 추격하지 않음). 사망자가 아닌 생존자 쪽에서 점프스케어 객체가 1회씩 감지된 원인 미확인. TwistedHead 마지막 얼굴 미식별, FacilityStalker 얼굴이 머리카락에 가림(디자인). 끌려가는 카메라 벽 판정 없음. 빌드(Player)에서 GPU 노멀 쓰기·목 가중치 적용 미검증
- 다음 작업: 리뷰 반영, Client 사망 6종·생존자 점프스케어 감지 원인 확인
