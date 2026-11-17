# 트레일러 촬영

스팀용 공식 트레일러를 실제 게임 화면으로 찍는 환경이다. 촬영 씬과 컷은 develop에 같이 두어, 게임 요소가 바뀌면 같은 카메라 동선으로 다시 녹화만 한다. Jira S15P31E107-551.

## 실행

1. `Assets/_Project/Trailer/Trailer.unity`를 열고 Play한다.
2. `TrailerLauncher`가 Bootstrap → 로컬 호스트 → Gameplay를 연다. 시작화면을 거치는 동안 심약자 경고문·로그인 창은 숨긴다. 맵은 인스펙터 `Seed`(기본 1)로 매번 같게 생성된다.
3. 맵이 생기면 HUD·안내 방송 자막·FPS 표시를 숨기고 `Shots` 목록의 컷을 순서대로 재생한다. 마지막 컷은 끝 장면에 멈춘다.
4. 나올 컷은 Hierarchy에서 `TrailerLauncher` 아래 컷 오브젝트를 켜고 끄는 것으로 고른다. 켜 둔 컷만 위에서부터 순서대로 재생된다.
5. 02 로고 글리치는 `Shot02_Logo`를 켜고 Play한다(켜면 이것만 나온다). 게임 대신 시작화면을 열고, 약 3초 검은 화면 뒤 실제 시작화면 로고 연출(`FrontendBrandIntro`, 3초)이 나온 다음 메뉴가 보인다. 편집에서 로고 구간만 잘라 쓴다.

컷은 하나씩 따로 녹화해 편집 프로그램에서 콘티 순서대로 붙인다. Gameplay 컷은 모두 이 씬 하나에 두고, Lobby에서 찍는 03만 별도 씬 `Trailer/Trailer03_Contract.unity`(Play만 하면 됨)로 만든다.

녹화: `Window > General > Recorder > Recorder Window` → Movie, 1920×1080, 60fps → Start Recording 후 Play.

전체 녹화: `Factory Escape > Trailer > Record All Shots`. 모든 컷(03 계약서 포함)을 하나씩 켜고 Play를 새로 시작해 컷이 시작되는 순간부터 끝까지 찍는다. 결과는 프로젝트 폴더 `Recordings/Trailer/컷이름.mp4`(1920×1080, 60fps, H.264, 게임 소리 AAC, Git 제외). 녹화 중에는 Game 창 음소거를 풀고(끝나면 원래대로) 내 마이크 음량을 0으로 눌러 음성 채팅 소리가 섞이지 않는다. 끝나면 원래 켜 두었던 컷만 다시 켠다. 중간에 멈추려면 `Stop Recording All Shots`. 녹화 중에는 에디터 창을 앞에 두고 건드리지 않는다(뒤에 있으면 다음 컷 Play가 늦게 시작하고 fps가 크게 떨어진다). 에디터는 60fps가 안 나와서 녹화기가 게임 시간을 늦춰 60fps 영상을 만든다. 그래서 실제 시간(unscaledTime)으로 움직이는 연출은 영상에서 빨라진다. 사망 점프스케어는 녹화기가 게임 시간에 맞춰 늦추고, 계약서 컷은 게임 시간을 쓴다. 로비 서류철·결과 화면 같은 UI 애니메이션은 그대로라 조금 빠를 수 있다. 컷마다 Console에 `영상 n초, 실제 m초`가 찍힌다.

## 트레일러 패널

`Factory Escape > Trailer > Trailer Panel` 창에서 컷 고르기, 팀원 기록·본 촬영 전환, Play·정지, Play 중 카메라 자리·줌 저장을 버튼으로 한다. 아래 수동 방법과 같은 필드를 바꾼다.

## 컷 고르기와 카메라 맞추기 (수동)

Trailer 씬 하나에 모든 컷이 `TrailerLauncher` 아래에 꺼진 채로 있다. 맵은 Play 중에만 생기므로 카메라도 Play 중에 맞춘다.

