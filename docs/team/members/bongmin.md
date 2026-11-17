# Bongmin

- 팀: Monster·Player
- TIL: [`bongmin/TIL/`](bongmin/TIL/) (날짜별 기록)
- 학습 노트: [`bongmin/notes/`](bongmin/notes/) (ML-Agents 훈련 순서 등)
- Git 작성자: `bongmin`

## 맡은 영역

- 괴물 AI: `Assets/_Project/Scripts/Monster/`, `Data/Monster/`, `Scenes/Sandbox/MonsterSandbox`, `Prefabs/Monsters/Monster.prefab`, `Art/Animations/Monster/`
- 소음 이벤트: `Assets/_Project/Scripts/Audio/`의 `NoiseEvents`·`NoiseEvent`·`NoiseType`·`NoiseSettings`
- 피격·사망: `Assets/_Project/Scripts/Player/PlayerHealth`, `Data/Player/PlayerHealthSettings`
- 사이트 계정 로그인: `Assets/_Project/Scripts/Networking/PlayerAccount.cs`, `Scripts/UI/LoginPanel.cs`와 `opening` 씬의 `LoginPanel`·계정 블록(시작화면 나머지는 유정 님)

## 할 일

Jira 상태가 기준이다. 시작·완료할 때 이 목록도 함께 고친다.

- 없음. 새 Task는 Jira에서 확인한다.

## 한 일

