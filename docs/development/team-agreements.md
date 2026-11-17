# 팀 합의 기록

## 발표용 빌드 설정 (S15P31E107-620)

- 괴물은 판 시작(씬 로드 완료) 15초 뒤에 스폰한다(`MonsterSpawner._spawnDelaySeconds`). 시작 엘리베이터 문이 열리는 데 약 6초가 걸려, 문이 열린 뒤 약 9초다. 판 시작 직후 `MonsterBrain`이 없을 수 있으므로, 괴물을 찾는 새 코드는 찾을 때까지 다시 찾는다(`RoundStats.FindMonster`처럼).
- 모든 미션이 1단계부터 나오고, 모든 단계가 최대 10개 배치·탈출 목표 4개다(`MissionSettings.asset`). 괴물 강화 단계는 그대로 판마다 오른다.
- 괴물 비율표(`MonsterRoster.asset`)에서 작업자 괴물(`Monster.prefab`)은 0, 나머지 6종은 같은 비율이다. 기본 괴물(`MonsterSpawner._monsterPrefab`)은 비율표가 없을 때만 쓴다.
- `Gameplay` 맵은 공장(`RoomCatalog_Horror`)만 나온다(오피스 테마 가중치 0). 공장의 백룸·안개·정전 확률은 0이다.
- 아이템 수는 10×10칸 층 기준 12개(전 9개)다(`TempMapGenerator.ItemsPerBaseArea`). 맵의 아이템 자리 수가 상한이다.

## 외부 관전자 4+1 (S15P31E107-617)

- 작업자 `NetworkSession.MaxPlayers`(4)명과 별도로 외부 관전자 1명(`SpectatorSlot.Capacity`)을 받는다. 세션(Lobby·Relay) 정원은 `MaxPlayers + 1`이다.
- 입장 역할: 방 목록의 JOIN GAME(작업자)·SPECTATE(관전자)로 고른 역할을 NGO 접속 승인 데이터로 보낸다(`SpectatorAdmission`, `Bootstrap`이 `ConnectionApproval`을 켠다). 서버가 승인 때 역할 값·정원·게임 진행을 다시 확인해 거부하면 이유 키(`joinReject*`)가 `DisconnectReason`으로 가고 시작화면에 표시된다. 자리가 찼다고 다른 역할로 바꿔 넣지 않는다. 방 목록 인원은 세션 공개 속성 `spectators`(방장이 갱신)로 "플레이어 n/4 · 관전자 n/1"을 나눠 보인다. 참가 코드 입장은 작업자다.
- 로비에서도 역할을 바꿀 수 있다(`LobbyRoster.SetSpectatorRpc`, 로비 왼쪽 위 "관전하기"·"플레이어로 돌아가기", 서버가 정원 재확인). 방장은 관전자가 될 수 없다. `LobbyMember.Spectator`가 true인 사람은 `Seat`가 `SpectatorSlot.NoSeat`(-1)이고, 서명·`AllSigned`(작업자만, 작업자 0명이면 시작 불가)·작업자 수 표시에서 빠진다.
- 게임 씬에서는 `PlayerSpawner`가 관전자 클라이언트 ID를 동기화하고 캐릭터를 만들지 않는다. 어디서든 관전자 여부는 `SpectatorSlot.IsSpectator(clientId)`/`IsLocalSpectator`로 묻는다. 접속 수(`ConnectedClients`)로 작업자 수를 세는 새 코드는 관전자를 빼야 한다(예: `MissionDirector`의 `MinPlayers` 인원).
- 게임 중 관전자 입장은 서버가 거부한다(`joinRejectGameStarted`). 게임 중 작업자로 들어온 사람은 기존처럼 늦은 참가 사망자가 되고, 접속 중인 작업자가 이미 정원이면 서버가 내보낸다. 관전자가 나가도 작업자 수와 게임 진행은 그대로다. 관전자 역할은 다음 판·로비 복귀까지 유지된다.
- 음성: 서버 `ProximityVoice.ApplyChannel`이 관전자에게 생존자·사망자 음성을 모두 보내고(`receivesAll`), 관전자가 보낸 음성은 아무에게도 중계하지 않는다(`deafenAll`). 관전자 화면은 녹음·송신(`InputEnabled`)을 끈다. 게임 중 관전자는 관전 카메라 아래 바닥(`SpectatorObserver.HearingPosition`)에 선 생존자처럼 같은 거리·층·벽 감쇠로 듣고(`ProximityVoiceOutput`, 괴물 흉내 `MonsterVoiceMimic`도 같다), 사망자 채널은 듣지 않는다. 3D 효과음은 관전 카메라의 AudioListener가, 안내 방송(Narrator)은 2D로 그대로 듣는다. 전화부스 방송은 서버가 관전자에게도 프레임을 보내고, 관전자 화면이 `HearingPosition`의 층으로 기존 방송 층 규칙을 판정한다.
- 관전 카메라(`SpectatorObserver`)·화면(`SpectatorObserverHud`)은 관전자 화면에만 게임 씬 오브젝트로 생기며, 작업자 HUD·PDA는 끈다. 플레이어·괴물은 읽기만 하고, 보이는 모습만 관전 중 잠깐 바꾼다(렌더러 `forceRenderingOff`, 괴물 Animator `cullingMode` → 원래 값으로 복구). 괴물 시점 기준점은 `MonsterJumpscareSource` 프로필의 머리 뼈·얼굴 위치(없으면 Humanoid Head)다. 사망 후 관전(`FirstPersonPlayerController.IsSpectating`)과는 상태·입력을 공유하지 않는다.
- 사망 점프스케어(S15P31E107-622): 서버 `PlayerDeathJumpscare`가 죽은 본인과 함께 외부 관전자에게만 같은 알림을 보낸다. 관전자 화면은 그 작업자를 1인칭으로 보고 있을 때만 같은 연출을 재생하고, 끝날 때까지(알림 대기 최대 `_signalWaitSeconds`) 시점·키 전환을 막은 뒤 다음 자리의 생존자 1인칭으로 넘긴다. 생존자가 없거나 점프스케어 없이 죽었으면 기존처럼 쓰러진 대상 3인칭이다. 사망 후 관전(작업자)에는 보내지 않는다.
- 관전자 키는 `ControlActions/Observer*.asset`(`_observerOnly`)이다. 작업자·사망자 관전 키와 겹쳐도 되며, 자유 카메라가 함께 읽는 작업자 이동·달리기·앉기 키와만 충돌을 검사한다(`GameSettings.IsFreeCameraAction`).

## SpiderCrab 전용 기믹 (S15P31E107-582)

- SpiderCrab(`Prefabs/Monsters/Variants/Monster_SpiderCrab.prefab`)에만 `SpiderCrabSurfaceCrawl`·`SpiderCrabLegGrounding`·`SpiderCrabSkitterAudio`·`SpiderCrabWebLayer`를 붙인다. `MonsterVariantPrefabBuilder`로 6종을 다시 만들면 `SpiderCrabGimmickSetup.Apply`가 SpiderCrab에만 다시 붙이고, 메뉴 `Factory Escape/Monster/Apply SpiderCrab Gimmicks`로 SpiderCrab 프리팹 하나에만 적용할 수도 있다. SpiderCrab은 사람 발소리(`MonsterSounds._footstepClips`)를 비우고 다리 타격음(`Audio/SFX/Monster/SpiderCrab/`)을 쓴다.
- 벽·천장 이동은 SpiderCrab 전용 표면 경로망(`SpiderCrabSurfaceNav`)으로 한다. 서버가 판 시작 뒤 공용 NavMesh·충돌체를 읽기만 해서 만들고, 공용 NavMesh·맵 생성기는 바꾸지 않는다. 백룸 맵(`BackroomsMap`)에서는 만들지 않는다.
- 표면에 있는 동안 이동 권한은 `SpiderCrabSurfaceCrawl`이 갖는다. `NavMeshAgent.updatePosition`·`updateRotation`·`updateUpAxis`를 끄고 루트(실제 거미 위치·회전)를 직접 움직이며, `MonsterBrain`은 끄지 않는다(상태·타이머·기억은 계속 돈다). 바닥 자리에 내려오면 `Warp` 뒤 권한을 돌려준다. 표면에서는 `MonsterVision`을 끄고 몸 위치에서 따로 보며, `MonsterBrain.AttackHold`로 공격을 막는다. MonsterBrain이 쫓기·수색에 들어가거나 다른 층·환풍구로 가려 하면 먼저 내려온다.
- SpiderCrab NetworkTransform만 회전 전체(X·Y·Z, 쿼터니언)를 동기화한다. 다른 괴물은 기존처럼 Y축만 보낸다.
- 오르기 확률(`SpiderCrabSurfaceCrawl._climbChancePerCheck`)은 0으로 꺼 두었다. 천장은 매달린 몸통(약 2.1 m) 아래에 플레이어 공간(1.95 m)이 남는 곳(약 4.0 m 이상)만, 벽 레인은 천장 약 3.73 m 이상인 곳만 쓴다. 공장 맵 천장은 대부분 3.5 m라 쓸 수 있는 곳이 적다.
- `MonsterBrain.AttackHold`(`Func<bool>`)가 true를 돌려주는 동안 공격을 시작하지 않고 쫓기만 한다. 비어 있으면(작업자·다른 5종) 기존과 같다.
- 거미줄은 서버가 60초마다 한 곳에 치고(이미 2개면 건너뜀) 120초 뒤 지운다. 밟은 사람은 소유자에서 `FirstPersonPlayerController.DepleteStamina()`로 지금 스태미나만 0이 되고 달리기가 잠긴다(키를 뗐다가 회복 기준까지 차야 다시 달림). 최대치 페널티는 깎지도 되돌리지도 않으며 회복은 기존 규칙을 따른다. 이동 속도는 바꾸지 않는다.
- 거미줄은 별도 네트워크 프리팹 없이 SpiderCrab의 `NetworkList`로 동기화하므로 `DefaultNetworkPrefabs`에 등록하지 않는다. 괴물이 사라지면(라운드 종료) 함께 사라진다. 충돌체가 없어 이동·시야·소리를 막지 않는다.
- 다리 타격음 원본은 Kenney Impact Sounds(CC0)이며, 출처는 `Audio/SFX/Monster/SpiderCrab/SpiderCrab_SFX_Sources.txt`에 둔다. 거미줄 설치·발동음은 Editor에서 합성했다.

## 웹 이미지 업로드 (S15P31E107-608)

- 자유게시판 본문 이미지는 글당 최대 20장, 갤러리 첨부는 게시물당 1장이다. 본문 이미지가 20장을 넘는 기존 글은 원래 장수까지 수정할 수 있다. 한 파일은 5MB·4천만 픽셀 이하이며 서버가 실제 디코딩 결과로 형식을 확인한다.
- 자유게시판에서 실패한 파일과 정상 파일을 같이 고르면 정상 파일은 계속 업로드한다. 게시글 저장은 이미지 업로드가 끝나면 가능하다.

## 일반 수리 경보 (S15P31E107-610)

- 일반 수리(`RepairMission`, 성웅 님 영역)는 진행도가 50%를 넘는 순간 기계 시동 소리(`MissionSettings.RepairHalfAlarm`, `Audio/SFX/Mission/Mission_RepairHalfEngine.wav` 3.9초, Sci-Fi Construction Kit `enginestart.wav`를 모노로 복사)를, 끝나는 순간 증기 터지는 소리(`MissionSettings.RepairCompleteSound`, `Mission_RepairCompleteSteam.wav` 3.6초, 같은 키트 `pressure_release_01.wav`를 모노로 복사)를 낸다. 사이렌은 실패처럼 들려 쓰지 않는다. 소리는 모든 피어에서 3D(4~40 m)로 나고, 서버는 각각 경보 소음(`NoiseType.Alarm`, 기본 60 m)을 한 번 낸다. 괴물은 이 소리를 듣고 수리 장소로 조사하러 온다.
- 작업 중 1.5초마다 나는 기계 소음은 그대로다. FacilityStalker는 경보 소음을 돌진 소리로 보므로 15 m 안이면 바로 돌진한다.
- 소리 클립은 프리팹에 꽂지 않고 `MissionSettings`에서 받는다. 수리 프리팹은 바꾸지 않았고 `AudioSource`는 스폰 때 코드로 붙인다.

## 오피스녀 가짜 환영 (S15P31E107-594)

- 오피스녀(`Monster_OfficeGirl`)의 `OfficeGirlApparition`이 피어마다 자기 플레이어에게만 가짜 오피스녀를 보여 준다. 네트워크로 보내지 않아 다른 사람 화면·서버·괴물 AI에는 없다.
- 살아 있는 동안 60~90초마다(무작위) 화면 가장자리 쪽(정면에서 좌우 25~38°), 8~15 m 떨어진 같은 층 내비 메시 위, 카메라에서 벽에 가리지 않는 자리에 나타난다. 진짜 오피스녀가 15 m 안이면 나오지 않는다. 자리를 못 찾으면 2초 뒤 다시 찾는다.
- 나타나면 진짜 오피스녀의 순찰 속도(`MonsterSettings.PatrolSpeed`)로 걷는다. 나를 향한 방향에서 좌우 50~75°(±15° 천천히 흔들림, 최대 85°) 꺾어 비스듬히 돌며 다가오고, 2.5 m 안에서는 옆으로만 돈다. 길찾기 없이 내비 메시 위만 걷고, 앞이 막히면 반대쪽으로 돈다. 발소리는 내지 않는다(진짜 하이힐 소리는 위험 판단 단서라 흉내 내지 않는다).
- 화면 중앙 20° 안에서 0.35초 쳐다보면 사라지고, 끝까지 안 보면 4초 뒤 사라진다. 수치는 프리팹 인스펙터에서 바꾼다. 나타나는 각도는 쳐다보는 각도보다 바깥이어야 나오자마자 사라지지 않는다.
- 외형은 점프스케어용 모델(`Data/Player/DeathJumpscare/OfficeGirlModel/Monster_OfficeGirl_Jumpscare.prefab`)을 복제하고, 이 괴물의 재질·Animator Controller·Avatar를 입혀 Idle로 세운다. 복제본에서 `JumpscareHairTendrils`는 지운다. 점프스케어 모델을 바꾸면 환영도 같이 바뀐다.

## BigEyes 은신 감지·처형과 눈맞춤 추격 (S15P31E107-603)

- BigEyes의 평소 시야와 은신 진입 시야는 135°다. 기존 시야각 바깥에서 플레이어를 발견하기까지 걸리는 시간은 1.4배다. 캐비닛·드럼통에 들어가는 순간에는 시야가 확보되면 기본 시야 거리의 1.5배에서 즉시 알아챈다. 1단계에서 손전등을 끈 기준은 14 m에서 21 m다.
- 필드에서 눈이 마주치면 걷는 속도로 즉시 다가가며 고개를 갸웃하고 웃는다. 약 0.42초 뒤 추격 속도로 전환하고, 그 사이 상대가 등을 돌려 뛰면 서버가 도주를 감지하는 즉시 전환한다. 표정은 걷기와 질주 사이에 이어진다.
- 캐비닛과 드럼통에서 발각되면 BigEyes가 지나치는 동작 뒤 돌아보고, 두 번 깜빡인 뒤 잠시 응시하며 웃는다. 드럼통에서는 먼저 어깨를 잡고 테두리 위까지 들어 올린 다음 밖으로 당긴다. 1인칭 처형은 입 안으로 들어가며 암전되고, 3인칭에서는 은신처에서 끌어내 물고 발밑에 놓으므로 기존 시체 부활을 사용할 수 있다.
- 임시 Unity 플레이테스트와 로그는 저장소 밖 `tmp/bigeyes-gameplay/`에 둔다. 새 브랜치의 Unity 플레이테스트에는 같은 계측 코드를 임시로 복사하고 확인이 끝나면 정리한다.

## FacilityStalker 소리 미행·돌진 (S15P31E107-584)

- FacilityStalker만 전용 설정을 쓴다: `Data/Monster/FacilityStalker/`의 `MonsterSettings_FacilityStalker`(시야 3.5 m·단계별 시야 증가 0, 손전등 반응 없음, 소리 위치 오차 5%·최대 1 m), `NoiseSettings_FacilityStalker`(걷기 14 m·달리기 30 m 등 넓은 청각), `StalkerSettings_FacilityStalker`(미행 속도 3.5 m/s·20초에 걸쳐 좁히는 미행 거리·돌진 수치). 공용 `MonsterSettings`·`NoiseSettings`는 바꾸지 않았다.
- 공용 `MonsterSettings.asset`을 바꿔도 FacilityStalker에는 반영되지 않는다(TwistedHead와 같음). 공용과 다른 값은 시야·소리 위치 오차 외에 때린 뒤 경직 `_attackRecovery` 4초(공용 2초), 추격 중 소리로 쫓던 지점 갱신 `_chaseNoiseDistance` 0 m(공용 3 m)다.
- `MonsterBrain`·`MonsterHearing`·`MonsterVision`은 고치지 않았다. `MonsterStalker`가 미행·멈칫·돌진·지침 동안 `MonsterBrain.enabled`를 꺼 두고 직접 움직이며, 붙잡을 거리(`AttackRange`)나 짧은 시야에 들어오면 다시 켜고 `ReportTargetVisible`로 기존 추격·공격에 넘긴다. 놓치거나 지친 뒤에는 `HearNoise(자기 자리)`로 주변 조사를 시킨다. 이 세 공개 동작(`enabled`, `ReportTargetVisible`, `HearNoise`)과 `TargetHit` 이벤트의 의미가 바뀌면 FacilityStalker도 같이 확인한다.
- FacilityStalker의 `MonsterBrain.State`는 미행 중 꺼지기 전 값에 멈춰 있다. 괴물 상태를 읽는 기능(매치 로그·학습 관측 등)은 `MonsterStalker.Mode`가 `Idle`이 아니면 미행 중으로 본다.
- `MonsterVariantPrefabBuilder.AddStalker`가 위 설정 연결과 `MonsterStalker`·`StalkerCues` 추가를 맡으므로, 빌더를 다시 돌려도 유지된다.
- 표적 전용 신호(`StalkerCues`)는 서버가 표적 클라이언트 ID만 보내고 그 피어에서만 늦은 발소리(작업자 괴물 발소리 클립)와 5 m 안 숨소리(`MonsterBreathLoop`)를 낸다.

## TwistedHead 약점 (S15P31E107-602)

- 기믹만큼 약점도 둔다는 팀 원칙에 따라 TwistedHead만 전용 설정 `Data/Monster/MonsterSettings_TwistedHead.asset`(공용 `MonsterSettings` 복사본)을 쓴다. 외눈이라 시야각 110° → 70°, 시야 거리 14 m → 10 m(단계별 +1 m는 그대로), 뒤틀린 몸이라 추격 속도 4.6 → 4.0, 단계별 최고 추격 속도 6.4 → 5.6, 순찰 중 달리기 4.6 → 4.0이다. 나머지 수치는 공용과 같다.
- 공용 `MonsterSettings.asset`을 바꿔도 TwistedHead에는 반영되지 않는다. 모든 괴물에 적용할 값은 두 에셋 모두 바꾼다.
- `MonsterBrain`·`MonsterVision`의 `_settings`를 `TwistedHeadScreamSetup.Apply`가 연결하므로 `MonsterVariantPrefabBuilder`로 다시 만들어도 유지된다.

## 엘리베이터에 갇힌 괴물 (S15P31E107-600)

- 괴물은 층 이동 엘리베이터를 타지 못한다. 문이 닫히면 `ElevatorDoor`가 문간을 NavMesh에서 잘라 내므로, 플레이어가 타고 떠난 층의 빈 칸에 괴물이 남으면 갇힌다.
- 괴물은 어느 환풍구로도 걸어갈 수 없는 상태가 3초 이어지면 갇힌 것으로 본다. 엘리베이터 칸 안이면 칸 안 버튼을 누른 것처럼 엘리베이터를 그 층으로 불러(`ElevatorSync.RequestFloorForMonster`, 성웅 님 영역에 서버 전용 함수 1개 추가) 문이 열리면 걸어 나온다. 사람 요청과 달리 거리·생존 검사가 없고, 매치 로그의 엘리베이터 요청 사건(`RequestAccepted`)에는 남기지 않는다. 엘리베이터(`ElevatorShaft`, 준성 님 영역) 코드는 바꾸지 않았다.
- 칸이 다른 층에서 사람을 태우고 오가는 중이면 끝난 뒤 부른다. 사람이 탄 채 다른 층으로 가려던 칸이 괴물 층으로 먼저 끌려올 수 있다.
- 엘리베이터가 아닌 곳에 갇혔으면 가장 가까운 환풍구로 빠져나온다. 이 처리는 환풍구가 방 밖에만 있다는 전제를 쓴다. 엘리베이터 칸 안이나 문으로 닫히는 공간에 환풍구를 두면 괴물 담당과 먼저 맞춘다.
- 괴물은 환풍구 입구 2 m 안에 멈춰야 환풍구로 들어간다. 전에는 길이 막혀 입구에 못 닿아도 막힌 길 끝을 도착으로 쳐서 먼 환풍구로 순간 이동했다.

## 게임 exe 하나만 실행 (S15P31E107-599)

- 배포 빌드는 한 PC(같은 Windows 사용자)에서 하나만 켜진다. 이미 켜진 게임이 있으면 새로 켠 exe는 "게임이 이미 실행 중입니다" 오류 알림 창(한국어·영어 함께)을 띄우고, 확인을 누르면 기존 창을 앞으로 가져오며 끝난다(`SingleInstance`, 이름 있는 뮤텍스 `Local\PhoneBooth.S15P31E107`).
- 개발 빌드(Development Build)와 에디터는 막지 않는다. 한 PC에서 빌드 여러 개로 멀티플레이를 시험하려면 개발 빌드로 만든다.
- 검사는 `VelopackStartup`(SubsystemRegistration)의 설치·업데이트·제거 처리 뒤(BeforeSplashScreen)에 한다. Velopack 처리보다 앞에서 실행을 막지 않는다.

## 캐비닛 사용 중 표시 (S15P31E107-598)

- 문이 닫힌 캐비닛(`HidingCabinet`, 준성 님 영역) 안에 다른 산 사람이 있으면, 밖에서 바라볼 때 `[E] 열기` 대신 `interactionCabinetOccupied`("누군가 숨어 있음" / "SOMEONE IS HIDING")를 키 없는 정보 안내로 띄운다. 닉네임은 표시하지 않는다. 드럼통(S15P31E107-596)과 같은 사용 불가 사유 경로다.
- 드럼통처럼 이때는 밖에서 문을 열 수 없다. `CanInteract`가 거짓이 되고, 서버 `ToggleRpc`도 같은 `CanInteract`로 막는다. 안에 있는 본인은 그대로 열 수 있고, 괴물이 여는 동작(`OpenByMonster`)은 바뀌지 않는다.
- 캐비닛에는 점유 값이 없어 `MonsterTarget.Active`(플레이어 프리팹, 모든 피어) 위치가 `IsInside`인지로 판단한다. 플레이어 위치는 모든 피어에 동기화되므로 서버와 클라이언트가 같은 답을 낸다.

## 드럼통 사용 중 표시 (S15P31E107-596)

- 다른 사람이 들어 있는 숨는 드럼통(`HidingBarrel`)을 바라보면 `[E] 숨기` 대신 `interactionBarrelOccupied`("누군가 숨어 있음" / "SOMEONE IS HIDING")를 키 없는 정보 안내로 띄운다. 닉네임은 표시하지 않는다(보안실 지도·CCTV와 같은 익명 원칙).
- 공통 상호작용의 사용 불가 사유(`Instruction.UnavailableEntry`)를 쓰므로 HUD 코드는 바꾸지 않았고, 안내 중에는 `CanInteract`가 거짓이라 E가 실행되지 않는다. 판단은 모든 피어에 동기화된 `_occupant`로 하므로 들어가고 나올 때 모두에게 같이 바뀐다. 안에 든 본인은 그대로 `[E] 나오기`를 본다.
- 캐비닛(`HidingCabinet`, 준성 님 영역)에는 아직 붙이지 않았다. 같은 방식(`Instruction`의 `unavailableEntry`)으로 붙일 수 있다.

## TwistedHead 정찰 쌍둥이 (S15P31E107-590)

- `Monster_TwistedHead`의 `TwistedHeadSplit`이 5단계(`MonsterBrain.Stage`)부터 순찰 중 60~90초마다 갈라진다. 1.2초 멈춰 서는 동안(정면 `ReportSuspicion`) 보라색 번개·살점 효과(`TwistedHeadSplitEffect`, 머티리얼 `Art/Materials/Monsters/Variants/TwistedHeadSplitSpark.mat`은 `faisca1` 복사본)와 쌍둥이 비명이 나고, 본체는 0.8배로 작아지며 옆에 0.8배 정찰 쌍둥이(`Prefabs/Monsters/Variants/Monster_TwistedHeadTwin.prefab`)가 서버에서 소환된다. 추격·환풍구·비명·머리 돌리기 중에는 하지 않는다. 본체 `NetworkTransform`은 크기를 보내지 않아 크기는 Rpc로 맞춘다.
- 정찰 쌍둥이(`TwistedHeadTwin`)는 `MonsterBrain`을 쓰지 않는 전용 AI다. 본체에서 15~30 m 떨어진 같은 층 `MonsterWaypoint` 중 길이 이어진 곳으로 가서 살피고, 앞쪽 12 m·반각 60° 안에서 보이는 산 사람(문 닫힌 숨는 곳 안 제외)을 보면 소리를 지르고 본체에 `HearNoise`로 알린다(4초 간격). 공격하지 않는다. 20초가 지나거나 본체가 추격을 시작하면 본체로 돌아가 1.6 m 안에서(못 오면 8초 뒤) 합쳐진다.
- 쌍둥이 프리팹은 본체를 복사해 `FactoryEscape`·ML-Agents 컴포넌트를 모두 빼고 모델·애니메이터·`NavMeshAgent`·네트워크 컴포넌트만 남긴 것이다. 그래서 `MonsterBrain`·`MonsterVentSync`로 "괴물 한 마리"를 찾는 기능(매치 로그·관전·추격 음악·점프스케어)에는 잡히지 않는다. 괴물을 찾는 방식을 바꾸면 쌍둥이가 섞이지 않는지 확인한다.
- `Tools/PHONE BOOTH/Monster/Add TwistedHead Gimmicks`가 쌍둥이 프리팹을 다시 만들고(네트워크 ID 재발급) `DefaultNetworkPrefabs`에 등록한 뒤 본체에 비명·머리 돌리기·갈라지기를 붙인다. 본체 기믹을 바꾸면 이 메뉴를 다시 실행한다.
- 플레이 중 Inspector에서 `TwistedHeadSplit` 우클릭 → `Test Split`으로 단계와 상관없이 바로 갈라지게 할 수 있다(호스트 전용).

## 오피스녀 지나간 자리 조명 끄기 (S15P31E107-583)

- 오피스녀(`Monster_OfficeGirl`)의 `OfficeGirlLightsOut`이 작동 중일 때 괴물 등 뒤 10 m 안과 앞 5 m 안(`_frontReach`, S15P31E107-594), 같은 층(발 기준 -1~+7 m)의 `GeneratedMap` 조명을 벽 너머까지 한 번에 끄고 60초 뒤 0.6초 깜빡이며 다시 켠다. 30초 주기 중 10초만 작동하고 추격 중·환풍구 안에서는 끄지 않는다. 수치는 프리팹 인스펙터에서 바꾼다.
- 서버는 작동 여부(NetworkVariable bool)만 보내고, 조명은 피어마다 동기화된 괴물 위치로 각자 끈다. 꺼지는 순간이 피어마다 조금 다를 수 있다.
- 조명은 `enabled`가 아니라 `intensity`를 0으로 해서 끈다(`FloorCulling`이 `enabled`를 쓴다). 켤 때는 끌 때의 세기로 돌리되, 그사이 다른 기능이 세기를 바꿨으면 덮어쓰지 않는다. 맵 조명 세기를 바꾸는 기능을 추가하면 이 규칙을 지킨다.
- 빛나는 형광등 모델(`_EMISSION` 재질)은 1.5 m 안 가장 가까운 조명 하나에 묶여 `MaterialPropertyBlock`의 `_EmissionColor`로 같이 꺼진다. 맵 렌더러에 다른 PropertyBlock을 쓰면 겹치지 않는지 확인한다.
- 엘리베이터(`ElevatorEntrySequence`·`ElevatorShaft` 아래) 조명은 끄지 않는다. 백룸 맵은 조명 대신 환경광을 써서 어두워지지 않는다(별도 작업).
- 전화부스(`TelephoneBooth`)는 `GeneratedMap` 밖에 스폰되므로 1초마다 새 부스를 찾아 같이 끈다(S15P31E107-594). 부스 조명 7개(간판·실내등·경광등)는 같은 기준으로 `intensity`를 0으로 하고, `_EMISSION` 재질 부분(경광등 렌즈·라이트바·화면)은 부스 스크립트(`TelephoneBooth`·`TelephoneBeacon`·`TelephoneRepairVisual`)가 매 프레임 다시 칠하므로 꺼진 동안 `LateUpdate`에서 `_EmissionColor`를 검게 덮는다. 켤 때는 꺼지기 직전의 PropertyBlock으로 돌린다. 꺼진 동안은 울리는 부스의 램프·경광등 빛도 안 보이고 벨 소리만 난다. 부스 쪽에서 발광을 `LateUpdate`로 칠하도록 바꾸면 이 덮어쓰기와 순서가 겹친다.
- 변형 괴물 프리팹을 `MonsterVariantPrefabBuilder`로 다시 만들면 빌더가 오피스녀에 이 컴포넌트를 다시 붙인다. 인스펙터에서 바꾼 수치는 기본값으로 돌아간다.

## 오피스녀 하이힐 발소리 (S15P31E107-587)

- 오피스녀(`Monster_OfficeGirl`)의 `MonsterSounds._footstepClips`는 하이힐 한 걸음 `Audio/SFX/Monster/OfficeGirl_HeelStep.wav` 하나다(Freesound 151208 owlstorm의 두 번째 걸음을 0.43초 모노로 잘라 정규화). 다른 괴물은 플레이어 발소리 6개를 그대로 쓴다.
- 괴물 발소리 음높이는 `MonsterSounds._footstepPitchMinimum`·`_footstepPitchMaximum`(기본 0.72~0.84)으로 괴물마다 정한다. 오피스녀만 1~1로 원본 그대로 날카롭게 낸다. 거리 감쇠(2~28 m)·걷기 0.65/추격 1 크기·다른 층 먹먹함은 모든 괴물이 같다.
- `MonsterVariantPrefabBuilder`로 변형 괴물을 다시 만들면 오피스녀에 클립과 음높이 1을 다시 넣는다.
- 원본 음원 라이선스(CC0 여부)는 배포 전에 Freesound 페이지에서 확인한다.

## TwistedHead 머리 돌리기 (S15P31E107-588)

