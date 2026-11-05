# 미션(기믹) 추가와 배치

작업: S15P31E107-273(공통 배치·탈출 목표), S15P31E107-269(밸브·압력 조절), S15P31E107-148(보안 코드, 정보 교환형 공통 부모), S15P31E107-271(발전기 수리).

새 기믹은 아래 공통 경로로만 만든다. 그러면 판마다 무작위 배치, 완료 집계, 탈출 목표, 스캔 발견 빛이 따로 연결하지 않아도 함께 동작한다.

기존 공중전화 페어 회선 수리 미션은 제거하고 [배터리 수리](telephone-line-repair.md)로 교체했다(S15P31E107-430). 문을 열고 기존 부스 안에서 배터리 칸을 선택한 뒤 E로 배터리 1개를 바로 넣으면 완료한다. 최소 1인·판당 최대 1개다. 수화기를 드는 선행 단계는 없으며, 수리 후 다음 E부터 기존 수화기·대기음·지도·통화를 사용한다. 수화기를 들지 않아도 액정의 배터리 부족 표시를 볼 수 있다. 필요 수량은 `TelephoneRequiredBatteries`에서 조정한다. 필요한 개수 이상의 기존 배터리 마커와 사용 가능한 전화 자리가 있어야 후보가 되며 교환기 메모 전화와는 자리 예약을 공유한다. PDA의 단일 미션으로 표시하며 페어 장치는 없다.

## 판마다 일어나는 일

1. 맵 생성기가 방마다 있는 미션 자리(`MissionSpawnPoint`) 후보를 모두 `GeneratedMap/SpawnMarkers`에 둔다.
2. 서버의 `MissionDirector`가 자리를 섞고, 현재 스테이지의 **최대 미션 수**만큼 미션을 놓는다. 자리마다 `MissionSettings`의 미션 목록에서 가중치로 종류를 고른다(인원 조건·판당 최대 개수·추가 자리 조건을 만족하는 것만).
3. 탈출 목표는 스테이지의 **탈출 목표 개수**다. 맵 자리가 모자라 목표보다 적게 놓인 판에서만 놓인 수로 줄인다(경고 로그).
4. 완료 수가 목표에 닿으면 모든 피어에서 `MissionDirector.EscapeUnlocked`가 한 번 발생하고, 서버가 닫혀 있던 시작 엘리베이터 문을 다시 연다.
5. 시작 엘리베이터 안 닫기 버튼으로 출발한다. 3초 안에는 열기 버튼으로 취소할 수 있고, 출발 순간 칸 안에 산 사람만 탈출한다. 탈출자가 있으면 전원에게 성공 결과를 보여 주고 방장이 이동 버튼을 누르면 로비 없이 새 맵의 시작 엘리베이터로 이어간다. 전멸·탈출자 0명은 결과 후 로비로 돌아간다. 성공마다 완료 목표가 4 → 6 → 8개로 오르고 이후 8개를 유지한다(S15P31E107-334, S15P31E107-344).

현재 호러 맵은 `RoomCatalog_Horror.MinMissionSpots`를 13으로 설정한다. 마지막 단계 미션 8개와 추가 단말기 최대 5곳을 확보하기 위한 값이다. 자리가 더 필요하면 방 프리팹의 `Points` 아래에 `MissionSpawnPoint_02`처럼 추가한다(맵 담당 확인 후).

## 밸런스 조정

`Assets/_Project/Data/Missions/MissionSettings.asset` 하나에서 고친다.

| 항목 | 뜻 | 기본값 |
| --- | --- | --- |
| `Difficulty` | 시작 스테이지. 실제 진행 단계는 서버 `MissionDirector.Difficulty`로 동기화. 탈출마다 1씩 오르고 상한이 없으며 `Levels`보다 큰 단계는 마지막 단계의 미션 수치를 쓴다(S15P31E107-458) | 1 |
| `Levels[n].MaxMissions` | 판마다 놓을 최대 미션 수 | 7 / 8 / 8 |
| `Levels[n].EscapeTarget` | 탈출에 필요한 완료 수(로비 계약서에도 표시) | 4 / 6 / 8 |
| `Missions` | 배치 후보 미션 목록(프리팹·가중치·판당 최대·최소 인원) | 일반 수리 1(최소 2인), 밸브 1(판당 2), 보안 코드 1(판당 1), 발전기 1(판당 1) |
| `Info*` | 정보 교환형 공통: 통화 여유 40초(S15P31E107-443, 20초에서 늘림), 이동 속도 3 m/s, 인원 계수 2/1.5/1.3/1.2(1~4명, 1인은 S15P31E107-443에서 3→2), 실패 잠김 10초 | 기획서 값 |

