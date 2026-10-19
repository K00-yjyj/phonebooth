# 괴물 AI

관련 작업: S15P31E107-150~156. 기준 수치는 [기획 기준](../design/game-design.md)의 괴물·소음 섹션이다.

## 구성

| 파일 | 역할 |
| --- | --- |
| `Scripts/Monster/MonsterBrain.cs` | 순찰·조사·추격·수색 상태머신. 서버에서만 동작한다. |
| `Scripts/Monster/MonsterVision.cs` | 시야 110°, 18 m, 눈 높이 2.1 m에서 플레이어 1.5 m 지점을 보고 추격을 알린다. 벽·장애물 뒤는 못 본다. |
| `Scripts/Monster/MonsterHearing.cs` | 소음 이벤트 중 괴물 위치에서 들리는 소리(`NoiseSettings.CanHear`)를 조사로 넘긴다. 벽은 소리를 막지 않는다. |
| `Scripts/Monster/VoiceNoiseEmitter.cs` | 플레이어에 붙이며, `IsSpeaking`인 동안 0.5초마다 음성 소음을 낸다. |
| `Scripts/Monster/MonsterTarget.cs` | 괴물이 노리는 플레이어 표시 |
| `Scripts/Monster/MonsterWaypoint.cs` | 순찰할 방 위치 |
| `Data/Monster/MonsterSettings.asset` | 속도·시간·반경 수치 |

## 상태

| 상태 | 들어가는 조건 | 행동 | 끝 |
| --- | --- | --- | --- |
| 순찰 | 시작, 조사·수색 종료 | 같은 층 무작위 방으로 2 m/s, 도착 후 2초 정지 | - |
| 조사 | `HearNoise(위치)` (추격 중엔 무시) | 소리 위치로 3 m/s, 도착 후 반경 6 m 배회 | 도착 6초 뒤 순찰 |
| 추격 | `ReportTargetVisible(대상)` | 대상 위치로 5 m/s | 마지막 목격 2초 뒤 수색 |
| 수색 | 추격 종료 | 마지막 목격 위치로 3 m/s, 도착 후 반경 6 m 배회 | 도착 15초 뒤 순찰 |

괴물 프리팹에는 `NavMeshAgent`, `MonsterBrain`, `MonsterVision`, `MonsterHearing`이 필요하다. Animator의 Apply Root Motion은 꺼야 한다.
켜 두면 애니메이션 이동이 에이전트 이동에 더해져 설정 속도보다 빨라진다.

## 테스트 씬

`Assets/_Project/Scenes/Sandbox/MonsterSandbox.unity`. 맵·플레이어 없이 괴물만 검증하는 임시 씬이다.

- 1층(y = 0)과 2층(y = 5)을 경사로로 잇고, 1층 가운데에 시야 가림용 벽이 있다.
- Play하면 `MonsterSandboxNavMesh`가 NavMesh를 만든 뒤 괴물을 켠다.
- `TestPlayer`는 `MonsterTarget`만 있는 캡슐이다. Scene 뷰에서 옮겨 테스트한다.

## 확인한 동작

2026-10-19, Unity 6000.3.26f1 Editor Play Mode, MonsterSandbox:

- 순찰: 2 m/s로 같은 층(1층 웨이포인트 4개 중) 방으로 이동.
- 조사: 9 m 떨어진 소리 위치까지 3 m/s, 도착 후 6.0초 뒤 순찰 복귀.
- 추격 → 수색: 마지막 목격 약 2초 뒤 수색, 수색 속도 3 m/s, 도착 후 15.0초 뒤 순찰 복귀.
- 웨이포인트 층 계산: 1층 4개 F0, 2층 3개 F1.
- 괴물 프리팹 Root Motion이 켜져 있으면 속도가 설정보다 빨라지는 것을 확인하고 테스트 씬 인스턴스에서 껐다. 프리팹 원본은 수정하지 않았다.
- 시야(-152): 15 m·17.9 m 정면 보임, 19 m 안 보임, 옆 50° 보임, 60° 안 보임, 뒤 안 보임, 벽 뒤 안 보임, 플레이어 자신의 충돌체는 가림으로 치지 않음, 사망한 대상 무시.
- 시야 → 추격 → 시야에서 사라진 약 2초 뒤 마지막 목격 위치(3, 0, −5)로 수색.
- 청각(-153): 같은 층 걷기 3.9 m 들음·4.1 m 못 들음, 달리기 11.9 m 들음, 한 층 위 전화벨 12 m 들음·12.5 m 못 들음, 추격 중 소리 무시.
- 음성(-153): 말하는 9.6초 동안 음성 소음 20회(0.5초 간격), 멈춘 뒤 0회. 괴물 20 m 거리에서는 못 듣고 14 m에서 조사 시작.
- 네트워크(호스트·클라이언트) 실행은 미검증이다. 실제 게임 씬과 플레이어가 생기면 확인한다.