1. Hierarchy에서 `TrailerLauncher` 아래 컷 오브젝트를 켜고 끈다. 켜 둔 컷만 위에서부터 순서대로 나온다. `Shot02_Logo`를 켜면 게임 대신 시작화면 로고만 나온다.
2. Play한다. 컷이 시작되면 Scene 뷰에서 원하는 시점으로 이동한다.
3. Hierarchy(DontDestroyOnLoad 아래 `TrailerLauncher`)에서 그 컷의 `VirtualCamera`를 고르고 Ctrl+Shift+F(Align With View)로 Scene 뷰 시점에 맞춘다. 화각은 `CinemachineCamera` → Lens → Field Of View.
4. `Factory Escape > Trailer > Keep Selected Camera`(Ctrl+Alt+K)를 누른다.
5. Play를 끄면 그 자리·방향·화각이 씬에 적용된다. 씬을 저장한다.

Play 중에 바꾼 다른 값은 Play를 끄면 사라진다. 한 번에 카메라 하나만 기억한다.

## 직접 플레이 컷과 고스트

유리미로처럼 직접 조작하는 컷은 `TrailerPlayer`가 내 캐릭터를 시작 자리로 옮기고 몸을 보이게 해 컷 카메라가 3인칭으로 찍는다. 팀원은 직접 플레이한 움직임을 기록(테이크)해 고스트로 재생한다.

1. 팀원 기록: 컷의 `TrailerPlayer` → `Record Take`에 `Takes/GlassMaze_GhostA`를 넣고 Play. `Record Start` 자리(관찰 복도)에서 시작하니 팀원 역할로 움직이고 Play를 끈다. 콘솔에 기록 길이가 나온다.
2. 다음 팀원: `Record Take`를 `GlassMaze_GhostB`로 바꿔 반복한다. 이미 기록한 고스트가 같이 움직여 타이밍을 맞출 수 있다.
3. 본 촬영: `Record Take`를 비우고 Recorder를 켠 뒤 Play. `Start` 자리(미로 입구)에서 시작하고 고스트가 컷 시작과 함께 움직인다.

직접 플레이하는 동안은 진짜 괴물 AI를 꺼 둔다(`Hide Monster`). 켜 두면 괴물이 캐릭터를 잡아 판이 끝나고 로비로 돌아간다. 고스트는 위치·방향·애니메이션만 따라 한다. 미션·문·알람은 본 촬영의 내 캐릭터에만 반응한다. 시작 자리는 컷 아래 `PlayerStart`·`RecordStart`를 옮겨 바꾼다.

Trailer 씬은 빌드 목록에 넣지 않는다. 트레일러 호스트는 루프백의 빈 포트로 열어, 다른 에디터(워크트리 등)가 Play 중이어도 포트 7777 충돌 없이 같이 돌린다. 시드 고정은 `MapSeedSync.SeedOverride`(0이면 평소처럼 무작위)를 쓴다.

## 구조