- S15P31E107-150 소리 이벤트 시스템 구현
- S15P31E107-205 플레이어 동작 에셋 추가 및 손전등 자세 구성
- S15P31E107-151 괴물 행동 상태머신 구현 (`docs/development/monster-ai.md`)
- S15P31E107-152 괴물 시각 감지 구현
- S15P31E107-153 괴물 청각 감지 및 플레이어 음성 연동
- S15P31E107-154 초반 조우 가중치 적용
- S15P31E107-155 환풍구 노드 기반 층간 이동 구현
- S15P31E107-156 환풍구 이동 소리·흔들림 연출
- S15P31E107-157 괴물 공격 2회 사망과 피격 회복 구현
- S15P31E107-208 사망자 음성 소음과 도달 불가 소리 조사 위치 수정
- S15P31E107-165 괴물 모델·애니메이션 적용
- S15P31E107-215 괴물 층 계산 기준을 맵 층 높이 9 m로 수정
- S15P31E107-218 괴물 작업 관련 문서 최신화
- S15P31E107-236 괴물 시각 감지 게이지 적용
- S15P31E107-238 손전등 켠 플레이어 괴물 감지 강화
- S15P31E107-239 소음 기억 기반 순찰 가중치 적용
- S15P31E107-240 괴물 환풍구 숨기·연출 클라이언트 동기화
- S15P31E107-242 괴물 수색 시작 위치에 도주 방향 반영
- S15P31E107-243 놓친 직후 쫓던 플레이어 소리로 추격 유지
- S15P31E107-245 괴물 환풍구 동기화 호스트·클라이언트 검증
- S15P31E107-260 괴물 AI 학습용 ML-Agents 4.1.0 패키지 추가
- S15P31E107-263 ML-Agents 학습 파이프라인 연결 테스트(테스트 씬·에이전트·Linux 서버 빌드 메뉴·학습 설정, `tools/monster-ai/README.md`)
- S15P31E107-265 괴물 방 선택 강화학습 설계 문서 (`docs/development/monster-learning.md`)
- S15P31E107-266 괴물 학습 씬 오프라인 부트스트랩 구현 (`Scenes/Sandbox/MonsterTraining`, Linux 서버 빌드 메뉴)
- S15P31E107-268 괴물 학습용 플레이어 봇 구현 (`Scripts/Monster/Learning/PlayerBot`)
- S15P31E107-276 플레이어 달리기 속도를 기획서 값 5.5 m/s로 조정 (`NetworkPlayer.prefab`, 윤지 님 영역, 사전 공유)
- S15P31E107-278 플레이어 시체를 괴물 길찾기 장애물로 처리 (`PlayerHealth`)
- S15P31E107-279 괴물이 들은 소리 위치에 거리 비례 오차 적용 (거리의 30%, 최대 6 m)
- S15P31E107-285 괴물 순찰 방 선택 학습 에이전트 v1 (`MonsterAgent`, `IPatrolRoomChooser`)
- S15P31E107-291 플레이어 스태미너 회복 20/초·30%에서 다시 달리기로 조정 (`NetworkPlayer.prefab`, 윤지 님 영역, 학습 봇 동일)
- S15P31E107-293 괴물 초반 조우 규칙 제거, 수색 중 알아채기 게이지(절반), 학습 첫 추격 보상
- S15P31E107-294 혼자 최신 게임을 바로 실행하는 로컬 테스트 씬 (`Scenes/Sandbox/LocalGameplay`)
- S15P31E107-295 괴물 추격이 실제 위치 대신 마지막으로 보거나 들은 자극을 쫓도록 변경
- S15P31E107-301 괴물 공격 선딜레이 0.5초·타격 순간 거리 판정·공격 모션 3배속
- S15P31E107-303 괴물 사운드 에셋 추가(숨소리 루프·타격음·환풍구 긁힘, Sonniss GDC 2026) 및 숨소리·타격음 연결
- S15P31E107-309 괴물 공격 선딜레이 0.25초·후딜레이 2초·타격 거리 1.8 m·공격 모션 6배속, 플레이어 최대 스태미너 110 (`NetworkPlayer.prefab`, 윤지 님 영역, 학습 봇 동일)
- S15P31E107-318 플레이어 탈진 누적 스태미너 페널티(−10%/회, 최저 50%, 30초 뒤 초당 1% 회복) (`FirstPersonPlayerController`, 윤지 님 영역, 사전 공유)
- S15P31E107-339 학습 씬을 호러 맵 카탈로그·봇 탈진 페널티 등 최신 게임 규칙에 맞춤, 판 종료 로그에 판 길이·결정 수 추가
- S15P31E107-345 손전등 완충 소진 시간을 240초에서 100초로 조정 (`Gameplay` 씬 `Flashlights`, 성웅 님 영역, 사전 공유)
- S15P31E107-346 학습 씬에 실제 게임 규칙의 미션 배치·완료·탈출 루프와 괴물 탈출 패널티 구현 (`TrainingMatch`, `TrainingMission`)
- S15P31E107-349 학습 봇 생존 행동(시야 끊기·숨기·동료 쪽 도주·근처 걷기·층 엘리베이터 탑승) 구현 (`ElevatorShaft`에 봇 탑승 API 추가, 준성 님 영역, 사전 공유)
- S15P31E107-355 괴물 학습 관측 60개(미션 자리·작업 중·완료 비율)와 미션 완료 패널티·타격·처치 보상, 환경 파라미터 스위치
- S15P31E107-356 괴물 학습 행동 확장: 방 도착 뒤 매복(0·30·60초)과 목소리 흉내(`PatrolChoice`, 행동 가지 [8,3,2]), 봇의 목소리 끌림·착각 반응
- S15P31E107-357 괴물 학습 환풍구 선택 행동(걷기·환풍구·규칙)과 환풍구 경로 길이·걸어갈 수 있음 관측(76개)
- S15P31E107-360 괴물 추격 스태미너(100, 소모·회복 20/초, 30에서 복귀, 지치면 3 m/s)와 추격 속도 5.5 m/s (`MonsterBrain`, `MonsterSettings`, 기획서 괴물 표)
- S15P31E107-369 학습 봇 아이템 줍기·회복 캔 사용·손전등 배터리 소모와 교체·웅크리기 (`PlayerBot`, `PlayerBotSettings`, `TrainingMatch` 통계)
- S15P31E107-374 학습 모델 게임 적용(`Monster.prefab`에 `MonsterAgent`, `MonsterTrainee` 삭제)과 미션 관측 어댑터(`Mission.All`·`MissionDirector` 읽기), 방 선택 응답 없을 때 규칙 복귀
- S15P31E107-375 학습 판 난이도 1~3 무작위·봇 1~4명·판 길이 1200초, 재추격 보상 0.25배, 봇 피격 경직 0.45초 (`MonsterTrainingBootstrap`, `TrainingMatch`, `MonsterAgent`, `PlayerBot`, `PlayerHealth` 오프라인 초기 체력)
- S15P31E107-390 전화부스에 숨은 플레이어를 문 앞에서 10초 응시 후 문 열기 동작으로 열고 공격(`MonsterBrain`, `Monster.controller` OpenDoor, `TelephoneBooth.IsInside` 공개·`TelephoneBoothDoor.OpenByMonster` 추가, 유정 님 영역)
- S15P31E107-381 학습 판 봇 수 가중치 4명 80%({1, 1, 2, 16}, `MonsterTrainingBootstrap`, `MonsterTraining.unity`)
- S15P31E107-388 미션 오입력 경보 청각 반경 30 m → 60 m(실효 거리 기준으로 같은 층 방 0~2개에서만 들리던 문제, `NoiseSettings.asset`)
- S15P31E107-389 탈출 해금 뒤 괴물이 70% 확률로 탈출구 층을 순찰하고 그 층에서는 탈출구 근처를 더 자주 들름(`MonsterBrain`, `MonsterSettings`)
- S15P31E107-465 설정 Display 페이지에 화면 모드(테두리 없는 창·전체 화면·창)·해상도 드롭다운 추가, 시작·변경 시 `Screen.SetResolution` 적용, 창 크기 조절 허용(`GameSettingsData`·`GameSettingsRuntime`·`SettingsController`·Settings 씬·한영 키 6개; 설정 UI는 유정 님 영역, 사전 공유)
- S15P31E107-402 학습 설정 3개(`room_v002_stage1`·`room_v004_stage2`·`room_v005_stage1.yaml`), 학습 과정 기록(`notes/monster-ai-journey.md`), 10/23~10/30 TIL 추가
- S15P31E107-468 랭킹 표를 닉네임 외 컬럼마다 오름차순·내림차순 정렬(백엔드 `/rankings` `sort`·`order`, 사이트 머리글 링크·▲▼; 백엔드·프런트는 성웅 님 영역, 사전 공유)
- S15P31E107-405 괴물이 순찰 중 확률 0.3·쿨다운 30초로 무작위 플레이어의 최근 발화를 괴물 위치에서 재생(`MonsterVoiceMimic`, `MimicVoiceMemory`, `ProximityVoice` 기록 2줄은 성웅 님 영역), 게임에서는 모델 흉내 가지 끔
- S15P31E107-463 전적 목록·게임 상세·개인 전적 최근 게임에 플레이한 게임 버전 표시(`formatVersion`, 프런트는 성웅 님 영역, 사전 공유)
- S15P31E107-410 웅크린 플레이어는 괴물이 0.9 m를 보고 머리·몸 두 지점 중 하나라도 보이면 본 것으로 판정(낮은 엄폐물 뒤 숨기 가능, `MonsterVision`·`MonsterTarget.IsCrouching`, `FirstPersonPlayerController` 1줄은 윤지 님 영역)
- S15P31E107-462 사이트 전적에 칭호·부활·추격·흉내·통화 중 사망 표시(`RoundStats` 부활·사망 횟수와 `PlayerHealth.RevivedBy`, `GameResultReporter` `titles`, 백엔드 `game_results` 컬럼·개인 전적 `titles`, 사이트 게임 상세 배지·개인 전적 패널; `ElevatorSync` 3줄·백엔드·프런트는 성웅 님 영역, 사전 공유)
- S15P31E107-413 게임 결과를 사이트 탈출 랭킹에 반영(백엔드 `POST /game/results`·`game_results`, 게임 `GameResultReporter`, `ElevatorSync` 판 ID 전달은 성웅 님 영역)
- S15P31E107-461 받지 못한 전화를 부스 램프·지도·E 안내에 부재중으로 표시(`TelephoneBooth.MissedFrom`, `PdaBoothMarker.Missed`·`CalledMe`, 한영 키 `interactionBoothMissed`; 전화·PDA는 유정 님 영역, 사전 공유)
- S15P31E107-415 랭킹 결과 조작 방지(게임 키 `X-Game-Key`, 미션 목표 미달·60초 미만 탈출 거절, 같은 플레이어 30초 간격, 웹 Nginx IP당 분당 10회)
- S15P31E107-420 게임 ID 없는 1.0.6 기록의 이어진 단계를 플레이어·시간으로 추정해 한 게임으로 묶음(`LegacyRunLinker`)
- S15P31E107-419 랭킹 최고 도달 단계 순(`player_stats.best_stage`), 전적을 랭킹 탭으로 옮기고 이어진 단계를 한 게임으로 묶음(`RoundContinuation.RunId`, `ElevatorSync` 결과 RPC는 성웅 님 영역)
- S15P31E107-458 단계 상한 제거(탈출 목표 4/4/4/5/5/6, 7단계부터 6단계 미션 수치 유지)와 괴물 단계별 강화(1단계 기본값, 5단계 = 기존 괴물, `MonsterSettings` 단계별 강화, `MonsterBrain.Stage`, `MissionSettings`·`MissionSettings.asset`은 미션 영역 사전 공유, 백엔드 단계 상한 999)
- S15P31E107-417 사이트 판 단위 전적(`/matches` 목록은 방장 대표, 상세는 팀원 전원 결과), 백엔드 `GET /matches`·`/matches/{id}`, 게임 결과에 방장 여부 추가
- S15P31E107-421 사이트 개인 전적(`/players/:id`)과 랭킹 탈출률·사망·플레이 시간 열, 전적 상세 단계별 탈출·사망·낙오 수와 팀원 링크
- S15P31E107-423 사이트 계정으로 게임 로그인(GAME START 1회용 코드, `PlayerAccount`), 게임 닉네임 고정, 게스트 `guest####` 결과는 원본에만 남기고 사이트 랭킹·전적에서 제외(로비 UI·`Networking`은 성웅 님 영역)
- S15P31E107-450 괴물 흉내가 실제 판에서 0번이던 문제: 방을 고를 때만이 아니라 추격 외 상태에서 5초마다 시도, 거리 20 m(`MimicCheckInterval`·`MimicListenerDistance`)
- S15P31E107-437 괴물 목소리 흉내를 같은 층 12 m(`MonsterSettings.MimicListenerDistance`) 안에 산 사람이 있을 때만 발동, 들을 사람이 본인뿐인 목소리는 고르지 않음
- S15P31E107-424 게스트끼리 한 게임도 사이트 전적에 표시(랭킹·개인 전적은 계정만)
- S15P31E107-445 방장이 방을 만들면 "플레이어 1"로 보이던 문제: 서버가 방장을 명단에 넣을 때 계정 닉네임을 바로 넣음(`LobbyRoster.AddClient`, 성웅 님 영역)
- S15P31E107-433 플레이어별 미션 완료 수 집계(`Mission.Credit`, `MissionDirector.CompletionsBy`)와 매치 로그 `mission.by`(schema 2), 미션 코드는 성웅 님 영역
- S15P31E107-434 매치 로그 schema 3: 방·부스·미션 배치, 위치 샘플에 웅크림·부스 안·말하기·피격·배터리·손전등 잔량·괴물 인지, 미션 첫 조작·실패·정보 주기·아이템 줍기·전화 상태·괴물 흉내·접속 종료 사건
- S15P31E107-435 매치 로그 schema 4: 괴물 순찰 결정(방식·후보·선택), 시야 진입·이탈, runId·단계, 회복·시체 끌기, 엘리베이터 요청, 호스트 FPS·핑(`ElevatorSync`는 성웅 님, `PlayerHealth`는 윤지 님 영역에 이벤트·읽기 속성만 추가)
- S15P31E107-449 매치 로그 재세동기 부활을 `revive`로 따로 기록(회복 `heal`로 잘못 찍히던 문제)
- S15P31E107-443 정보 교환형 통화 여유 20→40초, 미션 진행에 따른 주기 단축 끔(`_timeLimitEndScale` 0.6→1.0), 1인 계수 3→2
- S15P31E107-438 매치 로그 미션 완료자를 서버 이벤트(`MissionDirector.MissionCompleted`)로 전달, 괴물 시야 기록은 0.3초 이상 이어질 때만
- S15P31E107-439 사이트 전적 상세·개인 전적에 플레이어별 미션 완료·피격·생존 시간·이동 거리·통화 시간(게임 서버 집계 `RoundStats`·`RoundPlayerResult`, 부활 뒤도 이어서 셈, 백엔드 `game_results` 열 5개, 사이트 화면)
- S15P31E107-447 사이트 전적 피격 수를 단계 누적으로(회복·부활 뒤에도 셈)
- S15P31E107-480 사이트 단계를 같은 게임(`run_id`) 안의 판 순서와 보낸 값 중 큰 쪽으로 계산(`MatchStages`, 1.0.9 이전 빌드가 단계를 3으로 잘라 보내던 기록 보정, 전적·개인 전적·랭킹 `best_stage` 시작 시 재계산)
- S15P31E107-488 게임 안 로그인 창(사이트 계정 이메일·비밀번호 `POST /auth/login`, 게스트로 입장, 사이트 가입 링크)과 메인 메뉴 계정 블록(로그인 상태 표시·로그아웃), `PlayerAccount.Login/Logout`, Frontend 한영 키 13개
- S15P31E107-442 단계 결과 칭호 데이터·계산(`RoundTitles`, 흉내·추격·통화 중 사망 집계), 화면은 유정 님 영역이라 [사용법](../../development/round-titles.md)만
- S15P31E107-418 사이트 `index.html`에 `Cache-Control: no-cache`(배포 직후 예전 화면이 남던 문제, `frontend/nginx/default.conf`)
- S15P31E107-451 매치 로그 schema 5: 위치 샘플에 실제 목소리 크기 `voice`(호스트가 받은 음성 RMS dBFS, `talk`는 VAD라 부풀어 있음), `ProximityVoice`는 성웅 님 영역에 측정·읽기만 추가
- S15P31E107-407 게임 괴물 순찰 방은 기본 규칙(`MonsterSettings._useLearnedRoomChoice` 끔, 에이전트 비활성), 켜도 학습 안 된 매복·환풍구·흉내 가지는 게임에서 끔, 매치 로그 `monsterMode`가 실제 방식 기록
- S15P31E107-464 프레임 제한 무제한일 때 VSync를 켜 메인 화면 프레임·리소스 폭증 방지(`GameSettingsRuntime`, 설정은 유정 님 영역, 사전 공유)
- S15P31E107-408 괴물 시야가 전화부스 유리·문을 비쳐 보게 수정(문 닫은 부스 안이 어디서도 안 보이던 문제, `MonsterVision`)
- S15P31E107-479 괴물 에이전트를 안 쓸 때(클라이언트·규칙 순찰) `Awake`에서 꺼서 ML-Agents 센서가 없는 상태의 `OnDisable` NullReferenceException 제거(`MonsterAgent`)
- S15P31E107-486 시작화면 `작업 시작` 창(방 만들기·코드 입장·채널 1 공개 방 목록), 게임 중 세션 잠금 (`NetworkSession.QueryRooms/JoinRoom/SetLocked`, `RoomListRow`)
- S15P31E107-505 모든 상호작용 대상에 조준점·모서리 테두리 강조(`InteractionAimGraphic`, 배전반 전용이던 효과 공통화)
- S15P31E107-509 공장 맵 방 조명 10% 낮춤(`RoomCatalog.LightIntensityScale`, 테마별 생성 시 배율)
- S15P31E107-512 방 프리팹이 참조하는 SciFi 키트 파일 144개를 저장소에 추적(CI 배포 빌드 소품 누락 해결)
- S15P31E107-491 매치 로그 schema 6: 플레이어 속도·시선 pitch·달리기·괴물 시야(`sees`)·조준 장치(`aim`), 미션 조작 단계 `work` 사건(`Mission.Worked`, 수리·밸브·키패드·발전기·배전반·배터리·유리 미로)
- S15P31E107-503 유리 미로 경보 중 버튼 잠금, 잘못 밟은 사람은 출발 지점 복귀 뒤에만 누를 수 있게(`GlassMazeMission`, 로그 `fail`·`work alarm/blocked/restart`), 성웅 님 미션 영역이라 MR에서 공유
- S15P31E107-533 게임이 참조하는 텍스처 337장(ThirdParty 279·_Project 58) 임포트에 Streaming Mipmaps 플래그 적용. 530의 품질 설정과 함께 켜지면 공장 맵 텍스처 메모리 1306→511MB(예산 512MB)
- S15P31E107-508 CI `unity-lint` 잡(모든 MR·develop·master, .NET SDK 이미지)과 파이프라인 성공 머지 조건, 훅 없이 들어온 !347 보안실 빌더 lint 2건 정리
- S15P31E107-511 실제 판 로그 68판에서 이동 구간 2016개를 뽑아 "상황 → 목적지" 결정트리를 학습(`notes/bot_segments.py`·`bot_goal_train.py`), 학습 봇이 `PlayerBotGoals.json`으로 목표·달리기를 고르게(`PlayerBotGoalModel`, 설정으로 끄면 규칙), 봇 vs 사람 수치 비교표 노트
- S15P31E107-527 Relay 지역을 QoS 최저 지연(도쿄 약 40ms)으로 고르고 측정 실패 시 미국 중부 대신 도쿄로 대체(`RelayRegionSelector`), 통계 HUD 핑을 0.5초 양방향 빈 메시지로 계속 재고 최근 2초 최솟값으로 표시(`NetworkLatency`; `Networking`은 성웅 님, `RuntimeDiagnostics`는 유정 님 영역, MR 전 공유)
- S15P31E107-492 매치 로그 입력 샘플: 플레이어가 이동 키·달리기·웅크리기·상호작용·PDA·조준 대상을 서버로 보내 `pos`의 `ix`·`iz`·`keys`·`look`으로 기록(`PlayerInputReporter`)
- S15P31E107-531 괴물 추격 경로 요청을 목표 0.5m 이동 또는 0.2초마다로 제한(매 프레임 → 초당 약 1.4회), `Monster.prefab` 장애물 회피 품질 High→Low
- S15P31E107-497 방 만들기 창(방 이름·비밀번호)과 비밀번호 방 참가, 에디터에서도 로그인 선택 창 표시
- S15P31E107-530 공용 성능 설정: 최대 허용 타임스텝 0.33→0.1초, `runInBackground` 켬, 품질 6단계 밉맵 스트리밍 켬(텍스처 임포트 플래그는 별도), GPU 스키닝 켬·Ultra `skinWeights` 4(공용 설정이라 팀 공유)
- S15P31E107-541 괴물 추격 속도를 단계별 강화에 포함(1단계 4.6, +0.3/단계, 4단계 5.5, 7단계부터 6.4 상한)하고 추격 모션 변형을 1단계부터 적용(`Monster.prefab` `_firstVariantStage` 1). 근거: 1.0.10 로그 1~2단계 추격 사망 46% vs 3단계 이상 28%
- S15P31E107-613 달리기 소리 반경 12 m → 16 m(`NoiseSettings.asset`, FacilityStalker 전용 30 m는 그대로): 로그 210판 기준 마주침의 55%가 단서 조사에서 시작, 조사 +1.35번/판·추격 +0.65번/판 추정
- S15P31E107-548 게임 접속 실패·성공(DTLS/WSS·지역·걸린 초)·Relay 판정 이상·연결 끊김·Transport 실패(접속 뒤 초·RTT)·접속 중 1초 이상 멈춤·지난 실행 비정상 종료(상태 파일)·업데이트·계정 확인 실패·런타임 예외(직전 로그 20줄 포함)를 서버로 보고(`ErrorReporter`·`ErrorReporterRuntime`, `MatchTelemetry.asset` `_errorUrl`, `NetworkSession`·`RelayProtocolFallback`·`RelayRegionSelector` 연결, 백엔드 `POST /telemetry/errors`·`telemetry/errors/<UTC 날짜>.jsonl`, 웹 Nginx IP 제한; Telemetry·백엔드·Nginx는 성웅 님 영역, 사전 공유)
- S15P31E107-553 쫓다 놓친 플레이어가 숨은 캐비닛·드럼통·부스를 열지 못하고 주변만 돌던 것 수정(`MonsterBrain`: 숨은 곳 안이면 추격 기억 유지, 수색·조사 중 `_lostTarget`이 마지막 목격 3 m 안 숨는 곳이면 다시 추격, 직접 본 위치로도 기억 판정, 포위 중 소리 무시, 노려보기 남은 시간 이어 세기)
- S15P31E107-566 전화부스 지도에 탐사한 방·부스 마커가 안 뜨던 문제 수정(`TelephoneScreen`이 보안실 `PdaMapSource`를 잡던 것을 `PdaController.Source`로 변경; 전화는 유정 님 영역)
- S15P31E107-581 LongNeck 목 뻗기 원거리 공격: 5 m 안에서 보면 바로 반응해 0.5초 서 있다가 목을 뻗어 공격(선딜 0.6초, 타격 6 m, 후딜 4초), 1.3 m 안은 일반 공격 그대로. 뻗는 동안 머리 메시를 떼어 옮기는 연출(`MonsterNeckLunge`, `MonsterBrain.CanLunge`·`LungesOnSight`, `MonsterVision`, `MonsterSettings` `_lunge*`, `MonsterVariantPrefabBuilder.AddNeckLunge`, `Monster_LongNeck_WeightFix.fbx` Read/Write, `DeathJumpscarePresenter` 목 뻗기 사망 처리는 윤지 님 영역)
- S15P31E107-577 숨는 곳 근처에서 놓치고 못 찾은 사람을 숨는 사람으로 기억해, 다시 놓치면 근처 숨는 곳(캐비닛·드럼통)을 최대 2곳 확인(안에 있으면 포위, 비었으면 문을 열어 봄)하게(`MonsterBrain.PlanHideoutChecks`·`UpdateHideoutChecks`, `MonsterSettings` `_hideoutCheck*`), 계단에서 다시 놓친 사람은 향하던 층으로 바로 가서 수색(`HeadToNextFloor`)
- S15P31E107-576 괴물이 판 안에서 플레이어별로 쫓긴 횟수·숨은 곳 종류·달아난 방식·달리기와 혼자 있던 비율을 기억(`MonsterPlayerMemory`, `MonsterBrain.PlayerMemory`), 행동 변화 없이 `[MonsterMemory]` 로그로 남김
- S15P31E107-572 캐비닛·드럼통에 숨었다가 괴물이 문·뚜껑을 여는 순간 즉사하게(`MonsterBrain.KillCaught`), 문 다시 닫기로 끝없이 버티던 문제 해결, 문 앞 노려보기 10초 → 2초(`_boothStareSeconds`)
- S15P31E107-578 매치 로그 플레이어 `pos`에 숨는 곳 안 여부 `hid`(c 캐비닛, d 드럼통) 기록(`MatchRecorder.AppendHiding`, schema 6 선택 필드)
- S15P31E107-579 판이 끝날 때 괴물의 플레이어별 기억을 매치 로그 `memory` 사건으로 기록(`MatchRecorder.WriteMonsterMemory`)
- S15P31E107-569 괴물이 순찰 방으로 출발할 때마다 30% 확률로 그 구간을 4.6 m/s로 달려 발소리만으로 순찰·추격을 가를 수 없게(`MonsterBrain`, `MonsterSettings` `_patrolRunChance`·`_patrolRunSpeed`)
- S15P31E107-571 쫓은 적 없는 사람이 숨은 곳(캐비닛·드럼통·부스) 3 m 안에서 소리가 3초 이어지면 괴물이 그곳을 포위해 열게(`MonsterBrain.SuspectHideout`, `MonsterSettings` `_hideoutNoiseSeconds`), 짧게 내고 조용해지면 열지 않음
- S15P31E107-570 괴물 방 선택 재학습 준비(room-v006): 고른 방 적중 보상, 관측 77(구간 달리기 여부)·환풍구 길이 구간 속도 환산, 학습 빌드 경고 로그 끄기, `room_v006_stage1.yaml`(32 env·20배속·threaded·epoch 5·beta 0.001), 20배속 길 막힘 비교, `Monster.prefab` 옛 모델 연결 해제
- S15P31E107-575 학습 봇 목표 트리를 11월 12일까지 로그(1.0.9~2.0.2, 210판, 구간 7,188개)로 다시 만들고 읽기 성공 로그 추가(`PlayerBotGoals.json`, `PlayerBotGoalModel.Load`), 요약은 `notes/bot-goal-tree-2026-11-12.md`
- S15P31E107-609 사람 판 로그(210판, 순찰 결정 2,112번)로 "20초 뒤 그 순찰 지점 근처에 사람이 있을 확률"을 지도학습해 순찰 방 비중에 적용(로그 채점: 규칙 5.8% → 1등 방 14.5%, 게임에 넣은 세제곱 가중 11.1%; `PatrolPresenceModel`·`PatrolPresenceTracker`, `MonsterSettings._usePresencePatrol`, `PatrolPresence.json`, `notes/patrol_presence_train.py`, 매치 로그 `patrol.mode` `presence`)
- S15P31E107-600 문 닫힌 엘리베이터 칸에 갇힌 괴물이 3초 뒤 엘리베이터를 그 층으로 불러 걸어 나오게, 막힌 길 끝에서 먼 환풍구로 순간 이동하던 문제 수정(`MonsterBrain.EscapeIfTrapped`·`IsAtVent`, `ElevatorSync.RequestFloorForMonster`는 성웅 님 영역에 서버 전용 함수 추가, 엘리베이터는 준성 님 영역이라 수정 없음)
- S15P31E107-597 튜토리얼 PDA 지도 방 폭을 5 m에서 12 m로 넓혀 전화부스 아이콘이 0.44배로 줄어 보이던 문제 수정(`TutorialSceneBuilder.MapWidth`, `Tutorial.unity` `_mapArea`; 튜토리얼은 준성 님 영역)
- S15P31E107-605 웹 자유게시판 비로그인 접근 정책 통일: 열람은 허용, 글쓰기·수정 주소는 버튼·직접 입력 모두 안내 화면 없이 `/login`으로 보내고 로그인·회원가입 뒤 그 주소로 복귀(`BoardWrite`, `Board`, `AuthPage`; 웹은 성웅 님 영역)
- S15P31E107-621 게임 소개 영상 콘티 6 영상 생성 인계 문서: 장면 B·C 타임라인·생성 프롬프트·시작 프레임·시작 프레임 재렌더링 스크립트(`bongmin/notes/trailer/`), 콘티 원문 `docs/design/콘티.md` 추가
- S15P31E107-623 트레일러 키패드 오입력 인서트 컷(`Shot_KeypadWrongCode`, `TrailerMissionShot.Code`로 4827 입력 → ERROR·경보), 콘티 6 B+C 한 테이크 프롬프트·장면샷 갱신(`bongmin/notes/trailer/`)

