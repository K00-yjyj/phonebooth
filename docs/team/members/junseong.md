# Junseong

- 팀: Map
- Git 작성자: `박준성`

## 맡은 영역

- 맵 생성: `Assets/_Project/Scripts/MapGeneration/`, `ProcGenTest` 씬
- 엘리베이터(출입·탈출, 층 이동): `Assets/_Project/Scripts/Escape/Elevator*.cs`, `ElevatorEntry_A`·`ElevatorShaft_A` 프리팹
- Git LFS 설정: `.gitattributes`, `docs/development/git-lfs.md`
- 투명 미로 기믹방: `GlassMazeRoom_A`·`GlassMazeStation` 프리팹, `Missions/GlassMazeMission.cs`, `Rooms/Editor/GlassMazeRoomBuilder.cs`
- 호러 키트 맵: `Prefabs/Rooms/HorrorKit/`(부품·변환 방·계단실), `Data/Rooms/RoomCatalog_Horror`, `Rooms/Editor/HorrorKit*.cs`
- 오피스 키트 맵: `Prefabs/Rooms/OfficeKit/`(부품·변환 방), `Data/Rooms/RoomCatalog_Office`, `Rooms/Editor/OfficeKitMapBuilder.cs`
- 플레이어·괴물 캐릭터 외형 모델: `Art/Models/`의 `BaseWorker*`·`ToolBelt`·`RustyHook`, `Prefabs/Players/BaseWorkerFullGearBoots/` (프리팹 동작·컴포넌트는 각 담당 영역)
- 튜토리얼: `Assets/_Project/Scripts/Tutorial/`, `Scenes/Tutorial/Tutorial.unity`, `TutorialSwitchboardMission`·`TutorialGeneratorMission` 프리팹, `Data/Missions/TutorialMissionSettings`
- 숨는 캐비닛: `Assets/_Project/Scripts/Hiding/`, `Prefabs/Hiding/HidingCabinet`, `Art/Materials/Hiding/` (S15P31E107-529)
- FacilityStalker 괴물 기믹: `Scripts/Monster/MonsterStalker.cs`·`StalkerCues.cs`·`StalkerSettings.cs`, `Data/Monster/FacilityStalker/` (공용 괴물 AI는 봉민 님 영역, S15P31E107-584)

## 한 일