## 일반 수리 (`RepairStation`)

- 한 번에 한 명이 E를 길게 눌러 수리한다. 총 작업 시간은 `RepairHoldSeconds`(기본 6초)이며, 각 참가자는 전체 게이지의 최대 50%(기본 3초)까지만 기여한다. 최소 두 명이 나눠 수리해야 완료된다. 단, 접속 중인 플레이어 중 살아 있는 사람이 1명 이하가 되면 서버가 한도를 풀고 한도에 걸린 참가자 목록도 비워, 남은 한 명이 혼자 끝까지 채울 수 있다.
- 키를 떼거나 시선·거리를 벗어나도 전체 진행도와 참가자별 기여량은 유지된다. 자신의 한도에 도달하면 자동으로 중단되고, 같은 참가자가 다시 눌러도 수리를 시작할 수 없다. 다른 참가자는 남은 게이지를 채울 수 있다.
- 기여량과 한도는 서버가 판정하며, 한도에 도달한 참가자 정보도 동기화해 실제 입력과 HUD의 사용 가능 조건을 맞춘다. 두 명 이상 참가한 판에서만 무작위 배치된다.
- 본인의 기여량이 50%에 도달하면 장치를 바라볼 때 `수리 50% 완료 / 다른 팀원이 수리해야 합니다`를 게이지 위에 두 줄로 표시한다. 일반 수리 안내의 기준점은 실제 게이지 높이에 맞춰 외형이 바뀌어도 게이지를 가리지 않게 한다. 아직 수리할 수 있는 팀원에게는 기존 수리 키 안내가 보이고, 완료·거리 이탈·벽 가림·메뉴·사망 때는 정보 안내도 숨긴다.

## 새 미션 만들기

1. `Assets/_Project/Scripts/Missions/`에 `Mission`을 상속한 컴포넌트를 만든다. 조작만 구현하고, 성공하면 **서버에서** `Complete()`를 부른다. 판정·상태는 서버가 정하고 `NetworkVariable`로 동기화한다. 서버 검증을 통과한 조작마다 `Credit(조작한 clientId)`를 불러야 그 사람의 미션 완료 수와 매치 로그 `by`에 들어간다(S15P31E107-433).
2. 조작은 `IInteractable`(E)로 받는다. 여러 조작부가 있으면 조작부마다 충돌체와 `IInteractable` 컴포넌트를 붙이고(예: `ValveControl`), 전용 안내는 같은 오브젝트의 `InteractionHint`에 Frontend 한영 키를 넣는다. 공통 규칙은 [상호작용 문서](interaction-actions.md)를 따른다.
3. 거리 판정은 `IsPlayerInRange`, 소음은 서버에서 `NoiseEvents.Emit`을 쓴다.
4. 프리팹을 `Assets/_Project/Prefabs/Missions/`에 만든다. 루트에 `NetworkObject`와 미션 컴포넌트를 둔다. 뒤판(+Z)이 벽을 보고 앞(-Z)에서 조작하게 만든다(`SpawnMarkers.FacingAwayFromWall`).
5. 스캔에 닿으면 빛나게 하려면 루트에 `ScanGlow`를 붙이고 `Glow Meshes`에 겉모양 메시, `Glow Material`에 `Art/Materials/ScanGlow`를 넣는다.
6. 프리팹을 `Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset`에 등록한다. 빠지면 `MissionDirector`가 오류 로그를 남기고 목록에서 뺀다.
7. `MissionSettings.asset`의 `Missions`에 항목을 추가한다(`Weight`, `MaxPerGame`, `MinPlayers`). 협동 미션은 `MinPlayers` 2.
8. 로컬 호스트로 플레이해 배치·성공·실패·완료 집계를 확인한다. 콘솔의 `[MissionDirector]` 로그에 배치 수와 목표가 나온다.