## 작업 메모

인수인계와 다음 작업 때 지킬 것. 자세한 규칙은 `AGENTS.md`와 `docs/`가 기준이다.

- Jira: 이 PC의 Claude·Jira MCP 로그인은 문성웅 계정이다. 내 Task는 `assignee = "이봉민"`으로 찾는다.
- 작업 순서: Task를 진행 중 스프린트에 넣고 `In Progress` → 최신 `develop`에서 `feat/S15P31E107-<키>-<작업명>` → 커밋·MR 제목 끝에 티켓 키 → MR 본문은 템플릿, 마지막 줄 `Closes <키>`.
- MR마다 이 파일의 할 일·한 일, 남이 쓰는 함수·씬·설정은 `docs/development/team-agreements.md`를 같은 MR에서 고친다.
- 수치는 코드에 넣지 않고 ScriptableObject 에셋(`Assets/_Project/Data/Monster/`)에 둔다. 기본값은 `docs/design/game-design.md`.
- `Resources`·asmdef·테스트 어셈블리·새 패키지는 팀과 정하기 전에 추가하지 않는다.
- 괴물 판정은 서버(호스트)에서만 한다. 소리는 `NoiseEvents.Emit(종류, 위치, 층)`, 듣기 판정은 `NoiseSettings.CanHear`.
- 검증: lint(`dotnet run --project tools/unity-lint/UnityLint.csproj -- check`), Unity 컴파일·Play. 못 한 검증은 MR에 미검증으로 쓴다. 단독 테스트는 `Scenes/Sandbox`에 두고 임시 파일로 등록한다.
- develop을 받은 뒤 컴파일 오류가 나면 먼저 Package Manager에서 패키지를 다시 받는다(Localization 사례).
- 브랜치를 바꾸거나 합치기 전에 그 브랜치가 바꾸는 씬(`MonsterSandbox` 등)을 Unity에서 닫는다. 열어 두면 외부 변경 안내창이 떠서 에디터가 멈춘다.
- 맵 테스트(`ProcGenTest`)에는 무료 에셋 SciFi Warehouse Kit가 필요하다. Package Manager의 My Assets에서 받아 `Assets/ThirdParty/SciFiWarehouseKit`로 옮기고 머티리얼을 URP로 바꾼다. 공용 `.gitignore`에 없으므로 이 PC는 `.git/info/exclude`로 제외해 두었다. 커밋하지 않는다.
- 커밋·MR·코드에 AI 작성 표시를 남기지 않는다.