- S15P31E107-201 무료 에셋 기반 기본 방 프리팹 5종 추가, 맵 생성기 3층 확장
- 임시 절차적 맵 생성기와 테스트 씬 추가 (티켓 없음)
- Git LFS 설정과 사용 문서 추가 (티켓 없음)
- S15P31E107-258 시작 엘리베이터 입장 연출(눈 뜨기·흔들림·조명 깜빡임)과 전원 하차 시 문 닫힘
- S15P31E107-274 투명 미로 기믹방(한쪽 유리·안내판·복도 전용 바닥 길 표시·알람·버튼 미션)과 방 전용 미션 스폰
- S15P31E107-289 유료 에셋(Modular Horror Kit)으로 게임 맵 교체: 6m 격자 부품, 방 11종 변환, 키트 계단실, 방 등장 규칙(미로 1개·밸브 방 제한·미션 자리 8개 이상)
- S15P31E107-300 엘리베이터 소리(시작 연출·층 이동·탈출 출발, 문 열림·닫힘)와 탐색·추격 BGM(추격은 쫓기는 사람만, 0에서 5초 페이드 인)
- S15P31E107-311 맵 종류 3개(Square·LargeSquare·Long, 최대 132x60m)와 층당 전화부스 2개, 1칸 통로 대신 일반 방으로 구역·고리 잇기, 호러 키트 새 방 3종(긴 복도·실험실·창고 홀, `HorrorKitExtraRoomBuilder`), 판마다 방 바닥에 잡동사니 배치(문·스폰 자리로 가는 길 유지)
- S15P31E107-324 엘리베이터 문짝을 Office 팩 모델로 교체, 버튼판·둥근 버튼 불빛·층 표시등 추가, 방 사이 문지방 턱(문 벽 충돌체)과 계단실 천장이 위층 바닥 위로 솟는 턱 제거
- S15P31E107-338 정보 교환형 정보 단말기 외형 개선(녹슨 함·빨간 숫자·칸 막대), 밸브 전용 단말기(`InfoTerminalValve`)에 목표 바늘 압력계·이름표·배관 추가
- S15P31E107-347 시작 화면·설정·로비 배경음(씬이 바뀌어도 이어 틀고 게임 입장 시 페이드 아웃)과 메뉴 버튼 올리기·누르기 효과음
- S15P31E107-325 Higgsfield 수리공 캐릭터(작업복·방독면과 후드·조끼·공구 벨트·갈고리·장갑·무릎 보호대·안전화)로 `NetworkPlayer.prefab`·`Monster.prefab` 외형 교체(컴포넌트·네트워크 ID 유지, 윤지·봉민 님 영역 외형만 교체)
- S15P31E107-352 웹 회원가입·로그인 API(BCrypt, 세션 토큰, `/auth/me`·로그아웃)와 사이트 연결, `users.is_admin`과 관리자 계정 자동 생성(성웅 님 영역 웹·백엔드)
- S15P31E107-354 웹 자유게시판(글·댓글, 수정은 작성자·삭제는 작성자와 관리자)과 관리자 전용 공지 작성·수정·삭제(성웅 님 영역 웹·백엔드)
- S15P31E107-364 환풍구 후보 검사가 교체될 자기 자리 철문에 막히던 문제 수정, 민짜 벽이 없는 복도는 다른 방 벽을 복제(300판 기준 12개 채움 178→266판, 0개 판 제거, 수원 님 영역 환풍구 코드)
- S15P31E107-365 스테이지별 최대 미션 수 7/8/8→9/10/10(성웅 님 영역 `MissionSettings`), 맵 아이템 수 1.5배(Square 18·Long 20·LargeSquare 23개)와 회복 캔 층당 3개
- S15P31E107-372 오피스 팩으로 맵 테마 추가(호러 방 14종 배치 그대로 벽·바닥·천장 교체, 4m 천장·형광등·사무 가구 잡동사니, `OfficeKitMapBuilder`·`RoomCatalog_Office`), `Gameplay` 맵 생성기가 판마다 시드로 공장·오피스를 반반 선택(성웅 님 영역 씬 설정 5줄)
- S15P31E107-386 배포 전 종합 피드백: 배전반 1개 = 미션 1개(정답 쪽지는 다른 층 전화부스), 층당 전화부스 3대, 정보 교환형 미션 주기를 살아 남은 인원 기준으로 다시 계산하고 1인 계수 1.5→3, 전화 착신음 들리는 거리 20→45m
- S15P31E107-404 G키(`item.drop`)로 고른 칸 아이템 버리기, 배터리·캔은 맵 모델을 복사해 바닥에 놓고 다시 주울 수 있게, 발전기 부품은 발전기 미션이 놓음(윤지 님 영역 `NetworkPlayer` 프리팹, 성웅 님 영역 `GeneratorMission`, 유정 님 영역 번역)
- S15P31E107-426 1인용 일자 복도 튜토리얼(시작화면 버튼, 손전등·이동·지도·달리기·숙이기 → 배전반·통화 연습 → 다른 미션 전시 → 괴물 추격·문 닫힘 → 탈출 엘리베이터), 씬은 `Factory Escape/Tutorial/Build Tutorial Scene` 생성기로 관리(유정 님 영역 `opening` 버튼·`MainMenuController`, 배전반 `_phoneOnAnyFloor` 옵션)
- S15P31E107-431 시간제한 미션(밸브·보안 코드) 옆 1.8~6 m 빈 벽으로 같은 층 전화부스를 옮김(층당 3대·배전반 다른 층 규칙 유지, `TimedMissionBooths`), 부스 스폰을 미션 배치 뒤로 맞춤, 정보 교환 인원 계수 2·3·4명 1.5/1.3/1.2(성웅 님 영역 `MissionDirector`·`MissionSettings`)
- S15P31E107-455 튜토리얼 미션 자유 체험(밸브·보안 코드·발전기·수리 실제 동작, 단말기는 맞은편 벽, 정보 주기 약 3분)과 배터리 4개·재세동기 충전기·쓰러진 동료 더미로 소생 연습 추가, HUD 작업 수에 체험 미션 포함(성웅 님 영역 `MissionDirector.AddPlacedMissions`)
- S15P31E107-460 엘리베이터 층 버튼판·호출판·탈출 버튼판이 벽에서 16~35 cm 떠 있던 것을 벽에 붙임(호러·오피스), 오피스 맵 조명 35% 낮춤
- S15P31E107-481 8단계부터 나오는 순환형 맵(Ring 132x60m): 1층 좌우 분리·2층 가운데·3층을 계단 6개(양 끝 계단탑 포함)로만 이어 건물 전체를 고리로, 구역 출발점은 통로로 먼저 잇고 곧은 구간은 긴 복도로 채움, 맵 종류별 `MinStage`(성웅 님 영역 `MapSeedSync`가 단계 함께 동기화)
- S15P31E107-515 백룸 모드 맵(기본 꺼짐, `Weight` 0): 1층 84x84m를 벽 걷은 밝은 홀로, 가장자리 순간이동·거울 복사본으로 끝없이 이어 보이게, PDA 신호 없음, 환풍구 끔, 떨어진 미션 자리는 40m 이상(미션팀 `MissionDirector.IsSeparated`), 모든 맵 탈출구 문 앞 4.5m 스폰 금지
- S15P31E107-529 숨는 캐비닛(옷장, 층당 최대 2개, 가로 살 틈으로 밖이 조금 보임): 쫓기다 숨으면 괴물이 문 앞에서 노려보다 열고 잡음(봉민 님 영역 `MonsterBrain` 부스 포위 확장·닫힌 곳 공격 금지, `MonsterVision` 안에서 손전등 켜면 들킴), 복도 잡동사니 절반·벽에만
- S15P31E107-538 맵 렌더링·에셋 최적화: 카메라와 2층 이상 떨어진 층 렌더러·조명 끄기(`FloorCulling`, CCTV는 카메라별), 그림자 거리 50→15m·방 조명 하드 그림자, 아이템 외곽선 공용 머티리얼, 키트 모델 Read/Write 101개·블렌드셰이프·애니메이션 임포트 끄기(메시 콜라이더 메시 제외), Wall Fan 박스 콜라이더, 빌드 목록에서 PhoneBoothTest 제외(ThirdParty 삭제는 보류)
- S15P31E107-543 층 컬링 바닥 분류 수정: 위층 바닥이 같은 높이의 아래층 천장과 함께 한 층 아래로 분류되어 계단실로 내려다보면 계단·너머 방 바닥이 꺼지고 갈색 하늘이 보이던 문제, 층 경계의 얇은 판은 위아래 두 층에 모두 속하게(`FloorCulling`)
- S15P31E107-584 FacilityStalker 기믹: 눈 3.5 m·넓은 청각, 소리 낸 사람을 발소리만 따라 8~12 m에서 20초에 걸쳐 점점 좁혀 오며 미행(다 붙으면 덮침), 큰 소리 15 m 안이면 0.7초 멈칫 뒤 8.5 m/s 3.5초 돌진, 돌진 끝·타격 뒤 6초 못 들음, 표적에게만 늦은 발소리·숨소리(`MonsterBrain` 수정 없음)
- S15P31E107-610 일반 수리 50%에서 기계 시동 소리, 완료 시 증기 터지는 소리와 경보 소음(60 m)으로 괴물 유인(성웅 님 영역 `RepairMission`)
- S15P31E107-620 발표용 빌드 설정(괴물 15초 늦게 스폰, 아이템 +33%, 모든 미션 1단계부터·탈출 목표 4 고정, 작업자 괴물 제외, 일반 공장 맵 고정)