프리팹을 복사·재생성하면 저장된 `NetworkObject.GlobalObjectIdHash`와 씬 배치 플래그를 확인한다. `InfoTerminal`·`InfoTerminalValve`·`ValveStation`은 자체 에셋의 GlobalObjectId에 맞게 NGO 검증 후 저장하며, 임의 숫자를 넣거나 다른 프리팹의 ID를 복사하지 않는다. 등록 프리팹의 ID는 0이 아니고 서로 달라야 하며, Host/Client가 같은 목록·ID를 읽어야 한다. 중복이나 저장 전후 차이는 접속 시 `NetworkConfig mismatch`와 프리팹 등록 오류를 유발할 수 있다(S15P31E107-344).

### 다른 위치가 필요한 미션

정보 단말기처럼 본체와 떨어진 자리가 필요하면 두 가지를 재정의한다. 서버는 조건을 만족하는 자리가 있을 때만 그 미션을 고른다.

```csharp
public override int ExtraSpotCount => 1;

public override bool AcceptsExtraSpot(Vector3 main, Vector3 candidate)
{
    var director = MissionDirector.Instance;
    return director.FloorOf(main) != director.FloorOf(candidate);
}
```

받은 자리는 서버의 `OnNetworkSpawn`에서 `ExtraSpots`로 읽어 부품 프리팹을 스폰한다. 부품도 `DefaultNetworkPrefabs`에 등록한다. 정보가 바뀌는 주기는 `InfoExchange.Period(info, action, players)`로 기획서 공식을 그대로 쓴다.

### 정보 교환형 미션 (`InfoExchangeMission`)

다른 층 단말기에 정보가 뜨고, 실행 쪽은 그 정보를 전화로 받아 입력하는 미션은 `InfoExchangeMission`을 상속한다. 단말기 스폰(다른 층), 주기적 정보 변경과 남은 시간 막대, 변경 때 딸깍·램프 깜빡임, 오입력 때 경보 소음·잠김이 공통으로 붙는다.

1. `InfoText`(단말기에 보일 문자열)와 `ChangeInfo()`(서버에서 새 정보 고르기)를 구현한다.
2. 조작 가능 조건은 `CanUseBase(player)`에 미션 조건을 더한다. 서버 판정에서 맞으면 `Complete()`, 틀리면 `Fail()`을 부른다. 매 프레임 처리는 `OnUpdate()`를 재정의한다(`Update`는 부모가 쓴다).
3. 프리팹 루트 미션 컴포넌트에 `Terminal Prefab`(`Prefabs/Missions/InfoTerminal`), `Lamp`, `Speaker`(AudioSource)를 연결한다. 미션 전용 외형이 필요하면 단말기 프리팹을 복사해 따로 연결하고 `DefaultNetworkPrefabs`에도 등록한다(밸브는 `InfoTerminalValve`).

정보 교환형 미션 바로 옆(1.8~6 m, 같은 공간의 빈 벽)에는 항상 전화부스가 있다(S15P31E107-431). 미션 배치가 끝나면 서버가 `TimedMissionBooths.MoveNear`로 그 미션 근처에 부스가 없을 때 같은 층 부스 하나를 미션 옆 빈 벽으로 옮기고, `TelephoneSpawner`는 `MissionDirector.MissionsPlacedOnServer` 뒤에 스폰한다. 층당 부스 수와 다른 층 부스를 쓰는 배전반 규칙은 그대로다. 정보 교환형은 한 판 최대 3개라 한 층에 몰려도 층당 3대로 모두 덮는다.

### 짝 장치의 층 표시

보안 코드·압력·교환기는 양쪽 장치에 `PairedDeviceFloorLabel`을 둔다. 짝 생성 직후 서버가 `BindPair`로 서로의 층을 연결하며 `NetworkVariable`이 호스트·클라이언트·늦은 참가자에게 전달한다. 외형의 영문 `PAIRED DEVICE`와 `1F` 형식은 언어 설정에 영향을 받지 않는다. 표시 전 기본값은 `--`이다. 밸브에는 표시용 철제함을 왼쪽 하단에 추가하며 기존 화면·조작·정답 정보는 유지한다.

## 밸브·압력 조절 (`ValveStation`, `InfoTerminalValve`)