- `TrailerLogoShot`: 02 로고 컷 표시. 켜 두면 게임 대신 시작화면 로고 연출만 띄운다.
- `TrailerTopLight`: 컷이 켜진 동안 내 캐릭터와 고스트 팀원 머리 위에 아래로만 비추는 조명을 붙여 어둠 속에서도 보이게 한다.
- 컷 화면 보정: 컷 아래 `Look` Volume(`Shot08_GlassMaze_Look.asset`, 노출 +0.35·대비 30·약한 Bloom). 컷 카메라의 Post Processing을 켜야 적용된다.
- `TrailerMissionShot`: 미션 하나를 3인칭으로 직접 깨는 컷(`Mission_Valve`·`Mission_SecurityCode`·`Mission_Generator`·`Mission_TelephoneBattery`). 미션 배치가 끝나면 앞에 설 바닥이 있고 벽에 가리지 않는 그 종류의 미션을 찾고, 없으면 트레일러에서만 빈 미션 자리에 하나 놓는다. 캐릭터를 미션 정면에 세우고, 카메라는 캐릭터 뒤 대각선 위(왼쪽·오른쪽 중 트인 쪽 자동)에서 장치를 본다. 벽에 막히면 카메라를 당기고, 장치를 위에서 비추는 조명을 켠다. 보안 코드는 이번 판 코드를 한 자리씩 누르고 입력, 밸브는 목표 압력까지 돌리고 확정해 실제 미션 입력으로 완료까지 보여 준다(밸브 처음 압력은 목표보다 18 낮게 맞춤). `Code`를 적으면 이번 판 코드 대신 그 숫자를 쳐서 틀린 코드의 오류 표시·경보를 보여 준다(`Shot_KeypadWrongCode`: 4827을 1초 간격, 키패드 클로즈업 9.5초). 소개 영상 콘티 6-C의 키패드 입력 인서트 컷이다. 발전기·전화 배터리는 부품·배터리가 있어야 해 서 있는 모습만 나온다. 미션 컷은 각 3.5초(`TrailerShot` `Seconds`). 수리·배전반은 최소 2명이라 혼자 여는 트레일러 판에는 생기지 않는다.
- `TrailerMazeWalk`: 이번 판 유리미로 초록 길을 읽어 걷기 테이크를 만들어 같은 오브젝트의 고스트로 재생한다(`Shot08_GlassMaze/MazeWalker`). 길은 판마다 바뀐다.
- `TrailerMazePathView`: 유리미로 초록 길을 컷 카메라에도 보이게 한다(게임은 관찰 복도 카메라만 봄).
- `TrailerShot`: 컷 하나. 카메라(`CinemachineBrain`)·가상 카메라·소품·`PlayableDirector`를 묶고 꺼진 채로 둔다. `Start On Entry Door`면 시작 엘리베이터 문이 열리는 순간 재생한다. `Hide Entry Eyes`면 입장 연출의 눈 뜨기 화면을 숨긴다. `Seconds`가 0보다 크면 Timeline 길이 대신 그 시간만 보여 주고 다음 컷으로 넘어간다. `Seed`가 0이 아니면 런처 시드 대신 그 시드 맵(예: 백룸 4)에서 찍는다. 맵은 한 번만 만들어지므로 시드가 다른 컷은 혼자 켜서 찍는다.
- `TrailerPdaWalk`: 1인칭으로 PDA 지도를 들고 걷는 컷. 컷 카메라 없이 내 플레이어 카메라 화면을 쓴다. 내 캐릭터를 `Path` 첫 점에 세우고 PDA를 연 뒤(`PdaController.Open`), 게임 입력을 막고(`InputBlocked`) 점을 차례로 따라 걷게 한다. 시작 엘리베이터 문이 닫혀 있으면 PDA를 든 채 열릴 때까지 기다린다. 컷이 꺼지면 PDA를 닫고 입력을 돌려준다. PDA 지도는 탐사한 곳만 그리므로 걸으면서 채워진다.
- `TrailerMonster`: 정해진 시각(`Appear At`)에 나타나 바라보는 방향으로 `Move Speed`·`Move Distance`만큼 다가온 뒤 `Idle State`로 서고, `Attack At`에 `Attack State`(처형) 모션을 한다. `Hide At`에 사라진다. 게임 괴물 프리팹(`Monster.prefab`, `Variants/Monster_*.prefab`, 상태 `Locomotion`·`SpecialAttack`)을 받고, 컨트롤러·`Albedo`를 따로 줄 수도 있다. 손전등 세기 보정(`FlashlightModel`이 처음 닿는 곳까지 거리로 세기를 키움)이 게임과 같도록 몸통 충돌체를 둔다. 없으면 가까이 와도 하얗게 탄다.
- `TrailerJumpscareMontage`: (죽인 괴물 복사본은 전용 사망 연출 `IJumpscareShot`을 남기고, 컬링을 끄고 자세를 잡아 둔다. 컬링이 켜져 있으면 뼈가 T자 자세로 남아 장면 첫 프레임에 번쩍 보인다.) 괴물별 게임 사망 점프스케어(`DeathJumpscarePresenter`, 프로필 `Data/Player/DeathJumpscare`)를 `Start At`부터 차례로 잇는다. 각 장면은 덮치는 순간(프로필 PreRush + Rush) 뒤 `Tail Seconds`만큼 보여 주고 넘어가며 마지막 장면만 끝까지 재생한다. 매 장면 그 괴물(`Monster`)을 카메라 정면 `Distance`(기본 1.6m) 아래 바닥에 순간이동시켜 그 괴물이 죽인 것처럼 시작한다. 점프스케어는 시작하는 순간에만 자리·자세를 읽어서 세워 둔 괴물은 같은 프레임에 지운다. 시점은 컷 카메라에 고정한다(게임 점프스케어의 시점 돌리기·흔들림·줌은 장면을 끊어 이으면 매번 튀므로 덮어쓴다).
- `TrailerCabinetOpen`: 이 오브젝트 1.5m 안의 실제 캐비닛(`HidingCabinet`)을 `Open At`에 괴물이 연 것처럼(`OpenByMonster`) 연다. 캐비닛은 서버 스폰이라 컷이 켜질 때 찾고, 다른 시드에서는 자리가 달라 경고만 남긴다.
- `TrailerBlink`: 컷 손전등(비우면 손전등 없는 컷)을 `Flashlight Off` 구간(x~y초)마다 끄고, `Blackout At`부터 검은 화면(`Blackout`)을 덮는다. 점프스케어 Canvas가 그 위라, 점프스케어 시작에 맞추면 끝나고 걷힐 때 검은 화면이 남는다. 암전 동안 손전등도 끈다(게임도 죽으면 꺼지고, 켜 두면 코앞 괴물이 하얗게 탄다).
- `TrailerEscape`: 1인칭 탈출 컷. 컷 카메라 없이 내 플레이어 카메라 화면을 쓴다. 입장 연출이 시작되면 남은 대기·흔들림 시간을 0으로 줄여 바로 끝내고, 시작 엘리베이터 문을 소리 없이 바로 연 뒤 배치된 미션을 탈출 목표만큼 실제 완료 경로(`Mission.Complete`, 조작자는 나)로 끝낸다. 그래서 처음부터 탈출이 열려 문이 열린 장면으로 시작하고, 게임의 "탈출 문이 열렸습니다" 안내가 위에 뜬다. 입장 연출의 운행 시작음·도착음은 컷 처음 1.5초 안에 짧게 난다. 내 캐릭터를 `Path` 첫 점(엘리베이터 밖)에 세우고 입력을 막은 뒤 `Run Delay` 뒤 `Path`를 따라 엘리베이터 안으로 달려 들어가(`Speed`) `Face Yaw` 쪽으로 돌아서 닫기 버튼과 같은 출발 요청(`ElevatorSync.RequestDeparture`)을 보낸다. 그 뒤는 게임 그대로 문이 닫히고 출발해 탈출 결과 화면이 뜬다. 트레일러 호스트는 로그인하지 않아 이름이 "플레이어 1"이므로 `Nickname`을 채우면 출발 직전 서버 자리 목록의 내 닉네임을 바꾼다. `Teammates`(닉네임·결과·미션 수·생존 초·추격 횟수, 사망이면 피격 2번)는 결과 화면이 열린 프레임에 내 아래 줄로 덧붙여 다시 그린다. 칭호(`RoundTitles`, 기록 1위에게 주고 줄마다 첫 칭호만 보임)도 이 목록으로 다시 고르므로 숫자로 누가 무슨 칭호를 받을지 정한다. 화면에만 그리는 줄이라 서버 기록·랭킹 전송은 없다. 호스트에서만 된다.
- `TrailerContract`: 03 계약서 컷(`Trailer03_Contract.unity`). Gameplay 촬영 씬(`TrailerLauncher`)과 따로 돈다. Bootstrap → 로컬 호스트 → 실제 Lobby를 열고, 호스트 로스터에만 가짜 팀원 줄을 넣어 계약서·작업자 목록·교신 기록에 이름이 뜨게 한다(접속·서버 기록 없음). `Signers`의 0번이 나(게스트 이름을 이번 실행에만 바꿈, 저장값 그대로), 나머지가 팀원이고 `Stamp At`에 도장이 찍힌다. `Depart At`에 실제 출발 연출(`LobbyDossier.Depart`)을 부르되 게임 씬은 열지 않고, 서류철이 3초 뒤 제자리로 돌아오지 않게 내려간 채로 멈춘다. 0이면 도장까지만 찍는다.
- 괴물 능력 컷(`Shot_Ability1~5`): 괴물마다 게임 고유 능력을 `TrailerMonster`와 아래 능력 스크립트로 재현한다. 진짜 괴물 AI는 무작위라 타이밍을 맞출 수 없어 쓰지 않는다. `TrailerMonster`의 `Rush At`·`Rush Speed`를 주면 다가와 선 뒤 그 시각부터 뛰어온다(멈칫 뒤 돌진).
- `TrailerLightsOut`(오피스녀): 지나간 등 뒤 조명을 게임 `OfficeGirlLightsOut`과 같은 기준(같은 층, 10m, 등 뒤, 엘리베이터 제외)으로 끄고 하이힐 발소리(`OfficeGirl_HeelStep`)를 낸다. 게임의 30초 주기 대신 컷 내내 켜져 있고 컷이 꺼지면 조명을 되돌린다.
- `TrailerNeckLunge`(LongNeck): 게임 `MonsterNeckLunge`를 복사본에 꺼진 채 남겨(그 스크립트가 요구하는 괴물 AI·NavMeshAgent도 꺼 둠) 머리 떼기·목 늘이기는 게임 코드가 하고, 트레일러는 대상·시작 시각만 넣고 LateUpdate를 대신 부른다. 비공개 이름(`_target`·`_aim`·`_startedAt`·`LateUpdate`)을 쓰므로 게임 쪽 이름이 바뀌면 컷 시작 때 오류로 알린다. `Target`은 카메라 아래 바닥 점이다.
- `TrailerTwinSplit`(TwistedHead): `Split At`에 본체가 0.8배로 작아지고 오른쪽 1.2m에 쌍둥이(`Monster_TwistedHeadTwin`)가 게임 효과(`TwistedHeadSplitEffect`)·비명과 함께 나타나 `Twin Turn`만큼 돌아 걸어간다.
- `TrailerEyeContact`(BigEyes): `Contact At`에 게임 눈맞춤과 같은 시간(0.67초)·각도로 고개를 카메라 쪽으로 꺾는다. 그 뒤 추격은 `Rush At`.
- `TrailerVisual.Copy`: `keepScript`를 주면 그 게임 스크립트와 RequireComponent로 요구되는 컴포넌트를 지우지 않고 꺼 둔다.
- `TrailerBarrel`: 드럼통 숨기 컷용. 이 자리에 게임 드럼통(`HidingBarrel.prefab`) 모습을 두고 사람이 든 것처럼 뚜껑을 0.24m 띄워 닫는다. 컷이 켜진 동안 게임과 같은 엿보기 띠(가운데 35%만 보임)를 덮는다. 맵의 진짜 드럼통은 어두운 2·3층 구석에만 있어 밝은 1층 복도에 따로 둔다.
- `TrailerFigure`: 실제 `Monster.prefab`을 복사해 AI·네트워크·충돌을 뗀 연출용 괴물. Timeline 활성화 트랙으로 켜고 끈다. `Crawl`을 켜면 켜지는 순간 처음 자리에서 게임의 Creepy Crawl 애니메이션으로 바라보는 방향을 따라 `Crawl Speed`만큼 기어온다(게임의 불규칙한 박자·고개 꺾기는 없음). `Run`을 켜면 Locomotion `Speed`로 뛰는 모습이 되어 `Run Speed`(기본 5m/s)로 바라보는 방향을 따라 뛰어온다.
- `TrailerFlashlight`: 실제 `Flashlight.prefab`(`FlashlightModel`)을 카메라에 들려 켜고 끈다. `Brightness`로 게임 세기에 배율을 곱한다(괴물이 코앞까지 오는 컷에서 하얗게 타지 않게). 거리 밖 어둠 처리도 게임과 같다.
- `TrailerPlayer`: 직접 플레이 컷. 내 캐릭터를 `Start`로 옮기고 몸을 보이게 하며 컷 카메라가 캐릭터를 바라보게 한다. `Record Take`가 있으면 `Record Start`에서 시작해 그 테이크에 기록한다.
- `TrailerRun`: `Path` 지점들을 차례로 지나며 질주(게임 질주 5m/s, Run 애니메이션)하는 테이크를 만들어 같은 오브젝트의 고스트로 재생한다.
- `TrailerDance`: 이 오브젝트 자리·방향에 서서 게임 감정 표현(`Emote` 레이어, 기본 `Dance`)을 끝나면 다시 반복한다. `Start Offset`으로 박자를 엇갈린다. 모습은 고스트와 같은 내 플레이어 모델 복사본이다.
- `TrailerHidePlayer`: 컷이 켜진 동안 내 캐릭터 모델을 통째로 숨긴다. 1인칭에서도 1인칭 전용 신발은 켜져 있어, 내 캐릭터가 화면 안(시작 엘리베이터)에 있을 때 떠 있는 신발이 보이는 것을 막는다.
- `TrailerHideMonster`: 컷이 켜지면 진짜 괴물 AI를 치운다. 연출용 괴물만 나오는 컷에 붙인다.
- `TrailerGhost`·`TrailerGhostTake`: 기록한 테이크(`Takes/*.asset`)를 내 플레이어 모델 복사본으로 재생한다.
- `TrailerCameraKeeper`(에디터): Play 중 맞춘 카메라 자리를 Play 뒤 씬에 적용한다.
- 컷 Timeline은 `Assets/_Project/Trailer/ShotNN_이름.playable`.

