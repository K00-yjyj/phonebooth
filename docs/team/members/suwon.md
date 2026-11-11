# Suwon

- 팀: Map
- Git 작성자: `suwon`

## 맡은 영역

- 환풍구 환경 모듈: `Assets/_Project/Prefabs/Environment/Vents/`
- 환풍구 배치·연결 보조 코드: `Assets/_Project/Scripts/MapGeneration/Vents/`
- 환풍구 단독 검증 씬: `Assets/_Project/Scenes/Sandbox/VentTest.unity`
- 환풍구 프리팹의 입구 방향, 충돌 영역, 진입 공간 규격 관리
- 재세동기 부활: `Scripts/Items/DefibrillatorStation*.cs`, `Scripts/Items/Editor/DefibrillatorStationBuilder.cs`, `Prefabs/Items/DefibrillatorStation`·`DefibrillatorItemVisual`, `Art/Models/Defibrillator/`(팀 제작 모델)

## 할 일

- 괴물이 들어가고 나올 수 있는 환풍구 프리팹을 제작한다.
- 환풍구 앞쪽에 최소 1m의 이동 가능한 바닥 공간을 확보한다.
- 절차 생성된 방에 환풍구가 벽이나 다른 시설과 겹치지 않도록 배치 규칙을 만든다.
- 층마다 환풍구 2개를 배치할 수 있도록 생성기 연결 규격을 맞춘다.
- 봉민님이 구현한 `MonsterVent` 컴포넌트를 환풍구 프리팹에 연결한다.
- 다른 층의 환풍구 사이를 괴물이 이동할 수 있는지 검증한다.
- 방 배치와 시드가 달라져도 환풍구가 깨지거나 접근 불가능해지지 않는지 확인한다.

## 한 일

- S15P31E107-305 플레이어 상태·도구·아이템 효과음 적용
- S15P31E107-432 재세동기 스테이션(맵에 1곳, 복도, 배터리 4개 → 재세동기)과 시체 그 자리 부활(준성 님 영역 맵 생성기 자리 선택, 봉민·윤지 님 영역 `PlayerHealth`·`PlayerRagdoll`·`FirstPersonPlayerController` 부활 복구, `VoiceChannelState` 사망자 목록 해제, 유정 님 영역 핫바 아이콘·한영 문구)
- S15P31E107-470 환풍구 덮개 소리를 나온 환풍구 15m 안에서만 들리게(Linear 감쇠)
- S15P31E107-471 환풍구 타는 소리 루프의 툭 끊기는 무음 구간 다듬기(덩어리 간격 2.1초, 13.2초 → 10.6초)
- S15P31E107-476 내 발소리만 85% 크기로 살짝 줄이기(팀원·괴물 발소리는 그대로)
- S15P31E107-487 CCTV 카메라 모델(AK Studio Art Surveillance Camera) 머티리얼 2개를 Built-in Standard에서 URP Lit으로 바꿔 분홍색 표시 수정
- S15P31E107-490 CCTV 카메라를 공중 대신 방 벽·천장 모서리에 붙이기(천장·벽 레이캐스트, 문 1.5m 회피, 못 찾으면 기존 위치)
- S15P31E107-495 환풍구를 호스트가 NavMesh로 확인해 고르고 후보 목록을 클라이언트에 메시지로 전달(괴물이 못 쓰는 환풍구 제거)
- S15P31E107-498 환풍구 검증 도구를 실제 Horror·Office 방 목록과 단계 1~6, 호스트 선택→클라이언트 따라하기 방식으로 바꾸고 빈 층·4개 미만 층 집계 추가(시드 250개 모두 통과, 빈 층 0개·4개 미만 층 0개)
- S15P31E107-500 발전기 톱니바퀴를 6개(필요 4개 + 여유분 2개) 놓고, 자리가 모자라면 간격을 단계적으로 풀어 다 놓기, 완료 뒤에도 여유분을 지우지 않기(성웅 님 영역 `GeneratorMission`, 준성 님 영역 튜토리얼 변형은 여유분 0)
- S15P31E107-501 발전기가 없는 판에서 들고 온 톱니바퀴를 G로 버리면 칸 비우기, 완료된 발전기가 있으면 바닥에 다시 놓기(준성 님 영역 `ItemDrop`)
- S15P31E107-502 오피스 맵용 보안 통제실(CCTV) 추가: `SecurityControlRoomBuilder` 오피스 메뉴로 `OfficeKit/ControlRoom_A` 바탕 밝은 사무실 테마 방 생성(천장 4 m에 맞춰 모니터 벽 72%), `RoomCatalog_Office`에 맵당 1개(준성 님 영역), 에셋 경로를 `Assets/ThirdParty/`로 수정
- S15P31E107-506 보안실 생성기(`SecurityControlRoomBuilder`) 공용 lint 오류 수정(지역 상수 이름·100열 포맷, 동작 변경 없음)
- S15P31E107-525 보안실 모니터를 2×2 4대로 줄이고 가까운 방 CCTV에서 팀원 1명씩 실시간 화면으로 변경(팀원 있는 방 천장 아래에서 추적, 사망 시 시체, 빈 화면 잡음, 카메라 모델 제거)
- S15P31E107-528 환풍구 기어가는 소리를 들어간 환풍구에서 나올 환풍구 쪽으로 이동 시간 동안 옮기며 0.6→1로 키움(나올 환풍구 위치 동기화, 괴물 AI 영역 조회 속성·NetworkVariable 추가)
- S15P31E107-534 보안실 CCTV 렌더를 모니터 근처·시야 안에서만 초당 30번 상한(화면당 15장)으로, far clip 15 m·UI 레이어 제외. CRT 모니터 조각 물리(Rigidbody·MeshCollider·폭발 스크립트)를 박스 콜라이더 1개로 교체
- S15P31E107-547 호러 맵 드럼통을 층당 4개로 줄이고 모두 숨는 통으로(방 안 먼저, 빈 통은 뚜껑이 비뚤게 열림): E로 들어가 가운데 띠로 밖을 엿보고, 쫓기다 숨으면 괴물이 뚜껑을 날려 잡음. 캐비닛·드럼통을 IHidingSpot으로 묶어 괴물이 같은 규칙으로 봄(괴물·플레이어·맵 생성 영역 최소 수정)
- S15P31E107-556 환풍구 앞 바닥이 아래층 방 지붕이면 후보에서 빼서 괴물이 맵 밖 지붕으로 나가지 않게 함, 괴물이 방 밖에 서면 경고 로그(진단)
