# 팀 합의 기록

여러 사람과 AI가 나눠 작업해도 서로 맞춘 내용이 유지되도록 한곳에 기록한다.
코드만 봐서는 알 수 없는 **약속**과 **언젠가 지워야 할 임시 파일**을 적는다.

## 규칙

- 다른 담당자가 호출·참조하는 함수, 씬 이름, 설정값을 만들거나 바꾸면 같은 MR에서 [기능 간 약속](#기능-간-약속)을 갱신하고 사용하는 쪽 담당자에게 알린다.
- 임시 파일·설정을 추가하면 같은 MR에서 [임시 파일](#임시-파일)에 삭제 조건과 함께 적는다.
- 삭제 조건이 충족되는 MR에서 해당 파일과 이 문서의 줄을 함께 지운다. 약속이 없어지면 그 줄도 지운다.
- 한 줄에 한 항목만 쓰고, 관련 Jira 티켓 키를 남긴다. 자세한 설명은 코드·MR에 두고 여기에는 판단에 필요한 내용만 쓴다.

## 기능 간 약속

| 약속 | 제공 → 사용 | 내용 | 티켓 |
| --- | --- | --- | --- |
| `NetworkSession.StartHost()` | 네트워크 → `MainMenuController`(opening) | 릴레이 방을 만들고 `Lobby` 씬으로 이동한다. `Task`를 반환하며 실패 시 예외를 던진다. | S15P31E107-105 |
| `NetworkSession.JoinGame(string joinCode)` | 네트워크 → `MainMenuController`(opening) | 참가 코드로 방에 들어간다. `Task`를 반환하며 실패 시 예외를 던진다. | S15P31E107-105 |
| `NetworkSession.LeaveGame()` | 네트워크 → 로비 UI | 세션에서 나가 네트워크를 끄고 `opening`으로 돌아간다. 방장이 나가 연결이 끊긴 참가자도 자동으로 `opening`으로 돌아간다. | S15P31E107-108 |
| `NetworkSession.JoinCode` | 네트워크 → UI | 현재 방의 참가 코드. 방에 들어가기 전에는 `null`이다. | S15P31E107-105 |
| `Art/Animations/Player/FlashlightHold.anim`, `FlashlightArm.mask` | 아트 → 플레이어 | 손전등을 든 왼팔 자세. 플레이어 Animator에 `FlashlightArm` 마스크 레이어를 따로 두고 이 클립을 넣으면 이동 동작 위에 왼팔만 덮어쓴다. | S15P31E107-205 |
| 씬 이름 `opening`, `Lobby` | 메인 메뉴·네트워크 | Bootstrap의 `First Scene Name`이 `opening`을, `NetworkSession`이 `Lobby`를 연다. 바꾸면 빌드 목록과 이 설정·코드도 함께 바꾼다. | S15P31E107-198 |
| `LobbyRoster.WorkStartRequested` | 로비 → 게임 시작 흐름 | Lobby 씬의 `LobbyRoster`가 서버에서만 발생시킨다. 전원 서명한 상태에서 방장이 작업 시작을 누르면 한 번 알린다. 문 열림·씬 이동은 받는 쪽이 한다. | S15P31E107-108 |
| `LobbyRoster.Members`, `RepairTarget` | 로비 → 게임 시작 흐름·미션 | 참가자 ID·서명 여부·자리 번호(`Seat`, 0~3, 나간 자리는 다음 참가자가 채움), 인원별 수리 목표(기획서 보통 난이도 3/4/4/5). 모든 피어에서 읽을 수 있다. | S15P31E107-108 |
| `PlayerVoiceVolumes.Get(ulong clientId)` | 로비 UI → 음성 | 로비 왼쪽 슬라이더로 정한 플레이어별 음성 볼륨(0~1, 기본 1). 음성 기능이 그 플레이어 목소리를 재생할 때 설정의 Voice 볼륨과 함께 곱한다. `Changed`로 변경을 받는다. 실행 중에만 유지된다. `ProximityVoiceOutput`이 매 프레임 읽어 적용한다. | S15P31E107-108, S15P31E107-131 |
| `Bootstrap` 씬에서 Play 시작 | 네트워크 → 전원 | NetworkManager가 Bootstrap에만 있다. `Scenes/Frontend/` 씬을 연 채로 Play하면 `FrontendPlayModeStart`가 Bootstrap부터 시작한다. 다른 폴더 씬에서 네트워크가 필요하면 Bootstrap에서 Play한다. | S15P31E107-105 |
| 씬 이름 `Settings` | 설정 UI → 메인 메뉴 | `MainMenuController`가 Settings를 열고 뒤로 가기는 opening을 연다. 두 씬을 빌드 목록에 유지한다. | S15P31E107-202 |
| `Gameplay` 기본 조명 | 맵 기준 → 게임 화면·설정 UI | `ProcGenTest`의 맵팀 기준에 맞춰 Gameplay의 환경광·반사·주 조명만 반영한다. 환경광은 단색 `(0.04, 0.045, 0.05)`, 반사 `0.25`, 주 조명 색 `(1, 0.96, 0.88)`·강도 `1.2`다. 설정 밝기 50%는 추가 보정 없는 중립값이다. 맵팀 테스트 씬·생성 코드·프리팹·데이터 원본은 수정하지 않는다. | S15P31E107-223 |
| `GameSettings.Current`, `GetKey(GameControlAction)` | 설정 UI → 플레이어·카메라·음성 | 감도·변경 키·마이크 장치를 읽는다. `Changed` 이벤트로 미리보기와 적용을 받으며, 실제 소비 기능에서 연결한다. | S15P31E107-202 |
| `KeyBindingHint`, `GameSettings.FormatKey`, `IsConfigurableAction` | 설정 UI → HUD·후속 PDA UI | `LocalizeStringEvent`의 Smart String 문자열 변수 `key`에 현재 행동 키를 표시한다. HUD 상호작용 안내에 연결했으며 재활성화 시에도 현재 값을 읽는다. 설정은 이동 4개·달리기·상호작용·앉기 7개만 제공하고, 구형 Slot1~4의 저장 인덱스 6~9는 유지하되 숨기고 중복 검사에서 제외한다. F/R/G/Tab과 PDA 화면은 담당 기능·합의 후 연결한다. 실제 입력 실행 검증은 후속이다. | S15P31E107-210 |
| `GameControlAction.Crouch`, `GameSettings.Current.ToggleCrouch` | 설정 UI → 플레이어 입력 | 앉기 키 기본값은 LeftControl, 방식은 false(홀드)다. true는 토글이다. 기존 키 저장값의 순서를 유지한다. 사용자 확인에 따라 컨트롤러의 앉기 입력 연결만 추가했고, 플레이어팀의 속도·높이·카메라·천장 판정·네트워크 동작과 프리팹은 유지한다. | S15P31E107-227 |
| `GameSettings.Current.MicrophoneVolume` | 설정 UI → 로비·음성 | 내 마이크 입력 배율(0~1, 기본 1). `Changed`로 변경을 받고 송신 단계 한 곳에 적용한다. 설정 화면·저장·입력 테스트 막대까지 연결했고, 실제 음성 송신은 `ProximityVoice`가 마이크 배율(`VolumeMultiplier`)로 적용한다(S15P31E107-131). 로비 배치는 후속이다. 듣기용 `VoiceVolume`·`PlayerVoiceVolumes`와 구분하며 상세는 `docs/development/microphone-volume.md`를 따른다. | S15P31E107-221 |
| `AudioVolumeBinding` | 설정 UI → 오디오 | AudioSource에 붙여 Music/Effects/Voice를 지정한다. 원래 소스 음량에 해당 채널 설정을 곱하며, 전체 음량은 AudioListener에 적용한다. | S15P31E107-202 |
| `NoiseEvents.Emit(NoiseType, Vector3, int floor)` | 소음 이벤트 → 플레이어·전화·엘리베이터·미션·음성 | 괴물을 부르는 소리는 모두 이것으로 낸다. 서버에서만 호출한다. 소리를 내는 쪽은 반경을 넘기지 않는다. 층 번호는 1층 = 0이다(아래 괴물의 층 계산과 같다). | S15P31E107-150, S15P31E107-122 |
| `NoiseEvents.Emitted`, `NoiseSettings.CanHear(NoiseEvent, Vector3, int)` | 소음 이벤트 → 괴물 AI | 듣는 쪽이 `Data/Monster/NoiseSettings` 에셋으로 판정한다. 반경 기본값은 기획서 소음 표, 다른 층은 `반경 × 0.35^층차`, 거리는 높이를 뺀 수평 거리다. 생성된 맵이 있으면 `SoundRoomGraph`로 방·통로를 따라 잰다(벽·닫힌 문 너머는 덜 들린다). | S15P31E107-150, S15P31E107-225 |
| `MonsterTarget` | 괴물 AI → 플레이어 | 플레이어 프리팹 루트(발밑 기준)에 붙인다. `NetworkPlayer.prefab`에 붙어 있다. 사망 처리 쪽이 `IsAlive = false`로 바꾸면 괴물이 무시한다. 손전등 기능(S15P31E107-115)은 서버 쪽 플레이어 오브젝트에서 `IsFlashlightOn`을 켜고 끄고, 프리팹의 `Flashlight Aim`에 비추는 방향 Transform을 연결한다(비면 정면). 켜져 있으면 괴물이 30 m까지 보고, 불빛(18 m, 55°, `MonsterSettings`)이 닿으면 시야각 밖에서도 본다. 손전등 수치가 바뀌면 괴물 담당에게 알린다. | S15P31E107-151, S15P31E107-106, S15P31E107-238 |
| `Prefabs/Monsters/Monster.prefab` | 괴물 AI → 게임 흐름·맵 생성 | 괴물을 스폰할 때 이 프리팹을 쓴다. `NetworkObject`·`NetworkTransform`·`NetworkAnimator`(모두 서버 권한)가 붙어 있어 서버가 스폰하고 클라이언트는 위치와 애니메이터 상태를 받는다. 애니메이터 값·트리거는 서버에서만 쓰고, 트리거는 `NetworkAnimator.SetTrigger`로 보낸다. 원본 캐릭터 프리팹 `Apocalyptic character`는 플레이어와 함께 쓰므로 괴물용 설정을 넣지 않는다. | S15P31E107-165, S15P31E107-106 |
| `MonsterWaypoint` | 괴물 AI → 맵 생성 | 괴물이 순찰할 방마다 바닥 위치에 하나씩 놓는다. 기획서의 Monster Spawn Point 자리다. `TempMapGenerator`가 방 프리팹의 `MonsterSpawnPoint_xx` 자리마다 만든다. | S15P31E107-151, S15P31E107-106 |
| `VoiceNoiseEmitter.IsSpeaking` | 괴물 AI → 음성 | 플레이어 프리팹에 붙인다. 음성 기능이 서버 쪽 플레이어 오브젝트에서 말하는 동안 `true`로 두면 0.5초마다 음성 소음을 낸다. 사망자(`MonsterTarget.IsAlive = false`)는 켜 두어도 소음을 내지 않는다. `NetworkPlayer.prefab`에 붙어 있고 `ProximityVoice`가 서버에서 켜고 끈다. | S15P31E107-153, S15P31E107-208, S15P31E107-131 |
| `MonsterVent` | 괴물 AI → 맵 생성 | 환풍구마다 앞쪽 걸을 수 있는 바닥 위치에 놓는다(기획서 Vent Spawn Point). 층마다 1개 이상 있어야 괴물이 순찰·조사 중 다른 층으로 간다. 환풍구 프리팹이 생기면 `Scrape Sound`(AudioSource, `AudioVolumeBinding` Effects)와 `Cover`(덮개 Transform)를 연결한다. | S15P31E107-155, S15P31E107-156 |
| `PlayerHealth` | 괴물 AI → 플레이어·HUD | 플레이어 프리팹에 `MonsterTarget`과 함께 붙인다. 괴물 공격(`MonsterTarget.Attacked`)을 받아 2번 맞으면 `IsDead`가 되고 `MonsterTarget.IsAlive`를 끈다. 1번 맞은 상태(`IsWounded`)는 30초 뒤 풀린다. `Changed` 이벤트로 HUD·사망 처리를 연결한다. | S15P31E107-157 |
| 괴물의 층 계산 | 괴물 AI → 맵 생성 | 1층 바닥 y = 0, 층 높이 9 m(`MonsterSettings`, 맵 생성기 `TempMapGenerator`와 같음)로 층을 나누고 1층 = 0으로 센다. 엘리베이터 `_stops`·`ElevatorButton._floor`도 같은 기준이다. 맵 층 높이가 바뀌면 이 값도 함께 바꾸고, 맵 생성이 층 번호를 제공하면 그 값으로 바꾼다. | S15P31E107-151, S15P31E107-215 |
| UI 폰트는 고정 아틀라스 | UI → 전원 | `Frontend-SpecialElite`(영어)와 `Frontend-Korean-Static`(한글 KS X 1001 2,350자 + 영어·자모·기호)은 미리 그린 고정 폰트라 에디터에서 바뀌지 않는다. TMP 글자의 폰트는 이 둘 중 하나로 지정하고 동적 `Frontend-Korean`을 직접 지정하지 않는다(대체용으로만 쓴다). 2,350자 밖 글자는 대체 폰트가 그리며, 자주 쓰게 되면 고정 폰트에 추가한다. | S15P31E107-216 |
| `Frontend`, `FrontendFonts` Localization 테이블 | 설정 UI → UI | 번역과 언어별 TMP 폰트를 관리한다. 새 텍스트는 LocalizeStringEvent와 LocalizedFontBinding을 연결하고 테이블 변경 후 Addressables 콘텐츠를 다시 빌드한다. | S15P31E107-202 |
| `Prefabs/UI/HUDCanvas.prefab` | UI → 플레이어팀 | 손전등·스태미너·배터리 1칸·상호작용 안내·알림 표시용이다. 실제 데이터 제공 코드는 아직 없으며 플레이어팀이 제공하고 서유정이 연결한다. 현재 Inspector 테스트 값은 데이터 규격이 아니다. 상세 상태와 확인 방법은 `docs/development/hud-preview.md`를 따른다. | S15P31E107-167, S15P31E107-209 |
| `PlayerStart` 오브젝트 | 맵 생성 → 플레이어 | 생성된 맵의 시작 엘리베이터에 위치·방향만 남긴다. 4인 자리는 자식 `Spot_1`~`Spot_4`(문 쪽을 봄)이다. `PlayerSpawner`가 로비 자리 번호대로 `Spot_{Seat+1}`에 플레이어를 스폰한다. | S15P31E107-201, S15P31E107-106 |
| 생성된 맵의 NavMesh | 맵 생성 → 괴물 AI | 맵 생성 직후 생성된 맵의 충돌체로 NavMesh를 굽는다(엔진 기본 API, Humanoid 설정). 멀티에서는 서버만 굽는다(`Generate(seed, bakeNavMesh)`). 괴물 AI도 서버에서만 돌린다. | S15P31E107-122 |
| 맵 시드 동기화 `MapSeedSync` | 네트워크 → 맵 생성 | `Gameplay` 씬에서 서버가 시드를 정해 NetworkVariable로 보내고, 모든 피어가 `TempMapGenerator.Generate(seed)`로 벽·바닥을 각자 만든다. 생성 코드의 랜덤은 전달받은 `System.Random`만 쓰고 `UnityEngine.Random`은 쓰지 않는다. 모든 PC에 같은 방 에셋(SciFi Warehouse Kit 포함)이 있어야 같은 맵이 나온다. | S15P31E107-122 |
| 씬의 `TempMapGenerator` 오브젝트 | 맵 생성 → 네트워크·게임 흐름 | `TempMapGenerator.Generate(seed, bakeNavMesh)`를 쓰는 씬에는 `RoomCatalog`(`Data/Rooms/RoomCatalog`)를 연결한 `TempMapGenerator` 컴포넌트가 하나 있어야 한다. `Gameplay`에는 `Generate On Awake`를 끄고, 혼자 테스트하는 `ProcGenTest`에만 켠다. 빌드에서도 동작한다. | |
| 상태가 바뀌는 오브젝트는 서버 스폰 | 네트워크 → 맵 생성·괴물·미션·아이템·엘리베이터 | 문·아이템·미션·괴물·엘리베이터처럼 상태가 바뀌거나 위치를 숨겨야 하는 것은 시드로 만들지 않고 서버가 NetworkObject로 스폰해 동기화한다. | S15P31E107-122 |
| `ElevatorSync` | 네트워크 → 엘리베이터 | `Gameplay` 씬에 하나 둔다. `ElevatorShaft.RequestFloor`는 멀티에서 서버로 요청을 보내고, 서버가 허락한 요청만 모든 피어가 `Run`으로 실행한다. 엘리베이터 소음은 서버에서만 낸다. 탑승자는 `CharacterController`만 옮기며, 각 피어가 자기 소유 캐릭터만 `NetworkTransform.Teleport`로 옮긴다(탑승자 전원이 함께 이동). 다른 방식으로 플레이어를 움직이게 바꾸면 네트워크 담당에게 알린다. 버튼·상호작용 쪽은 계속 `RequestFloor`만 부른다. | S15P31E107-122, S15P31E107-106 |
| `PlayerSpawner` | 네트워크 → 플레이어 | `Gameplay` 씬에 하나 둔다. 모든 피어가 씬을 열고 맵을 만든 뒤 서버가 `NetworkPlayer.prefab`을 `Spot_{Seat+1}`에 스폰한다. 자리는 `LobbyRoster`가 게임 씬으로 넘어가기 직전 `RememberSeats`로 넘긴다. `PlacesPlayers`가 `true`인 씬에서는 플레이어 컨트롤러가 스스로 시작 위치를 찾지 않는다. 게임 도중 새로 들어온 사람은 스폰하지 않는다. 게임 씬 이동이 시작되면 `LoadingScreen`(실행 시 생성, DontDestroyOnLoad)이 켜지고, 서버가 스폰과 같은 프레임에 보내는 NGO `LoadEventCompleted`를 받으면 전원 동시에 닫힌다. 로딩 문구는 Frontend 테이블에 항목을 추가한 뒤 넣는다. | S15P31E107-106, S15P31E107-231 |
| `MonsterSpawner` | 네트워크 → 괴물 AI | 괴물 스폰은 게임 흐름이 맡는다. `Gameplay` 씬에서 모든 피어가 맵을 만든 뒤 서버가 맵 생성기가 고른 괴물 자리(`MonsterSpawnPoint` 표시)에 한 번만 스폰하고, 이후 이동은 괴물 AI가 한다. 기획의 등장 시점(문 열림 10초 뒤)은 엘리베이터 대기 흐름(S15P31E107-109)이 생기면 그쪽으로 옮긴다. | S15P31E107-106 |
| `ProximityVoice` | 음성 → 전원 | Bootstrap의 NetworkManager에 붙어 UniVoice를 세션에 연결한다. 방에 있을 때만 `GameSettings.Current.MicrophoneDevice`(없으면 첫 장치)로 녹음한다. 로비는 모두에게 2D로, 게임 씬은 말하는 사람 캐릭터 입 위치에서 3D(25 m, 3 m까지 최대 음량 뒤 1 - t² 감쇠, 층마다 ×0.35, 벽 너머 2 kHz 먹먹함)로 들린다. 괴물이 음성을 듣는 거리는 NoiseSettings 음성 반경을 따로 쓴다. 마이크는 20 ms 단위로 보내고, 재생 버퍼는 WebRTC NetEQ 방식으로 0.02~0.3초에서 자동 조절한다. 보내기 전에 RNNoise로 잡음을 지운 뒤 VAD가 말소리만 보낸다(Standalone `UNIVOICE_FILTER_RNNOISE4UNITY`, Windows·48 kHz 모노 마이크만 적용, Mac·Linux는 네이티브 파일이 없어 꺼짐). 그보다 먼저 `EchoCanceller`(WebRTC AEC3, `factory_aec.dll`)가 켜진 AudioListener의 출력과 비교해 스피커 울림을 지운다(Windows 전용, 빌드는 `tools/webrtc-aec`). | S15P31E107-131, S15P31E107-230 |
| `VoiceChannelState` | 음성 → 사망 처리·관전 | `Gameplay` 씬에 하나 둔다. 서버가 `MonsterTarget.IsAlive = false`인 플레이어를 사망자 채널에 넣어 모두에게 알린다. 사망자 목소리는 서버가 생존자에게 보내지 않고(UniVoice 태그 `dead`), 사망자끼리는 거리와 층에 상관없이 2D로 들린다. 사망자는 생존자 목소리를 근거리 규칙으로 듣는다. 사망은 되돌리지 않는다. 전화부스는 서버에서 두 사람이 수화기를 들면 `StartCall(caller, receiver)`, 어느 쪽이든 내려놓으면 `EndCall(clientId)`를 부른다. 통화 상대끼리는 거리와 상관없이 전화 음질(300~3400 Hz) 2D로 듣고, 주변 사람에게는 평소처럼 근거리로 들린다. 사망하면 통화가 자동으로 끊기고 사망자와는 연결되지 않는다. | S15P31E107-159, S15P31E107-132 |
| `SoundRoomGraph` | 음성·소음 → 맵 생성·문·괴물 AI | `TempMapGenerator`가 생성된 맵(`GeneratedMap`)에 방 상자와 이어진 통로를 넣는다. `Trace`가 통로를 따라 가는 길(닫힌 문마다 +10 m, 먹먹)과 벽·바닥을 뚫는 직선(층·벽마다 ×0.35, 먹먹) 중 더 잘 들리는 쪽을 고른다. 음성 재생과 `NoiseSettings.CanHear`가 같이 쓴다. 여닫는 문은 상태가 바뀔 때 모든 피어에서 `SoundRoomGraph.Current.SetDoorClosed(문 위치, 닫힘)`을 부른다. | S15P31E107-225 |
| `TelephoneBooth` (전화부스) | 네트워크·기믹 → PDA UI·전화 | `TelephoneSpawner`가 맵 생성기의 전화부스 자리(층마다 1개)에 서버 스폰한다. 상태(`State`: Idle·OffHook·Dialing·Ringing·InCall·Busy)·수화기 든 사람(`Holder`)·층(`Floor`)은 모두에게 동기화된다. E키로 수화기를 들고 내려놓는다. PDA는 수화기를 든 사람 화면에서 `TelephoneBooth.All` 중 대상을 골라 `booth.RequestDial(target)`을 부른다(서버가 들고 있는 사람인지 다시 확인). 벨 30초, 상대가 받으면 `VoiceChannelState.StartCall`, 3.5 m·높이 2 m 밖이면 자동으로 끊긴다. 벨은 2초마다 `NoiseType.PhoneRing`. | S15P31E107-134 |
| `ScanPulse.Fire(origin, forward)`, `ScanPulse.Started`, `ScanPulse.Radius` | 탐사 연출 → PDA 지도·미션·플레이어 입력 | 지도를 열 때 앞으로 퍼지는 스캔 파동(초당 10 m, 최대 40 m, 반각 60°). 파동은 눈을 중심으로 커지는 구다. 바닥에서는 바닥 위 약 8 cm에 떠서 바닥과 나란히 미끄러지는 동그란 점 한 장(파티클, 앞쪽 빽빽·뒤쪽 듬성, 일부는 0.9 m까지 옅게 피어오름)이 앞선이 되고 지나간 자리에 얇은 선 잔상(`Art/Textures/ScanPattern.png`)이 옅게 남는다. 벽·물건 같은 세로면에는 앞선이 동그란 점선으로 찍힌다. 주변 밝기는 바꾸지 않는다. 실행 시 생성되며 렌더러 설정 파일은 바꾸지 않는다. 벽 너머는 그리지 않고 괴물 소음은 내지 않는다. PDA 입력이 생기면 카메라 위치·정면으로 `Fire`를 부르고, 미션 발견 판정은 `Started`·`Radius`로 같은 파동을 따라가며 벽 가림은 판정 쪽에서 막는다. | S15P31E107-235 |
| `PlayerNames`, `PlayerNameTags` | UI → 로비·ESC 메뉴·게임 화면 | 화면에 보이는 플레이어 이름은 `PlayerNames`에서만 만든다(지금은 자리 번호로 "플레이어 N", 스팀 도입 시 여기서 스팀 이름으로 바꾼다). 게임 중 다른 플레이어 머리 위 이름표는 실행 시 생성되며 25 m 안, 벽에 가리지 않을 때만 보이고 20 m부터 흐려진다. 사망자(`VoiceChannelState.IsDead`)는 표시하지 않고, 내가 죽으면 이름표를 모두 숨긴다. | S15P31E107-233 |
| `FirstPersonPlayerController.FindInteractable()`, `HudController.SetInteractionVisible(bool)` | 플레이어·UI → 상호작용 기능 | 모든 상호작용은 E키(`IInteractable`)로 한다. 바라보는 대상이 있으면 게임 씬 HUD의 `InteractionPrompt`가 `[E] 상호작용`을 띄운다. 새 상호작용은 `IInteractable`만 구현하면 안내와 E키가 함께 동작한다. | S15P31E107-134 |
| `FirstPersonPlayerController.InputBlocked`, `PlayerSpawner.TryGetSeat`, 설정 씬 겹쳐 열기 | UI → 플레이어·네트워크·설정 UI | 게임 중 ESC 메뉴(`PauseMenu`, `Gameplay` 씬)가 열려 있는 동안 `InputBlocked = true`로 내 캐릭터의 시점·이동·상호작용을 막는다(중력만 받음). 게임은 멈추지 않는다. 게임 씬의 "플레이어 N"은 서버가 스폰 때 나눠 주는 자리 번호(`TryGetSeat`)를 쓴다. 전체 설정은 `Settings` 씬을 게임 위에 Additive로 열고, `SettingsController`는 게임 위에 열렸으면 뒤로 가기 때 그 씬만 닫고 마이크 테스트 버튼을 숨긴다(음성 채팅 녹음이 끊기지 않게). | S15P31E107-228 |
| 씬 이름 `Gameplay` | 네트워크 → 게임 흐름 | 로비에서 `WorkStartRequested`가 오면 `LobbyRoster`가 서버에서 `NetworkSession.GameSceneName`(`Gameplay`)을 연다. 엘리베이터 대기 흐름(S15P31E107-109)이 생기면 그쪽으로 옮긴다. | S15P31E107-122 |
| `RecoveryItemSpawnPoint`, `BatterySpawnPoint` 오브젝트 | 맵 생성 → 플레이어 | `TempMapGenerator`가 `GeneratedMap/SpawnMarkers` 아래에 아이템 모델을 이 이름으로 둔다. 회복 아이템(캔)은 층마다 1개, 나머지 아이템 자리는 배터리다(합계 최대 8개). 모델은 물리를 끄고 그 자리에 고정되며 외곽선만 붙어 있다. 줍기·사용은 플레이어팀이 이 이름으로 찾아 연결한다. 모델은 `RoomCatalog`의 `Recovery Item`·`Battery Item`이다. | S15P31E107-232 |
| SciFi Warehouse Kit 경로 `Assets/ThirdParty/SciFiWarehouseKit` | 맵 팀 내부 | Git에 올리지 않고 각자 Asset Store에서 임포트해 이 경로로 옮기고 URP 머티리얼로 변환한다. `.gitignore`가 이 폴더를 제외한다. 모델 메시의 Read/Write는 `Editor/ThirdPartyMeshImport`가 임포트 때 자동으로 켠다(꺼져 있으면 NavMesh 굽기 오류로 Error Pause·릴레이 끊김이 생긴다). 임시 방 프리팹과 생성기의 닫힌 문 벽이 이 경로를 참조한다. | S15P31E107-201, S15P31E107-122 |

## 임시 파일

| 경로·설정 | 이유 | 삭제 조건 | 티켓 |
| --- | --- | --- | --- |
| `Assets/_Project/Scripts/Monster/MonsterSandboxNavMesh.cs`, `Scenes/Sandbox/MonsterSandbox.unity` | 맵·플레이어 없이 괴물 AI를 검증하는 2층 테스트 씬과 NavMesh 생성 | 맵 생성이 서버에서 NavMesh를 굽고 실제 게임 씬에서 괴물을 검증할 수 있으면 삭제한다. | S15P31E107-151 |
| `Assets/_Project/Scripts/UI/DamageVignette.cs` | 1번 맞은 동안 화면 가장자리를 붉게 칠하는 임시 표시. 테스트 씬 HUD에만 연결돼 있다. | 최소 HUD(S15P31E107-167)가 피격 표시를 구현하면 삭제한다. | S15P31E107-157 |
| `Scenes/Sandbox/HUDPreview.unity`, `HudController`의 Test Values·`ApplyTestValues`·`Start` 테스트 적용 | 플레이어 데이터 없이 HUD 상태와 한영 표시를 확인 | 실제 데이터 연결과 게임 씬 통합 검증이 끝나면 테스트 필드·메서드·초기 적용을 제거하고 Sandbox 씬의 유지 여부를 정한다. HUD 프리팹과 표시 기능은 유지한다. | S15P31E107-167 |
| `Assets/_Project/Scripts/UI/LobbyRosterView.cs` | 참가자 목록·참가 코드를 IMGUI로 임시 표시 | 계약서 UI(S15P31E107-108)가 목록과 참가 코드를 표시하면 삭제한다. | S15P31E107-105 |
| `Assets/_Project/Scripts/MapGeneration/TempMapGenerator.cs`, `Assets/_Project/Scenes/Sandbox/ProcGenTest.unity` | 절차적 맵 생성 PoC. 스폰 위치는 색깔 도형으로만 표시한다. | 정식 맵 생성기가 `MapGeneration`에 들어오면 삭제한다. | S15P31E107-56 |
| `Assets/_Project/Prefabs/Rooms/` 의 `Warehouse_A`, `MachineRoom_A`, `Corridor_A`, `ControlRoom_A`, `Stairwell_A` | 무료 에셋으로 만든 임시 방. 에셋이 없는 PC에서는 벽·바닥이 빠져 보인다. | 유료 에셋으로 만든 방 프리팹으로 교체되면 삭제한다. | S15P31E107-201 |
| `ScanPulse`의 `TestFireKey`(Tab) | 지도(PDA) 입력이 없어 스캔 연출을 직접 시험하려고 Tab으로 쏜다. | PDA 열기에 `ScanPulse.Fire`를 연결하면 상수와 입력 처리를 지운다. | S15P31E107-235 |
| `Assets/_Project/Scripts/Telephone/PhoneTones.cs`, `Prefabs/Telephone/TelephoneBooth.prefab`의 도형 모양, `Art/Materials/Telephone*.mat` | 사운드·부스 아트가 없어 벨·연결음·통화 중 신호를 코드로 만들고 부스를 도형으로 만들었다. | 전화 사운드(S15P31E107-166)와 부스 모델이 생기면 클립·모델로 바꾸고 삭제한다. | S15P31E107-134 |
| `Assets/_Project/Scripts/Telephone/PhoneTones.cs`, `Prefabs/Telephone/TelephoneBooth.prefab`의 `Body`·`Handset` 도형과 `Lamp`, `Art/Materials/Telephone*.mat` | 사운드·부스 아트가 없어 벨·연결음·통화 중 신호를 코드로 만들고 부스를 도형으로 만들었다. 부스 겉모습은 `Visual`(UK Phone Box 모델)로 바꿨고 `Body`·`Handset`은 렌더러를 끄고 충돌체로만 남겼다(S15P31E107-232). | 전화 사운드(S15P31E107-166)와 수화기·램프 모델이 생기면 클립·모델로 바꾸고 삭제한다. | S15P31E107-134 |