## 컷 진행 상황

콘티 전체(13컷, 1:18)는 S15P31E107-551 Jira 설명과 콘티 페이지를 따른다.

| 컷 | 상태 | 메모 |
| --- | --- | --- |
| 01 암흑 복도 | 완료 | 시드 1, 1층 복도 카메라 (33, 1.55, 31.8) +Z, 괴물 문간 (33, 0, 47.3). 5.3초. 1.2~2.7초 손전등에 서 있는 괴물, 2.7~4.2초 암흑. 손전등이 꺼지는 2.7초부터 `CrawlFigure`가 4.5m/s(게임 1단계 추격 4.6m/s 수준)로 기어오고, 4.2초 다시 켜면 약 9m 앞, 컷 끝에 약 4m 앞까지 온다 |
| 02 로고 글리치 | 완료 | `Shot02_Logo`를 켜서 실제 시작화면 로고 연출을 찍는다. 시작화면 코드는 건드리지 않고 트레일러 쪽에서만 경고문·로그인 창을 숨긴다 |
| 03 계약서 | 진행 중 | 별도 씬 `Trailer03_Contract.unity`를 열고 Play. 4명(NightShift·MoonWalker·LastCall·NoSignal)이 계약서에 올라 있고 1.2·1.9·2.5·3.0초에 READY 도장이 차례로 찍힌 뒤 4.2초에 작업 시작 출발 연출(서류철이 내려감)로 끝나 엘리베이터 문 화면에 멈춘다. 게임 씬으로는 넘어가지 않는다. 참가 코드 칸은 Relay 없이 여는 호스트라 비어 있다 |
| 04·05 엘리베이터 | 제외 | 흐름을 01 → 02 로고 → 게임 화면으로 바꾸며 뺐다 |
| 08 유리미로 | 진행 중 | `Shot08_GlassMaze`. 미로 시드 1 위치 x 39~48, z 59~75. 카메라는 관찰 복도 북쪽 끝 유리 너머. 본인 직접 플레이 + 고스트 팀원 2명(GhostA·B) |
| 키패드 오입력(콘티 6-C 인서트) | 완료 | `Shot_KeypadWrongCode`. 시드 1에서 보안 코드 미션을 찾아 캐릭터를 앞에 세우고 4, 8, 2, 7, 입력을 1초 간격으로 눌러 표시창에 4827이 찍힌 뒤 ERROR·경보가 난다. 카메라는 캐릭터 왼쪽 어깨 너머(뒤 0.8, 옆 1.25, 높이 1.95, 화각 35)에서 표시창(높이 1.4)을 본다. 9.5초. AI 생성 영상의 키패드 부분을 이 컷으로 바꾼다 |
| 10 추격 | 진행 중 | `Shot10_Chase`. 1층 복도(x 33) 왼쪽 위 구석 고정 카메라 (31.4, 2.7, 31.3). 사람(고스트, z 46→21 질주 5m/s, 컷 5초 내내 달림)과 5m 뒤 괴물(`ChaseFigure` z 51, 6.3m/s로 좁혀 카메라 아래를 지날 즈음 약 1m)이 카메라 쪽으로 지나간다. 5초. 머리 위 조명(`TrailerTopLight`)이 괴물도 따라간다 |
| 춤(복도) | 완료 | `Shot_Dance`. 1층 복도 z 38에 4명이 살짝 둥글게 서서 같은 `Dance`. 카메라 (33, 1.15, 33.6) 정면 낮게, 왼쪽 위 따뜻한 보조 조명(`FillLight`). 6초 |
| 춤(엘리베이터) | 완료 | `Shot_ElevatorDance`. 시작 엘리베이터(방 x 30~36, z 24~30) 가운데 (33, 27) 반지름 0.9m 원으로 서로 마주 보고 각자 다른 춤(Dance·Capoeira·Spin·Cheer). 카메라는 Dancer1 뒤 왼쪽 높이 2.6m (31.91, 2.6, 24.54)에서 원 가운데 (33, 0.9, 26.8)를 약 34도로 내려다본다(천장 3.6m). 6초 |
| 쉿댄스(백룸) | 완료 | `Shot_ShushDance`. 컷 시드 4(백룸 맵, 백룸은 판마다 10% 확률이라 4·10·36·42 등에서 나온다). 넓게 트인 (25.5, 73.6)에 0.9m 간격 한 줄, 모두 카메라 쪽(yaw 180)을 보고 같은 박자로 Shush 춤(칼군무). 카메라 정면 (25.5, 1.6, 70.4)에서 (25.5, 1.0, 73.6)을 본다. 백룸은 그림자 없이 밝아서 TopLight·보조 조명을 빼야 하얗게 뜨지 않는다. 대신 그림자가 없어 바닥에 떠 보이므로, 머리 위에서 곧장 내리비추는 그림자 스폿(ShadowLight: (25.5, 3.4, 73.2), 각도 120, 범위 6, 세기 4, Soft 그림자)으로 발밑에 그림자를 깐다. 조명이 뒤에 있으면 긴 그림자가 카메라 쪽으로 늘어진다. 6초 |
| 캐비닛 숨기 | 진행 중 | `Shot_Cabinet`(몽타주 앞). 시드 1, 2층 캐비닛 (31.8, 9, 53.4) 안 1인칭 (31.8, 10.5, 53.25) -Z, 손전등 없음. 9.2초. 1초 LongNeck이 4m 앞(z 48)에서 걸어와 문 앞(z 51.9)에 서서 노려보고, 6초 문 열기 모션, 6.1초 실제 캐비닛이 괴물이 연 것처럼 열림(`TrailerCabinetOpen`), 6.6초 LongNeck 점프스케어 후 암전. 칸살 틈으로 보이도록 복도 안쪽 조명(`CorridorLight`)으로 뒤를 밝히고 문 위에서 괴물만 비추는 조명(`MonsterFill`)을 둔다 |
| 괴물 팟팟·처형 몽타주 | 진행 중 | `Shot_Approach`. 시드 1, 01과 같은 1층 복도 1인칭 손전등 (33, 1.55, 31.8) +Z, 손전등 세기 0.5배. 10.1초. 1초 빈 복도 뒤 게임 괴물 → TwistedHead → LongNeck → BigEyes → FacilityStalker → SpiderCrab → OfficeGirl이 한 마리씩 끊어 바뀌며(0.5초에서 0.09초로 고르게 빨라짐) 8.2m에서 3m까지 가까워진다. 2.7초부터 같은 순서로 게임 사망 점프스케어를 덮치는 순간 직후에 끊어 잇고(`TrailerJumpscareMontage`), 마지막 OfficeGirl만 끝까지 재생한 뒤 암전. 목이 늘어나는 LongNeck(여유 0.5초)과 늦게 덮치는 FacilityStalker(0.3초)는 얼굴이 화면에 들어올 때까지 장면을 늘였다. BigEyes는 괴물에 붙은 전용 사망 연출(`BigEyesDeathMouth`)을 남겨야 새 얼굴 구도가 나온다. 점프스케어는 실제 시간(unscaled)으로 돌아 녹화 프레임이 밀리면 영상에서 빨라질 수 있다 |
| PDA 보며 이동 | 진행 중 | `Shot_PdaWalk`. 시드 1. 시작 엘리베이터 (33, 27.5)에서 PDA를 들고, 문이 열리면 북쪽 복도로 (33, 46.3)까지 걷는다(문 앞, 그 너머 방 문은 닫혀 있어 막힌다). 걸음 2.6m/s. 1인칭은 어두워서 TrailerTopLight로 머리 위를 비춘다. 지도는 처음에 비어 있고 지나간 복도만 채워진다. 9초 |
| 탈출 | 진행 중 | `Shot_Escape`(마지막 컷). 시드 1, 1인칭 손전등. 1층 복도 (33, 40)에서 문이 열린 엘리베이터를 보고, 안에서 팀원 하나(`Dancer`, (34, 25.6) 북쪽 보고 `Dance`)가 춤춘다. 1초 뒤 (33, 31) 문을 지나 (33, 26.5)까지 4.5m/s로 달려 들어가 북쪽(문)으로 돌아서고 출발한다. 결과 화면: NightShift(나, 이달의 우수사원)·MoonWalker(미션 0·생존 600초, 월급 루팡) 탈출, LastCall(추격 5, 최애의 아이) 낙오, NoSignal(피격 2, 걸어 다니는 샌드백) 사망. 탈출 시간은 씬을 연 뒤 시간이라 약 8초로 나온다. `Seconds` 40 |
| 드럼통 숨기 | 진행 중 | `Shot_BarrelHide`(캐비닛 컷 뒤). 시점은 게임과 같다: 눈은 통 테두리 높이(`PeekLook`), 화각 60, 고개 3도 숙임(게임 한계 8도 안), 엿보기 띠 35%. 그래서 테두리 아래는 가려져 가까울수록 머리만 보인다. 시드 1, 1층 복도 동쪽 벽 (34.4, 39)에 드럼통, 북북서(yaw 340)를 본다. 오피스녀가 z50에서 1.5m/s로 걸어와(멀리서는 전신) 6m 앞 (31.4, 44.8)에 6.5초까지 멈춰 서 있다가(가슴 위만 보임) 통 앞을 스쳐 지나간다(머리카락만 테두리 위로). 하이힐 발소리가 나고 지나간 자리 맵 조명이 꺼진다(`TrailerLightsOut`). 11.5초. 컷 조명(`CorridorLight`·`FarLight`, 오피스녀만 비추는 `MonsterFill` 스포트)은 맵 조명이 아니라 꺼지지 않는다 |
| 괴물 능력 몽타주 | 진행 중 | 시드 1, 모두 01과 같은 1층 복도 1인칭 (33, 1.55, 31.8) +Z. `Shot_Ability1_OfficeGirl`(7초, 손전등 없음): z56에서 2m/s로 걸어오며 지나간 벽등(z51·z45)이 꺼진다. 복도가 원래 어두워 효과가 은은하다. `Shot_Ability2_LongNeck`(3.2초): z38에서 1.5m 걸어와 1.8초에 목을 뻗어 머리가 카메라 코앞까지 오고 2.75초 암전. `Shot_Ability3_TwistedHead`(5초): z40에서 2m 걸어와 2초에 갈라지고 쌍둥이가 돌아서 멀어진다. 게임 번개 효과가 이 조명에서는 어두운 선으로만 보인다. `Shot_Ability4_BigEyes`(3초): z35.8(4m)에 서서 1.2초 눈맞춤, 1.9초 6m/s 돌진, 2.55초 암전. `Shot_Ability5_FacilityStalker`(5.6초): z45에서 1.5m/s로 4m 미행하다 멈칫, 3.8초 6m/s 돌진, 5.2초 암전 |
| 06~13 | 미작업 | 06·07·09·11은 실제 4인 플레이 녹화 |

## 다음 작업

- 추격은 진짜 괴물 AI 대신 연출용 괴물(`TrailerFigure` `Run`)과 고스트로 찍어 괴물 코드를 건드리지 않는다. 11·12(등장·탈출)도 같은 방식으로 만들 수 있다.
- 유리미로 외 미션은 판마다 위치·종류가 무작위라, 직접 플레이 컷을 만들려면 트레일러에서만 미션 배치를 고정하는 장치가 필요하다.
- 처형 장면은 후반 클라이맥스에 둔다. 01은 덮치기 직전 암전으로 끊는다.
- 영상 녹화로 실제 움직임을 아직 확인하지 않았다.
