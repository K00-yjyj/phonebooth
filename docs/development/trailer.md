# 트레일러 촬영

스팀용 공식 트레일러를 실제 게임 화면으로 찍는 환경이다. 촬영 씬과 컷은 develop에 같이 두어, 게임 요소가 바뀌면 같은 카메라 동선으로 다시 녹화만 한다. Jira S15P31E107-551.

## 실행

1. `Assets/_Project/Trailer/Trailer.unity`를 열고 Play한다.
2. `TrailerLauncher`가 Bootstrap → 로컬 호스트 → Gameplay를 연다. 맵은 인스펙터 `Seed`(기본 1)로 매번 같게 생성된다.
3. 맵이 생기면 HUD·안내 방송 자막·FPS 표시를 숨기고 `Shots` 목록의 컷을 순서대로 재생한다. 마지막 컷은 끝 장면에 멈춘다.
4. 컷 하나만 다시 찍을 때는 `Play All`을 끄고 `Shot`에 그 컷을 넣는다.

녹화: `Window > General > Recorder > Recorder Window` → Movie, 1920×1080, 60fps → Start Recording 후 Play.

Trailer 씬은 빌드 목록에 넣지 않는다. 시드 고정은 `MapSeedSync.SeedOverride`(0이면 평소처럼 무작위)를 쓴다.

## 구조

- `TrailerShot`: 컷 하나. 카메라(`CinemachineBrain`)·가상 카메라·소품·`PlayableDirector`를 묶고 꺼진 채로 둔다. `Start On Entry Door`면 시작 엘리베이터 문이 열리는 순간 재생한다. `Hide Entry Eyes`면 입장 연출의 눈 뜨기 화면을 숨긴다.
- `TrailerFigure`: 실제 `Monster.prefab`을 복사해 AI·네트워크·충돌을 뗀 연출용 괴물. Timeline 활성화 트랙으로 켜고 끈다.
- `TrailerFlashlight`: 실제 `Flashlight.prefab`(`FlashlightModel`)을 카메라에 들려 켜고 끈다. 거리 밖 어둠 처리도 게임과 같다.
- 컷 Timeline은 `Assets/_Project/Trailer/ShotNN_이름.playable`.

## 컷 진행 상황

콘티 전체(13컷, 1:18)는 S15P31E107-551 Jira 설명과 콘티 페이지를 따른다.

| 컷 | 상태 | 메모 |
| --- | --- | --- |
| 01 암흑 복도 | 완료 | 시드 1, 1층 복도 카메라 (33, 1.55, 31.8) +Z, 괴물 문간 (33, 0, 47.3). 1.2초 손전등, 3.35~3.55초 깜빡임, 3.45초 괴물 사라짐 |
| 05 엘리베이터 문 열림 | 완료 | 시작 엘리베이터 (32, 1.6, 28.4) → (33, 1.6, 42) 레일 6초. 01이 도는 동안 입장 연출(약 6.2초)이 진행되어 이어서 문이 열린다 |
| 02 로고 글리치 | 미작업 | 편집 프로그램 글리치 효과 또는 힉스필드 |
| 03 계약서, 04 엘리베이터 하강 | 미작업 | 03은 Lobby 씬이라 별도 촬영 필요 |
| 06~13 | 미작업 | 06·07·09·11은 실제 4인 플레이 녹화 |

## 다음 작업

- 05가 어둠 효과 때문에 많이 어둡다. 컷에서만 `DistanceDarkness` 반경을 넓히는 옵션을 검토한다.
- 10·11·12(괴물 등장·추격·탈출)는 괴물 위치·행동을 연출용으로 고정하는 장치가 필요하다. 괴물 AI는 봉민 님 영역이라 먼저 상의한다.
- 08 미션 몽타주는 시드 1 맵의 미션 위치(`SpawnMarkers/MissionSpawnPoint`)에 클로즈업 카메라를 놓는다.
- 영상 녹화로 실제 움직임을 아직 확인하지 않았다. 01·05를 녹화해 속도·밝기를 본다.