- `Monster_TwistedHead` 프리팹의 `TwistedHeadLookBack`(서버 판정, 연출은 모든 피어)이 순찰(`MonsterState.Patrol`) 중 30~45초마다(S15P31E107-595에서 10~20초 → 30~45초) 멈춰 서서 고개를 0.12 m 꺼뜨리고, 목을 끊기며 70° → 140° → 200° → 180°로 돌려 1.5초 동안 뒤를 본 뒤 끊기며 돌아온다(약 3.6초). 몸은 그대로 두고 목(35%)·머리(65%) 뼈만 `LateUpdate`에서 몸 위쪽 축으로 돌린다. 끊길 때마다 `TwistedHeadNeckCrack.wav`를 높낮이 0.85~1.15로 낸다(2 m까지 최대, 12 m 밖은 안 들림, S15P31E107-590에서 25 m → 12 m). 추격·환풍구·비명(`TwistedHeadScream.IsScreaming`) 중에는 하지 않는다.
- 뒤를 보는 1.5초 동안 등 뒤 반각 60°, 10 m 안에서 벽에 가리지 않은 산 사람을 `ReportTargetVisible`로 넘긴다. 멈춤은 몸 정면 2 m 지점에 매 프레임 `ReportSuspicion`을 걸어 몸이 돌지 않게 한다. 괴물 AI는 고치지 않는다.
- 플레이 중 Inspector에서 `TwistedHeadLookBack` 우클릭 → `Test Look Back`으로 바로 확인할 수 있다(호스트 전용).
- 목 꺾임 소리 `Audio/SFX/Monster/TwistedHeadNeckCrack.wav`는 Freesound "BreakingNeck"(cinevid, CC0, https://freesound.org/people/cinevid/sounds/144159/)이다.

## TwistedHead 외눈 비명 (S15P31E107-586)

- `Monster_TwistedHead` 프리팹의 `TwistedHeadScream`(서버 판정, 연출은 모든 피어)이 대표 기술을 맡는다. 12 m 안에서 손전등 빛이 괴물에 닿으면(각도는 `MonsterSettings.FlashlightAngle`, 가림 판정 포함) 예고 1초(고개 젖히기·숨 들이쉬기) → 비명 1.5초 → 정전 3초가 이어진다. 쿨타임은 발동부터 30초다. 수치는 컴포넌트 필드에 있다.
- 괴물 AI는 고치지 않는다. 예고·비명 동안의 멈춤은 매 프레임 `MonsterBrain.ReportSuspicion`(기존 응시)으로, 정전 중 눈 막기는 `MonsterVision.enabled = false`로 한다. 그동안 `MonsterVision.Visible`(매치 로그)은 마지막 값으로 남는다. 비명이 끝나면 비춘 자리를 `HearNoise`로 넘기고, 정전 중에는 2배 거리 소리(`NoiseSettings.CanHear`에 듣는 자리를 소리 쪽으로 당겨 판정), 2 m 안의 사람, 다시 괴물을 비춘 사람을 `ReportTargetVisible`로 넘긴다. 응시·청각·시야 동작을 바꾸면 이 기술도 확인한다.
- 정전은 비명 시작부터 반경 10 m(발동 순간 괴물 위치 기준) 안 `GeneratedMap` 조명의 세기를 0으로 두고 끝나면 되돌린다. `enabled`는 층 컬링이 쓰므로 건드리지 않는다. 손전등(`FlashlightModel`)은 `Flashlights`가 세기를 정한 뒤 `LateUpdate`에서 3~20%로 깜빡이게 줄인다(켜짐 상태는 그대로).
- `MonsterVariantPrefabBuilder`가 TwistedHead를 만들 때 `TwistedHeadScreamSetup.Apply`를 불러 컴포넌트를 유지한다. 지금 프리팹에는 `Tools/PHONE BOOTH/Monster/Add TwistedHead Gimmicks`으로 붙인다.
- 비명 소리 `Audio/SFX/Monster/TwistedHeadScream.mp3`는 Freesound "Creepy scream"(scprice, CC0, https://freesound.org/people/scprice/sounds/517832/)이다. 샴 쌍둥이 기믹용 `TwistedHeadSplitScreech.mp3`는 Freesound "High Quality Monster Screech"(NaturesTemper, CC0, https://freesound.org/people/NaturesTemper/sounds/518297/)로, 아직 쓰는 곳이 없다.

## 숨은 곳 근처 소리로 포위 (S15P31E107-571)

- 괴물이 쫓은 적 없는 사람이라도, 사람이 들어 있는 닫힌 숨는 곳(캐비닛·드럼통·전화부스) 3 m 안에서 소리가 `MonsterSettings.HideoutNoiseSeconds`(3초) 동안 이어지면 그 안의 사람을 쫓던 대상으로 삼아 문 앞 포위(`BoothStareSeconds` 동안 노려보고 열기)로 넘어간다. 전에는 주변만 조사하고 열지 않았다.
- 판정은 실제 위치가 아니라 괴물이 짐작한 소리 위치(청각 오차 포함)로 한다. 1초 안에 이어진 소리만 쌓이고, 끊기면 끊긴 시간만큼 줄어든다. 소리 종류는 가리지 않는다(숨은 사람의 음성 소음은 0.5초마다 난다).
- 소리를 내지 않고 숨은 사람, 본 적도 들은 적도 없는 사람이 숨은 곳은 그대로 열지 않는다. 포위가 시작된 뒤에는 조용해져도 연다.

## 괴물 학습 관측 77과 모델 연결 (S15P31E107-570)

- 학습 에이전트 관측이 76 → 77로 바뀌었다(이번 순찰 구간 달리기 여부 추가). 크기는 `MonsterAgent.ObservationSize`가 기준이고 `Awake`에서 `BehaviorParameters`에 넣으므로 괴물 프리팹 7개(`Monster.prefab`, `Variants/` 6종)의 `Vector Observation Size` 값은 손대지 않아도 된다.
- 옛 모델 `MonsterRoomChoice.onnx`(관측 76)는 더 이상 맞지 않는다. `Monster.prefab`에서는 연결을 뺐고 `Variants/` 6종(윤지 님 영역)에는 그대로 남아 있다. 게임은 `MonsterSettings._useLearnedRoomChoice`가 꺼져 있어 에이전트가 켜지지 않으므로 영향이 없다. 새 모델을 7개 프리팹에 모두 연결하기 전에는 이 설정을 켜지 않는다.
- `MonsterBrain.VentRouteLength`는 관 안 시간을 이번 순찰 구간 속도로 환산한다. 순찰 달리기 수치(`PatrolRunSpeed`)를 바꾸면 학습 관측 값도 달라진다.

## 괴물 순찰 방 예측 모델 (S15P31E107-609)

- `MonsterSettings._usePresencePatrol`이 켜진 괴물은 순찰 방을 사람 판 로그로 학습한 확률(`PatrolPresence.json`)로 고른다. 입력은 `PatrolPresenceTracker`가 만들고 계산식·상수는 `docs/team/members/bongmin/notes/patrol_presence_train.py`와 같아야 한다. 한쪽만 바꾸면 모델이 학습 때와 다른 입력을 받는다.
- 입력이 기대는 값: 층 판정 `MonsterSettings.FloorOf`(층 높이 9 m), 매치 로그 첫 줄 `players`와 같은 판 시작 인원(`MonsterTarget.Active.Count`), `Mission.All`·`IsCompleted`, `TelephoneBooth.All`, 매치 로그의 `heard`·괴물 `pos`(0.5초 간격). 이 값들의 뜻이나 로그 형식을 바꾸면 봉민에게 알리고 다시 학습한다.
- 이렇게 고른 순찰은 매치 로그 `patrol.mode`가 `presence`다. `rule` 판과 나눠 분석한다.

## LongNeck 목 뻗기 공격 (S15P31E107-581)

- `MonsterNeckLunge`가 붙은 괴물(LongNeck)만 한다. 쫓는 대상이 일반 공격 거리(1.3 m) 밖, 5 m 안에서 가려지지 않고 보이면 목을 뻗는다. 선딜레이 0.6초 뒤 6 m 안에서 여전히 보이면 한 대 맞고, 후딜레이는 일반(2초)의 2배인 4초다. 일반 공격 거리 안에서는 다른 괴물과 같은 공격·후딜레이다.
- 순찰·조사·수색 중에도 5 m 안에서 보면 알아채는 시간(게이지) 없이 바로 추격으로 넘어간다(`MonsterBrain.LungesOnSight`, `MonsterVision`). 추격을 시작한 뒤 0.5초는 그 자리에 서서 대상을 보고 나서 뻗는다. 5 m 밖에서는 다른 괴물과 같이 알아챈다.
- 수치는 `MonsterSettings`의 `_lungeRange`·`_lungeHitRange`·`_lungeWindup`·`_lungeRecovery`·`_lungeSightDelay`다. `_lungeWindup`을 바꾸면 특수 공격 모션 배속이 달라지므로 변종 괴물을 다시 빌드한다.
- 판정은 서버의 `MonsterBrain`(`CanLunge`, `LungeStarted`)이 하고, `MonsterNeckLunge`는 RPC로 모든 화면에서 연출한다. LongNeck은 특수 공격 모션(`AttackKind` 1)을 무작위로 쓰지 않고 목 뻗기 때만 쓴다(`MonsterVariantMotion._specialAttackCount` 0).
- 이 모델은 헬멧 뒤쪽이 목 뼈에, 얼굴·헬멧 앞쪽이 가슴 뼈(`spine.003`)에 묶여 있어 목 뼈를 벌리면 머리가 목을 따라 늘어난다. 그래서 뼈를 움직이지 않고, 뻗는 동안만 머리를 뺀 몸 메시로 바꾼 뒤 떼어 둔 머리 메시를 옮기고 그 사이를 목 통으로 잇는다. 어느 삼각형이 머리인지(`_headTriangles`)와 기준점은 `MonsterVariantPrefabBuilder.AddNeckLunge`가 프리팹에 넣고, 메시는 괴물이 등장할 때 한 번 나눈다. 그래서 `Sandbox/MonsterSixVariantsTest/Models/Monster_LongNeck_WeightFix.fbx`는 임포트 설정의 Read/Write를 켜 둔다(끄면 빌드에서 메시를 읽지 못한다). 프리팹을 손으로 고치거나 LongNeck 모델을 바꾸면 변종 괴물을 다시 빌드한다.
- 목은 몸이 보는 쪽으로 뻗는다. 괴물은 서서 보는 0.5초와 선딜레이 동안 대상을 향해 돈다(초당 `_stareTurnSpeed` 120°).
- 사망 점프스케어(윤지 님 영역, `DeathJumpscarePresenter`)는 괴물을 복사하기 전에 `MonsterNeckLunge.Cancel()`로 원래 모습으로 되돌린다. 목을 늘이는 괴물이 1.8 m보다 멀리서(목 뻗기) 죽였거나 0.9 m보다 바짝 붙어 죽였으면 몸을 카메라 1 m 앞에 세운다(`PlantedPosition`). 바짝 붙으면 카메라가 몸에 파묻힌다. 목을 1 m 넘게 늘이면 점프스케어의 목 가중치로도 머리가 일그러지기 때문이다. 또 이 괴물이 카메라에서 30° 넘게 돌아선 채 죽였으면 구도를 잡기 전에 몸을 카메라 쪽으로 돌려 세운다(`PlantedRotation`). 얼굴이 가슴 뼈에 묶여 있어 몸이 돌아서 있으면 옆모습만 보인다.

## 숨는 버릇이 있는 사람 대응 (S15P31E107-577)

- 괴물은 숨는 곳이 가까운 자리에서 놓치고 끝내 못 찾은 사람을 "숨는 사람"으로 기억한다. 같은 판에서 그 사람을 다시 놓치면 주변을 돌아다니기 전에 마지막 목격 지점 12 m 안의 숨는 곳(캐비닛·드럼통)을 최대 2곳 확인한다. 전화부스는 유리라 안이 보여 숨는 곳으로 치지 않는다. 처음 한 번은 통하고 두 번째부터는 안 통하는 구조다.
- 확인 중에 괴물이 빈 캐비닛의 닫힌 문을 연다(`OpenByMonster`). 캐비닛 문이 사람 없이 열려 있을 수 있다.
- 안에 사람이 있으면 기존 포위(노려보기 뒤 열기, 캐비닛·드럼통은 즉사)로 이어진다. 쫓던 사람이 아닌 다른 사람이 들어 있어도 같다.
- 수치는 `MonsterSettings`의 `_hideoutCheckRadius`(12)·`_hideoutCheckCount`(2)·`_hideoutCheckSeconds`(1)·`_hideoutCheckTimeout`(8)이다.

## 계단으로 달아나는 사람 대응 (S15P31E107-577)

- 괴물은 계단을 타다 놓친 사람을 "다른 층으로 달아나는 사람"으로 기억한다. 같은 판에서 그 사람을 다시 계단에서 놓치면 같은 층을 수색하지 않고 향하던 층으로 바로 간다(걷기와 환풍구 중 짧은 길).
- 수색 중인 괴물이 환풍구를 탈 수 있게 됐다. 전에는 수색은 항상 걸어서만 했다. 환풍구 안에서는 소리를 듣지 않는 기존 규칙이 그대로 적용된다.

## 괴물의 플레이어별 기억 (S15P31E107-576)

- `MonsterBrain.PlayerMemory`가 판 동안 플레이어(`MonsterTarget`)마다 쫓긴 횟수, 맞은 횟수, 숨은 곳 종류별 횟수, 놓쳤을 때 달아난 방식, 보인 시간 중 달리기·혼자 있던 비율을 쌓는다. 서버에서만 쌓이고 괴물이 사라지면 없어진다.
- 이 값은 괴물이 직접 보고 겪은 것만으로 만든다. 플레이어별 대응 행동이나 학습 입력을 추가할 때 플레이어의 실제 위치·상태를 따로 읽지 말고 이 기록을 쓴다.
- 지금은 괴물 행동을 바꾸지 않는다. 판이 끝나면 `[MonsterMemory]` 로그 한 줄이 남는다.
- 새 숨는 곳 종류를 추가하면 `MonsterBrain.HideoutKind`와 `MonsterPlayerMemory.Hideout`에 함께 넣는다. 넣지 않으면 캐비닛으로 센다.

## 숨은 곳에서 잡히면 즉사 (S15P31E107-572)

- 괴물이 캐비닛 문이나 드럼통 뚜껑을 여는 순간 그 안에 있던 쫓던 플레이어는 남은 체력과 상관없이 죽는다(`MonsterBrain.KillCaught`). 전에는 문이 열린 뒤 괴물이 동작을 마치기 전에 문을 다시 닫으면 서로 열고 닫기를 끝없이 반복할 수 있었다.
- 문이 열리기 전에 스스로 나온 사람은 죽지 않고 평소 공격(한 대)을 받는다. 전화부스는 대상이 아니라 문 다시 닫기가 그대로 가능하다.
- 새 숨는 곳을 `IHidingSpot`으로 추가하면 같은 규칙이 적용된다.
- 문 앞 노려보기 시간(`MonsterSettings.BoothStareSeconds`)을 10초 → 2초로 줄였다. 캐비닛·드럼통·전화부스가 같은 값을 쓴다. 10초면 숨은 사람이 여유 있게 나와 달아났다.

## 괴물 순찰 중 달리기 (S15P31E107-569)

- 괴물은 순찰 방으로 출발할 때마다 `MonsterSettings.PatrolRunChance`(0.3) 확률로 그 구간을 `PatrolRunSpeed`(4.6 m/s)로 달린다. 발소리·숨소리로 "걷는 소리면 순찰"이라고 단정할 수 없게 하려는 것이다. 조사·추격·수색 속도는 그대로다.
- 소리와 모션은 따로 만들지 않고 실제 속도(Animator `Speed`)를 따른다. `MonsterSounds`는 `Speed`가 4 m/s(`Monster.prefab`의 `_chaseSpeed` 5 × 0.8) 이상이면 추격 보폭·크기로 발소리를 낸다. `PatrolRunSpeed`를 이 기준 아래로 내리면 달려도 걷는 소리가 난다.
- 추격 여부가 필요한 기능은 속도가 아니라 `MonsterBrain.State`를 본다(추격 음악 `MonsterChaseSync`, 기는 모션 `MonsterCreepyCrawl`·`MonsterHandCrawl`은 이미 그렇다). 기는 모션은 추격에서만 나오므로 달리는 순찰은 항상 서서 달린다.

## 지도 소스는 하나가 아니다 (S15P31E107-566)

- `PdaMapSource`는 판에 여러 개 있을 수 있다(PDA 것, 보안실 `CCTV` 것). 탐사 기록(`Explored`)은 `PdaController`가 자기 소스에만 적용한다.
- 탐사 여부가 필요한 기능은 `FindFirstObjectByType<PdaMapSource>()`로 찾지 말고 `PdaController.Source`를 쓴다. 전화 화면이 보안실 소스를 잡아 부스 지도에 탐사한 방과 부스 마커가 안 뜨던 문제가 있었다.
- 방·문 목록만 필요하면 어느 소스든 순서와 내용이 같다(`PlayerExploration`의 방 번호 기록).

## 보안실 팀원별 층 지도 (S15P31E107-562)

- 보안 통제실(호러·오피스) 모니터 4대(위 2·아래 2, `MonitorSize` 1.4배)는 팀원 1명씩(`OwnerClientId` 순, 왼쪽 위부터) 그 팀원이 지금 있는 층의 지도를 띄운다. 왼쪽 위에 `1F`·`2F`·`3F`가 뜨고 팀원이 층을 옮기면 화면도 바뀐다. 팀원이 없는 화면은 잡음이다. 이름은 표시하지 않는다. 오피스는 천장 4 m에 맞추려고 랙 선반을 책상 바로 위(1.12 m)로 내리고 배율을 줄인다. 모니터 배치를 바꾸면 `SecurityControlRoomBuilder`의 두 메뉴를 다시 실행한다.
- `SecurityRoomCctvSystem`이 자기 오브젝트에 `PdaMapSource`를 붙여 방·문 목록만 읽는다(PDA 영역, 수정 없음). 탐색 여부(`Explored`)는 무시하고 모든 방을 그린다. 미션·전화부스·제세동기·방 이름은 그리지 않는다. 층마다 그 층 방 범위에 맞춰 한 번 그려 두고(384x216 텍스처, 위가 +Z) 0.1초마다 그 위에 점만 찍는다.
- 그 팀원만 점으로 찍는다. 산 사람은 퍼지는 고리가 있는 초록 점, 죽은 사람은 `PlayerHealth.CorpsePosition`(래그돌 골반)에 큰 빨간 점이다. 층은 PDA와 같은 `FloorToInt((y + 0.5) / 9)`다. 래그돌은 피어마다 계산되므로 시체 점이 피어마다 조금 다를 수 있다.
- 화면 판 UV가 위아래·좌우로 뒤집혀 있어 텍스처를 `scale (-1, 1)`, `offset (1, 0)`으로 붙인다. 화면 판 모양을 바꾸면 방향을 다시 확인한다.
- 내 카메라(죽었으면 관전 카메라, 네트워크 없는 씬은 `Camera.main`)가 모니터 벽에서 같은 층(높이 차 4 m) 15 m 안이고 모니터 벽이 시야에 있을 때만 다시 그린다. 그 밖에서는 0.25초마다 확인만 한다. 백룸 모드(`PdaMapSource.Unavailable`)는 모든 화면이 잡음이다.

## 팀원 밀기 (S15P31E107-554)

- 다른 팀원을 바라보고 `player.shove`(기본 Space)를 누르면 약 1.5 m 밀린다. 안내는 E 상호작용처럼 `[Space] 밀기`로 뜬다. 기존 플레이어 코드는 고치지 않고 `PlayerShove`(NetworkPlayer 루트)와 자식 `ShoveTarget`의 `KeyInteraction`으로 분리했다. 루트 `KeyInteraction`은 `item.use`가 쓴다.
- `KeyInteraction._targetsOtherPlayer`를 켠 행동만 다른 플레이어 몸을 대상으로 고를 수 있다. 기본값은 꺼짐이라 기존 행동은 그대로다.
- 서버가 미는 사람·밀린 사람 생존, 거리 3.5 m, 사람마다 1초 쿨타임을 확인한다. 밀린 사람 피어가 0.4초 동안 처음 빠르고 끝에서 천천히 멈추게(ease-out) `CharacterController.Move`로 옮겨 벽은 통과하지 않는다. 숨어 있거나 죽은 사람은 밀리지 않는다.
- 밀기 모션은 `PlayerShove.Shoved`(미는 사람, 밀린 사람) 이벤트에 연결한다. 모든 피어에서 한 번 호출된다.

## 환풍구가 맵 밖 지붕에 놓이지 않게 (S15P31E107-556)

- 위층 바닥과 아래층 천장이 같은 높이(층 높이 9 m)라, 위층에 방이 없는 칸은 아래층 방의 천장 윗면이 위층 바닥처럼 드러난다(지붕). 민짜 벽 환풍구 후보는 벽 양쪽을 다 올리므로, 바깥쪽 후보가 이 지붕을 바닥으로 보고 NavMesh 검사까지 통과해 괴물이 맵 밖 지붕으로 나갈 수 있었다.
- `VentPlacementPoint.IsOnRoomFloor`: 환풍구 앞 지점 아래 맵 충돌체가 속한 방(`GeneratedMap` 바로 아래 자식)의 충돌체 범위가 그 높이의 층을 차지할 때만 방 바닥으로 본다(위아래 끝 0.5 m는 얇은 판이라 빼고 센다). 지붕은 아래층에만 있는 방의 것이라 떨어지고, 계단실처럼 여러 층에 걸친 방의 층참은 통과한다. 방마다 천장 높이(4~9 m)가 달라 위를 재는 방식은 쓰지 않는다. 층 높이 9 m를 바꾸면 이 값도 바꾼다.
- 진단: 서버(샌드박스 포함)의 `VentGameplayPlacer`가 괴물이 환풍구 밖에 있을 때 2초마다 같은 기준으로 발밑을 보고, 방 바닥이 아니면 `[VentGameplay] 괴물이 방 밖에 있습니다`(위치·상태)를 경고로 남긴다. 계속 밖이면 10초마다 다시 남긴다.

## 탈출 엘리베이터 탑승과 출발 확정 (S15P31E107-544)

- 세 종류의 `ElevatorEntry_A`에서 탑승 범위 앞쪽 끝은 닫힌 문짝의 칸 안쪽 면에 맞춘다. 플레이어 발이 칸 바닥 높이에 있어도 탑승으로 판정한다.
- 서버는 3초 출발 대기와 문 닫힘 완료를 모두 확인한 뒤 그 순간의 탑승 생존자를 탈출로 확정한다. 문이 닫히는 동안에는 열기 버튼으로 출발을 취소할 수 있다.

## 숨는 드럼통 (S15P31E107-547)

- 숨는 곳은 `IHidingSpot`(`Root`·`IsOpen`·`IsInside`·`OpenByMonster`)으로 묶고 `HidingSpots.All`에 등록한다. `MonsterBrain`(노려보다 열기·닫힌 곳 공격 금지)과 `MonsterVision`(손전등 새는 곳)은 캐비닛 목록 대신 이 목록을 본다. 캐비닛(`HidingCabinet`)과 드럼통(`HidingBarrel`)이 등록되며, 새 숨는 곳도 이 인터페이스로 넣는다.
- 호러 맵의 드럼통(`RoomCatalog.HidingBarrelModel` = `plastic barrel`, 잡동사니와 방 프리팹 소품 모두)은 전부 숨는 통이다. `TempMapGenerator.KeepHidingBarrels`가 층마다 `RoomCatalog.HidingBarrelsPerFloor`개(호러 4, 오피스·기본 0)만 남기고(방 안 먼저, 그다음 복도, 같은 순위는 시드 순) 나머지 드럼통은 지운다. 남긴 통도 장식 모델을 지우고 그 자리에 `HidingBarrelSpawnPoint`를 남기면 Gameplay 씬 `HidingCabinetSpawner._barrelPrefab`이 서버에서 같은 모델의 숨는 통을 스폰한다. 모든 피어가 같은 시드·같은 계층 순서로 같은 통을 고른다. `TimedMissionBooths`는 이 자리도 피한다. 드럼통이 든 방 프리팹·잡동사니 목록을 바꾸면 숨는 통 위치도 바뀐다.
- 드럼통은 E로 들어가고 나온다(`interactionBarrelHide`·`interactionBarrelExit`). 서버가 들어간 사람(`_occupant`)을 정하고, 소유자 피어는 `FirstPersonPlayerController.BeginHiding`으로 눈을 테두리 0.12 m 아래에 두고 충돌을 끈 채 이동·웅크리기를 막는다(위아래 8°). 화면은 위아래를 어둡게 가린 가운데 띠로 엿본다. 다른 피어에서는 숨은 사람 몸을 숨긴다. 통 캡슐 충돌체가 괴물 시야를 막는다.
- 쫓기다 숨으면 괴물이 앞에서 노려본 뒤 `OpenByMonster`로 뚜껑을 날리고, 안에 있던 사람은 통 옆으로 밀려 나와 평소처럼 공격받는다. 뚜껑 소리는 모든 피어, 놀람 소리는 그 사람만 듣는다. 프리팹은 `Tools/PHONE BOOTH/Hiding/Build Hiding Barrel`로 만들고 같은 메뉴가 네트워크 프리팹 등록과 씬 연결까지 한다.
- 숨는 통은 원본과 같은 파란 통이다. 비어 있을 때 모델 위쪽 조각(뚜껑)이 앞쪽으로 밀려 비뚤게 열려 있고, 사람이 들어가면 닫힌다. 안에서 E와 나오기 안내는 그 통을 직접 가리킨다(`BeginHiding`의 `exitTarget`).

## 보안실 CRT 모니터 물리 최적화 (S15P31E107-534)

- CRT 모니터(Pekdata `CRTMonitor`, 부서지는 모니터)는 생성기가 조각 Rigidbody·Collider와 `ExplodableMonitor`를 지우고 렌더러 범위를 덮는 `BoxCollider` 하나만 둔다. 꺼진 스크립트도 충돌 이벤트는 받기 때문이다. 검증은 CCTV 그룹에 Rigidbody·MeshCollider 0개, BoxCollider 4개다.

## 환풍구 기어가는 소리 이동 (S15P31E107-528)

- 괴물이 환풍구에 들어가면 들어간 환풍구의 `VentCrawlAudio`가 기어가는 소리(`CrawlSound`)를 나올 환풍구 쪽으로 관 안 이동 시간(`MonsterSettings.VentTravelTime`, 지금 6초) 동안 직선으로 옮긴다. 크기는 `_startLoudness`(0.6)에서 1까지 점점 커지고, 거리 곡선은 그대로라 가장 멀어도 25%로 다른 층에서도 들린다. 다 빠지면 소리 자리를 원래대로 되돌린다.
- 나올 환풍구는 서버 `MonsterBrain.ExitVent`(조회 전용, 괴물 AI 영역)에서 읽고, `MonsterVentSync`가 `_inVent`보다 먼저 `ExitPosition`(NetworkVariable)에 써서 클라이언트에 보낸다. 클라이언트는 덮개 흔들림을 0.25초 늦게 알아채므로 그만큼 이동한 것으로 시작한다. 괴물 환풍구 이동 방식(나올 환풍구를 정하는 시점·이동 시간)을 바꾸면 이 소리도 확인한다.

## 엘리베이터 칸 안 아이템·시체 이동 (S15P31E107-516)

- `ElevatorShaft`는 층 이동 끝에 서버가 탑승 범위(`BoardingArea`) 안의 `IElevatorCargo`를 함께 옮긴다. 산 플레이어는 기존대로 소유자가 옮긴다. 바닥 아이템(`ItemPickup`)·발전기 부품(`GeneratorPart`)은 `MoveToRpc`로 모든 피어에 도착 자리를 보낸다.
- 시체(`PlayerHealth`)는 서버가 `_corpseShift`(누적 이동 거리)를 늘리고 각 피어가 늘어난 만큼 `PlayerRagdoll.Shift`로 자기 래그돌 뼈를 옮긴다. 루트는 끌기처럼 쓰러진 자리에 둔다. 늦게 들어온 피어는 `_corpseShift - _corpseShiftAtRevive`만큼 한 번에 옮긴다. 운반 중인 시체는 운반자를 따라간다.
- 서버가 아이템을 버릴 자리는 `ElevatorShaft.FollowCar`를 거친다. 도착 직후 서버에 버린 사람이 아직 떠난 칸에 있는 것으로 보이면 지금 칸이 있는 층에 놓는다.
- 바닥에 놓이는 새 네트워크 물건을 만들면 `IElevatorCargo`를 구현한다. 칸 안 여부는 충돌체가 아니라 `Position`(놓인 자리)으로 본다.

## 시작 엘베 장비 안내 위치 (S15P31E107-520)

- 시작 문이 열리고 탑승 영역 안에 있을 때 손전등·PDA·감정표현과 조건부 배터리 교체 안내를 화면 왼쪽 중간(뷰포트 0.31, 0.45)에 표시해 하단 중앙의 입장 방송 자막과 분리한다. 엘베 밖의 배터리 교체 안내는 기존 손전등 옆 위치를 사용한다.
- S15P31E107-615부터 PDA가 열린 동안 장비 안내를 숨긴다. 방송 자막은 PDA 오른쪽, 전화기 위, 감정표현 휠 오른쪽에 배치하고 일시정지·설정 메뉴에서는 잠시 숨긴다. 조작 화면을 닫을 때 방송이 진행 중이면 자막은 하단 중앙으로 돌아온다. 검증 소스·측정·캡처는 저장소 밖 `outputs/ui-alignment-fix-615/`에 둔다.
- 임시 캡처 소스·실행 로그·화면·간격 측정은 저장소 밖 `outputs/start-elevator-emote-hint/`, `outputs/start-elevator-layout/`, `outputs/start-elevator-layout-left/`에 보관하며 검토가 끝나면 삭제할 수 있다. 임시 Editor 스크립트와 Unity 자동 변경 에셋·설정은 제품 변경에 포함하지 않는다.
- 최신 `develop` 기반 520 브랜치의 실제 Gameplay 로컬 호스트에서 기존 손전등 위치 안내와 입장 자막의 겹침을 재현했다. 이동 후에는 한영·1920×1080/1280×720/2560×1080·3줄/4줄 안내 12개 조합의 글자 표시와 자막 영역 분리를 확인했다. 백그라운드 캡처는 실제 플레이어 카메라와 런타임 HUD를 사용하며, 폰트가 준비될 때까지 기다린 뒤 기존 안내 함수를 호출한다.

## 계약서 READY 표시 복원 (S15P31E107-517)

- 계약서 페이지를 다시 표시할 때 준비 완료 도장은 애니메이션의 최종 진하기·크기로 복원한다. 페이지 밖에서 준비 상태가 바뀐 경우와 도장 모션 중 페이지를 넘긴 경우에 적용하며, 준비 판정·본인만 클릭·미준비 맥박 표시는 기존 경로를 유지한다. 임시 재현 스크립트·측정값·화면은 저장소 밖 `outputs/contract-ready-checks-517/`에 두고 검토가 끝나면 삭제할 수 있다.
- 2026-11-06 실제 Unity Host·MPPM Client 두 프로세스를 로컬 UDP로 연결했다. 호스트가 설명을 보는 동안 클라이언트가 READY 버튼을 누르는 경우와 반대 역할 모두 서버 RPC·명단 동기화를 거쳐 복귀 도장의 진하기 0.92·크기 1·원격 클릭 불가를 확인했다. `network-summary.json`과 원본 캡처는 같은 검증 폴더에 보관하며, MR 확인용 화면은 `docs/development/images/517-ready-{host,client}-after-guide.png`에 LFS로 기록한다. Relay 중계 서비스 경로는 이번 검증에 포함하지 않는다.
- 병합 충돌 확인용 독립 작업 폴더는 `outputs/ready-517-merge-fix/`에 두며 MR 반영과 커밋 보존을 확인한 뒤 정리할 수 있다.

## 전화부스 층별 안내방송 (S15P31E107-526)

- 먼저 시작한 방송이 선택된 층을 사용한다. 다른 부스는 해당 층을 방송 중으로 표시하고 선택을 막는다. 수신 대상이 한 층이라도 겹치면 시작하지 않는다. 서버가 시작 요청마다 검사하고, 종료·수화기 내려놓기·사망 후 10초 종료·접속 종료·부스 제거로 사용이 끝나면 다시 선택할 수 있다. (S15P31E107-555)
- 정상 부스의 수화기를 들면 안내방송 탭이 처음 열린다. 부스가 있는 층을 포함해 하나 이상의 층을 직접 선택할 수 있고, 전체 층은 한 번에 선택할 수 있다. 선택한 층에만 송출한다. 방송 중 지도·수리 메모로 이동할 수 있으며, 새 전화 발신은 방송 종료 후 가능하다. (S15P31E107-561)
- 서버가 수화기 소유·부스 내부·생존·대상 층을 검사한다. 일반 방송은 시간 제한 없이 종료 버튼, 수화기 내려놓기, 부스 이탈 또는 접속 종료까지 유지된다. 송신자가 사망하면 마이크 송출을 끊고 기존 사망 효과음을 같은 에코로 내보낸다. 부스는 사망 후 10초가 지나면 방송을 끝내고 다시 사용 가능해진다.
- `ProximityVoice`는 방송 중 기존 Opus 프레임을 방송 경로로 보낸다. `VoiceChannelState`는 사망 관전자의 유효한 생존 관전 대상을 서버에 알리고, 해당 팀원이 듣는 방송만 관전자에게도 전달한다. 송신자를 관전할 때는 송출 상태만 표시한다. 대상 층·관전 대상 변경으로 수신 조건이 사라지면 버퍼와 에코를 정리한다. 일반 근거리 음성과 전화 통화의 사망자 채널은 유지한다. (S15P31E107-546)

## 배전반 수리 메모 공유 (S15P31E107-518)

- 전화부스 앞 메모를 등록하면 실제 배전반 층을 제외한 모든 층의 모든 전화부스에서 같은 수리 메모를 열람한다. 등록 전에는 원래 메모가 배치된 부스에만 탭이 있고 정답은 숨긴다. 한 층짜리 튜토리얼은 원래 등록 부스에서 같은 층 열람을 허용한다.
- `SwitchboardNote.IsAvailableAt`을 전화 화면의 탭·열람 요청과 서버 검증에 공통으로 사용한다. 서버는 요청에 담긴 실제 전화부스의 층·수화기 소유자·생존 및 접근 조건·메모 등록 여부를 확인한 뒤 요청자에게만 정답을 보낸다. 원래 메모의 `BelongsTo` 연결은 배치·튜토리얼용으로 유지하며 PDA에 정답을 저장하지 않는다. 전화 종료 시 화면 메모를 지운다.
- 독립 작업 폴더는 저장소 옆 `outputs/switchboard-note-work/`, 임시 검증 코드·결과·에디터 로그는 `outputs/switchboard-note-sharing/`에 둔다. 검토가 끝나면 검증 자료를 삭제할 수 있으며, 브랜치 변경을 보존하기 전에는 작업 폴더를 삭제하지 않는다.

## 로비 교신 기록 (S15P31E107-507)

- 사용자 승인으로 로비 왼쪽 명단을 한 줄씩 압축하고 하단에 둥근 `교신 기록` 창을 배치한다. 별도 `로비` 라벨은 표시하지 않으며 입력창은 사각형, 음성 볼륨은 기존 `SliderCompactKnob` 사각 손잡이를 유지한다. 계약서·READY·시작 판정은 기존 `LobbyRoster` 경로를 유지한다.
- `LobbyChat`은 같은 로비 NetworkObject에서 명단을 읽고 채팅·입장·퇴장 이력만 서버 쓰기 `NetworkList`로 동기화한다. 메시지는 최대 120자, 이력은 최근 50개이며 발신자당 송신 간격은 1초다. 서버는 RPC의 실제 발신자로 이름을 결정하고 공백·제어 문자·길이를 검사한다. 늦게 들어온 참가자도 현재 로비의 이력을 받으며 게임에서 새 로비로 돌아오면 새 이력을 시작한다.
- S15P31E107-522: 서버는 `LobbyChatFilter`의 한·영 금칙어 목록과 등록한 우회 표기를 이력에 추가하기 전에 검사한다. 비교할 때만 유니코드 정규화와 대소문자 무시를 적용하고 단어 경계를 확인한다. 전송 결과는 발신자에게만 보낸다. 같은 초안은 결과를 기다리고, 수정한 초안은 전송 간격이 지나면 이어 보낼 수 있다. 마지막으로 제출한 초안이 승인되고 그 뒤로 입력이 바뀌지 않았을 때만 입력을 비운다. 마지막 요청에 5초 동안 응답이 없거나 연결이 끊기면 대기를 푼다. 임시 검증 소스·결과는 저장소 밖 `outputs/lobby-chat-filter-checks-522/`에 둔다.
- S15P31E107-513: 서버 명단의 닉네임이 바뀌면 같은 `ClientId`의 기존 교신 기록에 이름을 반영한다. 입장 후 계정 이름이 도착한 경우와 게스트의 반복 이름 변경에 공통으로 적용하며, 메시지 내용·순서·종류는 유지한다. 퇴장한 사람의 기록은 마지막 이름을 보관하고 같은 자리를 쓰는 새 참가자는 구분한다. 임시 검증 소스·결과는 저장소 밖 `outputs/lobby-chat-nickname-checks-513/`에 보관한다.
- `LobbyChatView`는 TMP 입력창의 Submit과 전송 버튼을 사용한다. 한글 조합 중 Submit을 막고 전송 후 입력 포커스를 유지한다. 이전 이력을 읽는 동안 받은 메시지는 스크롤을 강제로 내리지 않고, 자신의 전송은 최신 메시지로 이동한다. 사용자 글자는 TMP 서식으로 실행하지 않는다.
- S15P31E107-591: 비어 있거나 너무 빠른 Enter에도 입력 포커스와 초안을 유지한다. 메시지 첫 글자는 닉네임 옆에서 시작하며 한 줄에 들어갈 공간이 부족하면 닉네임 글자 크기를 줄인다. 입력창과 이력은 로비 전용 TMP 스프라이트 에셋으로 지원 이모지를 표시한다. 임시 생성·검증 소스와 결과는 저장소 밖 `outputs/lobby-chat-input-checks-591/`에 둔다.
- S15P31E107-607은 닉네임 옆부터 이어지는 본문이 첫 줄의 남은 폭을 사용하도록 줄바꿈을 조정한다. 이력의 위아래 경계에 페이드와 여백을 적용하고, 입력창과 전송 버튼의 테두리를 보강한다. 임시 QA 소스·로그·캡처는 저장소 밖 `outputs/lobby-chat-input-checks-591/qa-607-full/`에 둔다.
- 임시 검증 소스·MPPM 로그·화면은 저장소 밖 `outputs/lobby-chat-checks-507/`에 보관하며 변경 검토가 끝나면 삭제할 수 있다. 런타임 4인 배치 검증의 임시 참가자는 씬에 저장하지 않는다.

## 플레이어 상태 동기화 (S15P31E107-539)

- 로컬 HUD와 이동 계산은 스태미나의 원래 정밀도를 유지한다. 원격 스태미나는 기본 최대치의 1% 구간이 바뀔 때 전송하며 0과 최대치는 정확히 전달한다. 시선 pitch는 소유자가 변경된 값만 보내고 원격 카메라와 매치 로그에서 유한한 값과 허용 범위를 확인한다.

## 상시 성능·네트워크 표시 (S15P31E107-489)

- `Settings`의 별도 ‘통계’ 탭에서 `끄기 / 기본 / 상세 / 사용자 지정` 프리셋과 지표 9개의 표시 여부를 조절한다. `GameSettingsData.DiagnosticsDisplay`는 0/1/2/3이며 기본값은 기본(1)이다. `DiagnosticsMetrics`는 사용자 지정 비트 마스크다. 개별 변경 시 현재 프리셋을 기준으로 사용자 지정으로 전환한다. 기본은 FPS·PING·LOSS 한 줄이며 상세는 프레임 시간·지터·연결 역할/접속 인원·송수신량·초당 및 누적 패킷 수를 추가한다. 기존 미리보기·적용·취소·저장 경로를 따르고 화면 탭과 통계 탭은 각자 초기화한다.
- S15P31E107-521: 최초 실행과 통계 필드가 없는 기존 설정은 기본 3개를 표시한다. 사용자가 저장한 끄기(0)·상세·사용자 지정 선택은 유지하며 통계 탭 초기화는 기본(1)으로 복원한다. 임시 검증 코드·결과·캡처는 저장소 밖 `outputs/diagnostics-default-checks-521/`에 두며 검토 후 삭제할 수 있다.
- 통계 탭의 선택 목록 10개는 S15P31E107-482의 동일한 `FrontendToggleFeedback`과 GUID를 재사용한다. 필드 높이 54·목록 행 높이 56·글자 크기 22·체크 26×26·목록 글자 왼쪽 여백 52를 따르며, 선택한 행은 갈색 배경과 따뜻한 글자색으로 강조한다. 통계 설정 값과 저장 경로는 기존 컨트롤러가 유지한다.
- 기본 3개는 넓은 행 간격, 상세 6개는 일정한 좁은 행 간격으로 두 열의 전체 높이를 맞춘다. 첫 행·구역 제목의 기준선과 선택 컨트롤 크기는 공유한다. 화면 상단 표시 설명은 기본 지표 아래의 왼쪽 하단에 두 줄로 배치하며 프리셋은 상단으로 올린다. 기본 지표·사용자 지정 전환·미측정 안내는 전체 하단의 별도 한 줄로 정리한다. 한영 모두 설명문·안내·항목의 겹침과 넘침을 확인한다.
- `Scripts/UI/RuntimeDiagnostics`는 실행 시 한 번 생성되어 씬 이동·일시정지·관전·결과·재입장 중에도 오른쪽 맨 위에 남는다. 최초 경고·브랜드 인트로 중에는 숨기고 메인 메뉴가 준비되면 표시한다. 기본은 작은 한 줄, 상세는 짧은 한영 문구와 수신/송신 쌍으로 최대 세 줄을 표시한다. 검은 배경 없이 전용 폰트 재질의 외곽선으로 가독성을 보완한다. `HudController`가 체력·스태미나·손전등 묶음을 표시 행수에 따라 18/38/58 기준 픽셀 내려 겹침을 피하며 끄면 원래 위치로 복원한다. 입력을 받지 않는 Overlay Canvas이며 밝기·로딩 화면보다 위인 sorting order 32002를 사용한다. 표시는 0.5초 간격으로 갱신하며 FPS는 unscaled 시간으로 계산한다.
- 네트워크는 기존 `NetworkManager`·`UnityTransport`를 읽기만 한다. 클라이언트 PING은 서버 RTT, 호스트는 접속한 원격 클라이언트 중 최대 RTT다. RX/TX는 게임 Transport 전체의 통계이며 호스트는 모든 접속의 합계다. 별도 음성 Transport는 포함하지 않는다.
- 상세 JITTER는 Transport가 연결 중 누적한 reliable RTT 측정의 표준편차이며, 호스트는 연결별 표준편차 중 최대값을 표시한다. 연결 품질의 변동을 보는 보조 수치이며 패킷별 편도 지연 측정은 아니다.
- LOSS는 최근 약 5초의 reliable pipeline 통계로 구하는 추정치다. `ConnectionStatistics`의 누락·재전송 수를 수신·송신·누락·재전송 합계로 나눈다. 재시도를 분모에도 포함해 전송 시도 대비 비율로 계산한다. 지연에 따른 재전송도 포함할 수 있으며 unreliable 전체 패킷 손실률은 아니다. 연결 전·원격 상대 없음·측정 구간에 reliable 패킷 없음·미지원 Transport에서는 0%를 만들지 않고 `--`로 표시한다. 연결 종료·재접속·접속자 변경·표시 모드 변경 때 계산 기준을 다시 잡는다.
- 연결 통계는 NGO 2.13의 `GetTransportIdFromClientId`와 UTP 공개 통계 API를 사용한다. UTP가 `NetworkConnection`의 8바이트를 transport ID로 보관하는 형식을 따라 변환하며 크기를 확인한다. NGO/UTP를 올리면 이 형식과 손실 모의 테스트를 다시 확인한다. 전용 패킷·RPC·네트워크 설정 변경은 없다.
- 설정 연결·검증용 Pipeline 스크립트와 캡처는 제품 Assets 밖 로컬 `outputs/runtime-diagnostics-checks-489/`에 보관한다.

## 인트로 글리치·메인 로고 (S15P31E107-483)

- 경고 3초와 이미지 로고 인트로 3초로 약 6초에 메뉴로 이어진다. 경고의 0.25초 페이드는 인트로와 겹치고 기존 글리치·잡음을 1.2초 동안 한 번 재생하며 별도 반복 패턴은 추가하지 않는다. 부스 조립·결착 모션과 효과음은 제거한다. `FrontendBrandIntro._menuLogo`는 기존 `TitleText`를 참조하며, 메인에는 1.0.9 당시 `Frontend-SpecialElite` 폰트 로고를 한영 공통으로 표시한다. 실제 메뉴 부스·설정·네트워크 경로는 기존 구현을 사용한다. 수치는 `frontend-shell.md`에 기록한다.
- 메인 언어 버튼의 `LanguageSelector` 너비는 영어 기준 98로 고정하고 글자를 가로·세로 중앙에 배치한다. `MainMenuController`는 언어에 따라 글자와 폰트만 갱신하고 언어 블록 폭을 다시 계산하지 않는다. 최신 develop의 계정 버튼은 기존 자동 너비 계산을 유지한다. 높이·글자 여백은 기존 배치를 유지한다.
- 메인 메뉴·언어·계정·참가/취소 버튼 글자는 설정 화면 본문과 같은 `#E6E3D9`(RGB 0.9/0.89/0.85)를 공통으로 사용한다.
- 메인 PHONEBOOTH 로고는 따뜻한 회백색 `#D9D6CC`(RGB 0.85/0.84/0.80)로 메뉴 글자보다 한 톤 낮춘다. 폰트·크기·배치와 인트로 이미지 로고는 기존 구성을 따른다.
- 독립 작업 폴더는 저장소 옆 `outputs/intro-polish-483/`, 임시 검증·이미지는 `outputs/intro-polish-checks-483/`, 에디터 로그는 `outputs/intro-polish-483-*.log`에 보관한다. 검토가 끝나면 검증 자료를 삭제할 수 있으며, 브랜치 변경의 커밋·보존을 확인하기 전 작업 폴더는 삭제하지 않는다.

## 사망 시 소지품 드롭 (S15P31E107-477)

서버의 `PlayerHealth.OnDeadChanged`가 플레이어 자식의 `ItemDrop.DropOnDeath`를 호출해 회복 캔·배터리·재세동기를 기존 `ItemPickup`으로 스폰하고 해당 슬롯을 비운다. 부활은 인벤토리를 복원하지 않으므로 재세동기로 살아나도 떨어뜨린 아이템이 돌아오지 않는다. 발전기 부품은 기존 `GeneratorMission`의 사망·접속 종료 감시와 바닥 이탈 시 재배치 경로를 유지한다. 기본 장비인 손전등·PDA는 소지품 슬롯에 포함하지 않는다. 플레이어팀 코드 수정은 사용자 승인 범위다.

2026-11-05 Unity 6000.3.26f1의 별도 Host·MPPM Client 프로세스와 로컬 UDP로 양방향 검증했다. 각 방향에서 사망자가 가진 캔 1개·배터리 2개·재세동기 1개가 양쪽 피어에 동일하게 생성되고, 생존자의 실제 `ItemPickup.Interact` RPC로 네 개를 차례로 회수해 인벤토리 동기화·픽업 despawn·중복 없음까지 확인했다. 회수한 재세동기를 실제 부활 RPC에서 소비한 뒤 사망자가 빈 인벤토리로 살아나는 것도 양방향 통과했다. 검증용 임시 씬·Build Settings는 정리하고 게임 빌드에 포함하지 않는다. 원본 스크립트·단계별 JSON·로그는 로컬 작업 폴더 상위 `outputs/death-drop-checks-477/`에 보관한다. 검증 범위는 로컬 네트워크 전송·게임 RPC이며, 키보드 입력·Relay·배포 빌드는 포함하지 않는다.

## 게임 중 설정 복귀 (S15P31E107-478)

- 게임 위에 겹쳐 연 `Settings`를 닫으면 `PauseMenu`가 자기 EventSystem과 게임 입력·커서를 복구하며 ESC 메뉴를 다시 열지 않는다. 결과 화면이 표시 중이면 결과의 입력 차단·커서를 유지한다. 설정에서 저장한 값을 읽어 이전 마이크 초안으로 덮어쓰지 않는다.
- 설정의 Esc는 키 재지정 취소, 펼친 드롭다운 닫기, 미저장 확인 창 닫기를 우선한다. 설정을 종료한 Esc는 같은 프레임에 ESC 메뉴를 다시 열지 않으며 저장·버리기·취소 확인을 유지한다.
- 로컬 재현 스크립트·검증 결과·브랜치 이동 전 패치는 제품 Assets 밖 `outputs/settings-resume/`에 보관한다. MR 검토와 필요한 증거 이전을 마치면 삭제할 수 있다. `safety/settings-resume-before-develop-update-20261105` stash는 기존 로컬 변경 복구를 확인하기 전까지 삭제하지 않는다.
## HUD 미션 완료 숫자 강조 (S15P31E107-482)

- `HudController`가 기존 `MissionDirector.Completed/Target`을 읽고 완료 수 증가 시 완료 숫자 메시만 최대 1.08배·따뜻한 흰색으로 0.8초 동안 강조한다. 서버 판정·완료 집계·번역 문구·HUD 배치는 유지한다. 초기 표시·목표/언어 변경은 재생하지 않고, PDA 열기·HUD 비활성화 시 취소한다.
- 검증·캡처·반복 미리보기 코드는 기존 로컬 `outputs/ui-details-checks-482/`에 보관한다. `HUDPreview`의 임시 미션 데이터와 반복 동작은 Play 종료로 제거하며 씬·프리팹에 저장하지 않는다. MR 검토와 증거 이전 후 로컬 파일을 삭제할 수 있다.

## 설정 선택 상태 표시 (S15P31E107-482)

- `Settings`의 기존 여섯 선택 목록과 통계 선택 열 개는 동일한 행 높이·글자 크기·체크와 텍스트 여백을 사용한다. 목록 항목의 `FrontendToggleFeedback`은 기존 `Toggle.isOn`을 읽어 배경·글자만 바꾸며, 설정 값과 저장·취소 동작은 기존 `SettingsController`가 유지한다. 통계의 `RuntimeDiagnostics.HudTopInset`과 숫자 강조를 함께 유지하고, 로비 채움 색은 S15P31E107-484의 갈색 톤을 보존한다.
- 설정·ESC 내 마이크·게임과 로비의 팀원 음성 슬라이더는 손잡이 5×22, 트랙·채움 두께 6, 손잡이 영역 높이 30을 공유한다. `PauseMenu`, `LobbyPlayerRow`, `DossierPlayerRow`의 표시만 바꾸며 값 범위·음량 적용·저장은 기존 코드를 사용한다. ESC 전용 `PausePlayerRow` Variant는 예전 슬라이더 크기·색상 덮어쓰기를 제거해 공통 행의 스타일을 상속한다.
- `FrontendControlFeedback`의 전체 폭 빨간 포커스 채움은 슬라이더에서 사용하지 않는다. 실제 값의 채움과 손잡이의 기본 Selectable 피드백을 유지하고, 입력창·드롭다운의 포커스 효과는 유지한다.
- ESC 팀원 행의 음소거 버튼은 행 왼쪽에 고정하고 음량 바와 세로 중심을 맞춘다. 바는 왼쪽 52의 아이콘 여백을 두고 오른쪽 끝을 행·내 마이크 바와 맞춘다. 행 폭이 바뀌어도 고정 중심 좌표로 버튼이 밖으로 튀어나오지 않도록 앵커를 사용한다.
- 적용 스크립트·실행 검증·화면 캡처는 제품 Assets 밖 `outputs/ui-details-checks-482/`에 보관한다. MR 검토와 증거 이전이 끝나면 삭제할 수 있다.

## 그래픽 품질 단계 연결

- 설정의 낮음·보통·높음은 Unity 품질 단계 `Low`·`Medium`·`High`를 사용한다. `High`에 URP 에셋을 지정하지 않은 상태에서는 현재 `URP_PC`가 연결된 `Ultra`를 높음으로 사용한다. 세 단계에 서로 다른 URP 에셋이 연결되면 메뉴가 활성화된다. 단계별 에셋과 품질 설정은 공용 렌더링 담당자가 구성한다.
- 그래픽 품질 작업의 임시 생성·검증 스크립트와 실행 결과는 저장소 밖 `outputs/yujeong-ui-performance-checks/`에 둔다. 검토가 끝나면 삭제할 수 있다.
- S15P31E107-593: 품질 프리셋 구성이 부족하면 현재 품질을 유지하고 설정에서 비활성 사유를 표시한다. 그래픽 API는 Windows 플레이어에서 선택하고 다음 실행에 적용한다. 화면 탭 초기화는 현재 선택 가능한 항목에 적용한다. 해상도 목록이나 마이크 장치를 감지하지 못하면 해당 선택란에 이유를 표시한다.

## 로비 밝기·색감 (S15P31E107-484)

- 로비 강조색은 `DossierUi.Red`의 `#622E1F`로, READY 도장의 화면상 색과 비슷한 밝기·색조에서 HSV 채도만 약 3%p 높였다. `FrontendButtonStyle.Apply(button, accent)`로 로비 버튼에만 같은 색을 전달하며 기존 1인자 호출의 색은 유지한다. 영어 작업 시작·복사 버튼은 `Geometry` 세로 정렬과 일반 굵기를 사용하고 한국어는 기존 굵기·가운데 정렬을 유지한다. 콜라 체력 제한은 같은 강조색, 한국어 소모품 효과 문장은 36 크기, 영어 아이템명은 `COLA CAN`이다. 오른쪽 위의 끌린 핏자국은 제거하고 왼쪽 위의 작은 혈흔은 유지한다.

- 로비는 이전 서류철의 베이지 종이색을 사용하고, 1.0.9처럼 선명한 글자와 원본의 접힌 선·핏자국·지문으로 분위기를 낸다. 내장 이미지 생성으로 원본 종이의 인쇄선만 제거한 `UI/Frontend/Dossier/paper-incident.png`를 사용한다. `IndexTabs.mat`의 `_IncidentPaper`를 서류철과 종이 뒷면이 공유하며 `_PaperOnly`는 뒷면에만 켠다. 별도 `OldBloodDrops`·`OldDraggedBlood`·`OldTallyScratches`는 원본 질감과 겹치므로 런타임에 숨긴다. READY는 원본 도장에 최종 불투명도 0.92를 적용하고 서명·시작 판정은 기존 경로를 유지한다.
- 로컬 비교 이미지·미리보기 스크립트는 저장소 밖 `outputs/lobby-atmosphere-484/`에 보관한다. 변경 검토가 끝나면 삭제할 수 있다. `safety/settings-resume-before-lobby-484-20261105` stash는 설정 작업 복구를 확인하기 전까지 삭제하지 않는다.

## 단계 번호 상한 없음 (S15P31E107-458)

`MissionDirector.Difficulty`는 탈출할 때마다 1씩 오르고 상한이 없다(7, 8, …). 미션 수·탈출 목표는 `MissionSettings.Levels`의 마지막 단계(6단계, 10개 중 6개) 값을 유지하고, 괴물은 `MonsterSettings`의 단계별 강화로 계속 세진다. 결과·전적·랭킹·매치 로그의 `difficulty`도 그 숫자를 그대로 쓰며 백엔드는 999까지 받는다. 단계를 3이나 6으로 가정하는 UI·검증을 두지 않는다.

## 배터리 충전 부스의 PDA 표시 (S15P31E107-444)

`TelephoneBatteryMission`은 페어가 아닌 단일 부스 미션이다. 지도·목록은 굵은 수화기+배터리 아이콘을 함께 사용하고 색은 기존 고장 부스의 산호색 `#F05F55`를 유지한다. 미션 탭은 부스 층, `InsertedBatteries/RequiredBatteries`, 충전 필요/완료를 표시한다. 필요량·소비·완료 집계는 선행 S15P31E107-430의 공용 서버 데이터를 읽고 UI에서 별도 판정하지 않는다. 다른 정보 교환형 미션의 페어 역할·층 표시와 탐사 공개 조건은 유지한다.

## AED 지도 표식 (S15P31E107-440)

- `PdaMapSource.Defibrillators`는 1초 간격으로 현재 활성 `DefibrillatorStation`을 조회한다. 지도는 네트워크 스폰된 스테이션의 실제 Transform X/Z를 공용 `Project`로 투영하며, 선택한 층의 탐사·공유된 방에 있는 스테이션만 표시한다. 충전 상태·제작·부활·스테이션 배치 규칙은 기존 시스템에서 관리한다.
- 손 PDA와 전화기 `PdaView`는 사용자 제공 `UI/Sprites/AedMapIcon.png`를 44×44 영역 안에 원본 비율로 표시한다. 아이콘에 번호·연결선·좌표 오프셋은 없고 지도 클릭도 가로채지 않는다. 프리팹을 재생성할 때 `PdaPortrait`·`PdaDevice`의 `_aedIcon` 참조를 유지한다.

## PDA·전화 지도 위치 표시 (S15P31E107-436)

전화·미션 장치의 실제 좌표를 투영하고 해당 방을 기준으로 배치한다. 같은 방의 6m 이내 전화기가 있으면 미션은 그 전화기 옆에 가로로 나란히 배치하는 자리를 우선한다. 연결선·좌표 점은 표시하지 않는다. 미션 아이콘과 번호는 모든 방에서 배율 1을 유지하며 좁은 방에서는 경계 밖으로 나와도 된다. 낮고 넓거나 작은 정사각형 방에서는 번호를 지도 안쪽을 향하는 좌우에 둔다. 전화는 방 내부 여백 4와 크기 조정을 유지한다. 미션·번호·전화의 겹침을 피하고 지도 화면 바깥으로 잘리지 않게 배치한다. `BoothPlacement`·`MissionPlacement`의 위치·배율·영역과 `NumberOffset`을 렌더링, 번호, 전화 클릭이 함께 사용한다. 미션 번호 템플릿을 76×38보다 키우거나 아이콘 크기를 바꾸면 아래 배치(76×98)·옆 배치(136×56)의 footprint도 함께 조정한다. 맵·미션 배치와 탐사 공개 규칙은 기존 데이터를 읽는다.

## PDA 탈출 엘리베이터·미션 개수 (S15P31E107-427)

- UI는 생성된 방의 `ElevatorEntrySequence`를 조회해 탈출 전용 엘리베이터를 검정 바탕·붉은 글자(#FF4030)·약한 빛 번짐의 `EXIT` 표지로 표시한다. 빨간 전화 상태와는 사각 간판·굵은 `EXIT` 문구로 구분한다. 별도 '탈출' 글자 없이 표식 안에 `EXIT`를 넣고 언어에 관계없이 유지한다. 기존 방·인접 문 탐사 조건과 맵·엘리베이터 동작은 유지한다.
- 미션 탭 상단의 전체 수는 서버 동기화 `MissionDirector.Placed`다. 발견 목록 수나 탈출 목표 `Target`으로 대체하지 않는다. HUD는 기존 `Completed`/`Target`을 `작업 N/M 완료`로 표시한다.
## 메뉴·로비·결과 UI 외형 (S15P31E107-400)

- 경고·로고 글리치·실제 부스 전환은 약 6초다(S15P31E107-483). 간판은 제공된 PHONE 이미지, 버전은 `Application.version`을 읽고 메인 로고는 기존 폰트 PHONEBOOTH를 사용한다. 언어 버튼은 영어 기준 너비 98과 좌우 8px 여백으로 가운데 정렬하며 한영 모두 같은 블록 크기를 사용한다.
- 로비는 11쪽 종이 서류철이다. 작업 시작은 빨간 빈 네모, Settings·Leave는 밑줄, 복사·이름 변경은 사각 박스다. `LobbyRoster`가 서명·방장·게임 시작 판정을 유지하며 `DossierDepartureSync`는 출발 연출만 전달한다. 게스트 이름 변경은 기존 검증·RPC를 사용하고 사이트 계정 이름은 고정한다.
- 조작 안내는 저장 키와 실제 한영 폰트를 읽는다. 고정 1~4는 비활성 효과 없는 글자로 표시하고 WHEEL 안내를 60 기준 단위 내리며 꺾임을 700에 둔다. 전화 배터리 수리·소모품·제세동기 안내는 기존 게임 데이터를 설명한다.
- 접속 로딩은 검정 배경·붉은 막대 5개 순차 점등이다. `BeginConnection`·`CompleteConnection`·`CancelConnection`과 기존 게임 씬 신호를 따르며 완료 시 0.5초 페이드한다. 실패 시 기존 메뉴 오류 경로로 복귀한다.
- 결과는 성공/실패·서버 스테이지/시간, 닉네임 옆 수평 글자 도장, 맨 오른쪽 최우선 대표 칭호 하나를 표시한다. 도장 다음 빠른 입력을 한 행씩 재생하며 원래 상태 색·Effects 음량·공동 수상/0점 제외·최신 커서/이어하기 동작을 유지한다. 자세한 시간·우선순위는 `frontend-shell.md`와 `round-titles.md`를 따른다.
- S15P31E107-514: 대표 칭호는 28 크기·밝은 회백색, 설명은 64% 크기로 구분하고 ‘최애의 아이’ 설명은 ‘괴물의 최애’로 표시한다. 칭호 앞에만 80% 크기·적갈색 별표 하나를 붙이며 한영·무수상 조건은 같은 수상 결과를 따른다. 선정 기준은 기존 서버의 목소리 모방·추격 합산 횟수다. 성공 결과에서 방장에게만 표시되는 다음 구역 이동 버튼은 공통 `FrontendButtonFeedback.SetPrompt`를 사용하며 호버 시 밝게 유지한다. 임시 미리보기·검증 소스와 캡처는 저장소 밖 `outputs/result-work-notes-checks-514/`에 보관하고 검토가 끝나면 삭제할 수 있다. 최종 화면의 문서 예시는 `frontend-shell.md`와 `images/round-result-titles-514-ko.png`로 관리한다.
- ESC는 음성·마이크 왼쪽, 계속하기·설정·나가기 오른쪽이며 로고는 제거한다. 기존 확인 창·설정 저장·취소·키 재지정 기능을 유지한다.
- 400번 임시 사본·검증 소스·로그·스크린샷·영상은 저장소 옆 `outputs/`의 작업별 `*-400/`, `git-sync-400-*`, `publish-400/`에만 보관하고 커밋하지 않는다. MR 검토와 커밋 확인이 끝나면 삭제할 수 있다. 로컬 Git 동기화의 안전 stash는 확인 전 자동 삭제하지 않는다.

## 기본 수리 장치 외형 (S15P31E107-326)

- 승인 개선 시안 반영: 열린 퓨즈 정비함·붉은 손잡이와 아날로그 압력계·소형 키패드·엔진형 발전기로 구분한다. 생성 메시 `Art/Models/CoreMissions/`와 전용 재질을 함께 관리하며, 고정 메시만 재질별로 합친다. `ValveMission._pressureNeedle`은 선택적인 표시 참조로 현재 압력만 읽는다. 서버 판정·등록·목표 정보 공개 범위는 유지한다. 세부 내용은 `docs/development/core-mission-art.md`를 따른다.

- 일반 수리·밸브·보안 코드·발전기는 기존 프리팹 루트와 기능을 유지하고 `Artwork` 자식에 외형을 구성한다. `Factory Escape/Missions/Apply Core Mission Artwork`가 외형·상태 참조·조작 충돌체·스캔 메시를 함께 재생성한다. 루트 미션 수치·등록 목록·원본 ThirdParty 에셋은 변경하지 않는다. 외형의 조작면은 기존 규격인 로컬 -Z다. 상세 범위와 검증은 [기본 기믹 외형 문서](core-mission-art.md)를 따른다.

여러 사람과 AI가 나눠 작업해도 서로 맞춘 내용이 유지되도록 한곳에 기록한다.
코드만 봐서는 알 수 없는 **약속**과 **언젠가 지워야 할 임시 파일**을 적는다.

## 규칙

- 다른 담당자가 호출·참조하는 함수, 씬 이름, 설정값을 만들거나 바꾸면 같은 MR에서 [기능 간 약속](#기능-간-약속)을 갱신하고 사용하는 쪽 담당자에게 알린다.
- 임시 파일·설정을 추가하면 같은 MR에서 [임시 파일](#임시-파일)에 삭제 조건과 함께 적는다.
- 삭제 조건이 충족되는 MR에서 해당 파일과 이 문서의 줄을 함께 지운다. 약속이 없어지면 그 줄도 지운다.
- 한 줄에 한 항목만 쓰고, 관련 Jira 티켓 키를 남긴다. 자세한 설명은 코드·MR에 두고 여기에는 판단에 필요한 내용만 쓴다.

## 다음 게임 이어하기 (S15P31E107-334, S15P31E107-344, S15P31E107-416)

- 성공 결과가 표시되면 방장의 `다음 구역으로 이동` 버튼을 기본 선택해 기존 UI Submit(Enter)로도 진행한다. 마우스 클릭과 같은 `ContinueToNextRound` 경로를 쓰며, 요청 직전에 버튼을 비활성화해 중복 실행을 막는다. 참가자·실패 결과는 버튼을 표시하거나 선택하지 않는다. (S15P31E107-456)

- PDA가 닫히면 스폰된 로컬 플레이어의 게임 커서를 잠그고 숨긴다. 감정표현 휠에서 넘어오기 전의 커서 상태는 복원하지 않는다. `InputBlocked` 또는 ESC·결과 화면이 입력을 쓰는 동안은 PDA 열기·닫기가 커서 상태를 덮어쓰지 않는다. 감정표현 불가 상태로 휠을 닫을 때도 `InputBlocked`가 아니면 게임 커서를 복구한다. (S15P31E107-456)

- 결과 화면은 표시 중 `InputBlocked`와 성공/실패 커서 상태를 유지한다. 전화 화면은 결과가 뜨면 확대·지도 화면을 닫고 E·지도 입력을 중단하며, 확대 종료·비활성화가 결과 화면의 입력 차단이나 커서를 해제하지 않는다. (S15P31E107-456)

- 게임 결과 화면에서는 성공일 때만 커서를 풀고 표시하며, 실패 결과는 커서를 잠그고 숨긴 채 기존 자동 로비 복귀를 따른다. 결과 표시 중에는 PDA를 닫고 다시 열지 못하게 하며, PDA 닫기·파괴가 결과 화면의 커서 상태를 덮어쓰지 않는다. 결과 화면은 `LateUpdate`에서도 해당 상태를 유지한다. (S15P31E107-454)

- 최소 1명이 탈출하면 전원에게 성공 결과를 표시하고 방장만 `다음 구역으로 이동` 버튼으로 같은 세션의 새 `Gameplay` 시작 엘리베이터로 진행한다. 참가자는 `다음 구역 이동 승인 대기 중…`을 보며 자동 이동은 없다. `ElevatorSync.RequestNextRound`는 서버에서 성공 대기 상태·방장 ID를 검증하고 중복 요청을 차단한다. 사망한 방장도 진행할 수 있다. 실패(전원 사망 또는 탈출자 0명)는 기존처럼 결과를 7초간 보여 준 뒤 로비로 복귀한다. 성공 시 서버가 단계를 올리며 미션 완료 목표는 4 → 6 → 8 → 8개다.
- 서버 전용 `RoundContinuation`이 탈출 확정 순간의 접속자별 손전등 잔량, 체력과 닉네임·자리를 보관한다. `ElevatorSync`에서 확정한 탈출자 명단에 있는 사람만 아이템 4칸(빈칸 포함)을 저장한다. 사망자와 낙오자는 다음 판을 빈 인벤토리로 시작한다(S15P31E107-416, S15P31E107-589). 다음 씬의 `Inventories`·`Flashlights.OnNetworkSpawn`에서 복원하고, `PlayerSpawner`는 새 플레이어 스폰 전에 `PlayerHealth.InitializeForNextRound`로 초기 피격 횟수를 지정한다.
- 사망자와 낙오자는 다음 판을 체력 1칸으로 시작한다. 탈출자는 남은 체력을 이어받는다.
- 플레이어를 새로 스폰하므로 시체·운반·관전 카메라·피격 모션은 이어받지 않는다. 손전등은 잔량을 유지한 채 꺼진 상태로 시작하고, 지도·미션·맵은 새 판 기준으로 초기화한다. 사망 당시 이미 바닥에 떨어뜨린 발전기 부품은 보유 아이템이 아니므로 복원하지 않는다.
- 실패·방 나가기·새 방 생성 때 이어하기 저장소와 성공 횟수를 지운다. 새로 참가한 사람에게 이전 참가자의 상태를 주지 않는다. 단계는 `MissionDirector.Difficulty`로 동기화하고, `MissionSettings` 원본 에셋을 런타임에 수정하지 않는다. 수치는 `MissionSettings.asset`의 단계별 최대 배치 7/8/8·완료 목표 4/6/8에서 관리한다. `RoomCatalog_Horror.MinMissionSpots`는 미션 8개와 추가 단말기 최대 5곳을 위해 13이다.
- 검증 결과와 범위는 [이어하기 검증 기록](next-round-continuation.md)을 따른다. 사용자가 네트워크·플레이어 담당 영역의 필요한 수정 범위를 승인했다.
- 정보 단말기 2종과 밸브 본체의 네트워크 식별자는 각 프리팹 자체 GlobalObjectId로 NGO 검증 후 저장한다. `InfoTerminal`·`InfoTerminalValve`의 복제 ID 중복과 `ValveStation`의 저장값·메모리 차이를 수정한다. 등록 목록과 미션 연결은 유지하며, 모든 등록 프리팹의 ID 유일성과 Host/Client 일치를 확인한다(S15P31E107-344).

## 재세동기 부활 (S15P31E107-432)

- 맵 생성기가 맵 전체에 `DefibrillatorStationSpawnPoint`(모양 없는 위치 표시) 1곳만 고른다(층은 판마다 무작위). 전화부스를 고른 뒤 남은 자리 중 복도(`Corridor_A`·`LongCorridor_A`)의 전화부스 자리 → 복도 아이템 자리 → 아무 방의 전화부스 자리 순서다. 고른 아이템 자리는 배터리·캔에 쓰지 않는다. 전화부스 자리 규칙을 바꾸면 이 순서도 확인한다. 시간제한 미션 옆으로 부스를 옮기는 `TimedMissionBooths`도 스테이션 표시 2 m 안은 피한다(스폰 순서와 무관).
- `Gameplay` 씬의 `DefibrillatorStationSpawner`(서버)가 그 자리에 `DefibrillatorStation`을 스폰하고, 재세동기를 든 사람이 죽으면 시체 옆 바닥에 `ItemPickup`(재세동기)으로 떨어뜨린다. 스테이션 프리팹·떨어진 재세동기 모델·스포너·한영 문구는 `Factory Escape/Revive/Build Defibrillator Station`으로 다시 만든다.
- `ItemKind.Defibrillator`는 열거형 끝에 추가했다(칸 값이 종류+1 바이트라 순서를 바꾸지 않는다). 스테이션은 배터리를 1개씩 받아 4개가 차면 넣은 사람 칸에 재세동기를 넣고 0으로 돌아간다. 사용 횟수 제한은 없다.
- 고른 칸이 재세동기면 시체 E는 끌기 대신 `interactionRevive`(Hold 2초)다. 서버가 살아 있는 사용자·거리 3.5 m·재세동기 칸을 확인해 소비하고 `PlayerHealth`의 사망을 풀며 체력을 1칸(`HitsToDie - 1`)으로 둔다. 재접속·늦은 참가로 시작 엘리베이터에 있는 시체도 대상이다. 소리는 `Audio/SFX/Revive/`: 배터리 넣기 `BatteryInsert`(스테이션, 모든 피어), 누르는 동안 `DefibrillatorUse`(누르는 사람만, 손을 떼면 멈춤), 부활 순간 `ReviveComplete`(`PlayerHealthSettings`, 모든 피어).
- 부활은 모든 피어의 `PlayerHealth.OnDeadChanged(false)`에서 `PlayerRagdoll.Restore`로 뼈 물리를 멈추고 애니메이터·캐릭터 컨트롤러를 켠 뒤 `MonsterTarget.IsAlive`를 되돌린다. `FirstPersonPlayerController`는 사망에서 생존으로 바뀌는 순간 `Standing Up.fbx`를 한 번 재생해 기상을 표현한다(S15P31E107-441). 루트는 소유자 쪽 시체 위치(NavMesh)로 옮기고 `OwnerNetworkTransform`이 다른 피어에 보낸다. 래그돌은 피어마다 따로 계산되므로 다른 피어의 시체 위치와 조금 다를 수 있다. 소유자 화면은 관전 카메라를 치우고 1인칭으로 돌아간다. `VoiceChannelState`는 다시 살아난 사람을 사망자 목록에서 뺀다. 사망·관전에 새 상태를 더하면 부활 때 되돌리는지도 함께 확인한다.

## 사망 점프스케어 (S15P31E107-563)

- 괴물에게 맞아 죽은 플레이어 본인 화면에만 그 괴물의 얼굴이 약 1.8초 동안 화면 앞으로 달려드는 연출을 보여 준 뒤 기존 자기 몸 수직 시점(1초)과 관전으로 넘어간다. 다른 생존자 화면·괴물 AI·공격 판정·데미지·아이템 드롭·부활은 바꾸지 않는다.
- 서버의 `PlayerDeathJumpscare`(NetworkPlayer 루트)가 `MonsterTarget.Attacked`와 사망 확정(`PlayerHealth.Changed`)이 같은 프레임(±1)에 겹칠 때만 그때 이 플레이어를 쫓던 `MonsterBrain`(`Chased`)을 죽인 괴물로 보고 소유 피어에게만 `ShowJumpscareRpc`로 알린다. 늦은 참가·재접속 사망은 공격이 없어 보이지 않는다. 알림과 사망 동기화는 어느 순서로 와도 1초 안에 둘 다 갖춰지면 재생한다.
- 연출은 `DeathJumpscarePresenter`가 그 피어에서만 만든다. 괴물 복제본은 이름 없는 레이어 31을 재생 중에만 쓰고, 배경·얼굴 카메라 두 대가 RenderTexture에 그린 화면을 정렬 순서 최대 Canvas로 HUD·관전 UI 위에 덮는다. 기존 플레이어·관전 카메라, AudioListener, HUD·관전 UI 코드는 건드리지 않는다. 레이어 31을 다른 용도로 쓰려면 이 연출과 겹치지 않게 알린다.
- `FirstPersonPlayerController`는 연출이 재생 중이면 사망 수직 시점 종료(`_deathViewEndsAt`)를 연출 종료 + `_deathViewAfterJumpscareSeconds`(1초)까지 늦춘다. 부활하면 연출을 바로 걷는다.
- 괴물별 연출은 `MonsterJumpscareProfile`(접근 시작·끝 위치, 속도, 몸·머리 회전, 흔들림, 비명 음높이)이다. 기본(0번)은 `Data/Player/DeathJumpscare/MonsterJumpscare_Worker.asset`이고, 괴물 프리팹에 `MonsterJumpscareSource`를 붙이면 그 프로필을 쓴다. 그 프로필은 `NetworkPlayer.prefab`의 `PlayerDeathJumpscare._profiles`에도 넣어야 한다(모든 피어가 순번으로 찾는다). 신규 괴물 6종 프로필도 같은 폴더에 있고 `MonsterVariantPrefabBuilder`가 각 괴물 프리팹의 `MonsterJumpscareSource`에 연결한다.
- 프로필의 `_boneMotions`는 접근 중 실제 뼈를 움직인다(Wave 굽이침, Turn 꺾기, Spasm 경련, Aim 화면 쪽 뻗기, 축은 카메라 기준). `_preRushSeconds` 동안은 시작 위치에서 멈칫한다. 애니메이터 자세는 연출 시간으로 직접 정하고, 모션 뼈는 매 프레임 기본 자세로 되돌린 뒤 다시 더한다. 원본 모델·FBX는 바꾸지 않는다. 신규 6종 중 LongNeck(목 굽이침), TwistedHead(목·머리 경련), FacilityStalker(멈칫 후 팔 뻗기), OfficeGirl(머리카락·촉수 뻗기), SpiderCrab(집게 떨림)이 쓴다. OfficeGirl은 `Data/Player/DeathJumpscare/OfficeGirlModel/Monster_OfficeGirl_Jumpscare.prefab`(`OfficeGirlJumpscareModelBuilder`가 생성)을 쓴다. 정점 위치·UV·뼈·가중치는 원본 FBX 그대로다. 원본 노멀이 크게 갈라져 Lit에서 각진 면으로 깨지므로, Editor에서 부드럽게 다시 계산한 노멀(`_Normals.bytes`, `JumpscareSmoothNormals`가 복제본에 적용)과 카메라 기준 부드러운 음영 셰이더(`FactoryEscape/JumpscareStylizedSkin`)로 굴곡을 낸다. 얼굴 메시는 변형하지 않는다(턱 뼈·입 벌림 없음). 머리카락은 `JumpscareHairTendrils`가 머리에서 나오는 Bone 체인 Skinned Mesh 여섯 가닥을 늘이고 감고 줄이며, 프로필 `_pullViewer`를 켜 괴물은 제자리에 두고 카메라를 끌어온다. 모델 프리팹에 `IJumpscareMotion`을 붙이면 Presenter가 매 프레임 부르고 카메라 흔들림(`ViewOffset`)을 더한다. 끌려가는 카메라는 벽 판정이 없어 실제 게임에 넣을 때 벽을 통과할 수 있다.
- 실제 게임에서는 공격에서 끊김 없이 이어진다. 서버는 죽인 괴물의 `NetworkObjectId`를 함께 보내고, 사망자 피어는 그 괴물 인스턴스를 그대로 복사한다(같은 모델·머티리얼·크기·Animator 상태와 재생 시점·그 순간 뼈 자세). 프로필 `_modelFromKiller`를 끄면(OfficeGirl) 전용 모델을 쓰되 자리·방향·크기·뼈 자세는 같다. 첫 프레임은 살아 있을 때의 카메라 위치·방향·화각과 URP 후처리 설정 그대로다. 측면·후면이면 시점이 죽인 괴물 쪽으로 0.18~0.6초(각도 비례) 돌아가고, 그 비율(`_turnLead`)만큼 돈 뒤에 괴물별 연출 시간이 흐른다. 맞은 순간 화면 가장자리부터 짧게 어두워진다(전체 15%, 가장자리 60%).
- 얼굴 구도는 머리 뼈 축이 아니라 메시에서 구운 얼굴 기준점(`_faceAnchor`·`_faceNormal`, 머리 뼈 기준)으로 맞춘다. `Factory Escape/Testing/Bake Monster Face Anchors`(`JumpscareFaceAxisCheck`)가 bind pose에서 머리 정점 중 가장 앞쪽 15%의 중심과 정면을 구워 넣고 그 자리에서 찍은 사진을 남긴다. 머리 뼈·모델을 바꾸면 다시 굽는다. 마지막에는 얼굴 기준점이 카메라 앞 `_faceDistance`(기본 0.45m, SpiderCrab 0.75m, OfficeGirl 0.4m) 가운데에 오고, 괴물별 머리 꺾임(`_headEuler` 피치·요)은 끝에서 1/4로 줄어 얼굴을 가리지 않는다.
- LongNeck은 `_planted`라 몸·골반·다리는 공격한 자리에 그대로 두고, 상체(`_straightenBones`)만 곧게 펴며 목만 늘여 얼굴(머리 뼈 `NeckLong_04`)을 가져온다. 목 늘이기는 `JumpscareNeckReach`가 `LongNeckModel/Monster_LongNeck_JumpscareNeck.bytes`(`Factory Escape/Testing/Build LongNeck Jumpscare Neck`)의 가중치를 복제본 메시 사본에만 입혀 만든다. 원본 FBX·실제 괴물 메시는 바꾸지 않는다. 모델을 바꾸면 다시 굽는다.

## 튜토리얼 (S15P31E107-426)

- 시작화면 `TutorialButton` → `MainMenuController.OnTutorialClicked` → `TutorialSession.Start`가 Relay·로비 없이 루프백(127.0.0.1:7777) 로컬 호스트로 `Tutorial` 씬을 연다. 끝나면 `NetworkSession.LeaveGame`으로 `opening`에 돌아온다. 씬 이름 `Tutorial`은 빌드 목록에 있어야 한다. 시작화면 버튼은 유정 님 영역이며 사용자 요청으로 함께 추가했다.
- `Tutorial` 씬은 `Factory Escape/Tutorial/Build Tutorial Scene`이 다시 만든다. 씬을 직접 고치지 말고 생성기를 고친다. `PlayerSpawner`·`Flashlights`·`Inventories`·`MissionDirector`·`VoiceChannelState`는 `Gameplay`에서 복사하고 HUD·일시정지 프리팹은 게임 씬 덮어쓰기와 함께 넣으므로, 게임 씬의 이 오브젝트 구성이 바뀌면 생성기를 다시 실행한다. 튜토리얼 손전등만 소진 시간을 1200초로 늘린다.
- 튜토리얼은 본게임 규칙과 별개다. 배전반은 `TutorialSwitchboardMission` 프리팹(`SwitchboardMission._phoneOnAnyFloor` 켬, 같은 층 전화부스에 메모)을 `MissionDirector` 방 전용 미션으로 하나 두고 `TutorialMissionSettings`(무작위 목록 없음, 목표 1)를 쓴다. 이 프리팹은 `MissionSettings.asset` 무작위 목록에 넣지 않는다. 통화 연습용 전화부스 하나를 더 두고, 배전반 뒤 체험 구간에는 밸브·보안 코드·`TutorialGeneratorMission`(부품 거리 3 m·간격 2.5 m로 줄인 발전기 변형)·수리 실제 미션을 `TutorialMissionPractice`가 정해진 자리에 스폰한다(S15P31E107-455). `MissionDirector` 무작위 배치를 쓰지 않으므로 `Mission.AssignExtraSpots`로 정보 단말기를 같은 복도 맞은편 벽에 직접 넘기고, 발전기 부품용 NavMesh는 체험 구간 바닥에만 실행 중에 만든다. 체험 미션 수는 `MissionDirector.AddPlacedMissions`(성웅 님 영역, 배치 완료 뒤 서버에서 배치 수·목표에 더함)로 HUD 작업 수 `N/5`에 넣는다. `TutorialMissionSettings._infoCallSeconds`를 60초로 늘려 1인 정보 변경 주기가 약 3분이다. 그다음 소생 구간은 `Gameplay`에서 복사한 `ItemSpawner`·`DefibrillatorStationSpawner`로 배터리 4개와 충전기를 놓고, `TutorialCorpse`(플레이어 외형, `Standing Up.fbx` 첫 자세로 누움, 루트 이동 켬)를 재세동기로 살려야 다음 문이 열린다. 원본 미션·플레이어 외형 프리팹 구조나 `Mission.AssignExtraSpots`·`GeneratorMission` 부품 거리 필드가 바뀌면 생성기를 다시 실행한다.
- 추격 괴물은 AI 없이 `Monster.prefab` 외형과 `Monster.controller`의 `Speed`·`Attack` 파라미터만 쓰는 `TutorialChaser` 연출이다. 파라미터 이름이 바뀌면 생성기를 다시 실행하고 튜토리얼 담당에게 알린다.

## 시간제한 미션 옆 전화부스 (S15P31E107-431)

- 서버의 `MissionDirector.SpawnMissions`가 미션 배치 끝에 `TimedMissionBooths.MoveNear`를 불러 정보 교환형(밸브·보안 코드) 미션 옆 빈 벽으로 같은 층 부스를 옮기고 `MissionsPlacedOnServer`를 낸다. `TelephoneSpawner`는 같은 로드 이벤트에서 먼저 불려도 이 이벤트 뒤에 스폰한다(성웅 님 영역 `MissionDirector`, 전화부스 스폰 코드 공유). 빈 벽 판정은 `TempMapGenerator.TelephoneFits(위치, null)`로 미션 장치까지 포함해 본다.
- `MissionSettings.asset`의 정보 교환 인원 계수를 2·3·4명 1.2/1.0/0.9 → 1.5/1.3/1.2로 올렸다. 부스가 장치 옆으로 오며 줄어든 주기를 메우기 위해서다. 1명 3, 막바지 배율 0.6은 그대로다.

## 플레이어 상호작용 탐색 (S15P31E107-540)

- 기본 상호작용의 주변 후보는 같은 시점에서 0.05초 간격으로 모은다. 정확히 조준한 대상, 거리, 시야, 벽 가림과 사용 가능 여부는 입력과 안내가 요청할 때 공통 경로에서 확인한다. 임시 검증 소스와 로그는 저장소 밖 `outputs/yunji-player-performance-checks/`에 둔다.

## 기능 간 약속

- 게임 실행 아이콘은 `Assets/_Project/UI/Branding/PhoneBoothIcon.png`의 P 로고(180×180, 검은 바탕·투명 모서리)를 기본·Standalone 전체 크기 슬롯에서 사용하며 NPOT 축소 없이 가져온다. Unity 기본 스플래시는 꺼 둔다. 새 빌드를 배포한 뒤 Velopack 최초 실행·업데이트 재실행 콜백에서 실행 파일과 기본 바탕화면·시작 메뉴 `PHONE BOOTH.lnk`의 변경을 Windows에 알린다. 알림 실패는 게임 시작을 막지 않는다. 임의로 옮기거나 이름을 바꾼 바로가기·작업 표시줄 고정 아이콘의 갱신은 보장하지 않는다(S15P31E107-428, S15P31E107-452).

- 전화기 액정의 지도·층·회선 점검·메모 텍스트는 `FrontendFonts/Telephone`을 사용하며 한글·영문 모두 `UI/Fonts/Monoplex/Telephone-MonoplexKR.asset`을 참조한다. 동적으로 복제되는 층·지도 표식도 전화기 프리팹의 글꼴을 상속한다. 공용 `UI`와 손 PDA의 `PDA` 항목은 기존 글꼴을 유지한다. 원본 Monoplex KR Regular 1.1.0 TTF·OFL 1.1 고지와 SDF 설정은 폰트 폴더 README를 따른다(S15P31E107-401).
- 전화기 하단 안내는 전용 프리팹의 폭 550·자동 크기 24~30·자동 줄바꿈 해제를 사용한다. 수화기 안내의 명시적인 두 줄은 유지하며, 닫기 키는 한영 `pdaReceiverHint`의 `{pdaKey}`로 현재 설정을 표시한다(S15P31E107-401).
- 전화기 지도 요소는 `TelephoneMemoView.BindMap`에서 실행 중 별도 표시 그룹으로 묶는다. 수리 메모·회선 점검을 볼 때 지도 제목·층·범례·안내와 입력을 숨기고, 지도 복귀·화면 종료·미션 사용 불가 시 복원한다. 미션 패널은 이 지도 그룹 바깥에 유지한다(S15P31E107-401).
- 전화기 공통 2탭은 높이 96·양옆 여백 20·상단 여백 16이며 클릭 영역도 헤더 안의 양쪽 절반을 따른다. 미션 탭에서만 켜지는 불투명 `Mission background`가 액정 전체를 채워 지도 숨김 뒤의 초록 띠·투명한 틈을 막는다. 지도 복귀·종료 시 배경을 끄며 교환기 생성 도구에도 같은 구조를 유지한다(S15P31E107-401).
- 수리 메모 배선 표는 글자 크기 40·행 높이 1.35em, 실제 배선 이름 최대 폭과 0.35em 간격을 기준으로 화살표·숫자 열을 정렬한다. 하단 전달 안내만 90% 크기이며 한영 모두 공백 개수로 열 위치를 맞추지 않는다(S15P31E107-401).

| 약속 | 제공 → 사용 | 내용 | 티켓 |
| --- | --- | --- | --- |
| 결과·ESC·확인 창·서버 안내 외형 | 메뉴 UI → 기존 게임·설정·서버 확인 흐름 | 기존 컨트롤러 참조·버튼 이벤트와 서버·엘리베이터 조건을 유지한다. ESC만 `UI/Frontend/PausePlayerRow` Variant를 사용하며 공용 `LobbyPlayerRow`는 보존한다. `BetaServerGate`의 메시지·재시도·종료 UI는 `Resources/Frontend/ServerNotice.prefab`이 제공한다. 관전·HUD·PDA는 이 후속 변경 범위 밖이다. 로컬 Host의 UI 흐름·한영·화면비를 확인했으며 실제 승리·다음 라운드·외부 4클라이언트·배포 빌드는 미검증이다. | S15P31E107-400 |
| 메인 화면 버전 (`Application.version`) | 빌드·배포 → 메뉴 UI | `MainMenuController`가 `opening/Canvas/MenuActions/VersionLabel` 참조를 소유하고 활성화마다 `v{Application.version}`을 표시한다. CI의 `RELEASE_VERSION`은 Unity 빌드와 Velopack 패키지에 동일하게 적용하며 수동 빌드도 Player Settings Version과 `--packVersion`을 맞춘다. 업데이트 후 재시작한 실제 빌드의 버전을 사용한다. | S15P31E107-400 |
| `GET /api/game/status`(`GameController`, `app.game.open`), `BetaServerGate` | 백엔드 → 게임 시작화면 | 게임 exe는 시작화면이 처음 열릴 때 이 주소가 `{"open":true}`를 5초 안에 돌려줘야 메뉴를 쓸 수 있다. 응답 형식을 바꾸면 게임이 막힌다. 베타 열고 닫기는 서버 `.env`의 `GAME_OPEN`. 에디터는 확인하지 않는다. [배포 문서](deployment.md#베타-exe-열고-닫기-s15p31e107-392) | S15P31E107-392 |
| `MimicVoiceMemory.Record`·`Clear` | 음성 → 괴물 | `ProximityVoice`의 `PlaybackBoost`가 받은 다른 사람 목소리를 듣는 사람별 증폭·통화 처리 전에 `MimicVoiceMemory.Record(말한 사람, 샘플, 주파수, 채널)`로 넘기고(말한 사람과 듣는 사람이 모두 살아 있을 때만. 사망자 대화가 흉내로 새지 않게 한다), 방을 나갈 때(`StopMic`) `Clear()`한다. 메모리에만 사람별 최근 발화 4개(각 최대 3초)를 두며 디스크에 쓰지 않는다. `MonsterVoiceMimic`(Monster.prefab)이 추격하지 않는 동안(순찰·조사·수색) `MimicCheckInterval`(5초)마다, 같은 층 `MimicListenerDistance`(20 m) 안에 산 사람이 있을 때만(S15P31E107-450) `MonsterSettings`의 확률(0.3)·쿨다운(30초)으로, 산 채로 말한 적 있고 근처에 그 목소리를 들을 다른 사람이 있는 사람 하나를 골라 RPC로 알리고(S15P31E107-437), 각 피어가 이 기록으로 괴물 위치에서 재생한다. 재생은 근거리 음성과 같은 규칙(`ProximityVoice.BoostReceivedVoice` 증폭·플레이어별 볼륨, `ProximityVoiceOutput.ProximityVolume` 소리 길·(1 - t)² 감쇠(최대 40 m)·벽 먹먹함, 설정 Voice 음량, 사망자에게는 안 들림)을 쓴다(S15P31E107-469). 흉내 당한 본인에게는 들리지 않는다. 음성 수신 경로를 바꾸면 이 두 호출을 유지한다. | S15P31E107-405, S15P31E107-437, S15P31E107-450 |
| `EscapeResultScreen.IsSuccessfulResultShowing` | 결과 UI → 음성 | 서버가 성공 결과를 표시한 동안에만 true이며 화면 파괴 시 false로 초기화한다. 이때 `ProximityVoice`는 생존·사망 음성을 전원에게 전달하고 `ProximityVoiceOutput`은 거리·층·전화 필터 없이 설정 음량으로 2D 재생한다. 전화 추가 증폭은 끄고 사람별 음량은 유지한다. 실패 결과와 다음 판은 기존 규칙을 따른다. 사용자가 결과 화면 예외에 한정해 음성 파일 수정을 승인했다. | S15P31E107-344 |
| 백엔드 개발 환경 | 백엔드 → 기능 개발 | `backend/`는 Java 21·Spring Boot 4.1.2·Gradle Wrapper 기반의 별도 Spring Web MVC 프로젝트다. 기본 개발 포트는 8080이며 실행·빌드 방법은 `backend/README.md`를 따른다. 공지·랭킹·메인 요약 읽기 API, 회원가입·로그인 API(`users.is_admin` 기본 false, 관리자 `admin@phonebooth.com`은 시작 시 자동 생성, 배포 비밀번호는 서버 `.env`의 `ADMIN_PASSWORD`)와 JDBC 저장소, 관리자 전용 공지 작성·수정·삭제와 자유게시판(글·댓글, 수정은 작성자, 삭제는 작성자·관리자, 회원당 대상마다 한 번인 글·댓글 좋아요, 갤러리 category(screenshot·fanart)와 이미지 업로드 `app.uploads.dir`·compose `uploads` 볼륨, 본문 중간 이미지 `POST /board/images`) API를 제공한다. 로컬은 파일 H2, 테스트는 메모리 H2, compose의 prod 프로필은 PostgreSQL과 Docker secret을 사용한다. 게임 결과는 `POST /game/results`(S15P31E107-413)로 받아 `game_results` 원본과 `player_stats` 랭킹에 더한다. 랭킹·개인 전적에는 계정 결과만 집계하고, 게스트 결과는 전적(게임 단위)에만 보인다(S15P31E107-424). 게임 계정 로그인은 사이트 GAME START의 1회용 실행 코드(`/auth/launch-code`)로 하며, 게임 안 닉네임은 계정(게스트는 `guest####`)으로 고정된다(`PlayerAccount`, 로비 닉네임 입력 숨김, S15P31E107-423). `schema.sql`은 없는 테이블만 생성하며 초기 데이터를 넣지 않는다. | S15P31E107-328, 342, 352, 354, 367 |
| GitLab CI 러너 | 개발 도구 → 백엔드 | EC2의 GitLab Runner `ec2-backend-runner`(태그 `backend-linux`, docker executor, 기본 이미지 `eclipse-temurin:21-jdk`)가 `.gitlab-ci.yml` 작업을 실행한다. lint는 로컬 훅이, 테스트·빌드·배포는 CI가 맡는다. `backend-verify` 작업은 `backend/` 변경이 있는 MR과 `develop`·`master` 푸시에서 자동으로 `gradlew --no-daemon test bootJar`를 실행해 JUnit 결과·실행 JAR(1주일)를 보관하고, MR에서는 `backend-image-check`가 Docker 빌드를 확인한다. GitLab 'Pipelines must succeed'로 실패 시 머지를 막는다. CI는 lint를 돌리지 않는다. LFS 본문은 받지 않는다(`GIT_LFS_SKIP_SMUDGE`). `runner-smoke`는 수동 실행 전용이다. `master` 푸시는 웹 작업 없이 `game-release`(GameCI `unityci/editor` 이미지, Unity 라이선스 CI 변수 필요)와 `game-release-pack`(.NET SDK 이미지, 패키징·업로드)만 실행해 게임 설치본을 배포한다([Velopack 문서](velopack.md#master-자동-배포-game-release)). Unity 에디터 버전을 바꾸면 이 작업의 이미지 태그도 바꾼다. | S15P31E107-330, 331, 332 |
| 백엔드 자동 배포 | 개발 도구 → 백엔드·클라이언트 | `develop` 머지 시 CI `deploy-backend`가 `backend/Dockerfile` 이미지를 EC2 Docker Compose 프로젝트 `game-server`(`deploy/compose.yaml`: PostgreSQL 18 `db` + `backend` 8080)에 올리고 `/actuator/health`로 확인한다. 서버 `compose.yaml`은 CI가 덮어쓰므로 저장소 파일을 고친다. DB 비밀번호는 서버 `postgres_password.txt`(Docker secret)에만 있다. 백엔드는 서버 안 `127.0.0.1:8080`에만 열리고 외부 주소는 `https://k15e107.p.ssafy.io/api/`. 절차·되돌리기는 `docs/development/deployment.md`. | S15P31E107-336 |
| 게임 공식 사이트 | 웹 → 전원·기획·백엔드 | `frontend/`는 PHONE BOOTH 공식 사이트(React·Tailwind CSS 4·React Router, 반응형)다. 게임 시작 버튼은 `phonebooth://play` 스킴으로 설치된 게임을 실행하므로 **게임 설치기가 이 스킴을 Windows에 등록해야 한다**. 메인(`/`)은 게임 시작·최신 소식 5개·상위 랭킹 5개와 바로가기를 보여 주고, `/about`·`/notices`·`/notices/:id`·`/board`(자유게시판, 글 상세의 좋아요·댓글은 새로고침 없이 화면 상태만 갱신, 본문 중간 이미지)·`/gallery`(예전 미디어를 합친 공식·회원 스크린샷·팬아트, `/media`는 여기로 이동)·`/ranking`·`/guide`·`/download`는 별도 페이지이고 없는 주소는 게임 분위기 404 페이지다. 이미지 업로드 크기는 컨테이너·호스트 Nginx `client_max_body_size 6m`과 백엔드 5MB 제한을 함께 바꾼다. 콘텐츠 읽기 API(`/api/home`, `/api/notices`, `/api/notices/:id`, `/api/rankings`)와 페이지 응답 계약은 `frontend/README.md`를 따른다. 프록시는 `/api/`를 제거한다. 데이터 없음과 서버 오류를 구분하며 가짜 데이터를 넣지 않는다. 로그인·회원가입은 `/api/auth/*`(계약은 `backend/README.md`). 문구는 `src/content.ts`, 색·폰트 토큰은 `src/index.css`의 `@theme`. `develop` 머지 시 CI `deploy-frontend`가 Nginx 이미지(`frontend/Dockerfile`)로 compose `web` 서비스(80)에 올린다. 다운로드 버튼은 서버 `downloads/releases.win.json`(Velopack 릴리스 목록)에서 최신 버전을 읽어 `PhoneBooth-win-Setup.exe`를 받게 하고, 게임 설치기(`VelopackStartup`)가 `phonebooth://`를 등록한다([Velopack 문서](velopack.md)). 설치본 파일 이름(`packId PhoneBooth`)을 바꾸면 사이트도 함께 바꾼다. 사이트 주소는 `https://k15e107.p.ssafy.io/`(호스트 Nginx가 HTTPS를 맡고 컨테이너는 127.0.0.1:8081), 백엔드는 같은 도메인의 `/api/`. | S15P31E107-337, 342, 352, 354, 367, 394 |
| Java·TypeScript 커밋·푸시 검사 | 개발 도구 → 전원 | `tools/git-hooks/run-lint`가 Unity C#에 더해 `backend/`(Spotless·Checkstyle)와 `frontend/`(ESLint 10·Prettier)를 검사한다. 커밋 때는 index 내용을 자동 수정·재검사하고 남은 오류는 커밋을 막는다. 푸시 때는 원격에 없는 커밋 중 해당 폴더가 바뀐 커밋만 검사하며 기존 커밋을 고치지 않는다. 해당 폴더 변경이 없으면 도구를 실행하지 않는다. 필요한 도구: JDK 21, Node.js 22.13+·`cd frontend && npm ci`. `frontend/`는 React 19·Vite 8·TypeScript 5.9 앱 뼈대(S15P31E107-333)이며 실행·빌드는 `frontend/README.md`를 따른다. 사용법은 `docs/development/code-quality.md`. | S15P31E107-328 |
| 공포 UI 외형 에셋 | UI → 프런트엔드·게임플레이 UI | 검붉은 강조색은 `#88322C`, 본문은 회색 계열을 쓴다. `Art/UI/Frontend/`의 표지 버튼 상태·짧은 사각 슬라이더 손잡이와 `Art/Materials/UI/`의 머티리얼을 `.meta`와 함께 유지한다. `RoundResultScreen/EscapeWarning`의 Animator는 CanvasGroup 알파만 1.2초 주기로 1↔0.25 변경하며 입력을 가리지 않는다. 경고 표시 조건·출발 대기 3초·실패 결과 표시 7초·PDA와 결과의 코드 고정 상태색은 기존 동작을 유지한다. | S15P31E107-290 |
| 같은 방의 닉네임 유지 | 로비·네트워크 → 다음 로비·게임 UI | 서버가 게임 시작 때 `PlayerSpawner.RememberSeats`로 저장한 닉네임·자리를 로비의 `LobbyRoster`가 복원한다. 복귀 후 서명은 다시 받으며, 변경한 닉네임은 다음 게임 시작 때 갱신한다. 방 나가기·새 방 생성 때만 저장한 참가자를 지운다. | S15P31E107-299 |
| 공통 라운드 결과·탈출 경고 | `ElevatorSync` → 결과 UI·ESC 메뉴 | 서버가 종료 순간의 닉네임·자리·탈출/사망/낙오와 개인 기록(`MissionsDone`·`Hits`·`SurvivalSeconds`·`Distance`·`CallSeconds`, 서버 `RoundStats` 집계, 사이트 전적용, S15P31E107-439)과 칭호용 `Mimicked`·`Chased`·`DiedInCall`(S15P31E107-442)을 `RoundPlayerResult[]`로 확정하고 자리 순서대로 전원에게 전송한다. `RoundResultScreen`은 탈출 성공/실패·스테이지·시간, 닉네임 옆의 선명한 상태 낙인, 오른쪽 대표 칭호 하나와 선정 기준을 표시한다. 서버 결과 배열에 `RoundTitles.Compute`를 적용하고 표 우선순위의 첫 칭호만 표시하며 동점·0점 제외를 유지한다. 도장이 정착한 뒤에만 칭호를 표시하며 로컬 참가자만의 강조나 자체 집계는 넣지 않는다. 성공 시 방장 진행 버튼·참가자 승인 대기 문구와 실패 시 7초 복귀 안내를 유지한다. `DepartureAt`은 서버 시각의 출발 예정 시각이며 취소·결과 표시 때 0으로 돌린다. `GoalReached`가 켜지면 생존자에게 문 열림 안내를 판마다 한 번 3초간 표시한다. 출발 카운트다운은 밖에 있는 생존자에게 우선 표시하며 취소 후 문 열림 안내를 다시 시작하지 않는다. 안내는 입력·커서·화면 배경을 바꾸지 않는다. 결과 표시 중에만 `EscapeResultScreen.IsShowing`·플레이어 입력 차단을 켜고 ESC 메뉴 열기를 막으며 씬 종료 때 해제한다. 기존 3초 출발 대기를 유지한다. 성공 결과는 방장 선택을 기다린 뒤 로비 없이 다음 `Gameplay`로 이동하며, 실패 시 전멸 대기와 결과 표시 7초 뒤 `Lobby`로 복귀한다. | S15P31E107-299, S15P31E107-329, S15P31E107-439, S15P31E107-442, S15P31E107-400 |
| 사망자 관전 UI·괴물 시점 | 플레이어·음성 → UI | `PauseMenu.prefab`의 `SpectatorHud`가 로컬 `FirstPersonPlayerController.IsSpectating`·`IsSpectatingMonster`·`SpectatedPlayer`를 읽어 상단 상태·사망자 이름·하단 키 안내를 표시한다. `SpectatedPlayer`는 사망 직후 자기 시점·괴물 시점·유효한 생존자 부재 시 null이며, 유효한 대상은 `{playerName} 관전 중` / `Spectating {playerName}`으로 표시한다. 사망자 목록 위에는 기존 UI의 암적색 `#88322C`로 `사망` / `DEAD` 제목을 둔다. 이름은 `PlayerNames.InGame`, 발화는 `ProximityVoice.IsSpeaking`의 실제 로컬 VAD 통과·수신 프레임 기록(0.3초 유지)을 사용하며 발화 종료 후 0.2초 기준으로 밝기를 부드럽게 복원한다. 본인 포함 사망자만 자리 순서로 표시하고 생존자와 메뉴 화면에서는 숨긴다. 관전 중 기존 체력·인벤토리·배터리 부족 표시는 숨긴다. `spectator.previous/next/monster`는 사망 전용 키 설정(기본 A/D/F)이며 F를 누를 때만 기존 관전 카메라가 괴물 눈높이·동기화된 방향을 따른다. A/D·오비트는 괴물 관전 중 보존하고 해제 시 유효한 생존자 또는 직전 안전 시점으로 복귀한다. | S15P31E107-277, S15P31E107-313 |
| 괴물 관전용 읽기 값 | 괴물·네트워크 → 로컬 관전 | `MonsterVision.EyePosition`은 모든 피어에 있는 설정 에셋의 눈높이와 현재 Transform만 계산한다. `MonsterVentSync.IsInVent`는 기존 `_inVent` NetworkVariable의 읽기 값이다. 서버 전용 `MonsterBrain.IsInVent`·AI 상태를 클라이언트 관전 판정에 사용하지 않는다. 사용자 최종 선택에 따라 환풍구 진입·눈 위치의 벽 겹침·괴물 제거 시 생존자 관전으로 복귀한다. 마지막 안전 시점에서 대기하지 않으며 위치 전환은 보간하지 않는다. 화면의 상태·키 안내·설정 이름은 '괴물시점'으로 표시한다. 모델 가림은 로컬 Renderer의 `forceRenderingOff`만 보관·복원하고 서버가 정한 `enabled`는 바꾸지 않는다. AI·스폰·이동·공격과 음성 채널 규칙은 유지한다. | S15P31E107-277 |
| HUD 사망 불투명도 | HUD → 플레이어 상태 표시 | `HUDCanvas`의 `HudController`가 로컬 `PlayerHealth.IsDead`를 읽어 `StatusHUD`·`InventoryHUD` CanvasGroup 알파를 생존 1, 사망 0.4로 맞추고 관전 카메라가 활성화되면 둘 다 숨긴다. `HotbarView`는 `InventoryHUD` 아래 템플릿과 같은 부모에 4칸을 복제한다. 상호작용 안내·경고·피격 화면 효과는 이 그룹 밖에 두며 배터리 부족 경고도 관전 중에는 숨긴다. | S15P31E107-212, S15P31E107-277 |
| `NetworkSession.StartHost(string roomName, string password)` | 네트워크 → `MainMenuController`(opening) | 릴레이 방을 만들고 `Lobby` 씬으로 이동한다. `Task`를 반환하며 실패 시 예외를 던진다. 방 만들기 창의 자물쇠 버튼을 눌러 비밀번호를 입력한다. 잠금을 풀면 입력한 비밀번호를 지우고 입력창을 닫는다. 비밀번호가 걸린 방도 목록에 표시되며 `HasPassword`에 따라 자물쇠를 표시한다. 목록에서 참가하면 세션 ID와 입력한 비밀번호로 입장한다. 두 경우 모두 참가 코드가 발급된다. 방 이름은 1~32자(기본 닉네임), 비밀번호는 비우거나 8~64자(`IsValidRoomName`·`IsValidPassword`로 검사). 세션 속성 `channel`(String1 색인)은 `NetworkSession.Channel`("1")이다. | S15P31E107-105, S15P31E107-486, S15P31E107-497, S15P31E107-592 |
| 방 만들기 비밀번호 입력 `RoomPasswordInputField` | 시작화면 → `NetworkSession.StartHost` | 자물쇠를 닫으면 영문·숫자·ASCII 특수문자 8~64자의 비밀번호가 필요하다. 입력과 붙여넣기에서 공백·한글을 걸러내고, 눈 버튼으로 표시를 전환한다. 입력창을 닫으면 마스킹을 복원한다. 기존 방의 비밀번호는 참가 화면에 그대로 입력할 수 있다. | S15P31E107-604 |
| `NetworkSession.JoinGame(string joinCode, string password = null)` | 네트워크 → `MainMenuController`(opening) | 참가 코드로 방에 들어간다. 방에 비밀번호가 설정되어 있으면 코드 입장 화면에서 함께 입력한다. `Task`를 반환하며 실패 시 예외를 던진다. | S15P31E107-105, S15P31E107-592 |
| `NetworkSession.QueryRooms()`, `JoinRoom(string sessionId, string password)` | 네트워크 → `MainMenuController`(opening) 방 목록 | `QueryRooms`는 채널 1의 공개 방 가운데 빈자리가 있고 게임 중이 아닌 방을 최근 생성 순으로 최대 20개 돌려준다(`IList<ISessionInfo>`). `JoinRoom(sessionId, password)`는 목록의 세션 ID로 참가하며 비밀번호 방(`ISessionInfo.HasPassword`)은 비밀번호 입력 창을 거친다. 참가 요청이 Unity의 횟수 제한에 걸리면 1.25초 뒤 한 번 다시 시도한다. 시작화면 `작업 시작` 버튼이 여는 `StartPanel`에 방 만들기·코드로 입장(기존 `JoinCodePanel`) 버튼과 목록이 있으며, 열려 있는 동안 3초마다 다시 조회한다. 행은 `UI/Frontend/RoomListRow.prefab`(`RoomListRow`)이다. | S15P31E107-486, S15P31E107-604 |
| `NetworkSession.SetLocked(bool)` | 네트워크 → `LobbyRoster` | 방장만 세션 잠금을 바꾼다(`async void`, 실패는 로그). `LobbyRoster`가 서버에서 게임 씬으로 넘어갈 때 `true`, 로비 스폰 때 `false`로 호출해 게임 중에는 목록·참가 코드로 들어올 수 없다. 세션 없는 튜토리얼·로컬 테스트에서는 아무 일도 하지 않는다. | S15P31E107-486 |
| 조준 강조 `InteractionAimGraphic`·`HudController.SetAimTarget` | HUD → 모든 `IInteractable` | `InteractionPrompt`가 고른 상호작용 대상(`FindInteractionCollider`)마다 화면 중앙 작은 원 조준점과 충돌체 둘레의 모서리 테두리를 그린다. `CanInteract`가 참이면 연두색(#B7DE62), 정보 안내만이면 회백색이다. 충돌체 화면 크기가 가로·세로 40%를 넘으면(문·전화부스) 테두리 없이 조준점만 그린다. 배전반 플러그 보유 중 단자 강조는 기존대로 같은 그래픽을 쓴다. 기능 코드에서 별도 강조를 만들지 않는다. | S15P31E107-453, S15P31E107-505 |
| `NetworkSession.LeaveGame()` | 네트워크 → 로비 UI | 세션에서 나가 네트워크를 끄고 `opening`으로 돌아간다. 방장이 나가 연결이 끊긴 참가자도 자동으로 `opening`으로 돌아간다. 방장도 Relay 연결 실패(Transport failure) 등으로 자기 연결이 끊기면 `opening`으로 돌아간다. 나갈 때 `UnityTransport.UseWebSockets`를 꺼서 튜토리얼 로컬 호스트는 WebSocket 없이 연다. | S15P31E107-108, S15P31E107-519 |
| Relay 프로토콜 선택 `RelayProtocolFallback` | 네트워크 → 방 만들기·참가 | 방장·참가자 모두 게임을 켤 때 `Bootstrap`이 `NetworkSession.CheckRelayProtocolInBackground`로 로그인 후 시험용 Relay 할당에 DTLS(UDP)로 5초 동안 붙어 보고, 되면 기존과 같은 DTLS로, 안 되면(UDP를 막는 학교·회사 망) WSS로 방을 만들거나 참가한다. 주의: WSS는 게임이 3초 이상 멈추면 Relay 서버가 연결을 끊는다. 빌드는 게임 시작 때 1초 넘게 멈추지 않아 WSS 방장·참가자 모두 유지되지만, MPPM은 씬 로딩이 5초 이상 멈춰 WSS 플레이어가 게임 시작 직후 끊기므로 WSS 확인은 빌드로 한다. 매 실행 다시 확인하며 결과는 `Application.persistentDataPath/relay-wss` 파일로 남겨 확인하지 못할 때(할당 요청·로컬 바인드 실패, 이미 Relay 없는 호스트가 시작됨, 예외)만 지난 결과를 쓴다. 확인용 드라이버를 만든 같은 프레임에 Transport 연결 정보를 되돌리고, WSS로 방 만들기·참가가 실패하면 `UseWebSockets`도 바로 끈다. WSS를 쓸 때만 `UseWebSockets`를 켜고 `WithNetworkOptions(RelayProtocol.WSS)`를 넘긴다. 세션을 만든 뒤 취소하고 다시 붙는 방식은 SDK가 취소된 세션 네트워크를 로비 이벤트로 다시 시작해 충돌하므로 쓰지 않는다. 확인 결과는 `Player.log`의 `[RelayProtocolFallback]` 줄로 볼 수 있다. | S15P31E107-519 |
| Relay 지역 선택 `RelayRegionSelector`, 핑 측정 `NetworkLatency` | 네트워크 → 방 만들기·통계 HUD | 방장은 `NetworkSession.StartHost`에서 `RelayRegionSelector.ChooseAsync`로 Relay 지역을 직접 골라 `WithRelayNetwork(region)`에 넘긴다(지역을 넘기면 SDK는 QoS 선택을 건너뛴다). 지역 목록(`ListRegionsAsync`)에 QoS 측정(`GetSortedRelayQosResultsAsync`)으로 지연이 가장 낮은 지역을 고르고, 측정이 실패하거나 비면(UDP를 막는 망) SDK 기본 지역인 미국 중부(한국 측정 180ms) 대신 도쿄 `asia-northeast1`(39~41ms)로 할당한다. 서울 지역은 없다. 결과는 `[RelayRegion]` 로그 한 줄로 남는다. 통계 HUD의 핑은 `RuntimeDiagnostics`가 `UnityTransport.GetCurrentRtt`를 바로 읽지 않고 `NetworkLatency.TryGetRtt`를 쓴다. `NetworkLatency`는 실행 시 자동 생성돼 연결 중 0.5초마다 1바이트 신뢰 전송 이름 메시지 `LatencyKeepalive`를 서버↔참가자 양방향으로 보내(받는 핸들러 없음, Netcode가 버림) 로비처럼 보낼 게 없을 때도 RTT 측정이 멈추지 않게 하고, 매 프레임 읽은 RTT(방장은 참가자 중 최대)의 최근 2초 최솟값을 돌려준다. 순간값은 양쪽 프레임 대기만큼 들쭉날쭉하고(도쿄 Relay 실측 82~264ms) 최솟값이 실제 망 왕복(약 80ms)에 가장 가깝다. | S15P31E107-527 |
| `NetworkSession.JoinCode` | 네트워크 → UI | 현재 방의 참가 코드. 방에 들어가기 전에는 `null`이다. 로비가 먼저 열려도 `JoinCodeChanged`를 받아 실제 코드를 표시한다. | S15P31E107-105, S15P31E107-604 |
| 로비 비밀번호 복사 | `NetworkSession` → `LobbyView` | 비밀번호를 설정한 방장은 로비 참가 코드 옆의 `비밀번호 복사`를 눌러 클립보드에 복사할 수 있다. 복사용 값은 방장 클라이언트의 메모리에만 두고 방이 종료되거나 나갈 때 지운다. | S15P31E107-604 |
| `NetworkSession.MaxPlayers` | 네트워크 → 로비·스폰·UI | 방 정원. Bootstrap 씬 `Bootstrap` 컴포넌트의 `Max Players`(정식 4)로 정하고 상수가 아니다. 테스트 때 늘리면 로비 도장 자리(`LobbyRoster.Stamp Slot Count`, 4)를 넘는 자리는 입장 시 자동 서명되고, 맵 스폰 자리(Spot_1~4)를 넘는 인원은 엘리베이터 안 두 열 사이에 앞뒤로 스폰된다. | S15P31E107-254 |
| `Art/Animations/Player/FlashlightHold.anim`, `FlashlightArm.mask`, `FlashlightRightArm.mask` | 아트 → 플레이어 | 손전등을 든 왼팔 자세. 손전등은 오른손에 들므로 `NetworkPlayer.controller`의 `Flashlight Arm` 레이어(기본 가중치 0, 켜져 있는 동안 `FlashlightModel`이 0.25초에 걸쳐 1로 올림)가 이 클립을 좌우 반전(Mirror)하고 `FlashlightRightArm` 마스크로 오른팔만 덮어쓴다. 왼팔 마스크 `FlashlightArm`은 원본 그대로 둔다. | S15P31E107-205 |
| 감정 표현 `PlayerEmotes`·`EmoteWheel`, `emote.wheel` | 플레이어 → UI·애니메이션 | `FirstPersonPlayerController`가 실행 시 플레이어 루트에 `PlayerEmotes`를 추가한다. 키 행동 `emote.wheel`(기본 T, `ControlActions/EmoteWheel.asset`)로 화면 가운데 원형 선택 창을 열고 마우스 방향+왼쪽 클릭으로 고른다(가운데·오른쪽 클릭·T는 닫기). 창이 열린 동안 커서만 풀고 `InputBlocked`는 건드리지 않으며, 다른 화면이 커서를 다시 잠그면 창을 닫는다. 재생 값은 소유자 쓰기 `byte` NetworkVariable(0 없음, 1부터 `PlayerEmotes.Catalog` 순서)이라 순서를 바꾸지 않고 뒤에 추가한다. 동작은 `NetworkPlayer.controller`의 마지막 레이어 `Emote`(전신 Override, 기본 가중치 0, 0.25초 보간)에 Catalog의 State와 같은 이름의 상태로 둔다. 쉿 댄스(`Shush`, `EmoteShushDance.anim` 5초 반복, 참고 `Assets/pajama_dance.gif` 4.59초: 쉿 유지 좌우 흔들기·바운스 → 작은 스텝 8번으로 한 바퀴 → 쉿 풀고 마무리 → 쉿 복귀)는 근육 곡선 Humanoid 클립이라 괴물 등 다른 Humanoid 아바타도 그대로 쓸 수 있고, 발은 IK 목표로 고정하므로 그 상태는 Foot IK를 켠다. 이동·앉기 상태·시체 운반·피격·사망·`InputBlocked`이면 끝나고, 한 번 하는 동작은 끝까지 재생하면 끝난다. 재생 중 내 시점은 3인칭 궤도 카메라(거리 2.6 m, 벽 앞까지 당김)로 바꾸고 몸을 보이며, 모델 발 높이 보정은 멈춘다. 이름은 `Frontend`의 `keyEmoteWheel`·`interactionEmoteWheel`·`emote*` 키다. | S15P31E107-321 |
| 1인칭 몸 표시 `SetCharacterVisible`, `_firstPersonOnlyRenderers` | 플레이어 → 관전·감정 표현·래그돌 | 내 1인칭(`SetCharacterVisible(false)` + 입력 권한)에서는 `_firstPersonOnlyRenderers`(발목 입구를 막은 안전화 복사본 `FirstPersonBoot_L/R`)만 켜고 나머지 몸·장비는 끈다. 다른 플레이어 모델을 관전 중 숨길 때(`false`, 입력 권한 없음)는 전부 끈다. `true`(3인칭·사망)에서는 1인칭 전용 렌더러를 끄고 원래 전신을 켜며, 래그돌이 렌더러를 켜도 `LateUpdate`에서 1인칭 전용 렌더러를 다시 끈다. 1인칭 전용 렌더러는 그림자를 드리우지 않는다. 아래쪽 시점 한계는 `NetworkPlayer.prefab`의 `_maximumPitch` 70°이고, 모델 발 높이 보정은 `_ankleAboveSole`(0.11 m)만큼 밑창을 바닥에 맞춘다. 캐릭터 외형을 바꾸면 이 렌더러 목록과 값을 함께 갱신한다. | S15P31E107-351 |
| 씬 이름 `opening`, `Lobby` | 메인 메뉴·네트워크 | Bootstrap의 `First Scene Name`이 `opening`을, `NetworkSession`이 `Lobby`를 연다. 바꾸면 빌드 목록과 이 설정·코드도 함께 바꾼다. | S15P31E107-198 |
| `LobbyRoster.WorkStartRequested` | 로비 → 게임 시작 흐름 | Lobby 씬의 `LobbyRoster`가 서버에서만 발생시킨다. 전원 서명한 상태에서 방장이 작업 시작을 누르면 한 번 알린다. 문 열림·씬 이동은 받는 쪽이 한다. | S15P31E107-108 |
| `LobbyRoster.Members`, `RepairTarget` | 로비 → 게임 시작 흐름·미션 | 참가자 ID·서명 여부·자리 번호(`Seat`, 0부터 `MaxPlayers`-1, 나간 자리는 다음 참가자가 채움)·닉네임(`Nickname`, `FixedString64Bytes`), 현재 스테이지의 탈출 목표 개수(`MissionSettings` 스테이지 값, 기본 시작 단계 1의 목표 4개). 모든 피어에서 읽을 수 있다. `SetNicknameRpc`는 요청자 자신의 이름만 서버에서 갱신한다. 앞뒤 공백을 제거하고 1~16자, 제어 문자·꺾쇠 없는 이름만 허용한다. 내 로비 행에서 변경 버튼 또는 Enter로 적용하며 다른 참가자 행은 기존 음성 조절을 쓴다. 닉네임은 현재 방에서 유지한다. | S15P31E107-108, S15P31E107-273, S15P31E107-277 |
| `PlayerVoiceVolumes.Get(ulong clientId)` | 로비 UI → 음성 | 로비 왼쪽 슬라이더로 정한 플레이어별 음성 볼륨(0~1, 기본 `DefaultVolume` 0.5). `ProximityVoice.PlaybackBoost`가 받은 목소리에 `10 × 이 값`(기본 5배, 통화 상대는 2배 더)을 곱하고 큰 소리만 부드럽게 눌러 1을 넘지 않게 한다. 설정의 Voice 볼륨은 `ProximityVoiceOutput`이 AudioSource 음량으로 곱한다(S15P31E107-310). `Changed`로 변경을 받는다. 방에 있는 동안만 유지되고 `NetworkSession.LeaveGame`에서 지운다(S15P31E107-292). | S15P31E107-108, S15P31E107-131, S15P31E107-310 |
| `Bootstrap` 씬에서 Play 시작 | 네트워크 → 전원 | NetworkManager가 Bootstrap에만 있다. `Scenes/Frontend/` 씬을 연 채로 Play하면 `FrontendPlayModeStart`가 Bootstrap부터 시작한다. 다른 폴더 씬에서 네트워크가 필요하면 Bootstrap에서 Play한다. | S15P31E107-105 |
| `VelopackStartup`, `Plugins/Velopack` | 배포 → 전원 | 게임 시작 때 씬보다 먼저(`SubsystemRegistration`) Velopack 시작 처리를 한다. 설치기가 설치·업데이트·제거 때 게임 exe를 특별 인자로 실행하므로 이보다 먼저 무거운 초기화를 넣지 않는다. `Velopack.dll`은 netstandard2.0 판 하나만 두고 Newtonsoft.Json·레지스트리 DLL을 따로 넣지 않는다(이유는 폴더 `README.md`). 검증은 Mono 기준이며 IL2CPP로 바꾸면 다시 확인한다. 자세한 내용은 `docs/development/velopack.md`. | S15P31E107-382 |
| 씬 이름 `Settings` | 설정 UI → 메인 메뉴 | `MainMenuController`가 Settings를 열고 뒤로 가기는 opening을 연다. 두 씬을 빌드 목록에 유지한다. | S15P31E107-202 |
| 공용 성능 설정 `ProjectSettings`·`QualitySettings`·`TimeManager` | 전체 | `runInBackground`를 켜 방장이 창을 벗어나도 게임이 멈추지 않는다(에디터는 영향 없음). 최대 허용 타임스텝은 0.1초라 긴 히치 뒤 물리·ML-Agents 스텝이 최대 5회만 몰린다. GPU 스키닝(Compute)을 쓰고 Ultra의 뼈 가중치는 4개다. 품질 6단계 모두 밉맵 스트리밍이 켜져 있지만 텍스처 임포트의 `Streaming Mipmaps` 플래그가 켜진 텍스처(현재 3장)만 적용되므로, 메모리를 줄이려면 텍스처 임포트 설정을 함께 바꿔야 한다. 이 설정을 바꿀 때는 팀에 먼저 공유한다. | S15P31E107-530 |
| `Gameplay` 기본 조명 | 맵 기준 → 게임 화면·설정 UI | `ProcGenTest`의 맵팀 기준에 맞춰 Gameplay의 환경광·반사·주 조명만 반영한다. 환경광은 단색 `(0.04, 0.045, 0.05)`, 반사 `0.25`, 주 조명 색 `(1, 0.96, 0.88)`·강도 `1.2`다. 설정 밝기 50%는 추가 보정 없는 중립값이다. 맵팀 테스트 씬·생성 코드·프리팹·데이터 원본은 수정하지 않는다. | S15P31E107-223 |
| `GameSettings.Current`, `GetKey(GameControlAction)` | 설정 UI → 플레이어·카메라·음성 | 감도·변경 키·마이크 장치를 읽는다. `Changed` 이벤트로 미리보기와 적용을 받으며, 실제 소비 기능에서 연결한다. | S15P31E107-202 |
| `KeyBindingHint`, `GameSettings.FormatKey`, `IsConfigurableAction` | 설정 UI → HUD·PDA UI | `LocalizeStringEvent`의 Smart String 변수 `key`에 현재 행동 키를 표시하고 재활성화 시에도 현재 값을 읽는다. 기존 이동·달리기·상호작용·앉기 7개와 `GameKeyAction` 등록 항목을 설정에서 제공한다. 구형 Slot1~4의 저장 인덱스 6~9는 유지하되 숨기고 중복 검사에서 제외한다. 손전등·배터리 교체·PDA는 공통 정의로 키 변경을 읽으며 새 키 행동은 아래 자동 연동 규격을 따른다. 실제 키보드 게임 조작 검증은 사용자가 진행한다. | S15P31E107-210, S15P31E107-259 |
| `GameControlAction.Crouch`, `GameSettings.Current.ToggleCrouch` | 설정 UI → 플레이어 입력 | 앉기 키 기본값은 LeftControl, 방식은 false(홀드)다. true는 토글이다. 기존 키 저장값의 순서를 유지한다. 사용자 확인에 따라 컨트롤러의 앉기 입력 연결만 추가했고, 플레이어팀의 속도·높이·카메라·천장 판정·네트워크 동작과 프리팹은 유지한다. | S15P31E107-227 |
| `GameSettings.Current.MicrophoneVolume` | 설정 UI → 로비·음성 | 내 마이크 입력 배율(0~1, 기본 1). `Changed`로 변경을 받고 송신 단계 한 곳에 적용한다. 설정 화면·저장·입력 테스트 막대까지 연결했고, 실제 음성 송신은 `ProximityVoice`가 마이크 배율(`VolumeMultiplier`)로 적용한다(S15P31E107-131). 로비 배치는 후속이다. 듣기용 `VoiceVolume`·`PlayerVoiceVolumes`와 구분하며 상세는 `docs/development/microphone-volume.md`를 따른다. | S15P31E107-221 |
| `AudioVolumeBinding` | 설정 UI → 오디오 | AudioSource에 붙여 Music/Effects/Voice를 지정한다. 원래 소스 음량에 해당 채널 설정을 곱하며, 전체 음량은 AudioListener에 적용한다. | S15P31E107-202 |
| `NoiseEvents.Emit(NoiseType, Vector3, int floor)` | 소음 이벤트 → 플레이어·전화·엘리베이터·미션·음성 | 괴물을 부르는 소리는 모두 이것으로 낸다. 서버에서만 호출한다. 소리를 내는 쪽은 반경을 넘기지 않는다. 층 번호는 1층 = 0이다(아래 괴물의 층 계산과 같다). | S15P31E107-150, S15P31E107-122 |
| `NoiseEvents.Emitted`, `NoiseSettings.CanHear(NoiseEvent, Vector3, int)` | 소음 이벤트 → 괴물 AI | 듣는 쪽이 `Data/Monster/NoiseSettings` 에셋으로 판정한다. 반경 기본값은 기획서 소음 표, 다른 층은 `반경 × 0.35^층차`, 거리는 높이를 뺀 수평 거리다. 생성된 맵이 있으면 `SoundRoomGraph`로 방·통로를 따라 잰다(벽·닫힌 문 너머는 덜 들린다). | S15P31E107-150, S15P31E107-225 |
| `MonsterTarget` | 괴물 AI → 플레이어 | 플레이어 프리팹 루트(발밑 기준)에 붙인다. `NetworkPlayer.prefab`에 붙어 있다. 사망 처리 쪽이 `IsAlive = false`로 바꾸면 괴물이 무시한다. 손전등 기능(S15P31E107-115)은 서버 쪽 플레이어 오브젝트에서 `IsFlashlightOn`을 켜고 끄고, 프리팹의 `Flashlight Aim`에 비추는 방향 Transform을 연결한다(비면 정면). 켜져 있으면 괴물이 30 m까지 보고, 불빛(18 m, 55°, `MonsterSettings`)이 닿으면 시야각 밖에서도 본다. 손전등 수치가 바뀌면 괴물 담당에게 알린다. 플레이어 조작(`FirstPersonPlayerController`)은 웅크리기 동기화 값이 바뀔 때 모든 피어에서 `IsCrouching`을 같이 바꾼다. 웅크리면 괴물이 1.5 m 대신 0.9 m(`MonsterSettings.CrouchTargetHeight`)를 보고, 머리·몸(그 높이의 0.6배) 중 하나라도 보이면 본 것으로 친다. 웅크린 키(1.1 m)가 바뀌면 괴물 담당에게 알린다. | S15P31E107-151, S15P31E107-106, S15P31E107-238, S15P31E107-410 |
| `Prefabs/Monsters/Monster.prefab` | 괴물 AI → 게임 흐름·맵 생성 | 괴물을 스폰할 때 이 프리팹을 쓴다. `NetworkObject`·`NetworkTransform`·`NetworkAnimator`(모두 서버 권한)가 붙어 있어 서버가 스폰하고 클라이언트는 위치와 애니메이터 상태를 받는다. `MonsterVentSync`가 환풍구 안 숨김과 환풍구 연출을 클라이언트에 보낸다(환풍구는 위치로 찾으므로 `MonsterVent`가 네트워크 오브젝트일 필요는 없다). 애니메이터 값·트리거는 서버에서만 쓰고, 트리거는 `NetworkAnimator.SetTrigger`로 보낸다. 외형은 플레이어와 같은 수리공 캐릭터다. `Apocalyptic character.prefab`의 Variant 구조와 루트 컴포넌트·네트워크 ID는 그대로 두고, 기존 모델 자식(메시·`metarig.001`)을 제거한 뒤 `BaseWorkerFullGearBootsCharacter`의 메시·뼈대(`BaseWorkerRig`)를 루트 자식으로 넣고 아바타를 바꿨다. 플레이어 외형이 바뀌면 괴물 자식도 같이 바꾼다. | S15P31E107-165, S15P31E107-106, S15P31E107-325 |
| `MonsterWaypoint` | 괴물 AI → 맵 생성 | 괴물이 순찰할 방마다 바닥 위치에 하나씩 놓는다. 기획서의 Monster Spawn Point 자리다. `TempMapGenerator`가 방 프리팹의 `MonsterSpawnPoint_xx` 자리마다 만든다. | S15P31E107-151, S15P31E107-106 |
| `VoiceNoiseEmitter.IsSpeaking`·`VoiceLevelDb` | 괴물 AI → 음성 | 플레이어 프리팹에 붙인다. 음성 기능이 서버 쪽 플레이어 오브젝트에서 말하는 동안 `true`로 두면 0.5초마다 음성 소음을 낸다. 사망자(`MonsterTarget.IsAlive = false`)는 켜 두어도 소음을 내지 않는다. `NetworkPlayer.prefab`에 붙어 있고 `ProximityVoice`가 서버에서 켜고 끈다. `VoiceLevelDb`는 `ProximityVoice.RecentVoiceLevelDb`(최근 0.5초 가장 큰 프레임 dBFS, 읽기 전용이라 매치 로그 `TakeVoiceLevelDb`와 겹치지 않음)로 채우고, 소음에 실려 `NoiseSettings`가 크기별 반경(기본 -75 dB 이하 6 m, -55 dB 15 m, -35 dB 이상 25 m, 사이는 dB 비례. 실제 판 발화 중앙값 -54 dB 기준이라 평균 반경은 이전 고정 15 m와 같다)을 정한다. 크기가 없는 음성 소음(괴물 흉내 등)은 15 m다. | S15P31E107-153, S15P31E107-208, S15P31E107-131, S15P31E107-469 |
| `MonsterVent` | 괴물 AI → 맵 생성 | 환풍구마다 앞쪽 걸을 수 있는 바닥 위치에 놓는다(기획서 Vent Spawn Point). 층마다 1개 이상 있어야 괴물이 순찰·조사 중 다른 층으로 간다. 환풍구 프리팹이 생기면 `Scrape Sound`(AudioSource, `AudioVolumeBinding` Effects)와 `Cover`(덮개 Transform)를 연결한다. | S15P31E107-155, S15P31E107-156 |
| 환풍구 배치 목록 메시지 (`FactoryEscape.Vents.Request`·`FactoryEscape.Vents.Picks`) | 맵 생성(환풍구) → 네트워크 | 멀티플레이에서는 서버의 `VentGameplayPlacer`만 NavMesh로 괴물 진입 지점(`MonsterVent` 자리, 반경 0.3 m)을 확인해 환풍구를 고르고, 고른 후보 ID·층·번호 목록을 Netcode 이름 메시지로 클라이언트에 보낸다. 클라이언트는 맵이 준비되면 시드를 담아 1초마다 요청하고 받은 목록 그대로 놓는다. 네트워크 오브젝트·씬·`Networking` 코드는 추가하지 않는다. 같은 이름의 메시지를 다른 기능에서 쓰지 않는다. 네트워크가 꺼진 Sandbox는 기존 `SelectionMode` 그대로다. | S15P31E107-495 |
| `MonsterChaseSync.IsChasing(ulong clientId)` | 괴물 AI → 사운드 | 서버가 `MonsterBrain.State == Chase`인 동안 `Chased`의 NetworkObject 주인을 NetworkVariable로 보낸다. `GameMusic`(NetworkPlayer, 내 캐릭터만)이 이 값으로 추격 BGM을 5초에 걸쳐 0에서 키우고, 끝나면 탐색 BGM으로 돌아간다. 추격 상태 이름이나 `Chased` 의미를 바꾸면 사운드 담당에게 알린다. | S15P31E107-300 |
| `MonsterChasePicker`·`MonsterHandCrawl`·`MonsterCreepyCrawl` 추격 모션 | 괴물 AI·게임 흐름 → 괴물 연출 | `Monster.prefab`의 `MonsterChasePicker`(서버)가 `MonsterBrain.ChaseStarted`마다 괴물 단계(`MonsterBrain.Stage`)가 `_firstVariantStage`(1, S15P31E107-541부터 1단계 포함) 이상이면 Run 40·Creepy Crawl 20·Fast Creepy Crawl 20·HandCrawl 20(Inspector 비율) 중 하나를 고르고, 미만이면 Run이다. 고른 모션은 그 추격이 끝날 때까지 유지된다. HandCrawl은 `MonsterHandCrawl.ServerBegin()`, 3·4번은 `MonsterCreepyCrawl.ServerBegin(fast)`로 시작하며 각자 모드·시작 시각(·시드)을 NetworkVariable로 보내 모든 피어가 같은 포즈·박자를 계산한다. `AttackStarted`·`BoothDoorOpening`·`VentEntered`·추격 종료 때 서버가 끈다. 이동·회전(NavMeshAgent 추격 `MonsterSettings.ChaseSpeedAt(단계)` 4.6~6.4m/s·지침 3m/s, NetworkTransform)은 바꾸지 않는다. 3·4번 모션의 `Animator.speed`는 실제 이동 속도 기준이라 단계별 추격 속도에 따라 달라진다. HandCrawl은 `LateUpdate`에서 뼈만 덮어쓰고 손발 박자를 루트 속도에 맞춰 올린다. 3·4번은 `Monster.controller`의 `CreepyCrawl` bool(NetworkAnimator 동기화)로 `Creepy Crawl` 상태(Running Crawl)에 들어가고, 각 피어가 `Animator.speed`를 실제 이동 속도÷클립 속도(2.02m/s) 기준으로 바꾸며 `Head Snap` 레이어(평소 가중치 0)로 고개를 꺾는다. 원본의 멈춤은 0.1~0.2초 경직 연출로 줄였다. 이 이벤트들의 의미, `MonsterBrain.Stage` 기준, 추격 속도, `Monster.controller`의 Attack·OpenDoor AnyState 전환이 바뀌면 이 컴포넌트 담당에게 알린다. | S15P31E107-457, S15P31E107-485, S15P31E107-499 |
| `MenuMusic`·`MenuButtonSounds`·`Settings/Resources/MenuAudio.asset` | 사운드 → UI | 실행 시 한 번 만들어지고(DontDestroyOnLoad) 씬에 따로 두지 않는다. `MenuMusic`은 활성 씬이 `opening`·`Settings`·`Lobby`일 때 메뉴 배경음을 이어 틀고(음악 볼륨), 게임 씬이 되면 서서히 끈다. `MenuButtonSounds`는 0.5초마다 그 씬들의 `Button`과 `PauseMenu` 아래 `Button`에 `MenuButtonSoundHook`을 붙여 마우스를 올리면 Hover, 누르는 순간 Click을 낸다(효과음 볼륨, 누를 수 없으면 조용). 메뉴 버튼에 따로 소리를 달지 않는다. 음원·볼륨·음높이는 `MenuAudio.asset`에서만 바꾼다. | S15P31E107-347 |
| `MonsterSounds`, `PlayerHealthSettings.HitSound`, `Audio/SFX/Monster/*` | 괴물 AI → 사운드·맵 생성 | 괴물 숨소리는 `Monster.prefab`의 `Breath` AudioSource(3D, 2~18 m)를 `MonsterSounds`가 Animator `Speed`로 키운다. 타격음은 `PlayerHealth`가 피격 횟수 동기화를 받는 모든 피어에서 플레이어 위치에 `PlayClipAtPoint`로 내며 클립은 `Data/Player/PlayerHealthSettings`에 둔다. 두 소리는 매 프레임·일회성이라 `AudioVolumeBinding` 대신 `GameSettings` 효과음 음량을 직접 곱한다. 환풍구 긁힘 `MonsterVentScrape.wav`는 `MonsterSandbox` 환풍구에만 연결했고 `VentModule.prefab`의 `Scrape Sound`에는 맵 팀이 연결한다(3D, 2~25 m 권장). 클립 출처는 Sonniss GDC 2026 번들(로열티 프리, 출처 표기 불필요, 재배포·AI 학습 금지). | S15P31E107-303 |
| `PlayerHealth` | 괴물 AI → 플레이어·HUD | 플레이어 프리팹에 `MonsterTarget`과 함께 붙인다. `NetworkPlayer.prefab`에 붙어 있다. 서버(네트워크 없는 샌드박스는 그대로)가 괴물 공격(`MonsterTarget.Attacked`)을 받아 2번 맞으면 `IsDead`가 되고 `MonsterTarget.IsAlive`를 끈다. 1번 맞은 상태(`IsWounded`)는 자동으로 풀리지 않는다. 선택한 콜라캔을 사용하면 서버의 `TryRecover()`가 피격 횟수를 0으로 돌리며 사망자는 회복하지 않는다(S15P31E107-317). `Hits`·`IsDead`는 NetworkVariable로 모든 피어에 동기화되고, 값이 바뀌면 피어마다 `Changed`가 온다. 클라이언트는 읽기만 한다. HUD(`HudController`)는 로컬 플레이어의 `Hits`·`MaxHits`·`IsDead`를 읽어 체력 바(`HealthBar`)와 사망 라벨(`hudDead`)을 보여 준다. 죽으면 모든 피어에서 Humanoid 래그돌과 `NavMeshObstacle`(carving, `CharacterController` 크기)을 활성화한다. 생존 플레이어는 1.375m 이내 가장 가까운 시체를 상호작용 키로 운반·해제할 수 있고, 서버가 사망·거리·생존·점유 권한을 검증한다(S15P31E107-429). 운반 중에는 걷기·달리기 모두 이동속도가 70%이며 몸통(가슴·골반)을 팔 위치에 위치와 회전 모두 고정하고 나머지 관절은 물리에 따라 처진다. 다리는 이동 모션, 팔은 `NetworkPlayer.controller`의 `Corpse Carry` 레이어(`CorpseCarryArms.mask`)로 운반 자세를 유지한다(S15P31E107-429). 운반자와 시체의 충돌 및 `NavMeshObstacle`은 운반 중 끄고 내려놓으면 복원한다. | S15P31E107-157, S15P31E107-244, S15P31E107-272, S15P31E107-278 |
| 괴물의 층 계산 | 괴물 AI → 맵 생성 | 1층 바닥 y = 0, 층 높이 9 m(`MonsterSettings`, 맵 생성기 `TempMapGenerator`와 같음)로 층을 나누고 1층 = 0으로 센다. 엘리베이터 `_stops`·`ElevatorButton._floor`도 같은 기준이다. 맵 층 높이가 바뀌면 이 값도 함께 바꾸고, 맵 생성이 층 번호를 제공하면 그 값으로 바꾼다. | S15P31E107-151, S15P31E107-215 |
| UI 폰트는 고정 아틀라스 | UI → 전원 | `Frontend-SpecialElite`(영어)와 `Frontend-Korean-Typewriter`(한글 UI, 송명 2,350자 + 영어·자모·기호), PDA용 `Frontend-Korean-Static`(나눔고딕 2,350자 + 영어·자모·기호)은 미리 그린 고정 폰트라 에디터에서 바뀌지 않는다. TMP 글자의 폰트는 `LocalizedFontBinding`의 `FrontendFonts` 테이블(`UI`·`PDA`)로 정하고 동적 `Frontend-Korean`을 직접 지정하지 않는다(대체용으로만 쓴다). 고정 폰트 밖 글자는 대체 폰트가 그리며, 자주 쓰게 되면 고정 폰트에 추가한다. | S15P31E107-216, S15P31E107-377 |
| 타자기 질감 셰이더 `FactoryEscape/TMP Typewriter` | UI → 전원 | `Frontend-SpecialElite`·`Frontend-Korean-Typewriter`의 기본 재질이 이 셰이더라 두 폰트를 쓰는 모든 글자(대체 폰트 글자 포함)에 낡은 타자기 질감이 붙는다. 수치는 각 폰트 에셋의 재질에서만 조정한다. 글자 크기 약 56 px 이상은 마모 그대로, 약 40 px 이하(메뉴 버튼·HUD)는 마모 없이 그린다. TMP 기본 셰이더 기능 중 굵게·외곽선만 지원하고 그림자(Underlay)·발광(Glow)은 그리지 않는다. 새 TMP 글자의 기본 폰트는 `Frontend-SpecialElite`, 전역 대체 폰트는 `Frontend-Korean-Typewriter`다(`TMP Settings`). 한글 송명은 2,350자만 있어 드문 글자·`·`는 나눔고딕으로 대체된다. | S15P31E107-377 |
| 안내 방송 `Narrator`, `ElevatorEntrySequence.EntryDoorOpened`, `ElevatorSync.ResultsDisplayed`, `InfoExchangeMission.WrongInputAlarmed` | 사운드 → 전원 | 세 이벤트는 모든 피어에서 각각 시작 엘리베이터 문이 처음 열릴 때·결과 화면이 뜰 때(성공 여부)·오입력 경보가 울릴 때 발생한다. 안내 방송은 이 이벤트와 `MissionDirector.CompletedChanged`·`EscapeUnlocked`, `PlayerHealth.IsDead`를 보고 재생한다. 대사·녹음은 `Settings/Resources/Narration.asset`과 연결된 성우 에셋에서만 바꾼다. 대사·조건 목록은 `docs/development/narration.md`. | S15P31E107-380 |
| `Frontend`, `FrontendFonts` Localization 테이블 | 설정 UI → UI | 번역과 언어별 TMP 폰트를 관리한다. 새 텍스트는 LocalizeStringEvent와 LocalizedFontBinding을 연결하고 테이블 변경 후 Addressables 콘텐츠를 다시 빌드한다. | S15P31E107-202 |
| `Prefabs/UI/HUDCanvas.prefab` | UI → 플레이어팀 | 손전등·스태미너·아이템 4칸·상호작용 안내·알림 표시용이다. 스태미너 막대는 내 플레이어의 `StaminaRatio`에 연결했다(S15P31E107-237). 기존 배터리 칸(`BatterySlot`)은 `HotbarView`가 틀로 써서 4칸 핫바가 됐다(S15P31E107-114). 손전등 막대와 `BATTERY LOW` 알림은 `Flashlights` 잔량에 연결했다(S15P31E107-241). 나머지 실제 데이터는 플레이어팀이 제공하고 서유정이 연결한다. 현재 Inspector 테스트 값은 데이터 규격이 아니다. 상세 상태와 확인 방법은 `docs/development/hud-preview.md`를 따른다. | S15P31E107-167, S15P31E107-209 |
| `PlayerStart` 오브젝트 | 맵 생성 → 플레이어 | 생성된 맵의 시작 엘리베이터에 위치·방향만 남긴다. 4인 자리는 자식 `Spot_1`~`Spot_4`(문 쪽을 봄)이다. `PlayerSpawner`가 로비 자리 번호대로 `Spot_{Seat+1}`에 플레이어를 스폰한다. | S15P31E107-201, S15P31E107-106 |
| 생성된 맵의 NavMesh | 맵 생성 → 괴물 AI | 맵 생성 직후 생성된 맵의 충돌체로 NavMesh를 굽는다(엔진 기본 API, Humanoid 설정). 멀티에서는 서버만 굽는다(`Generate(seed, bakeNavMesh)`). 괴물 AI도 서버에서만 돌린다. | S15P31E107-122 |
| 맵 시드 동기화 `MapSeedSync` | 네트워크 → 맵 생성 | `Gameplay` 씬에서 서버가 시드와 단계(`RoundContinuation.CompletedRounds + 1`)를 정해 NetworkVariable로 보내고, 모든 피어가 `TempMapGenerator.Generate(seed, bakeNavMesh, stage)`로 벽·바닥을 각자 만든다. 완료한 판 수는 서버만 알므로 단계도 반드시 함께 보내야 같은 맵이 나온다. 생성 코드의 랜덤은 전달받은 `System.Random`만 쓰고 `UnityEngine.Random`은 쓰지 않는다. 모든 PC에 같은 방 에셋(SciFi Warehouse Kit 포함)이 있어야 같은 맵이 나온다. | S15P31E107-122, S15P31E107-481 |
| 씬의 `TempMapGenerator` 오브젝트 | 맵 생성 → 네트워크·게임 흐름 | `TempMapGenerator.Generate(seed, bakeNavMesh)`를 쓰는 씬에는 `RoomCatalog`를 연결한 `TempMapGenerator` 컴포넌트가 하나 있어야 한다. `Gameplay`는 호러 키트 방 목록(`Data/Rooms/RoomCatalog_Horror`), `ProcGenTest`·`MonsterTraining`은 기존 SciFi 목록(`Data/Rooms/RoomCatalog`)을 쓴다. 맵 스타일을 되돌리려면 `Gameplay`의 `Catalog` 한 칸만 바꾼다. `Gameplay`에는 `Generate On Awake`를 끄고, 혼자 테스트하는 `ProcGenTest`에만 켠다. 빌드에서도 동작한다. 판마다 시드로 `RoomCatalog`의 `Layouts`(층 크기·방 수·고리 수·층당 전화부스 수) 중 하나를 고르고, 목록이 비면 예전 60x60m·전화부스 층마다 1개로 만든다. 호러 목록은 Square 84x84m·LargeSquare 96x96m·Long 132x60m, 전화부스 층마다 2개다. 맵 크기·부스 수를 가정하는 코드는 생성된 맵의 범위와 `TelephoneBooth.All`을 읽는다. 맵 종류의 `MinStage`보다 낮은 단계에서는 그 종류를 고르지 않는다. 호러·오피스 목록의 순환형 `Ring`(132x60m, `MinStage` 8)은 1층이 좌우로 갈리고 2층 가운데·3층이 계단으로만 이어진 고리 구조이며, 모든 층에 서는 층 이동 엘리베이터(`ElevatorShaft_A`)를 놓지 않는다. 백룸 모드(`MapLayout.Backrooms`, 호러·오피스 `Backrooms` 84x84m 1층, `MinStage` 5)는 지금 `Weight` 0으로 꺼 두었다. 켜면 방 벽을 걷은 밝은 홀에 `GeneratedMap`의 `BackroomsMap`이 붙어 가장자리를 넘으면 반대편으로 순간이동하고(플레이어·괴물), `BackroomsMap.Current`가 있으면 PDA는 지도 대신 `pdaSignalLost`를 띄우며 환풍구·`SoundRoomGraph`는 만들지 않는다. 모든 맵에서 시작 엘리베이터 문 4.5m 안의 스폰 자리(미션·전화부스·아이템 등)는 쓰지 않는다. | S15P31E107-311, S15P31E107-481, S15P31E107-515 |
| `FloorCulling`(생성된 맵 층 컬링), 그림자 설정 | 맵 생성 → 렌더링·CCTV·조명 기능 | `GeneratedMap`에 붙어 카메라가 그리기 직전마다 그 카메라 층과 2층 이상 떨어진 층의 렌더러를 `forceRenderingOff`로, 조명을 `enabled`로 끈다. 위아래 한 층은 남기고, CCTV처럼 다른 층을 그리는 카메라는 그 카메라 층 기준이다. 맵 안 렌더러의 `forceRenderingOff`를 다른 기능이 쓰면 덮어쓰이므로 `enabled`를 쓴다. 맵 레이어(Default)를 그리지 않는 UI 카메라와 씬 뷰는 무시한다. `URP_PC` 그림자 거리는 15m, 방 프리팹 조명은 하드 그림자다(손전등은 소프트 유지). 맵 아이템 외곽선은 색별 공용 머티리얼을 원래 렌더러에 덧붙인다(PropertyBlock 없음). | S15P31E107-538 |
| 상태가 바뀌는 오브젝트는 서버 스폰 | 네트워크 → 맵 생성·괴물·미션·아이템·엘리베이터 | 문·아이템·미션·괴물·엘리베이터처럼 상태가 바뀌거나 위치를 숨겨야 하는 것은 시드로 만들지 않고 서버가 NetworkObject로 스폰해 동기화한다. | S15P31E107-122 |
| `ElevatorSync` | 네트워크 → 엘리베이터 | `Gameplay` 씬에 하나 둔다. `ElevatorShaft.RequestFloor`는 멀티에서 서버로 요청을 보내고, 서버가 요청자 위치(칸에서 8 m 이내)를 확인해 허락한 요청만 모든 피어가 `Run`으로 실행한다. 아직 이동 중인 피어는 받은 이동을 버리지 않고 도착 후 순서대로 실행한다(S15P31E107-292). 엘리베이터 소음은 서버에서만 낸다. 탑승자는 `CharacterController`만 옮기며, 각 피어가 자기 소유 캐릭터만 `NetworkTransform.Teleport`로 옮긴다(탑승자 전원이 함께 이동). 다른 방식으로 플레이어를 움직이게 바꾸면 네트워크 담당에게 알린다. 버튼·상호작용 쪽은 계속 `RequestFloor`만 부른다. 시작 엘리베이터(`ElevatorEntrySequence`)는 각 피어가 전원 로드 완료 시점에 입장 연출을 재생하고, 살아 있는 전원이 내렸는지는 서버만 판단해 `CloseEntryDoor`로 모든 피어의 문을 닫는다. 탈출 목표를 채우면 `MissionDirector`(서버)가 `ReopenEntryDoor`로 모든 피어에서 그 문을 다시 열고 다시 닫지 않는다. 그 뒤 칸 안의 닫기 버튼(`ElevatorEscapeButton`)으로 `RequestDeparture`를 보내면 서버가 안에 산 사람인지 확인하고 모든 피어의 문을 닫는다. 3초 안에 열기 버튼(`RequestCancelDeparture`)으로 취소할 수 있고, 3초가 지나면 그 순간 칸 안에 산 사람만 탈출로 쳐 `EscapeResultScreen`(전원 공통 탈출·사망·낙오 목록)을 띄운다. 탈출자 1명 이상이면 이 결과 화면을 생략하고 즉시 새 `Gameplay` 시작 엘리베이터로 이동하며, 0명이면 결과 7초 뒤 `Lobby`로 이동한다(S15P31E107-334). 출발 대기가 아닐 때 접속 중인 플레이어가 모두 죽으면 3초 뒤 같은 결과 화면(사망, 0명 탈출)을 띄우고 7초 뒤 로비로 돌린다. | S15P31E107-122, S15P31E107-106, S15P31E107-258, S15P31E107-273, S15P31E107-129, S15P31E107-297, S15P31E107-299 |
| `PlayerSpawner` | 네트워크 → 플레이어 | `Gameplay` 씬에 하나 둔다. 모든 피어가 씬을 열고 맵을 만든 뒤 서버가 `NetworkPlayer.prefab`을 `Spot_{Seat+1}`에 스폰한다. 자리는 `LobbyRoster`가 게임 씬으로 넘어가기 직전 `RememberSeats`로 넘긴다. `PlacesPlayers`가 `true`인 씬에서는 플레이어 컨트롤러가 스스로 시작 위치를 찾지 않는다. 게임 도중 새로 들어온 사람은 스폰하지 않는다. 게임 씬 이동이 시작되면 `LoadingScreen`(실행 시 생성, DontDestroyOnLoad)이 켜지고, 서버가 스폰과 같은 프레임에 보내는 NGO `LoadEventCompleted`를 받으면 전원 동시에 닫힌다. 로딩 문구는 Frontend 테이블에 항목을 추가한 뒤 넣는다. 첫 스폰 뒤 들어온 사람(재접속 포함)은 맵 동기화가 끝나면(`OnSynchronizeComplete`) 시작 엘리베이터에 스폰하고 바로 `PlayerHealth.KillOnLateJoin`으로 시체·관전자로 만든다. | S15P31E107-106, S15P31E107-231 |, S15P31E107-297 |
| `MonsterSpawner` | 네트워크 → 괴물 AI | 괴물 스폰은 게임 흐름이 맡는다. `Gameplay` 씬에서 모든 피어가 맵을 만든 뒤 서버가 맵 생성기가 고른 괴물 자리(`MonsterSpawnPoint` 표시)에 한 번만 스폰하고, 이후 이동은 괴물 AI가 한다. 기획의 등장 시점(문 열림 10초 뒤)은 엘리베이터 대기 흐름(S15P31E107-109)이 생기면 그쪽으로 옮긴다. | S15P31E107-106 |
| `ProximityVoice` | 음성 → 전원 | Bootstrap의 NetworkManager에 붙어 UniVoice를 세션에 연결한다. 방에 있을 때만 `GameSettings.Current.MicrophoneDevice`(없으면 첫 장치)로 녹음한다. 로비는 모두에게 2D로, 게임 씬은 말하는 사람 캐릭터 입 위치에서 3D(25 m, 3 m까지 최대 음량 뒤 1 - t² 감쇠, 층마다 ×0.35, 벽·닫힌 문·바닥 너머는 1 kHz 먹먹함과 ×0.3(약 -10 dB), 바닥을 뚫으면 층마다 ×0.1(-20 dB) 더)로 들린다. 계단실처럼 여러 층에 걸친 한 방 안이나 통로로 돌아오는 길은 바닥 감쇠를 받지 않는다. 벽을 뚫는 직선과 열린 문으로 돌아가는 길 중 더 크게 들리는 쪽을 쓴다. 괴물이 음성을 듣는 거리는 NoiseSettings 음성 반경을 따로 쓴다. 마이크는 20 ms 단위로 보내고, 재생 버퍼는 0.15초로 고정하고(Relay 2인 실측 기반, 새 소리가 0.1초 안 오면 재생을 멈춰 링 버퍼의 예전 말소리를 다시 틀지 않는다), 평소 도착보다 0.2초 넘게 늦은 프레임은 `LateFrameDropper`가 버려 끊겼다 몰려온 옛날 말소리가 뒤늦게 들리지 않게 한다(S15P31E107-469). 보내기 전에 RNNoise로 잡음을 지운 뒤 VAD가 말소리만 보낸다(Standalone `UNIVOICE_FILTER_RNNOISE4UNITY`, Windows만 적용, Mac·Linux는 네이티브 파일이 없어 꺼짐). 그보다 먼저 `EchoCanceller`(WebRTC AEC3, `factory_aec.dll`)가 켜진 AudioListener의 출력과 비교해 스피커 울림을 지운다(Windows 전용, 빌드는 `tools/webrtc-aec`). 두 기능은 48 kHz 모노만 처리하므로 맨 앞의 `MicFormatConverter`가 다른 형식 마이크(44.1 kHz·스테레오 등)를 48 kHz 모노로 바꾼다(S15P31E107-469). | S15P31E107-131, S15P31E107-230, S15P31E107-387, S15P31E107-469 |
| `VoiceChannelState` | 음성 → 사망 처리·관전 | `Gameplay` 씬에 하나 둔다. 서버가 `MonsterTarget.IsAlive = false`인 플레이어를 사망자 채널에 넣어 모두에게 알린다. UniVoice 태그 `alive`·`dead`로 생존자·사망자 음성을 양방향 분리하고, 수신부도 서로 다른 채널의 재생을 차단한다. 단 호스트는 받는 쪽을 막지 않는다(죽은 뒤에도 산 사람 음성을 받아야 괴물 청각이 동작하며, 재생은 수신부가 막는다, S15P31E107-292). 사망자끼리는 거리와 층에 상관없이 2D로 들린다. 클라이언트가 음성 설정을 재전송해도 서버가 즉시 채널을 다시 적용하며, 목록 동기화 전에도 플레이어의 사망 값을 확인한다. 사망은 되돌리지 않는다. 전화부스는 서버에서 두 사람이 수화기를 들면 `StartCall(caller, receiver)`, 어느 쪽이든 내려놓으면 `EndCall(clientId)`를 부른다. 통화 상대끼리는 거리와 상관없이 전화 음질(300~3400 Hz) 2D로 듣고, 주변 사람에게는 평소처럼 근거리로 들린다. 사망하면 통화가 자동으로 끊기고 사망자와는 연결되지 않는다. | S15P31E107-159, S15P31E107-132, 수정 Task 연결 대기(Jira 재인증 필요) |
| `FirstPersonPlayerController.IsDead`, 사망 후 관전 | 플레이어 → 상호작용·장비·관전 | `MonsterTarget.IsAlive`를 읽어 이동·시점·앉기·E 상호작용과 안내를 차단한다. 아이템 줍기·손전등 켜기/충전·엘리베이터 요청·전화 발신은 서버도 생존 여부를 검증한다. 사망 시 손전등은 꺼지고 PDA·통화는 닫힌다. 소유자만 별도 카메라와 AudioListener를 만들며, 생존자 뒤·위 3인칭(기본 3 m·주목 높이 1.6 m·하향 20°)으로 관전한다. 사망 직후 자기 모델을 표시하고 2초간 수직 하향 시점으로 본 뒤 생존자 관전으로 전환한다. 마우스 좌우 회전·A 이전/D 다음 대상 선택(순환, 사망자 제외), 사망/퇴장 자동 전환, 전원 사망 시 마지막 시점 유지다. 벽 앞까지 카메라를 당기고 1 m 미만에서는 대상 모델을 로컬에서 숨겼다가 복원한다. ESC 메뉴에서는 관전 입력도 멈춘다. | Task 연결 대기(Jira 재인증 필요) |
| `SoundRoomGraph` | 음성·소음 → 맵 생성·문·괴물 AI | `TempMapGenerator`가 생성된 맵(`GeneratedMap`)에 방 상자와 이어진 통로를 넣는다. `Trace`가 통로를 따라 가는 길(닫힌 문마다 +10 m, 먹먹)과 벽·바닥을 뚫는 직선(층·벽마다 ×0.35, 먹먹) 중 더 짧은 쪽을 고른다. 음성은 `out route` 오버로드로 두 길을 받아 먹먹함 감쇠까지 넣어 더 크게 들리는 쪽을 고른다. 방 판정은 발 위치를 0.5 m 올려 `FloorOf`과 같은 기준으로 한다. 벽 근처에서 경계 여유(0.3 m) 때문에 두 방 상자에 걸리면 가장자리에서 더 깊이 들어간 방으로 판정한다(S15P31E107-469). 음성 재생과 `NoiseSettings.CanHear`가 같이 쓴다. 여닫는 문은 상태가 바뀔 때 모든 피어에서 `SoundRoomGraph.Current.SetDoorClosed(문 위치, 닫힘)`을 부른다. | S15P31E107-225 |
| `OtherFloorMuffle`, `ActiveAudioListener` | 사운드 → 플레이어·괴물·피격 | 3D 효과음 AudioSource에 붙이고 `Setup(MonsterSettings)`를 부르면, 켜진 AudioListener(`ActiveAudioListener.Current`)와 층이 다를 때 층마다 ×0.35, 1 kHz 위를 잘라 먹먹하게 한다(근거리 음성의 층 규칙과 같지만, 음성에만 있는 바닥 -20 dB 추가 감쇠는 없다). 크기는 `AudioSource.volume`이 아니라 오디오 필터에서 곱하므로 설정 음량·`AudioVolumeBinding`과 겹치지 않는다. 현재 `PlayerSfx`(월드·발소리·숨소리), `MonsterSounds`(발소리·숨소리), `PlayerHealth`(피격·부활)에 적용. 남의 플레이어 카메라 리스너는 꺼져만 있으므로 리스너는 `FindAnyObjectByType` 대신 `ActiveAudioListener`로 찾는다. | S15P31E107-469 |
| `TelephoneBooth` (전화부스) | 네트워크·기믹 → PDA UI·전화 | `TelephoneSpawner`가 맵 생성기의 전화부스 자리(층마다 1개)에 서버 스폰한다. 상태(`State`: Idle·OffHook·Dialing·Ringing·InCall·Busy)·수화기 든 사람(`Holder`)·층(`Floor`)은 모두에게 동기화된다. E키로 수화기를 들고 내려놓는다. 전화기 발신 UI는 `booth.RequestDial(target)`을 사용한다(서버가 들고 있는 사람인지 다시 확인). PDA는 조회 전용이며, E로 수화기를 들 때 지도 등록·수신을 함께 처리한다. 벨 30초, 상대가 받으면 `VoiceChannelState.StartCall`, 부스 내부 사용 범위를 벗어나면 자동으로 끊긴다(S15P31E107-302). 벨은 2초마다 `NoiseType.PhoneRing`. | S15P31E107-134, S15P31E107-140 |
| `HidingCabinet` (숨는 캐비닛) | 맵 생성 → 괴물 AI·게임 흐름 | 맵 생성기가 층마다 최대 2개를 남은 전화부스 자리(벽에 붙고 앞이 빈 자리)에 `HidingCabinetSpawnPoint`로 고르고, `Gameplay`의 `TelephoneSpawner` 오브젝트에 붙은 `HidingCabinetSpawner`가 서버에서 `Prefabs/Hiding/HidingCabinet`을 스폰한다(`DefaultNetworkPrefabs` 등록). 플레이어는 걸어 들어가 E로 문을 닫는다. 문은 가로 살(컷아웃 `Art/Materials/Hiding/CabinetSlats`) 사이로 안에서 밖이 조금 보이지만, 문짝 상자 콜라이더가 괴물 시야를 막는다. 단 안에서 손전등을 괴물 쪽으로 켜면(`MonsterVision`의 손전등 판정) 그 캐비닛 충돌체는 가림으로 치지 않아 들킨다. 벽 등 다른 가림은 그대로다. 문틀 트리거(`Doorway`)는 안팎 E 대상이며 이동·시야는 막지 않는다. 안쪽은 `NavMeshObstacle`로 깎아 괴물이 문을 통과하지 않는다. `MonsterBrain`의 부스 포위는 `HidingCabinet.All`·`IsInside`·`IsOpen`·`OpenByMonster`로 캐비닛도 노리며, 닫힌 캐비닛·부스 안의 대상은 문을 열기 전에는 공격하지 않는다. 시간제한 미션 옆 부스 이동은 캐비닛 자리 2m 안을 피한다. 프리팹은 `Tools/PHONE BOOTH/Hiding/Build Hiding Cabinet`로 다시 만든다. | S15P31E107-529 |
| `TelephoneScreen`, `PdaBoothMarker.Mine` | 기믹 → PDA UI | 수화기를 든 사람에게 전화기 모델의 화면(`PhoneInsetDisplay`)에 `PdaDevice.prefab`을 띄우고 카메라를 화면 앞으로 당긴다(시야 22°). 지도의 부스를 클릭하면 `RequestDial`, E로 내려놓는다. 그동안 `InputBlocked`를 켜고 커서를 풀며 손 PDA는 닫는다. 지도 부스 표시 색: 걸 수 있으면 파랑, 사용·통화 중이면 빨강, 벨 울리면 깜빡임, 내가 든 부스(`Mine`)는 노랑. `PdaMapSource`·`PdaView`는 PDA 것을 그대로 쓴다. | S15P31E107-257 |
| `MissionDirector.Completed`·`Target`·`Placed`·`GoalReached`·`CompletedChanged`·`EscapeUnlocked`·`TimeLimitScale` | 기믹 → PDA UI·엘리베이터·시간제한 미션 | `Gameplay` 씬의 `MissionDirector`가 서버에서 맵의 미션 자리(`MissionSpawnPoint`, 생성기가 후보를 모두 넘김)를 섞어 현재 스테이지의 최대 미션 수만큼 `MissionSettings.Missions` 목록에서 가중치로 골라 스폰하고, 완료 수·목표·배치 수를 모두에게 동기화한다. 목표는 스테이지의 탈출 목표 개수이고, 자리가 모자라 적게 놓인 판만 배치 수로 줄인다. 목표에 처음 닿으면 모든 피어에서 `EscapeUnlocked`가 한 번 발생하고 시작 엘리베이터 문이 다시 열린다. `TimeLimitScale`은 수리가 진행될수록 시작 배율→끝 배율로 바뀌는 값이라 시간제한 미션은 유효 시간에 곱한다. 지금은 시작·끝 모두 1.0이라 줄지 않는다(S15P31E107-443에서 0.6을 1.0으로 바꿈, 다시 켜려면 `_timeLimitEndScale`만 낮춘다). 미션은 서버 검증을 통과한 조작마다 `Credit(clientId)`를 부르고, 완료 때 조작한 사람 전원이 1회씩 받는다(실패한 시도 포함, 정보를 불러 준 사람 제외). 서버 전용 `CompletionsBy(clientId)`가 판 동안의 플레이어별 완료 수, 서버 전용 `MissionCompleted(미션, 조작한 사람)`가 완료 수를 올린 직후 발생한다(S15P31E107-438). 새 미션도 조작 RPC에서 `Credit`을 불러야 집계된다(S15P31E107-433). 사용법은 `docs/development/missions.md`. | S15P31E107-142, S15P31E107-273, S15P31E107-433 |
| `Mission` 상속, `Mission.All`, `ExtraSpotCount`·`AcceptsExtraSpot`·`ExtraSpots`, `InfoExchange.Period` | 기믹 내부 | 새 기믹은 `Mission`(NetworkBehaviour)을 상속해 조작만 구현하고 서버에서 `Complete()`를 부른다. 거리 판정은 `IsPlayerInRange`를 쓴다. 프리팹을 `DefaultNetworkPrefabs`와 `MissionSettings.Missions`(가중치·판당 최대·최소 인원)에 등록하면 판마다 무작위 배치된다. 다른 층 정보 단말기처럼 추가 자리가 필요하면 `ExtraSpotCount`·`AcceptsExtraSpot`으로 요청하고(떨어진 곳 판정은 `MissionDirector.IsSeparated`: 보통 다른 층, 1층뿐인 백룸은 가장자리 너머 거리 40m 이상) 서버 `OnNetworkSpawn`에서 `ExtraSpots`를 읽어 부품을 스폰한다. 정보 교환형 주기는 `InfoExchange.Period`(기획서 공식, 수치는 `MissionSettings`). 정보 교환형은 `InfoExchangeMission`을 상속하면 단말기(`InfoTerminal`)·정보 변경·딸깍·램프·오입력 잠김이 공통으로 붙는다. 지금은 `RepairMission`(E 홀드 수리, 1인 누적 기여 최대 50%, 생존자 1명이면 한도 해제, 최소 2인 배치), `ValveMission`(밸브·압력 조절), `SecurityCodeMission`(보안 코드), `GeneratorMission`(발전기 수리)이다. 일반 수리는 중단 후에도 전체·개인 진행도를 보존하고 서버가 개인별 한도와 완료를 판정한다. | S15P31E107-142, S15P31E107-273, S15P31E107-269, S15P31E107-148, S15P31E107-271, S15P31E107-403 |
| 방 전용 미션: `MissionDirector.Room Missions`, 생성기 `_roomMissionKinds` | 맵 생성 → 기믹 | 특정 방에 딸린 미션은 방 프리팹 `Points`에 `종류_번호` 자리를 두고, 생성기 `_roomMissionKinds`와 `Gameplay` 씬 `MissionDirector`의 `Room Missions`(자리 이름·프리팹)에 같은 이름을 등록한다. 생성기는 이 자리를 고르지 않고 방마다 모두 남기며 방 회전도 함께 남긴다. `MissionDirector`는 무작위 배치보다 먼저 그 위치·방향 그대로 스폰하고, 스테이지의 최대 미션 수(`MaxMissions`)와 배치 수·완료 수에 함께 센다. `MissionSettings`의 `Missions` 목록에는 넣지 않는다(무작위 자리에 나오지 않게). 지금은 `GlassMazeSpawnPoint` → `GlassMazeStation` 하나다. | S15P31E107-274 |
| 투명 미로 방 `GlassMazeRoom_A`·`GlassMazeMission` | 맵 생성 → 기믹·괴물 | 2 x 4칸(12 x 24 m), 맵의 일반 방 후보다. `RoomCatalog_Horror`의 방 등장 규칙으로 맵마다 정확히 1개 나온다(기존 SciFi 목록에서는 0~여러 개). 미션 루트는 방 끝 계기판(방 기준 (7.5, 0, 23.3))이고 타일 판(`TileGrid`)·안내판·경광등 위치가 방 배치와 맞물려 있으므로 방 배치를 바꾸면 `Tools/PHONE BOOTH/Rooms/Build GlassMazeRoom_A`로 둘 다 다시 만든다. 서버가 6열 x 11줄(1.5 m) 위에 상하좌우로만 이어진 길을 정해 안내판과 바닥에 표시한다. 바닥 표시는 카메라마다 그리기 직전에 판단해 관찰 복도(타일 판 기준 x -3~0, z -1~19)에 있는 카메라에만 보이고, 미로실 안·입구 홀에서는 모든 칸이 똑같이 보인다. 꺾는 줄(옆으로 2칸 이상)과 곧은 줄 1~2개를 번갈아 놓아 4~6번 꺾이고, 안전한 칸은 평균 26개다(`MinTurnShift`·`ExtraStraightChance`로 조절). 게임에 점프가 없으므로 높이는 보지 않는다. 살아 있는 플레이어가 길 밖 칸 안쪽(경계 0.25 m 제외)에 들어서면 `NoiseType.Alarm`을 2초마다 내고, 벗어난 뒤 10초 지나면 멈춘다. 버튼은 3 m·높이 2 m 안에서만 눌리며 완료 뒤에는 알람이 울리지 않는다. 버튼 안내는 `Instruction`(`interactionGlassMazeButton`, Press)으로 자동 생성한다. | S15P31E107-274 |
| `SpawnMarkers.Find`·`Ground`·`FacingAwayFromWall`·`Hide`·`HideAll` | 네트워크 → 스포너 전부 | `GeneratedMap/SpawnMarkers` 아래 표시를 읽어 서버 스폰 위치·방향을 정하고 스폰 뒤 표시를 숨긴다. 전화부스·미션 스포너가 같이 쓴다. 미션은 쓰지 않은 자리도 보이지 않게 `HideAll`로 모든 미션 자리 표시를 숨긴다. | S15P31E107-142, S15P31E107-273 |
| `ScanPulse.Fire(origin, forward)`, `ScanPulse.Started`, `ScanPulse.Radius` | 탐사 연출 → PDA 지도·미션·플레이어 입력 | 지도를 열 때 앞으로 퍼지는 스캔 파동(초당 10 m, 최대 40 m, 반각 60°). 파동은 눈을 중심으로 커지는 구다. 바닥에서는 바닥 위 약 8 cm에 떠서 바닥과 나란히 미끄러지는 동그란 점 한 장(파티클, 앞쪽 빽빽·뒤쪽 듬성, 일부는 0.9 m까지 옅게 피어오름)이 앞선이 되고 지나간 자리에 얇은 선 잔상(`Art/Textures/ScanPattern.png`)이 옅게 남는다. 벽·물건 같은 세로면에는 앞선이 동그란 점선으로 찍힌다. 주변 밝기는 바꾸지 않는다. 실행 시 생성되며 렌더러 설정 파일은 바꾸지 않는다. 벽 너머는 그리지 않고 괴물 소음은 내지 않는다. PDA를 열 때 카메라 위치·정면으로 `Fire`를 한 번 호출한다. ScanPulse의 임시 Tab 입력은 제거했으며, 미션 발견 판정은 `Started`·`Radius`로 같은 파동을 따라가며 벽 가림은 판정 쪽에서 막는다. | S15P31E107-235 |
| `ScanGlow` | 탐사 연출 → 미션·발견 대상 | 붙인 오브젝트는 `ScanPulse` 파동이 닿는 순간(부채꼴·40 m 안, 스캔 시작점에서 벽에 가리지 않을 때) 내 화면에서만 지정한 메시(`Glow Meshes`) 둘레가 은은하게 빛난다. 0.5초에 켜져 1.5초 유지 뒤 1.5초간 꺼지며, 그동안 천천히(초당 0.8회) 밝기가 오르내린다. 빛은 `Art/Shaders/ScanGlow.shader`(`Art/Materials/ScanGlow.mat`)로 메시를 살짝 부풀린 껍질에 더해 그려 모서리(경계 상자 모서리 6 cm)와 비스듬한 가장자리가 진하고, 조명이 아니라 주변은 밝히지 않는다. 지금은 `RepairStation` 프리팹(몸통·램프)에만 붙어 있다. 전화부스는 자체 조명으로 따로 디자인하므로 붙이지 않는다. | S15P31E107-142 |
| `com.unity.inputsystem` 1.20.0, Active Input Handling = Both | 설정 → 전원 | 외부 UI 에셋(Dark - Complete Horror UI)이 새 Input System을 쓰므로 패키지를 넣고 입력 방식을 Both로 둔다. 우리 코드는 계속 예전 `Input`(GameSettings 키)을 쓰며 그대로 동작한다. 새 입력 코드도 기존처럼 `GameSettings.GetKey`를 쓴다. 외부 에셋 코드(`Assets/ThirdParty/`)는 lint 검사에서 제외한다. | S15P31E107-281 |
| `ItemPickup.PickedUp(clientId, ItemKind)`, `ItemSpawner` | 네트워크 → 인벤토리·배터리·회복 | `Gameplay` 씬의 `ItemSpawner`가 서버에서 맵의 아이템 모델 자리마다 `ItemPickup`(네트워크 오브젝트, `Prefabs/Items/ItemPickup.prefab`)을 스폰하고, 각 피어는 같은 자리 모델과 짝지어 둔다. E키로 주우면 서버가 거리(4 m)·중복과 주운 사람의 빈 칸(`Inventories`)을 확인해 칸에 넣고, `PickedUp`을 서버에서만 한 번 발생시킨 뒤 오브젝트를 지워 모든 화면에서 모델이 사라진다. 칸이 다 차면 E 안내가 뜨지 않고 줍지 못한다. 회복 사용은 아래 `RecoveryItemUse` 계약을 따른다(S15P31E107-317). 플레이어가 G(`item.drop`)로 버리면 `NetworkPlayer`의 자식 `ItemDrop`이 서버에서 고른 칸을 비우고 발 앞 0.8 m(NavMesh로 막히면 발밑)에 놓는다. 배터리·캔은 `ItemPickup.SetDropped(kind)` 후 스폰해 자리 짝짓기 대신 같은 이름의 맵 모델을 각 피어가 복사해 쓰고, 주우면 복사본을 지운다. 발전기 부품은 그 판의 발전기(완료 여부 무관) `GeneratorMission.DropPart`로 놓고, 발전기가 없는 판(지난 판에서 들고 온 경우)이면 칸만 비운다(S15P31E107-501). 발전기는 부품을 필요 수보다 여유분만큼 더 놓고, 수리 완료 뒤에도 남은 부품을 지우지 않는다(S15P31E107-500). | S15P31E107-237, S15P31E107-114, S15P31E107-404, S15P31E107-500, S15P31E107-501 |
| `RecoveryItemUse`, `item.use` | 아이템·플레이어 → 인벤토리·HUD | 콜라캔 슬롯을 선택하고 설정의 아이템 사용 키(기본 E)를 누르면 서버가 요청자의 부상·소유권·슬롯 종류를 검증해 캔 한 개를 소비하고 체력을 회복한다. `NetworkPlayer`의 `KeyInteraction`이 같은 사용 가능 조건과 키로 한영 안내를 제공한다. 체력 가득 참·사망·빈 슬롯·다른 아이템·입력 차단 중에는 소비하지 않는다. 기본 E는 월드 상호작용이 우선이며, 대상이 없을 때만 콜라 사용으로 전달한다. `PlayerHealth.Recovered`가 기존 `PlayerSfx`의 캔 개봉·마시기 효과음을 한 번 재생하고 소비에 따른 버리기음은 억제한다. 부활·스태미너·정신력 변경은 없다. [사용·검증](recovery-can.md) | S15P31E107-317 |
| `Inventories`, `HotbarView.SelectedSlot` | 네트워크·UI → 배터리·회복·손전등 | `Gameplay` 씬의 `Inventories`가 플레이어마다 아이템 4칸을 서버에서 관리하고 모두에게 동기화한다. PDA·손전등은 칸을 차지하지 않고 칸에는 주운 배터리·회복 캔·발전기 부품(`ItemKind.GeneratorPart`, S15P31E107-271)이 들어간다. 종류로 분기하는 기능은 다른 종류를 무시해야 한다. 칸은 서버만 바꾼다(`TryAdd`·`TryTake`), 읽기는 `TryGetSlot`·`HasFreeSlot`, 변경 알림은 `Changed`. HUD 오른쪽 아래 4칸에서 숫자 키(설정 Slot1~4)로 칸을 고르며 고른 칸은 `HotbarView.SelectedSlot`이다(내 화면에서만, 아이템 사용 기능이 읽는다). | S15P31E107-114 |
| `Flashlights`, `FlashlightModel` | 플레이어·네트워크 → HUD·괴물 AI·아트 | `Gameplay` 씬의 `Flashlights`가 플레이어마다 손전등 켜짐·배터리 잔량을 서버에서 관리하고 모두에게 동기화한다. F키로 켜고 끄며, 켜져 있을 때만 닳아 가득 찬 배터리가 240초에 0%가 된다. 20% 아래면 어두워지고 깜빡이며 HUD에 `BATTERY LOW`가 뜨고, 0%면 서버가 끈다. R키는 고른 칸(`HotbarView.SelectedSlot`)이 배터리면 그 칸을, 아니면 앞쪽 첫 배터리를 서버에서 꺼내(`Inventories.TryTake`) 100%로 채운다. 켜고 끌 때 서버가 `MonsterTarget.IsFlashlightOn`을 바꾼다. 읽기는 `IsOn(clientId)`·`GetCharge(clientId)`(0~1)·`LowCharge`. 모델은 `Prefabs/Items/Flashlight.prefab`(`FlashlightModel`)을 실행 시 붙인다. 내 플레이어는 1인칭에서 몸을 숨기므로 카메라 앞에 두고, 다른 플레이어는 오른손(손목~집게손가락 뿌리 사이)에 쥐여 그 사람의 카메라(조준 Pitch 동기화) 방향으로 비춘다. Humanoid 손 본을 찾지 못하면 카메라 앞에 둔다. 켜져 있을 때만 손에 든다. 다른 플레이어가 감정 표현(`FirstPersonPlayerController.IsEmoting`)을 하는 동안은 손이 몸·방독면을 지나가므로 보이는 모델·불빛만 넣어 두고 서버 켜짐 상태·괴물 감지·배터리 소모는 그대로다. 끄면(배터리 0%·사망 포함) 0.25초에 걸쳐 1인칭은 화면 아래로 내리고 다른 플레이어는 팔을 내린 뒤 모델 Renderer를 숨긴다. HUD 장비 안내가 루트 위치를 쓰므로 루트는 옮기지 않고 안쪽 모델만 움직인다. 모델 안의 모델 안의 `LightPoint`·`Flashlight_Lens`·`Flashlight_GaugeNeedle` 이름으로 불빛·렌즈 발광·게이지 바늘을 연결한다. 불빛은 스팟 하나이고 범위는 괴물 감지(18 m, 55°)와 같다. 비친 지점이 4 m보다 멀면 거리에 따라 세기를 키워(거리 비율의 1.5제곱) 먼 벽도 보이게 한다. 조명 수 제한 때문에 렌더러는 Forward+다. 키는 아직 키 설정에 없는 고정 키다. | S15P31E107-241 |
| `ElevatorShaft.FloorCount`·`BoardingCenter(floor)`·`IsDoorOpen(floor)`, 칸 안 `NavMeshAgent` 이동 | 엘리베이터 → 괴물 학습 봇 | 학습 씬 봇(`PlayerBot`)이 계단으로 못 가는 층을 갈 때 이 API로 칸 앞에 가서 `RequestFloor`로 부르고 탄다. 칸이 움직일 때 `ElevatorShaft`가 탑승 범위 안의 `NavMeshAgent`도 `Warp`로 함께 옮긴다. 사람 플레이어(CharacterController) 경로는 그대로다. 이름을 바꾸면 봉민에게 알린다. |
| `PlayerNames`, `PlayerNameTags` | UI → 로비·ESC 메뉴·게임 화면 | 화면에 보이는 이름은 `PlayerNames.FromMember`·`InGame`에서 닉네임을 우선 사용하며 미설정자는 자리 번호로 현지화한 "플레이어 N"을 표시한다. 서버의 `PlayerSpawner.RememberSeats`가 로비 참가자 정보 전체를 보관하고 게임 씬에서 자리·닉네임을 함께 동기화한다. `TryGetMember`로 이를 읽는다. `PlayerNameTags`는 실행 시 생성되며 로컬 `FirstPersonPlayerController.SpectatorCamera`가 활성화된 관전 중에만 생존자의 머리 본 위에 이름을 표시한다. `SpectatorCamera`는 관전이 아니면 null이다. 카메라가 갱신된 뒤 투영하며 관전 대상 본인도 화면에 보이면 표시한다. 카메라 범위 밖·벽 뒤·사망·퇴장한 대상과 ESC 메뉴에서는 숨긴다. 별도 거리 제한이나 거리별 흐려짐은 없으며, 괴물 시점에도 같은 관전 카메라를 사용한다. 제목·사망 목록·이름표는 기존 `LocalizedFontBinding`의 한영 폰트를 유지하며 영어는 `Special Elite`를 사용한다. | S15P31E107-233, S15P31E107-277, S15P31E107-313 |
| `FirstPersonPlayerController.FindInteractionCollider()`, `FindInteractable()`, `InteractionDistance`, `InteractionTargeting` | 플레이어·UI → 상호작용 기능 | E 입력과 물체 옆 안내는 동일한 대상 선택을 쓴다. 유효 거리는 플레이어 설정 + 0.25 m(기본 2.75 m)이며 카메라에서 충돌체 표면까지 잰다. 일반 아이템은 중앙 32°, 내부 층 버튼은 18° 여유를 허용하고, 호출 버튼·전화기 본체는 화면 안에 보이면 후보로 삼는다. 정확히 맞힌 대상 우선, 다음은 중앙에 가까운 대상 하나다. 현재 층 내부 버튼·벽 뒤·화면 밖·거리 밖·사망·메뉴·커서 해제 때는 선택과 안내를 함께 막는다. 전화 안내는 본체 중앙에만 붙이며 수화기 들기 때 지도 자동 등록·동기화, 든 뒤에는 내려놓기를 표시한다. 키는 사용자 설정을 따른다. | S15P31E107-134, S15P31E107-259 |
| `ElevatorButton.Floor`, 시작 엘베 문·탑승 영역 → 장비 안내 | 맵·장비 → UI | `Floor`는 기존 `_floor`를 읽는 속성(0 = 1층)이며 이동 동작은 바꾸지 않는다. UI는 이름에 `ElevatorEntry_A`가 있는 시작 방의 `ElevatorDoor.IsOpen`과 `BoardingArea` BoxCollider의 로컬 center·size를 읽어, 문이 완전히 열리고 플레이어가 그 안에 있을 때 화면 왼쪽 중간에 손전등 ON/OFF, 그 아래 PDA 열기/닫기와 감정표현을 표시한다(기본 F·Tab·T, 실제 설정 키 사용). 세 줄은 같은 영역 판정으로 엘베 밖에서 함께 숨긴다. 감정표현 안내는 실제 입력과 같은 `PlayerEmotes.WheelAction`(`emote.wheel`)을 읽는다. 영역 충돌체는 꺼 둔 채로 읽는다. 배터리가 있고 잔량이 100% 미만일 때는 위치와 관계없이 손전등 옆에 R 교체를 함께 표시한다. 진입 연출에서 시작 방 이름·문 컴포넌트·영역 이름/규격이 바뀌면 UI 연결도 함께 조율한다. | S15P31E107-259, S15P31E107-258 |
| `FirstPersonPlayerController.InputBlocked`, `PlayerSpawner.TryGetSeat`, 설정 씬 겹쳐 열기 | UI → 플레이어·네트워크·설정 UI | 게임 중 ESC 메뉴(`PauseMenu`, `Gameplay` 씬)가 열려 있는 동안 `InputBlocked = true`로 내 캐릭터의 시점·이동·상호작용을 막는다(중력만 받음). 게임은 멈추지 않는다. 게임 씬의 "플레이어 N"은 서버가 스폰 때 나눠 주는 자리 번호(`TryGetSeat`)를 쓴다. 전체 설정은 `Settings` 씬을 게임 위에 Additive로 열고, `SettingsController`는 게임 위에 열렸으면 뒤로 가기 때 그 씬만 닫고 마이크 테스트 버튼을 숨긴다(음성 채팅 녹음이 끊기지 않게). | S15P31E107-228 |
| 씬 이름 `Gameplay` | 네트워크 → 게임 흐름 | 로비에서 `WorkStartRequested`가 오면 `LobbyRoster`가 서버에서 `NetworkSession.GameSceneName`(`Gameplay`)을 연다. 엘리베이터 대기 흐름(S15P31E107-109)이 생기면 그쪽으로 옮긴다. | S15P31E107-122 |
| 텍스처 `Streaming Mipmaps` 임포트 플래그 | 아트·맵 → 전체 | `Assets/_Project`의 씬·프리팹·머티리얼에서 GUID로 따라가 실제로 쓰이는 밉맵 있는 기본·노멀맵 텍스처 337장(ThirdParty 279, _Project 58)에 켜져 있다. 품질 설정의 밉맵 스트리밍(S15P31E107-530)이 켜져 있을 때만 동작하며 둘이 합쳐지면 공장 맵 텍스처 메모리가 1306→511MB로 준다(예산 512MB, 화면 품질 차이 없음 확인). UI 스프라이트·쿠키·밉맵 없는 텍스처는 제외했다. 새 3D 텍스처를 추가하면 임포트 설정에서 `Streaming Mipmaps`를 켠다. 참조 추적 스크립트는 저장소에 두지 않았다. | S15P31E107-533 |
| `RecoveryItemSpawnPoint`, `BatterySpawnPoint` 오브젝트 | 맵 생성 → 플레이어 | `TempMapGenerator`가 `GeneratedMap/SpawnMarkers` 아래에 아이템 모델을 이 이름으로 둔다. 회복 아이템(캔)은 층마다 1개, 나머지 아이템 자리는 배터리다(합계 최대 8개). 모델은 물리를 끄고 그 자리에 고정되며 외곽선만 붙어 있다. 줍기는 `ItemPickup`이 이 이름으로 짝지어 처리한다(아래). 사용은 플레이어팀이 연결한다. 모델은 `RoomCatalog`의 `Recovery Item`·`Battery Item`이고 크기 배율은 `Recovery Scale`(1.8)·`Battery Scale`(0.7)이다. | S15P31E107-232 |
| SciFi Warehouse Kit 경로 `Assets/ThirdParty/SciFiWarehouseKit` | 맵 팀 내부 | Git에 올리지 않고 각자 Asset Store에서 임포트해 이 경로로 옮기고 URP 머티리얼로 변환한다. `.gitignore`가 이 폴더를 제외하지만, 저장소의 방·벽 프리팹이 참조하는 키트 파일(프리팹·메시·머티리얼·텍스처 체인 144개와 `.meta`)은 S15P31E107-512부터 같은 경로·GUID 그대로 `git add -f`로 추적한다. CI(master) 빌드에 소품이 빠지지 않게 하기 위해서다. 새 키트 소품을 방에 쓰면 그 파일과 참조 체인도 `git add -f`로 함께 올린다. 나머지 키트 파일은 계속 무시한다. 모델 메시의 Read/Write는 `Editor/ThirdPartyMeshImport`가 임포트 때 자동으로 켠다(꺼져 있으면 NavMesh 굽기 오류로 Error Pause·릴레이 끊김이 생긴다). 임시 방 프리팹과 생성기의 닫힌 문 벽이 이 경로를 참조한다. 호러 맵 방도 엘리베이터 문·방 안 소품·변환 방의 계단 통로가 아직 이 키트를 쓰므로 계속 필요하다. | S15P31E107-201, S15P31E107-122, S15P31E107-289, S15P31E107-512 |
| 호러 키트 모듈 `Prefabs/Rooms/HorrorKit/*(Horror)` | 맵 생성 → 방 제작 | Modular Horror Kit을 6m 격자에 맞춘 부품이다(벽 0.75배 = 6 x 6m, 바닥 0.6배 = 6 x 6m, 천장 아랫면 6m). 벽은 기존 SciFi 벽과 같이 기준점이 한쪽 끝 바닥, 로컬 +Z로 6m, 문 중앙 = 기준점 + 회전 * (0, 0, 3)이다. 생성기는 벽 종류를 이름 앞부분(`Wall Plain`·`Wall Door`·`Wall DoorClosed`·`Wall Window`)으로, 방 크기를 `Floor Tile` 이름으로 알아보므로 새 방에서도 이 이름을 지킨다. 층 높이 9m는 그대로이고 천장 위 3m는 비워 둔다. 부품은 `Tools/PHONE BOOTH/Rooms/Build Horror Kit Modules`로 다시 만든다. | S15P31E107-289 |
| 호러 맵 방 `Prefabs/Rooms/HorrorKit/Rooms/`, `RoomCatalog_Horror` | 맵 생성 → 게임 흐름·미션·엘리베이터·환풍구 | 기존 SciFi 방을 그대로 두고 같은 배치에 호러 부품을 입힌 방이다. 생성기가 시작 방·계단실 등을 이름으로 구분하므로 원본과 같은 이름으로 다른 폴더에 둔다. 벽·바닥·천장만 바꾸고 엘리베이터 문·버튼·미션 칸막이·문 자리·스폰 자리는 원본 그대로다. 원본 방을 고치면 `Tools/PHONE BOOTH/Rooms/Build Horror Kit Rooms`로 다시 변환한다(시작 엘리베이터의 탈출 버튼도 이렇게 옮겨 왔다). 계단실만 키트 계단으로 따로 지으며(`Build Horror Kit Stairwell`) 변환이 덮어쓰지 않는다. 호러·오피스 `ElevatorShaft_A`의 층 버튼판·호출판·층 표시판과 `ElevatorEntry_A`의 탈출 버튼판은 변환 뒤 벽에 붙도록 직접 맞췄다(배전함 x 5.56, 판 뒷면이 두 키트 벽 안에 묻히는 두께). 원본에는 호출판이 없으므로 다시 변환하면 이 수정이 사라진다. 오피스 방 조명은 원본 세기에 `OfficeKitMapBuilder.LightIntensityScale`(0.65)을 곱한다. | S15P31E107-289, S15P31E107-460 |
| 테마별 방 조명 배율 `RoomCatalog.LightIntensityScale` | 맵 생성 → 방 조명 | 생성기(`TempMapGenerator.Build`)가 방을 놓을 때 방 안 모든 `Light.intensity`에 카탈로그 배율을 곱한다. 공장 `RoomCatalog_Horror`는 0.9, 오피스·기본은 1이다. 맵 밝기는 이 값으로만 조정하고 방 프리팹·빌더 조명값은 바꾸지 않는다. 오피스 프리팹은 빌더가 공장 프리팹 조명에 0.65를 곱해 둔 값이라 이 배율과 별개다. | S15P31E107-509 |
| 방 등장 규칙 `RoomCatalog.RoomRules`·`MinMissionSpots` | 맵 생성 → 기믹·미션 | 일반 방마다 뽑힐 확률(`Weight`)·맵당 최소(`MinPerMap`)·최대(`MaxPerMap`, 0이면 제한 없음)를 정한다. 목록에 없는 방은 확률 1, 제한 없음이다. 맵 전체 미션 자리(`MissionSpawnPoint` + 방 전용 미션 자리)가 `MinMissionSpots`보다 적거나 최소 개수를 못 채우면 그 배치를 버리고 다음 시도로 다시 만든다. `RoomCatalog_Horror`: `ValveRoom_A`·`ValveRoom_Mission` 최대 1개씩, `GlassMazeRoom_A` 정확히 1개, 보안 통제실 `SecurityControlRoom_A` 정확히 1개(S15P31E107-412), 미션 자리 13개 이상(마지막 단계 미션 8개와 추가 단말기 최대 5곳, S15P31E107-334). `RoomCatalog_Office`: 오피스 보안 통제실 `OfficeKit/Rooms/SecurityControlRoom_A` 정확히 1개(S15P31E107-502). 이 줄은 `SecurityControlRoomBuilder`의 오피스 메뉴가 넣으므로 `OfficeKitMapBuilder`로 목록을 다시 만들면 그 메뉴를 다시 실행한다. 기존 `RoomCatalog`는 규칙이 없어 예전과 같다. | S15P31E107-289, S15P31E107-412, S15P31E107-502 |
| Modular Horror Kit 메시 Read/Write | 맵 생성 → 괴물 NavMesh | 생성기는 게임 시작 때 충돌체로 NavMesh를 굽는데, 메시 충돌체의 Read/Write가 꺼져 있으면 그 충돌체가 빠진다(빌드에서는 굽기 실패). 키트는 Git에 있으므로 자동 설정 대신 메시 충돌체를 쓰는 모델 17개의 `.fbx.meta`에서 Read/Write를 켰다. 키트의 다른 모델에 메시 충돌체를 붙이면 같은 설정을 켠다. | S15P31E107-289 |
| 호러 계단실 `HorrorKit/Rooms/Stairwell_A`의 경사판 | 맵 생성 → 플레이어·괴물 | 키트 계단(`Steel_ladder`)은 디딤판 사이가 뚫려 괴물 NavMesh가 끊기므로 충돌체를 지우고 겉모습만 둔다. 실제로 밟는 면은 보이지 않는 경사판(`Stairs Ramp`)과 양옆 막이다(약 34도, 1층 → 4.5m 층계참 → 9m 층계참). 계단 위치를 바꾸면 경사판도 같이 맞추고 1층 문 ↔ 2층 문 NavMesh 경로를 다시 확인한다. | S15P31E107-289 |
| 매치 로그 `MatchRecorder`, `ElevatorSync.ResultsShown`, `POST /telemetry/matches` | 네트워크·백엔드 → 괴물 AI 학습 | 서버가 괴물 스폰 뒤 `MonsterBrain`의 `NoiseHeard`·`RoomChecked`·`ChaseStarted`·`TargetHit`·`TargetKilled`·`VentEntered`·`VentExited`와 `State`·`Chased`, `MonsterTarget.Active`, `NoiseEvents`, `MissionDirector.CompletedChanged`(목표 변경)·`MissionCompleted`(완료와 조작한 사람), `Mission.Touched`·`Failed`, `InfoExchangeMission.NextChange`·`Period`, `MonsterVoiceMimic.Mimicked`, `ItemPickup.PickedUp`, `TelephoneBooth.State`·`Holder`·`Peer`·`IsInside`, `ProximityVoice.IsSpeaking`·`TakeVoiceLevelDb`, `PlayerHealth.Hits`, `Inventories`, `Flashlights.GetCharge`, `MonsterVision.Awareness`·`Visible`·`VisibleDistance`, `MonsterBrain.PatrolChosen`·`PatrolCandidates`, `ElevatorSync.RequestAccepted`, `PlayerHealth.DraggerClientId`, `RoundContinuation.RunId`·`CompletedRounds`, 씬의 `GeneratedMap` 방 구조(`Structure`·`Points`)를 읽어 기록한다. 이 이벤트·속성의 이름이나 의미를 바꾸면 `MatchRecorder`도 함께 고친다. 형식·설정·서버 저장 위치는 `docs/development/match-telemetry.md`. | S15P31E107-370, S15P31E107-433, S15P31E107-434, S15P31E107-435, S15P31E107-438, S15P31E107-451 |
| `Mission.Worked`·`ReportWork` (schema 6) | 미션 → 매치 로그 | 각 미션이 서버 검증을 통과한 조작 단계마다 `ReportWork(clientId, step, value)`를 부르고 `MatchRecorder`가 `work` 사건으로 남긴다. 새 미션을 만들면 조작 단계마다 같이 불러야 봇 학습 로그에 빠지지 않는다. 단계 이름은 `docs/development/match-telemetry.md`. | 미션 조작 방식이 바뀌면 단계 이름·값을 같이 고치고 문서를 갱신한다. | S15P31E107-491 |
| `PlayerInputReporter` (NetworkPlayer 프리팹) | 플레이어 → 매치 로그 | 플레이어 본인이 이동 키·달리기·웅크리기·상호작용·PDA·조준 대상을 샘플 주기마다 서버 RPC로 보내고 `MatchRecorder`가 `pos`의 `ix`·`iz`·`keys`·`look`으로 남긴다. 조작 키를 바꾸면 `GameControlAction` 키 읽기를 같이 본다. | 플레이어 프리팹을 새로 만들면 이 컴포넌트를 같이 붙인다. 매치 로그를 접으면 뗀다. | S15P31E107-492 |
| `ErrorReporter`, `POST /telemetry/errors` | 네트워크·백엔드 → 전원 | 게임이 켜져 있는 동안 Error·Exception·Assert 로그와 `NetworkSession`의 방 만들기·참가 실패·성공(프로토콜·지역·걸린 초), Relay 판정 이상(`RelayProtocolFallback`·`RelayRegionSelector`의 `ReportRelay`), 연결 끊김 사유·Transport 실패(접속 뒤 초·RTT), 접속 중 1초 이상 멈춤, 지난 실행의 비정상 종료(`persistentDataPath/error-report-launch.json`), Velopack 업데이트 실패, 계정 토큰 확인 실패를 백엔드 `telemetry/errors/<UTC 날짜>.jsonl`로 보낸다. 오류 보고에는 직전 Debug 로그 20줄이 붙으므로 Debug.Log에 닉네임·계정 정보를 찍지 않는다. 같은 오류는 실행마다 한 번, 실행당 40건까지다. 새 접속 경로를 만들면 실패 예외를 `ErrorReporter.ReportConnection(단계, 예외, 초)`로, 성공을 `ReportConnected`로 알리고, 자기 전송 실패를 Error로 찍는 코드는 메시지를 `[ErrorReport]`로 시작하지 않는다. 형식·설정·저장 위치는 `docs/development/match-telemetry.md`. | 실제 오류를 Warning으로 낮추면 서버에 안 남는다. | S15P31E107-548 |

### 상호작용 안내 자동 연동 (S15P31E107-259, S15P31E107-275)

- `InteractionInstruction.HintOffset`은 공통 안내 기준점에 더하는 월드 좌표 오프셋이며 대상 선택 판정은 바꾸지 않는다. 일반 수리는 실제 게이지 높이에 맞춰 표시한다. `HasInteractionTarget()`은 정보 안내를 실행 대상으로 취급하지 않아 소지품의 E 사용 우선순위를 유지한다. (S15P31E107-327)

- `InteractionInstruction.UnavailableEntry`는 사용 불가 사유의 한영 키다. 지정된 대상은 공통 거리·시야·벽 판정으로 정보 안내를 표시하고, 실제 `FindInteractable()`은 `CanInteract`가 참일 때만 반환한다. 일반 수리는 본인 기여량 50% 이후 다른 팀원이 수리해야 한다는 안내를 표시하며, 완료되면 숨긴다. 사용 가능한 팀원은 기존 Hold 안내를 받는다.

- 밸브 기믹(S15P31E107-273) 통합: `ValveControl`의 압력 올리기/내리기는 Hold, 확정은 Press로 안내한다. `ValveMission`은 같은 정의로 지속 입력을 읽으며 기존 RPC를 유지한다. `ValveStation`은 기존 위치·시야 설정을 유지하고 `InteractionHint` 문구 덮어쓰기만 비워 자동 안내를 쓴다.
- `IInteractable`은 동작 이름의 한영 번역 키와 `Press`/`Hold`를 제공하는 `Instruction`을 필수 구현한다. 누락하면 컴파일 오류가 나며, 비어 있는 정의는 입력·안내에서 제외한다. HUD는 해당 정의와 설정 키로 안내 문장을 자동 생성한다. 예: `수리하기 + Hold` → `[E] 길게 눌러 수리하기`, `문 열기 + Press` → `[E] 문 열기`. Hold 기능은 같은 `Instruction.IsHeld`로 지속 입력을 확인한다. 기능 담당자는 `CanInteract`로 사용 가능 상태를 제공하며 입력 거리·설정 키는 플레이어 값을 따른다.
- 시체 운반은 정밀 조준 없이 1.375m 이내에서 가장 가까운 운반 가능한 시체를 일반 상호작용보다 먼저 선택한다. 입력은 고정 키가 아니라 `GameControlAction.Interact` 설정을 사용하고 서버 검증은 `PlayerHealth`가 담당한다. (S15P31E107-272)
- 위치·시선 조건은 같은 GameObject의 `InteractionHint`에서 `Anchor`, `Requires Aim`을 지정한다. `Entry Key`가 비었거나 `hudInteract`이면 자동 안내를 쓴다. 특수 문장 덮어쓰기에만 `Frontend` 한영 Smart String 키를 지정하며 동적 변경은 `SetEntry(string)`로 한다. HUD의 물체별 분기 추가는 필요 없다.
- 별도 키 행동은 `Resources/ControlActions`의 `GameKeyAction`(고유 ID·기본 키·설정 이름·동작 이름·Press/Hold)과 `KeyInteraction`을 사용한다. 예: 문 열기·기본 G·Press → `[G] 문 열기`. 이름이 없으면 오류를 표시하고 등록·입력·안내에서 제외한다. Press는 `On Pressed`, Hold는 시작·지속·종료 이벤트를 연결하며 키를 떼거나 거리·시야·벽·사용 가능 조건을 벗어나면 종료한다. 설정 항목·저장·키 중복 검사·실제 입력·HUD가 같은 정의를 읽으며 HUD 분기나 enum 확장은 필요 없다. `SetAvailable`은 입력과 안내를 함께 막고, `SetHintVisible`은 안내만 숨긴다. 서버 검증은 연결된 기능이 유지한다. 사용법은 `docs/development/interaction-actions.md`를 따른다.
- 새 상호작용의 입력과 안내를 함께 구현하는 규칙은 루트 `AGENTS.md`에 명시한다. `CLAUDE.md`는 이를 가져오며, 팀원·AI 모두 별도 고정 키 입력·안내·거리 판정을 추가하지 않고 위 공통 경로를 사용한다. 이 지침과 공통 코드·에셋이 포함된 브랜치를 받아야 다른 작업 환경에도 적용된다.
- `Flashlights`는 `flashlight.toggle`(기본 F), `flashlight.reload`(기본 R), `PdaController`는 `pda.toggle`(기본 Tab)을 `GameSettings.GetKey`로 읽는다. 장비 안내의 `{key}`·`{toggleKey}`·`{reloadKey}`도 같은 설정을 따른다. 기존 키 배열 인덱스를 유지하고 새 행동은 `ActionKeys`의 ID로 저장한다.

### PDA 지도 연동 (S15P31E107-140)

- 전화 화면 탭·지도 맞춤(S15P31E107-363): `TelephoneMemoView`는 현재 부스에 `SwitchboardNote.BelongsTo`로 연결된 메모가 있을 때만 지도/전화·수리 메모 탭 전체를 표시한다. 숨긴 탭은 입력을 가로채지 않고 메모 연결이 사라지면 내용을 지운다. 기존 수집·서버 열람 권한은 유지한다. `TelephoneScreen`은 생성한 메모 UI에 지도 영역을 연결하며, 제목·하단 안내를 보존하고 96 높이 탭 아래에 전체 맵을 맞춘다. 지도 크기가 바뀌는 프레임에 표식과 클릭 좌표를 함께 갱신한다. 별도 개발 중인 회선 수리 탭은 통합 시 같은 예약 영역 기준을 맞춘다.

- 엘리베이터 표식(S15P31E107-363): 같은 층의 엘리베이터 칸 또는 실제 문으로 직접 연결된 방을 알면 아이콘을 표시한다. 직접 탐사·전화부스 수신을 동일하게 처리하며 칸의 탐사 기록·윤곽·다른 층·주변 미션은 공개하지 않는다. 지도는 전체 층 범위를 비율 유지로 맞추므로 가로로 긴 층은 위아래 여백이 남는다.

- 전화부스 표식(S15P31E107-363): `PdaMapGraphic`은 네모 테두리·곡선 수화기와 버튼 달린 유선전화 실루엣을 그린다. 정상은 주황, 사용·통화 중은 빨강, 내가 수화기를 든 부스는 노랑이며 수신 중 점멸은 유지한다. 손 PDA와 전화기 화면이 같은 도형·상태색을 사용하며 `TelephoneScreen`의 -28 중심 오프셋과 26 클릭 반경을 유지한다. 통화·발신·부스 상태 판정은 변경하지 않는다.

- HUD 미션 진행 수(S15P31E107-329): `HUDCanvas/MissionProgressText`는 `MissionDirector.Completed/Target`을 `0/4 완료` 형식으로 읽고 PDA가 닫힌 동안 왼쪽 위에 표시한다. 목표가 정해지기 전에는 숨기며, PDA를 열면 PDA 내부 목표 표시를 사용한다. 목표 수를 HUD 코드에 고정하거나 완료 수를 별도로 집계하지 않는다.

- 탈출 안내 배치(S15P31E107-329): `EscapeResultScreen`은 로컬 `PdaController.IsOpen`을 읽어 평소에는 상단 중앙, PDA를 연 동안에는 PDA 오른쪽 빈 공간에 안내를 표시한다. 배터리 부족 경고는 손전등 표시 아래 위치를 유지한다.

- 미션 표시(S15P31E107-329, S15P31E107-363): `PdaView`는 스폰된 `Mission.All`을 스폰 ID 순서로 번호 매긴다. 지도는 알려진 방 안의 장치만 표시하고, 짝의 어느 쪽이든 알려지면 미션 탭에는 한 그룹으로 양쪽 역할·층을 표시한다. 코드 단말기/키패드, 압력 단말기/밸브, 배전반 A/B, 전화부스 A/B가 대상이다. 탐사 여부는 표시하지 않으며 장치 사이는 세로선·미션 사이는 가로선으로 구분한다. 보안 코드·압력 조절의 역할은 정보/장치로 줄이고 각 역할과 층을 한 줄에 둔다. `InfoTerminal.SourceMission`, `SwitchboardPanel.SourceMission/Side`는 기존 동기화 참조의 조회 전용 API다. 짝 장치의 미탐사 방·지도 아이콘·퍼즐 정답·바닥 부품은 공개하지 않는다. 같은 미션 번호를 공유하며 미션·완료 집계는 한 개다. 전화기의 가로 지도에도 알려진 장치의 표식만 추가하고 전화 클릭 판정은 유지한다.

- 전화 화면 입력(S15P31E107-259): `TelephoneScreen`은 수화기를 들어 화면을 처음 연 프레임의 상호작용 키를 내려놓기로 재처리하지 않는다. 이후 새로 누른 상호작용 키는 기존 `TelephoneBooth.Interact`를 호출해 수화기를 내려놓는다. 호스트에서 플레이어와 전화 화면의 `Update`가 같은 E 입력을 중복 처리하는 것을 막는다.
- 상호작용 안내(S15P31E107-259): 수화기를 들고 있는 동안에는 전화 화면의 입력 차단·커서 해제에도 내려놓기 안내를 유지한다. ESC 메뉴·설정·사망은 계속 숨긴다. 엘베 내부 버튼은 PDA·탐사와 같은 층 높이 9 m 기준의 플레이어 현재 층과 목적지가 같으면 안내를 숨긴다. 바깥 호출 버튼과 실제 E 입력·엘베 이동 동작은 유지한다.
- `PdaMapSource`는 `GeneratedMap`의 방별 `Structure` 바닥 타일과 `Points`를 읽는다. 생성기 코드는 수정하지 않는다. 타일 6m·층 높이 9m와 방/층 순서로 방 인덱스를 만들므로 맵 구조가 바뀌면 모든 피어의 인덱스 일치를 확인한다.
- `NetworkPlayer`의 `PlayerExploration`은 서버가 0.2초마다 현재 방을 확인해 일반 방·복도·통로 모두 진입한 구역의 현재 층 전체를 기록한다. 미진입 옆방·다른 층은 공개하지 않는다. `Visited(int)`는 직접 탐사, `Knows(int)`는 직접 탐사와 수신 구역이다. 목록과 `SyncCount`는 서버와 해당 소유자만 읽으며 현재 플레이어 오브젝트가 유지되는 세션 안에서만 보존한다. 전화부스 공용 합집합에도 이 방 인덱스를 등록·수신한다.
- 전화부스를 보고 상호작용 키(기본 E)로 수화기를 들면 `ToggleReceiverRpc`가 부스 내부 위치·생존·점유 검증 후 서버 전용 `PlayerExploration.SyncAtBooth`를 호출한다. 내 지도를 모든 부스가 공유하는 서버 합집합에 등록하고 공용 지도를 내려받는다. 내려놓기·통화 연결/종료는 전송하지 않는다. 새 탐사는 다시 등록해야 하고 다른 사람도 부스에서 다시 받아야 한다. 부스를 떠나도 받은 지도는 유지하며, 모든 부스가 제거되면 공용 저장소를 비운다.
- `PauseMenu.prefab`의 `PdaController`가 로컬 플레이어 카메라에 세로형 `PdaHandheld.prefab`을 붙이고 `PdaGrip/ScreenMount`에 World Space `PdaPortrait.prefab`을 장착한다. 화면 왼쪽 절반에 표시하고, 하단 중앙 아이템 슬롯과 겹치지 않도록 크기·세로 위치에 여백을 둔다. 층 선택은 PDA 하단에 가로로 배치한다. 전화기 화면은 기존 가로형 `PdaDevice.prefab`을 유지한다. 임시 손은 추가하지 않는다. (S15P31E107-261)
- `PlayerExploration.IsPdaRaised`는 모든 참가자가 읽는 장비 표시 상태다. 소유자만 `SetPdaRaised(bool)`로 서버에 요청하며 서버가 생존 여부를 확인하고 사망 시 false로 정리한다. 개인 탐사 목록의 소유자 전용 전송은 유지한다. (S15P31E107-261)
- `PdaRemoteEquipment`는 원격 플레이어의 `PdaSocket`에 PDA 본체를 부착한다. 소켓이 없으면 손·팔 없이 몸 왼쪽 앞(-0.3, 1.25, 0.4 m)에 띄운다. 플레이어 쪽 `PdaHoldPose`(Animator 옆, `FirstPersonPlayerController`가 실행 시 추가)가 `PdaSocket`을 만들어 가슴 앞(몸 방향 기준 -0.05, -0.2, 0.35 m, 화면 45° 기울임)에 두고, 소켓의 본체가 켜져 있는 동안 왼손 IK로 본체 왼쪽 손잡이를 쥔다. `PdaRemotePose`가 열림 상태에 따라 왼쪽 아래에서 꺼내고 넣는 위치·회전을 0.28초간 보간하며, 완전히 넣으면 숨긴다. 도중 토글은 현재 진행도에서 반전하고 사망 시 즉시 숨긴다. 손 완성 후 손 아래에 `PdaSocket`을 두면 연결된다. 소켓은 본체 중심의 위치·회전이며 모델은 약 0.214×0.294 m다. 원격 화면에는 개인 지도 없이 옅은 녹색만 표시한다. 플레이어 프리팹·Animator는 수정하지 않는다. (S15P31E107-261)
- 지도 키(기본 Tab)로 열기/닫기, 마우스 휠로 층 조회한다. 실제 층이 바뀌면 현재 층으로 전환한다. 이동·시선·상호작용은 유지하며 PDA에는 클릭 요소가 없다. ESC 메뉴·설정이 열리면 PDA를 닫는다. 지도 키는 `pda.toggle`의 현재 설정을 읽고 E 안내는 기존 `KeyBindingHint`를 사용한다.
- 지도 중심·배율은 조회 층의 전체 방 좌표 범위로 고정하고 탐사·지도 수신 때 바꾸지 않는다. 전체 맵 테두리와 미탐사 방·아이콘은 그리지 않는다. 한쪽 방이라도 직접 탐사하거나 전화부스에서 받은 방이면 그 방의 모든 실제 연결 문을 표시한다. 양쪽 모두 미탐사인 문은 숨긴다(S15P31E107-363). 직접 탐사는 초록색, 수신 구역은 황색이며 알려진 방이 없는 층에는 빈 지도 안내를 표시한다. 방 이름·전화부스 번호·6m 보조 격자는 숨기고 계단/승강기·전화부스 아이콘·내 위치와 방향·발견한 미션을 표시한다. 부스 아이콘의 위치 오프셋은 전화기 화면의 클릭 판정과 동일하게 유지한다. 부스 고장은 후속 범위이며 팀 완료 수/탈출 목표는 S15P31E107-329에서 연결한다.
- `PdaScreenSurface`는 고정 주사선·미세 노이즈·가장자리 어두움을 상시 표시한다. 텍스처를 실행 시 한 번 생성하고 장비 제거 시 해제한다. 확률 연출·움직이는 스캔선·전원음은 없다. PDA 텍스트는 기존 폰트를 참조하는 `FrontendFonts/PDA`를 사용한다.
- 손 PDA의 화면은 `PdaPortrait` 935×1400을 본체 `ScreenSize`(0.2948×0.3752 m)에 맞춘다. 본체 X 배율은 0.85이며 로컬에서는 승인 시안의 `PdaReferenceFrame` 이미지 외장과 실제 UI를 합성한다. 원격은 기존 3D 본체를 유지한다. 상단 목표는 공통이고 휠로 층별 지도와 마지막 `미션` 페이지를 순환한다. 지도는 850×1020 전체 영역, 미션은 850×960에 한 열 8그룹(높이 120, 이름 40, 짝 장치 역할 30·층 26)으로 표시한다. 하단 탭은 850×72 전체 폭에 간격 16·글자 36으로 배치하고 범례·키 안내는 다음 줄로 분리한다. 목록 소제목·별도 PageDown 입력은 없다. `PdaScreenSurface.Recessed`는 손 PDA에만 접촉 그림자와 옅은 유리 반사를 추가하며 전화기용 가로 UI는 층 전용으로 유지한다. (S15P31E107-261, S15P31E107-329)
- 승인 팔레트 후속(S15P31E107-363): 지도·본문·탭·목표·구분선은 형광 녹색, 공유 구역은 밝은 황색이다. 일반 수리 #F0E8D2, 밸브 #42B2D7, 보안 코드 #FFD84A, 발전기 #4099FF, 유리 미로 #A99BDD, 배전반 #B7DE62, 전화 음성 동시 수리 #F05F55, 정상 전화부스 #FF963C를 쓴다. 기믹은 지도·목록 모두 원형 테두리이고 일반 전화부스 위치는 네모 테두리다. 방 내부의 불투명도는 65%이며 완료 아이콘·행도 82% 밝기를 남긴다. 손 PDA와 전화기 화면에 같은 기준을 적용한다. 주사선은 `Screen` 배경 자식으로 실제 글자·아이콘·지도 선을 덮지 않으며 기존 입력·게임 판정은 유지한다.
- 전화 음성 수리 UI·PDA 종류·아이콘 연결은 사용자 요청으로 제거했다(S15P31E107-430).
- PDA 본체 도장면은 기존 SciFi Warehouse Kit의 `walls_a.png`를 참조한다. 테스트 씬·전용 검증 코드·빌드·이미지·로그는 로컬에만 보관하며 이 MR에 포함하지 않는다.

## 임시 파일

| 경로·설정 | 이유 | 삭제 조건 | 티켓 |
| --- | --- | --- | --- |
| 제품 Assets 밖 `outputs/pda-wording-checks-494/` | PDA 문구의 Unity 화면 검증·캡처와 MR 게시 자료 | 검증 결과와 캡처를 MR에 남긴 뒤 삭제할 수 있다. 제품 Assets와 빌드에는 포함하지 않는다. | S15P31E107-494 |
| 제품 Assets 밖 `outputs/cursor-state-456/`, `outputs/result-enter-456/` | 커서·입력 회귀 검사 스크립트와 결과, 현재 런타임 소스의 Unity C# 컴파일 응답 파일·산출물, 에디터 실행 확인 자료 | 실제 플레이 검증과 변경 검토가 끝나 필요한 결과를 남기면 삭제할 수 있다. 제품 Assets와 빌드에는 포함하지 않는다. | S15P31E107-456 |
| 제품 Assets 밖 `outputs/modal-refine-400/` | 다섯 패널 붓결·ESC 간격 후속의 수정 전 사본, 글꼴·이벤트 기준값·비교 기록과 임시 작성·검증 파일 | 재생 확인을 마치고 필요한 결과를 MR에 남기면 삭제할 수 있다. 제품 Assets와 빌드에는 포함하지 않는다. | S15P31E107-400 |
| 제품 Assets 밖 `outputs/modal-style-400/` | 결과·ESC·나가기·미저장·서버 안내 외형의 임시 작성·검증 스크립트, 수정 전 사본과 캡처 | 실행 검증을 마치고 필요한 결과를 MR에 남기면 삭제할 수 있다. 제품 Assets와 빌드에는 포함하지 않는다. | S15P31E107-400 |
| 제품 Assets 밖 `outputs/warning-english-400/` | 영어 경고 제목·본문·헤드폰 안내의 임시 렌더 검증과 캡처 | 검증 결과를 MR에 남긴 뒤 삭제할 수 있다. 제품 Assets와 빌드에는 포함하지 않는다. | S15P31E107-400 |
| 제품 Assets 밖 `outputs/language-no-frame-400/` | 언어 버튼 테두리 제거 전 씬 사본과 임시 실행 검증·캡처 | 검증 결과를 MR에 남긴 뒤 삭제할 수 있다. 제품 Assets와 빌드에는 포함하지 않는다. | S15P31E107-400 |
| 제품 Assets 밖 `outputs/menu-version-400/` | 메인 화면 버전 표시의 임시 작성·검증 스크립트와 캡처 | 버전 표시 검증을 마치고 필요한 결과를 MR에 남기면 삭제할 수 있다. 제품 Assets와 빌드에는 포함하지 않는다. | S15P31E107-400 |
| `Assets/_Project/Scripts/Monster/MonsterSandboxNavMesh.cs`, `Scenes/Sandbox/MonsterSandbox.unity` | 맵·플레이어 없이 괴물 AI를 검증하는 2층 테스트 씬과 NavMesh 생성 | 맵 생성이 서버에서 NavMesh를 굽고 실제 게임 씬에서 괴물을 검증할 수 있으면 삭제한다. | S15P31E107-151 |
| `Assets/_Project/Scripts/UI/DamageVignette.cs`, `HUDCanvas.prefab`의 `DamageVignette` | 1번 맞은 동안 화면 가장자리를 붉게 칠하는 임시 표시. `HUDCanvas` 프리팹 첫 자식으로 들어가 로컬 플레이어의 `PlayerHealth`를 실행 시 찾는다. 샌드박스는 Inspector로 직접 연결한다. | 최소 HUD(S15P31E107-167)가 피격 표시를 구현하면 프리팹의 오브젝트와 함께 삭제한다. | S15P31E107-157, S15P31E107-244 |
| `Assets/_Project/Scripts/Monster/MonsterSandboxNetwork.cs`, `MonsterSandbox` 씬의 `NetworkManager` | 호스트·클라이언트에서 괴물 환풍구 동기화를 확인하는 임시 네트워크 구성. 메인 에디터가 호스트, Multiplayer Play Mode 가상 플레이어가 클라이언트가 된다. Play 전 `MonsterSandbox`를 Build Settings에 넣어야 하며 그 변경은 커밋하지 않는다. | 실제 게임 씬에 환풍구 지점이 생겨 거기서 확인할 수 있으면 삭제한다. | S15P31E107-245 |
| `Assets/_Project/Scripts/UI/DamageVignette.cs` | 1번 맞은 동안 화면 가장자리를 붉게 칠하는 임시 표시. 테스트 씬 HUD에만 연결돼 있다. | 최소 HUD(S15P31E107-167)가 피격 표시를 구현하면 삭제한다. | S15P31E107-157 |
| `Scenes/Sandbox/HUDPreview.unity`, `HudController`의 Test Values·`ApplyTestValues`·`Start` 테스트 적용 | 플레이어 데이터 없이 HUD 상태와 한영 표시를 확인 | 실제 데이터 연결과 게임 씬 통합 검증이 끝나면 테스트 필드·메서드·초기 적용을 제거하고 Sandbox 씬의 유지 여부를 정한다. HUD 프리팹과 표시 기능은 유지한다. | S15P31E107-167 |
| `Assets/_Project/Scripts/UI/LobbyRosterView.cs` | 참가자 목록·참가 코드를 IMGUI로 임시 표시 | 계약서 UI(S15P31E107-108)가 목록과 참가 코드를 표시하면 삭제한다. | S15P31E107-105 |
| `Assets/_Project/Scripts/MapGeneration/TempMapGenerator.cs`, `Assets/_Project/Scenes/Sandbox/ProcGenTest.unity` | 절차적 맵 생성 PoC. 스폰 위치는 색깔 도형으로만 표시한다. | 정식 맵 생성기가 `MapGeneration`에 들어오면 삭제한다. | S15P31E107-56 |
| `Assets/_Project/Prefabs/Rooms/` 의 `Warehouse_A`, `MachineRoom_A`, `Corridor_A`, `ControlRoom_A`, `Stairwell_A` | 무료 에셋으로 만든 임시 방. 에셋이 없는 PC에서는 벽·바닥이 빠져 보인다. `Gameplay`는 이제 호러 변환 방을 쓰지만, 이 방들이 변환의 원본이다. | 호러 키트로 방을 직접 지어 변환이 필요 없어지면 삭제한다. | S15P31E107-201, S15P31E107-289 |
| 호러 맵 방 안의 SciFi 소품, 변환 방의 SciFi 계단 통로 | 기능 부품과 소품은 변환에서 그대로 두어 아직 SciFi 모양이다. 엘리베이터 문짝은 Office 팩 `Elevator_Doors` 모델로 바꿨다(S15P31E107-324). | 호러 키트 모델로 교체하면 이 줄을 지운다. | S15P31E107-289, S15P31E107-324 |
| `ScanPulse`의 `TestFireKey`(Tab) | 지도(PDA) 입력이 없어 스캔 연출을 직접 시험하려고 Tab으로 쏜다. | PDA 열기에 `ScanPulse.Fire`를 연결하면 상수와 입력 처리를 지운다. | S15P31E107-235 |
| `Assets/_Project/Scripts/Telephone/PhoneTones.cs` | 전화 효과음 클립이 연결된 경우 클립을 우선 사용한다. 벨·연결음 클립이 없는 경우와 통화 중 신호는 기존 생성음을 사용한다. 부스 외피는 GLB, 전화기는 WallPhone 기반 메시와 새 수화기를 사용한다(S15P31E107-302). 문은 서버 상태로 여닫고 수화기는 기존 `Holder`를 따라 이동한다. | 모든 신호음의 클립 연결과 대체 경로 제거가 끝나면 삭제한다. | S15P31E107-134 |
| `Prefabs/Missions/RepairStation.prefab`·`ValveStation.prefab`·`SecurityKeypad.prefab`·`InfoTerminal.prefab`·`InfoTerminalValve.prefab`·`GeneratorStation.prefab`·`GeneratorPart.prefab`의 도형, `HotbarView`의 부품 아이콘 도형과 `Art/Materials/MissionStation*.mat` | 미션 장치 아트가 없어 상자·램프·진행 막대·바퀴·키패드·톱니 부품 도형으로 만들었다. | 미션 장치 모델이 생기면 모델로 바꾸고 삭제한다. | S15P31E107-142, S15P31E107-269, S15P31E107-148, S15P31E107-271, S15P31E107-338 |
| 호러 `ElevatorEntry_A`·`ElevatorShaft_A`의 버튼판·버튼·층 표시등 도형 | 버튼판은 녹슨 철판 상자, 버튼은 `ElevatorButtonLamp.mat` 원기둥, 글자·층 숫자는 TextMeshPro다. 버튼 불빛(`ElevatorButtonLamp`)은 요청한 층에 칸이 도착하면, 시작 엘베 닫기 버튼은 출발 취소 때 꺼진다. 임시 결과 표시는 S15P31E107-299의 공통 결과 프리팹으로 교체했다. | 엘리베이터 버튼 모델이 생기면 교체한다. | S15P31E107-129, S15P31E107-299, S15P31E107-324 |
| `Assets/_Project/Scripts/Missions/MissionTones.cs` | 미션 사운드가 없어 딸깍(정보 변경)·경보(오입력) 소리를 코드로 만든다. | 사운드 에셋(S15P31E107-166)이 생기면 클립으로 바꾸고 삭제한다. | S15P31E107-269 |
| `GlassMazeStation`의 계기판·버튼·안내판 도형, `GlassMazeRoom_A`의 칸막이·미로 타일 도형, 사이렌 `SciFiWarehouseKit/Demo/Audio/SFX/siren.wav` | 계기판·안내판 모델과 알람 사운드가 없어 도형과 에셋 데모 소리를 쓴다. 키트 데모 폴더를 지우면 사이렌이 빠진다. | 미션 장치 모델·알람 사운드(S15P31E107-166)가 생기면 빌더에서 교체한다. | S15P31E107-274 |
| `Scenes/Sandbox/MlAgentsPipelineTest.unity`, `Scripts/Monster/Learning/PipelineTestAgent.cs`, `tools/monster-ai/configs/pipeline_test.yaml` | ML-Agents 학습 흐름(Linux 서버 빌드 → GPU 서버 학습 → .onnx 추론)을 괴물 코드 없이 검증하는 최소 에이전트. | 괴물 방 선택 학습 씬·에이전트가 들어오면 삭제한다. 빌드 메뉴 `Editor/MlAgentsServerBuild.cs`와 `tools/monster-ai/README.md`는 그때 괴물 학습용으로 바꿔 유지한다. | S15P31E107-263 |
| `Scenes/Sandbox/MonsterTraining.unity`, `Scripts/Monster/Learning/MonsterTrainingBootstrap.cs`, `TrainingCameraFollow.cs` | 네트워크 없이 `TempMapGenerator`로 판마다 새 맵을 만들고 괴물을 놓는 학습 씬. 빌드 메뉴 `Tools > Monster AI > Build MonsterTraining Linux Server`. 카메라 따라가기는 에디터 확인용이다. | 정식 맵 생성기가 들어오면 생성 호출을 바꾼다. 괴물 학습을 접으면 삭제한다. | S15P31E107-266 |
| `Scripts/Monster/Learning/PlayerBot.cs`, `PlayerBotSettings.cs`, `Prefabs/Monsters/Learning/PlayerBot.prefab`, `Data/Monster/Learning/PlayerBotSettings.asset` | 학습 씬에서 사람 대신 소음·위치를 만드는 NavMesh 캡슐 봇. 이동 속도·스태미너는 `NetworkPlayer.prefab` 값을 복사해 두었으므로 플레이어 이동 수치를 바꾸면 `PlayerBotSettings.asset`도 같이 고친다. 미션 위치는 생성기의 `MissionSpawnPoint` 마커를 쓴다. 아이템은 생성기가 놓은 `SpawnMarkers`의 `BatterySpawnPoint`·`RecoveryItemSpawnPoint` 모델을 봇이 직접 줍고 `SetActive(false)`로 숨긴다(이름은 `ItemPickup` 상수를 쓰므로 마커 이름을 바꾸면 그 상수를 고친다). | 괴물 학습을 접으면 삭제한다. 미션 시스템이 들어오면 목표를 실제 미션으로 바꾼다. | S15P31E107-268, S15P31E107-369 |
| `Scripts/Monster/Learning/MonsterAgent.cs`, `tools/monster-ai/configs/*.yaml` | 괴물 순찰 방 선택 학습. `MonsterAgent`·`BehaviorParameters`는 `Monster.prefab`에 붙어 있어 게임 호스트도 `Data/Monster/Learning/MonsterRoomChoice.onnx`로 순찰 방을 고른다(S15P31E107-374). 모델을 빼면 Heuristic(규칙)으로 돌아간다. 학습 씬 전용 변형 `MonsterTrainee.prefab`은 지웠다. 미션 관측은 `Mission.All`·`MissionDirector.Instance`(성웅 님 영역의 공개 API)를 읽기만 한다. | 괴물 학습을 접으면 `Monster.prefab`에서 두 컴포넌트를 떼고 삭제한다. | S15P31E107-285, S15P31E107-374 |
| `Scenes/Sandbox/LocalGameplay.unity`, `Scripts/Testing/LocalGameplayLauncher.cs` | 로비·Relay 없이 혼자 최신 게임을 해 보는 테스트 씬. Play하면 Bootstrap을 띄우고 메뉴 씬이 뜬 뒤 로컬 호스트로 `Gameplay`를 연다. Bootstrap·메뉴 씬 이름(`NetworkSession.MenuSceneName`)이 바뀌면 같이 고친다. | 팀 공용 로컬 실행 방법이 생기거나 사람 기준 측정이 끝나면 삭제한다. | S15P31E107-294 |
| `Scripts/UI/LoginPanel.cs`, `opening` 씬 `LoginPanel`·`AccountSelector`·`AccountStatusLabel` | 계정 → 시작화면 | 시작화면(유정 님 영역)의 `MainMenuController`가 `PlayerAccount.NeedsLoginPrompt`를 보고 로그인 창을 띄우고, 계정 버튼(`OnAccountClicked`)으로 로그인 창 열기·로그아웃을 한다. 창 자체와 `PlayerAccount`의 로그인·로그아웃은 봉민 담당. 문구는 Frontend 표의 `login*`·`account*` 키. | 시작화면을 다시 만들면 `LoginPanel`과 계정 블록을 같이 옮기고 `MainMenuController`의 세 참조를 다시 연결한다. | S15P31E107-488 |
| `Audio/Narration/TempTTS/`, `Audio/Narration/NarrationVoice_TempTTS.asset` | 성우 녹음 전까지 안내 방송에 쓰는 Windows TTS(Heami·Zira) 기계음 처리 음성. 배포 라이선스 미확인 | 성우 녹음이나 상업 이용이 허락된 음성으로 대본(`Settings/Resources/Narration`)의 Voice를 바꾸면 폴더째 삭제한다. 공개 배포 전에 반드시 교체한다. | S15P31E107-384, S15P31E107-406 |
| `Assets/_Project/Sandbox/MonsterCreepyCrawl/`(MonsterCreepyCrawlTest 씬·스크립트·Animator Controller·Head Mask) | 3번 Creepy Crawl·4번 Fast Creepy Crawl 모션 확인 전용 테스트 씬. 실제 게임 코드와 연결하지 않고 빌드 설정에 넣지 않는다. | 3번, 4번 실제 Gameplay 추격 연동 및 Host/Client 검증을 완료하고, 테스트 씬이 더 이상 필요하지 않다고 확인된 후 별도 정리 작업에서 삭제한다. | S15P31E107-496, S15P31E107-499 |
| `Assets/_Project/Sandbox/SpiderCrabGimmicks/`(SpiderCrabGimmicksTest 씬·`SpiderCrabGimmicksTestHarness`·Editor 빌더·테스트용 회색 머티리얼) | SpiderCrab 표면 경로망·벽·천장 이동·몸 시야·공격 보류·다리 소리·거미줄 주기를 확인하는 전용 씬. 천장 4.5 m 복도(벽 선반·들보), 문틀, 기둥이 있는 천장 4.5 m 방을 둔다. 빌드 목록에 넣지 않으며 씬 동기화를 끈 호스트로 시작한다. 메뉴 `Factory Escape/Testing/Build SpiderCrab Gimmicks Test`로 다시 만든다. `SpiderCrabPlayTest` 씬·`SpiderCrabPlayTestLauncher`·`SpiderCrabPlayTestTool`은 실제 Gameplay에서 직접 확인하는 에디터 전용(`#if UNITY_EDITOR`) 실행 씬이다. 메인 에디터를 127.0.0.1 호스트, Multiplayer Play Mode 가상 플레이어를 클라이언트로 붙여 고정 시드 495089796 맵을 열고, 이 씬으로 시작한 판에만 F1~F10 단축키(소환·숨기기·오르기 강제·거미줄 넣기/지우기·순간이동·따라오기)와 상태 표시를 붙인다. 테스트 조작은 실행 중 인스턴스만 바꾸고 프리팹·씬 값은 바꾸지 않는다. 빌드 목록에 넣지 않는다. | SpiderCrab 벽·천장 이동을 실제 게임에서 켜고 검증한 뒤 정리 작업에서 삭제한다. | S15P31E107-582 |
| `Assets/_Project/Sandbox/MonsterSixVariantsTest/`(MonsterSixVariantsTest 씬·테스트 컨트롤러·Editor 빌더·괴물 6종 테스트 모델·전용 Animation Clip·괴물별 Animator Controller) | 신규 괴물 6종(LongNeck·BigEyes·TwistedHead·SpiderCrab·FacilityStalker·OfficeGirl)의 리깅·Idle/Walk/Run/Attack·특수 공격·특수 추격을 눈으로 확인하는 전용 테스트 씬. BigEyes·TwistedHead는 원본에 Armature가 없어 Blender 복사본에서 새로 리깅한 `_Rigged.fbx`를 쓰고, 임포트 때 테스트 복사본의 Skin Weight를 보정한다(`MonsterSixVariantsTestModelImporter`·`WeightSmoother`, LongNeck·OfficeGirl·SpiderCrab). TwistedHead·LongNeck은 Blender에서 Weight를 다시 나눈 `Monster_TwistedHead_WeightFix_Rigged.fbx`·`Monster_LongNeck_WeightFix.fbx`를 쓴다. TwistedHead는 손·팔이 엉덩이·허벅지에 붙은 메시를 팔/몸 경계에서 갈라 막았으므로 위치로 정점을 합치는 임포트 보정에서 뺀다. 두 수정본의 `.meta`는 원본 Humanoid 매핑을 그대로 복사했고, 원본 FBX(`Monster_TwistedHead_Rigged.fbx`·`Monster_LongNeck.fbx`)는 테스트 씬에서 쓰지 않지만 비교용으로 남긴다. SpiderCrab의 Idle·Walk·Run·Chase는 FBX 임포트 설정에서 Loop Time을 켰다. Mixamo·HandCrawl 원본과 `Monster.prefab`·`Monster.controller`·Gameplay 씬에는 연결하지 않고 빌드 설정에 넣지 않는다. 씬·Clip·Controller는 `Factory Escape/Testing/Build Monster Six Variants Test` 메뉴로 다시 만든다. | 신규 괴물을 실제 게임에 적용하는 작업에서 필요한 모델·Clip을 정식 경로로 옮기고, 테스트 씬이 더 이상 필요하지 않다고 확인된 후 별도 정리 작업에서 삭제한다. | S15P31E107-542 |
| `Assets/_Project/Sandbox/MonsterDeathJumpscare/`(미리보기 씬·조작·Editor 빌더·신규 괴물 6종 점프스케어 프로필, `JumpscareMultiplayerTest` 씬·`JumpscareMultiplayerLauncher`) | 네트워크 없이 괴물 7종 사망 점프스케어를 눌러 보는 테스트 씬. `JumpscareMultiplayerTest`는 메인 에디터를 로컬 호스트, Multiplayer Play Mode 가상 플레이어를 127.0.0.1 클라이언트로 붙여 실제 Gameplay에서 Host/Client 사망 연출을 확인한다(가상 플레이어는 게임 중 참가라 관전자로 들어온다). 실제 게임과 같은 `DeathJumpscarePresenter`를 쓴다. 호스트는 가상 플레이어 접속을 최대 30초 기다린 뒤 Gameplay를 연다(테스트 씬 전용). `JumpscareGameplayProbe`(정면·측면·후면 AI 공격 사망·연속 캡처·첫 프레임 측정)와 `MonsterBehaviorProbe`(7종 순찰·감지·추격·공격·데미지·복귀 측정, Host/Client 상태 한 줄)는 eval로 부르는 검증 도구다. 배치·체력·전원 사망 판정만 테스트용으로 바꾸고 AI·판정 코드는 바꾸지 않는다. 프로필 값은 `Factory Escape/Testing/Build Monster Death Jumpscare Preview` 메뉴의 빌더 표가 기준이고 다시 실행하면 같은 값으로 덮어쓴다. 신규 6종 모델은 `Sandbox/MonsterSixVariantsTest/Models`를 참조하므로 게임 데이터에서 이 폴더를 참조하지 않는다. 빌드 설정에 넣지 않는다. | 신규 괴물을 실제 게임에 넣을 때 6종 프로필을 정식 경로로 옮기고 각 괴물 프리팹에 `MonsterJumpscareSource`를 붙인 뒤, 테스트 씬이 필요 없으면 삭제한다. | S15P31E107-563 |

## 전화부스 외형 통합 (S15P31E107-302)

기존 TelephoneBooth 프리팹 GUID를 유지해 자동 배치와 전화·탐사·음성 상태에 연결한다. 문은 공통 상호작용 안내와 서버 검증을 사용한다. 통화 중 로컬 수화기·줄은 숨기고, 원격 플레이어는 기존 Holder 상태에 따라 오른팔 IK·손목·손가락 보정으로 수화기를 귀에 댄다. EarpieceAnchor·GripAnchor·ReceiverSocket을 모델과 함께 유지한다.

수화기는 부스 안에서만 받는다. 기존 3.5 m 거리 검사를 프리팹의 `_useBounds`(로컬 중심 (0,1.2,0.0455), 크기 (0.96,2.16,0.88)) 안의 플레이어 발 위치 검사로 대체했다. UI 안내·서버 받기/발신/지도 접근·통화 유지가 같은 범위를 사용하고, 벗어나면 수화기와 통화를 종료한다. 확대 카메라 좌표로 내부 여부를 판정하지 않는다.

공용 NetworkPlayer near clip은 0.3 m를 유지한다. TelephoneScreen이 로컬 카메라에 한 번 붙이는 TelephoneCameraClipping은 전화기 본체 Collider에서 0.55 m 이내일 때만 최대 0.05 m로 줄이고, 이탈·카메라/컴포넌트 비활성화 시 이전 값을 복구한다. 전화기와 가까운 동안 같은 카메라의 다른 물체에도 해당 near clip이 적용된다.

부스 외피는 폭 20%·깊이 10% 확대했고 높이·전화기·수화기 크기는 유지한다. 뒷판 위치는 고정하고 깊이를 입구 방향으로 늘렸으며 문 폭·힌지·사용 범위도 함께 맞췄다. 부스 모델의 문은 +Z, 뒷판은 -Z다. +Z를 벽 쪽으로 향하게 하는 공용 SpawnMarkers의 규칙은 유지하며, TelephoneSpawner에서만 Y축 180°를 추가해 뒷판이 벽을 향하게 한다.

늦게 접속한 Client에서도 올바른 자세가 보이도록 머리·손·손가락 기준 회전은 첫 OnAnimatorIK의 평가된 자세에서 구한다. 수화기 초기 바인딩 때 스폰 자세로 미리 계산하지 않는다. 실제 별도 Windows Client에서 이미 수화기를 든 Host의 자세와 E 종료 후 복구를 확인했다.

부스 외피는 Higgsfield GLB를 쓰며, 전화기는 기존 WallPhone의 회색 본체·화면 크기를 유지한 Unity 에셋이다. 아래 버튼·패널을 제거하고 화면만 오른쪽 영역의 세로 중앙으로 옮겼다. 깊이 11.5 cm 본체와 진회색 곡면 수화기는 선반 받침 위에 놓고, 옅은 마모와 작은 마른 핏자국을 더했다. 거치 시 스피커 면은 본체를 향한다. 공용 PdaDevice의 변형 TelephoneDisplayView를 유리 화면 비율에 맞춰 중복 테두리·상하 여백 없이 채우며 원본 PDA는 유지한다. CordStart·CordGuide·CordEnd는 굵기 6.5 mm 줄을 선반 앞쪽으로 안내한다.

TelephoneBeacon은 기존 Ringing 상태와 서버 시각을 읽어 벨과 함께 약한 주황색 스폿 하나를 0.5초에 한 바퀴 회전시키고, 수신·취소·종료 시 끈다. 각 클라이언트에서 빛이 카메라를 향할 때 렌즈도 밝아진다. 따뜻한 천장등·간판·전화기 에셋은 프리팹에 함께 저장된다. 최종 구성과 검증 한계는 [전화부스 문서](phone-booth.md)를 따른다.

TelephoneBoothDoor의 문 소리는 기존 `_open` 상태 변경에서 각 피어가 재생한다(S15P31E107-307, S15P31E107-399). 승인한 v13에 맞춰 `_openClip`은 맨 앞 기존 열림음→A 경첩음, 새 `_closingHingeClip`은 닫는 동안의 A 경첩음으로 분리한다. 닫힌 각도에 도착하면 움직임 소리를 멈추고 기존 `_closeClip`을 `PlayOneShot`으로 한 번 재생한다. 개폐 속도는 기존 110°/s(100° 회전 약 0.909초)를 유지하며, 반전하면 이전 재생과 대기 충격음을 취소한다. 늦은 접속 시 과거 소리는 재생하지 않는다. 기존 열림·닫힘 GUID를 유지하고 새 `Telephone_BoothDoorHinge.wav`를 프리팹에 연결한다. `DoorAudio`는 문 자식 3D AudioSource이며 Effects 음량 설정을 따른다. [음원 출처·가공과 검증](phone-booth-door-sfx.md).

수신 벨의 플레이어 청취 거리는 Linear 20 m이며, `TelephoneBellAcoustics`가 실제 활성 AudioListener와 부스의 층 차이를 적용한다(S15P31E107-315). 한 층 차이는 700 Hz Low-pass, 두 층 이상 차이는 벨만 무음이며 같은 층으로 돌아오면 복원한다. MonsterSettings의 공용 층 높이를 사용한다. 벨 WAV는 청감 후속에서 원본 대비 1.2배 증폭했다. 수화기 2D 연결음·통화 음성·NoiseSettings의 괴물 PhoneRingRadius(35 m)·서버 Ringing 상태는 이 청취 제한과 별개다. 수화기 Earpiece AudioSource만 TelephoneEarpieceVolume을 사용해 Effects × 1.6(최대 1)로 재생하며 기존 AudioVolumeBinding은 해당 자식에서만 제거했다. 성웅의 음성 작업 S15P31E107-310과 범위를 분리해 공용 음성/AudioVolumeBinding 코드는 수정하지 않는다.

발신 버튼음은 TelephoneBooth.RequestDial의 로컬 검증 후 별도 DialButtonAudio에서 한 번 재생한다(S15P31E107-315). 버튼을 누르면 수화기 대기 루프를 즉시 끄고 버튼음을 재생하며, DialButtonAudio 재생이 끝날 때까지 로컬 수화기 루프를 대기시켜 연결음/통화 중 신호가 겹치지 않게 한다. 서버 발신·수신 상태 처리는 즉시 진행한다. 지도에서 상대 부스를 클릭하는 기존 경로를 사용하며, 수화기 미사용·다른 소유자·OffHook 이외 상태·자기 자신/null·부스 외부 요청은 버튼음과 로컬 발신 요청을 보내지 않는다. 서버 DialRpc의 검증도 유지한다. 다른 피어에는 버튼음 재생 이벤트를 보내지 않으며 2D AudioSource/Effects 설정을 사용한다.

수화기 들기 클립은 최종 요청에 따라 null이며, 내려놓기는 사용자 제공 효과음을 0.345초로 가공해 기존 Holder 변경 이벤트에서 3D 원샷으로 재생한다(S15P31E107-315). `_handsetDownGain` 4배를 적용하되 재생 배율×소스 음량을 1 이하로 제한한다. 런타임 원샷 소스는 템플릿에 적용된 Effects 음량을 복사하지 않고 기준 1에서 AudioVolumeBinding을 한 번 적용한다. 대기음·연결음 등 수화기 루프의 1.6배 설정은 별개로 유지한다.

부스 문은 InteractionHint의 RequiresAim을 끄고, 부스 루트의 DoorInteractionAnchor(입구 중앙·높이 1.65 m)를 사용한다(S15P31E107-315). 공용 90도/화면 안 후보 규칙으로 내부에서 문을 고르기 쉽게 하며 안내 위치는 문 회전과 독립적이다. 거리·화면 뒤·벽 가림·E 입력·서버 거리 검증은 기존 공통 경로를 유지한다. 수화기 화면 확대 중 E는 내려놓기이며 이 동작을 문 조작으로 바꾸지 않는다.

E 확대 중에만 TelephoneDisplayView의 1400×850 가로 지도와 로컬 카메라 투영을 함께 맞춘다. 전화기 메시 크기와 원격 외형은 유지한다. 카메라 이동은 플레이어 높이 갱신 뒤 LateUpdate에서 적용하고 종료 시 위치·회전·FOV·자동 종횡비를 복구한다. 지도는 상태 HUD와 인벤토리 사이에 두며 전화 중 내려놓기 안내만 왼쪽 아래에 표시한다.

부스 유리 4면의 먼지층과 프레임 녹 7곳은 TelephoneBooth 프리팹의 렌더 전용 자식이다. 별도 Collider·NetworkObject·스크립트를 추가하지 않는다. 문에 붙은 먼지/녹 5개는 DoorPivot 아래 계층을 유지해 서버 동기화 문 회전을 따른다. 원본 GLB 대신 PhoneBooth 폴더의 전용 재질·PNG를 참조한다.

`Scenes/Sandbox/PhoneBoothTest.unity`와 `Scripts/Testing/PhoneBoothTestMap.cs`는 맵 생성 없이 두 부스의 문·수화기·지도·통화를 확인하기 위한 임시 검증용이다. 실제 게임 맵에서 같은 Host/Client 검증을 안정적으로 수행할 수 있게 되면 두 파일과 테스트 씬의 Build Settings 등록을 함께 제거한다.

## 교환기 복구 (S15P31E107-314)

- S15P31E107-504: 키패드 12개·밸브 3개 조작부는 S15P31E107-505의 공통 `HudController.SetAimTarget`·`InteractionAimGraphic`을 사용한다. 정답 여부·조작 판정·프리팹·엘리베이터와 다른 기믹의 공통 표시는 바꾸지 않는다.

- 플러그를 잡은 작업자와 선 번호는 SwitchboardPanel 서버 상태다. 기본 상호작용으로 뽑기/돌려놓기/단자 연결을 처리하며 HUD도 같은 상태를 읽는다. 손 모델 없이 기존 플러그·케이블만 시선을 따라 움직이고 원격 위치는 기존 플레이어 시선 동기화를 사용한다. 원본 플레이어 프리팹/애니메이션은 수정하지 않는다. 패널 여백·배선 이동 검증은 [교환기 문서](switchboard-repair.md)의 최신 항목을 따른다.

- S15P31E107-453: 줄을 잡은 동안 기본 상호작용은 같은 배전반의 빈 단자를 보면 연결하고, 그 외에는 시선과 관계없이 놓는다. 이 상태는 다른 E 행동보다 먼저 처리하고 소지품의 같은 키 사용도 막는다. `IsMoving` 입력 의도만으로 해제하므로 이동 충돌 여부와 무관하며, 고개만 돌릴 때는 유지한다. HUD 빈 원 조준점·선택 테두리·놓기 안내는 같은 대상과 설정 키를 따른다. 조준점은 기본 회백색이며 실제 연결 가능한 단자를 선택할 때만 연두색(#B7DE62)이다. 움직이는 플러그 콜라이더는 Trigger다. `tools/gimmick-checks/SwitchboardControlsChecks.cs`는 검증 전용 Pipeline 스크립트로 빌드에 포함하지 않는다. 임시 편집 코드·결과·캡처 `outputs/switchboard-controls/`는 로컬 자료이며 커밋에 포함하지 않는다.

- S15P31E107-453 정렬 후속: 배전반 외함은 1.42×1.95m, 번호 단자 간격은 0.225m다. 숫자는 구멍과 같은 높이·깊이에 붙이고, 연결 플러그는 단자 축으로 장착한다. 배전반의 고정 외형은 `BakeStaticGeometry`로 합쳐 저장되므로 조작부 Transform을 옮길 때 본체·Remote 메시도 재생성한다. 튜토리얼은 기본 프리팹 Variant 상속을 유지한다. 자세한 수치·검증은 [교환기 문서](switchboard-repair.md)의 최신 항목을 따른다.

- `SwitchboardMission`은 서로 다른 층의 4선/6단자 배전반 두 개를 한 미션으로 집계한다. 각 배전반 근처 전화부스에는 상대 배전반의 메모를 배치한다. 정답은 판 시작 때 서버에서 한 번 생성하며 오접속·재통화로 바뀌지 않는다. S15P31E107-350부터 네 선을 모두 꽂은 후 전체를 판정하고, 오답 연결도 보존해 다시 뽑아 수정한다. 개별 선의 정답은 표시하지 않는다.
- `SwitchboardNote` 수집은 특정 전화기에 메모를 등록한다. 서버는 수집 여부·연결된 부스·수화기 소유자·생존/접근 조건을 확인한 뒤 요청자에게만 정답을 전송한다. PDA·공유 지도에는 메모를 저장하지 않는다. 수화기를 내려놓으면 전화 화면의 메모 텍스트를 지운다.
- `TelephoneScreen._memoPrefab`은 전화기 전용 지도/메모 탭이다. `InteractionTargeting.CanReach`는 로컬 카메라 회전에 의존하지 않는 서버 거리·벽 가림 검증이며, 기존 `TryScore`도 같은 판정을 사용한다.
- 메모 외형(S15P31E107-383): `SwitchboardNote`의 인쇄면은 부스 입구 방향인 로컬 +Z를 향하고, `Paper` 자식 전체를 기존 수집 상태로 숨긴다. 종이 바탕과 교차 표식에는 추가 Collider가 없다. `TelephoneMemoView`는 같은 종이 스타일을 사용하며, 프리팹 참조·네트워크 식별자·정답 공개 조건은 기존 경로를 따른다.
- 메모 본문은 언어 변경 시 전달받은 전선 정보를 현재 언어로 다시 표시한다. 정보는 해당 전화기를 사용하는 동안만 보관하고 전화 종료·화면 비활성화 시 지운다. 수리 메모 탭은 지도/전화 탭과 같은 단순한 스타일을 사용한다(S15P31E107-383).
- 상단 탭은 develop의 96 높이·상단 고정 배치를 유지한다. 미션 부스에서만 표시하고 메모 선택, 지도 영역 조정은 공용 `TelephoneMemoView` 흐름을 따른다. 종이 외형은 탭 아래 메모 본문에만 적용한다(S15P31E107-383).
- `Factory Escape/Missions/Build Switchboard Repair`로 편집 가능한 프리팹·한영 문구·네트워크/미션 등록을 재생성한다. 판당 최대 1개, 최소 인원 2명이다. 경보 잠금은 기존 `InfoFailLockSeconds` 설정을 따른다.

- 승인 외형 적용: 기존 Electrical_panel/Fusebox 02 에셋을 재사용한다. 배선·플러그·상태등은 실제 미션 상태에 연동하며 조작부 10개는 공통 대상 판정을 유지한다. Editor 전용 RepairDeviceArt는 316 브랜치와 동일 소스/meta GUID다. (S15P31E107-314)

## 장치 상태 피드백 (S15P31E107-350)

- 수리·보안 코드·교환기 3종의 4개 프리팹에 올리브 도장·회색 철재·탁한 황동을 적용한다. 생성 메뉴는 `Factory Escape/Missions/Apply Device Feedback Designs`다. 세부 동작·검증 도구는 [장치 피드백 문서](device-feedback.md)를 따른다.
- 수리 실린더는 서버 진행도를 따라 초록색으로 채워진다. 교환기 자유 끝은 짧은 구리 가닥 3개이며 네 선이 찼을 때만 전체 정답을 판정한다. 오답은 빨간 표시·고음 세 번·서버 Alarm 소음 한 번이다. 잠금과 30m Alarm 반경은 기존 설정을 따른다.

### 장치 시안 후속 (S15P31E107-361)

사용자 승인 범위는 수리·보안 코드·교환기의 외형·재질·표시 보정이다. 기존 프리팹 GUID와 NetworkObject 식별, 입력·서버 판정은 유지한다. 교환기 원형 전선 메시는 기존 연결 곡선을 시각화한다.

임시 A/B 테스트장, 전용 검사 스크립트와 캡처는 로컬에만 보관한다. 테스트 씬·빌드 설정·괴물 중지 설정은 커밋하지 않는다.

사용자 요청에 따라 재가동 장치의 구현·전용 에셋·미션 및 네트워크 등록·전용 번역과 전화 이동 UI를 제거한다. 괴물·학습 코드와 데이터·모델은 수정하지 않는다. 변경하지 않은 `TrainingMatch`의 타입 참조를 위해 `SynchronizedRestartMission`의 추상 선언만 유지한다. 이 선언은 동작·프리팹·배치 항목이 없으며 생성할 수 없다. 학습에서도 공용 MissionSettings에 등록된 나머지 미션만 선택한다.

검증 범위와 재생성 방법은 [장치 피드백 문서](device-feedback.md)를 따른다. 학습 반복 실행과 모델 성능은 검증 범위에 포함하지 않는다.

### 짝 장치 층 표시 (S15P31E107-376)

보안 코드·압력 조절·교환기 양쪽 장치에 `PAIRED DEVICE`와 상대 층(`1F` 등)을 표시한다. 언어 설정과 무관한 영문 장치 표기이며, 시안처럼 굵은 산세리프와 큰 층수, 차분한 도장색을 쓴다. 단말기 받침대와 키패드·교환기 보조함의 기존 표면을 사용한다. 사용자 후속 요청에 따라 밸브는 왼쪽 하단에 낡은 철제함을 추가하고 그 문에 표시한다. 철제함과 표기는 배관·밸브보다 뒤쪽에 함께 배치한다. 기존 밸브·레버·제어함·조작부·충돌체는 유지한다.

`PairedDeviceFloorLabel`은 서버에서 실제 짝의 위치로 계산한 층을 동기화한다. 미연결·디스폰 상태는 `--`로 표시하며, 늦게 접속한 클라이언트도 현재 층을 읽는다. 프리팹 표기는 `Factory Escape/Missions/Apply Paired Device Floor Markings`로 재생성한다. 공통 장치 외형 재생성에도 표기를 다시 붙인다.
### 전화부스 배터리 수리 (S15P31E107-430)

기존 페어 회선 수리·송신 출력 UI·수신 음성 왜곡은 제거한 상태를 유지한다. `TelephoneBatteryMission`이 기존 부스 한 곳을 예약한다. 문을 열고 부스 안에서 배터리 칸을 선택해 E를 누르면 기존 배터리 1개를 바로 소비해 완료한다. 수화기를 드는 선행 단계는 없고 서버가 Idle·수화기가 걸린 상태도 검증한다. 최소 1인·판당 최대 1개이고 다른 장치와의 페어는 없다. 교환기 메모 전화와는 `MissionPhonePlacement` 예약을 공유한다. 필요 수량은 `MissionSettings.TelephoneRequiredBatteries`(기본 1)이다.

기본 상호작용과 한영 안내는 기존 `TelephoneBooth`의 `IInteractable` 경로를 사용한다. 미수리 부스는 `NeedsBattery`로 수화기 들기·발신·착신·모든 전화 음원을 막는다. 액정의 `TelephoneBatteryDisplay`는 수화기를 들지 않아도 빈 배터리와 부족/필요 수량을 표시하며 입력을 가로채지 않는다. 완료 후 경고가 사라지고, 다음 E로 수화기를 들 때 기존 발신 대기음·지도 확대·지도 동기화가 돌아온다. `TelephoneRepairVisual.SetDamaged`는 각 피어의 복제된 완료 상태를 0.85초 외형 전환으로 표시한다. 기본 부스의 문·통화·지도/메모와 기존 배터리·인벤토리는 유지한다.

`Factory Escape/Telephone/Build Battery Repair Mission`이 미션·미션/네트워크 등록·한영 문구를 재생성한다. PDA는 단일 `TelephoneBattery` 아이콘/명칭을 사용한다. `TelephoneBoothBroken.prefab`은 외형 전용 보관 에셋이고 실제 배치는 기존 전화부스 하나를 사용한다. 세부 계약과 로컬 Host 검증 범위는 [배터리 수리 문서](telephone-line-repair.md)를 따른다.

- 2026-11-02 전화기 조작 안내(S15P31E107-409): 일반·미션 전화기 모두 수화기를 든 동안 손 PDA 토글 입력을 받지 않는다. 전화 지도 하단은 한영 모두 층 변경·끊기 한 줄로 표시하고, 끊기 안내와 실제 입력은 공통 상호작용 키 설정을 따른다. 미션 화면 전환 버튼과 손 PDA의 평상시 토글은 유지한다. 검증용 스크립트·캡처는 저장소 밖 로컬 `outputs/telephone-controls-409/`에 보관한다.

### 로비 서류의 최신 수리·소생 안내 (S15P31E107-400)

로비 2쪽은 MR !293의 `TelephoneBatteryMission`과 `MissionSettings.TelephoneRequiredBatteries`(현재 1개)를 따른다. 10쪽 배터리 설명에는 손전등·전화 수리·제세동기 스테이션 용도를 표시하고, 11쪽에는 실제 휴대용 기계의 스케치와 배터리 4개 투입·마지막 투입자 수령·선택한 제세동기로 2초 Hold 소생을 안내한다. `DossierSupplyKey`는 상호작용 또는 전용 행동의 실제 설정 키를 문장에 반영한다. 전화·스테이션·소생 로직은 수정하지 않는다. 기타 인덱스는 10~11쪽 전체에서 선택 상태를 유지한다. 임시 모델 렌더러·로컬 Host 한영 검증·캡처는 제품 Assets 밖 `outputs/dossier-gameplay-guide-400/`에 둔다.

- 2026-11-03 방장 시작 안내(S15P31E107-400): 전원 READY와 서버 역할을 소유하는 `LobbyView`가 기존 버튼 피드백의 `SetPrompt`를 켜고 끈다. 시작 가능 조건과 RPC는 기존 `LobbyRoster.AllSigned`를 유지한다. 자동 깜빡임은 방장 시작 버튼에만 적용하고, 참가자는 클릭 불가능한 방장 시작 대기 문구를 유지한다. 검증용 임시 4행 로스터·역할 전환과 캡처는 제품 Assets 밖 `outputs/dossier-host-start-pulse-400/`에 보관한다.


- 2026-11-04 방장 시작 강조(S15P31E107-400): 전원 READY 시 시작 글자와 기존 빨간 강조 밑줄은 같은 표면 그룹에서 1.3초 주기·alpha 0.12~1로 깜빡인다. 호버 시 밝게 유지하고 READY 취소·미준비 입장 시 중단한다. 시작 권한·RPC·참가자 대기 문구는 유지한다. 검증 자료는 제품 Assets 밖 `outputs/dossier-host-start-emphasis-400/`에 둔다.

## 부재중 전화 표시 (S15P31E107-461)

`TelephoneBooth.MissedFrom`·`HasMissedCall`은 서버가 정해 모든 피어에 동기화된다. PDA·전화기 지도는 `PdaBoothMarker.Missed`(부재중 부스)·`CalledMe`(내가 든 부스로 걸었던 부스)로 색만 바꾸고 별도 판정을 두지 않는다. 안내 키 `interactionBoothMissed`는 `Frontend` 테이블의 한영 두 줄 형식(동작 이름 + "지도 자동 등록·동기화")을 따른다.

## 사이트 전적 칭호·부활 기록 (S15P31E107-462)

`RoundPlayerResult`에 `Revived`·`Revives`·`Deaths`가 추가됐고 `ElevatorSync`가 `RoundStats`에서 채운다. `PlayerHealth.RevivedBy`(되살아난 사람, 살린 사람 clientId)는 서버에서 재세동기 부활 때 한 번 발생한다. 게임 결과 전송(`GameResultReporter`)과 백엔드 `game_results`는 `mimicked`·`chased`·`diedInCall`·`revived`·`revives`·`deaths`·`titles`를 함께 다루며, 사이트는 `titleNames`로 칭호 이름을 바꿔 보여 준다. 칭호 종류를 늘리면 게임 `RoundTitleKind`·Frontend 번역 키·사이트 `titleNames`를 함께 늘린다.