## 남은 일·주의

아직 Jira Task가 없는 항목이다. 시작할 때 Task를 만든다.

- 괴물 네트워크 동기화: 괴물 판정은 서버에서만 돈다. `MonsterSandbox`에서 호스트·클라이언트로 환풍구 숨김·연출·순간 이동·애니메이션을 확인했다(S15P31E107-245, 방법은 `docs/development/monster-ai.md` 테스트 씬). 실제 게임 씬에 환풍구 지점이 생기면 거기서 2인 이상으로 다시 확인한다.
- 손전등 감지 마무리: 카메라 상하 각도 동기화와 `NetworkPlayer.prefab`의 `Flashlight Aim` 연결은 윤지 님이 S15P31E107-234에서 한다. 머지되면 `MonsterSandbox`에서 켠 상태 감지 30 m, 불빛 18 m·55°를 검증한다.
- 층 번호 기준: 괴물은 맵 생성기와 같은 층 높이 9 m로 층을 나눈다(S15P31E107-215, 기획서도 9 m로 맞춤). 맵 층 높이가 바뀌면 `MonsterSettings`, `team-agreements.md`, 기획서를 함께 고친다.
- 맵 연결: 생성기가 방마다 `MonsterWaypoint`, 환풍구 지점에 `MonsterVent`를 붙이고 NavMesh를 구워야 실제 맵에서 괴물이 돈다. 지금 생성기에는 환풍구 지점이 없다. 맵 팀(준성·수원)과 맞춘다. 자세한 내용은 `docs/development/monster-ai.md`의 "맵 연결에 필요한 것".
- 연결 대기: 실제 소리(발소리·전화·엘리베이터·미션)는 각 기능에서 `NoiseEvents.Emit`을, 음성 기능은 `VoiceNoiseEmitter.IsSpeaking`을 연결해야 한다. 괴물 시작 위치·등장 시점(문 열림 10초 뒤)도 아직 없다. 사망 뒤 조작 막기·배터리 떨어뜨리기·관전 전환은 `PlayerHealth.Changed`/`IsDead`에 연결한다.
- 플레이어 Animator 컨트롤러가 없다. S15P31E107-205의 동작들과 손전등 왼팔 레이어를 연결할 담당을 윤지 님과 정한다.
- 괴물 테스트는 `Scenes/Sandbox/MonsterSandbox`, 확인 결과는 `docs/development/monster-ai.md`에 있다.