- 정보 단말기는 밸브와 **다른 층**에 놓인다. 목표 압력(20~90, 직전 값과 15 이상 차이)과 다음 변경까지 남은 시간 막대를 보여 준다. 완료되면 `OK`.
- 밸브 전용 단말기는 밸브와 같은 눈금판(0~100 bar)에 목표 바늘(`InfoTerminal._targetNeedle`)이 목표 압력을 가리킨다. 밸브 `_maxPressure`를 바꾸면 단말기 `_needleMax`도 같이 바꾼다.
- 밸브 쪽: 바퀴에서 E를 누르고 있으면 압력이 초당 12 오르고, 배출 레버는 내린다. 손을 떼거나 시선이 벗어나면 멈춘다. 돌리는 동안 1.5초마다 기계 소음(15 m).
- 확정 버튼: 목표와 3 이내면 완료, 아니면 경보 소음(60 m)과 10초 잠김(램프 빨강 깜빡임).
- 밸브 쪽은 목표 숫자를 모른다. 목표가 바뀌면 딸깍 소리와 램프 노랑 깜빡임만 준다.
- 수치(범위·속도·허용 오차)는 `ValveStation` 프리팹의 `ValveMission` Inspector에서 고친다.

## 보안 코드 (`SecurityKeypad`, `InfoTerminal`)

- 정보 단말기는 키패드와 **다른 층**에 놓인다. 4자리 코드(1000~9999, 직전 값과 다름)와 다음 변경까지 남은 시간 막대를 보여 준다. 완료되면 `OK`.
- 키패드는 눈높이(버튼 1.16~1.58 m)에 있고 버튼 12개(0~9, `C` 지우기, `OK` 입력)를 각각 바라보고 E로 누른다. 안내에 누를 숫자가 나온다(`[E] 5 누르기`). 화면에 입력한 숫자가 `12__`처럼 보인다. 4자리를 넘게 눌러도 무시한다.
- 4자리를 채워 `OK`: 맞으면 완료(`OPEN`), 틀리면 입력이 지워지고 경보 소음(60 m)과 10초 잠김(`ERROR`, 램프 빨강 깜빡임). 4자리 미만에서 `OK`는 아무 일도 없다.
- 키패드 쪽은 코드를 모른다. 코드가 바뀌면 딸깍 소리와 램프 노랑 깜빡임만 준다. 입력 중이던 숫자는 유지된다.

## 발전기 수리 (`GeneratorStation`, `GeneratorPart`)

- 판마다 부품 6개(필요 4개 + 여유분 2개, 인원 무관)를 서버가 **NavMesh 바닥**에서 골라 놓는다. 4개만 끼우면 된다. 미션 자리를 쓰지 않는다. 발전기에서 걸어갈 수 있고(경로 확인), 평평하고, 머리 위 1.8 m가 비어 있고, 발전기와 15 m·부품끼리 8 m 떨어진 곳이다. 자리가 모자라면 발전기 거리 → 부품 간격 4 m → 간격 없음 순으로 풀고, 그래도 모자라면 놓은 수만 쓴다(필요 수는 최대 4, 경고 로그). 튜토리얼 변형은 여유분 0개다.
- 부품은 E로 주워 인벤토리 한 칸(`ItemKind.GeneratorPart`)에 넣는다. 발전기에서 E를 누르면 하나씩 끼워지고 화면에 `2/4`가 뜬다. 누구의 부품이든 끼울 수 있다.
- 다 끼우면 `READY`, E를 3초 길게 눌러 시동. 시동 중 1.5초마다 기계 소음, 손을 떼거나 멀어지면 진행이 0으로 돌아간다. 완료되면 `ON`. 남은 여유분 부품은 지우지 않고 바닥과 인벤토리에 그대로 둔다(든 채로 탈출하면 다음 스테이지로 이어진다).
- 부품을 든 사람이 죽거나 나가면 마지막 위치 주변(반경 0.5~1.2 m, 벽 너머 제외)에 들고 있던 부품을 흩뿌린다. 툭 튀어 떨어지는 연출은 모든 화면에서 보인다. 근처 3 m 안에 걸어갈 바닥이 없으면(맵 밖 추락 등) 처음 배치와 같은 조건의 새 자리에 놓는다.
- 수치(부품 수·시동 시간·거리)는 `GeneratorStation` 프리팹의 `GeneratorMission` Inspector에서 고친다.
