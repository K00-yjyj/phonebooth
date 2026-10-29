# 괴물 방 선택 학습 설계

관련 작업: S15P31E107-260(패키지), S15P31E107-263(파이프라인 테스트), S15P31E107-265(이 문서). 괴물 동작의 기준은 [괴물 AI](monster-ai.md), 수치의 기준은 [기획 기준](../design/game-design.md)의 괴물·소음 섹션이다. 서버 학습 절차는 `tools/monster-ai/README.md`에 있다.

## 목표

- 괴물이 순찰할 때 **다음에 갈 방 하나를 고르는 판단**만 학습한다. 조사·추격·수색·환풍구 이동·공격은 지금의 `MonsterBrain` 규칙을 그대로 쓴다.
- 지금의 규칙은 `MonsterBrain.PickPatrolWaypoint()`에 있다. 등장 후 180초 동안 70% 확률로 생존 플레이어와 가장 가까운 방, 그 밖에는 가중치 `1 + 관심도`로 무작위 선택이다. 이 수치가 좋은지 아무도 검증하지 않았고, 플레이어 습관(자주 가는 방, 통화 뒤 동선)을 반영하지 못한다.
- 원하는 결과: 플레이어 위치를 치트로 알지 않고, 소음 기억·방 배치·시간·플레이어 습관 통계만으로 플레이어를 더 자주 마주치되, 한 사람을 집요하게 죽이지는 않는 괴물.

학습이 실패해도 게임이 멈추지 않도록 규칙 기반 대안([확률 지도](#대안-확률-지도))을 같은 자리에 끼울 수 있게 만든다.

## v1 구현 (S15P31E107-285)

파이프라인(학습 씬 → 서버 학습 → .onnx → 추론)을 끝까지 확인하는 최소 버전이다. 아래 초안과 다른 점만 적는다.

- 연결: `MonsterBrain`이 `IPatrolRoomChooser`(`Scripts/Monster/IPatrolRoomChooser.cs`)가 붙어 있으면 순찰 방을 그쪽에 맡긴다. 처음엔 등장 180초 뒤부터였으나, 판 96%가 그 전에 봇 전원 사망으로 끝나 결정이 거의 없어서 초반 조우 규칙과 함께 없앴다(S15P31E107-293). 등장 직후부터 고른다. 고르는 동안 제자리에서 기다리고, 그사이 상태가 바뀌면 결과를 버린다. `RoomPickMode` 스위치 대신 컴포넌트가 있는지로 정한다. `Monster.prefab`에는 없어서 게임 동작은 그대로다.
- 학습 씬 괴물: `Prefabs/Monsters/Learning/MonsterTrainee.prefab`(`Monster.prefab` 변형 + `MonsterAgent` + Behavior Parameters `MonsterRoomChoice`).
- 관측 43개: 후보 8칸(관심도 > 0인 방 중 높은 순 4 + 나머지 경로 짧은 순) × 경로 거리/120 m, 같은 층, 관심도/최대, 최근 60초 소음 횟수/10, 마지막 확인 뒤 시간/300초(없으면 1) + 공통 3개(등장 뒤 시간/600초, 생존자/4, 마지막 추격 뒤 시간/300초).
- 보상: 추격 시작 +1.0, 등장 180초 안 첫 추격 +0.5(한 번), 결정 사이 시간 −0.002/초, 직전 3번 안에 고른 방 −0.2. 판이 시간으로 끝나면 `EpisodeInterrupted`, 전원 사망이면 `EndEpisode`.
- `MonsterBrain`이 내는 이벤트: `NoiseHeard(방)`, `RoomChecked(방)`, `ChaseStarted`.
- 설정: `tools/monster-ai/configs/monster_room_choice.yaml`(20000 스텝, 확인용).

### 학습 환경을 최신 게임 규칙에 맞춤 (S15P31E107-339)

10/23 첫 학습(room-v001) 뒤 게임이 바뀐 만큼 학습 씬을 따라가게 한 것.

- 맵: 학습 씬의 `TempMapGenerator` 카탈로그를 Gameplay와 같은 `RoomCatalog_Horror`로 바꿨다. 판마다 맵 종류 3개(Square 14×14, LargeSquare 16×16, Long 22×10칸)가 시드로 섞여 나온다. 전에는 옛 SciFi `RoomCatalog`(맵 종류 없음)였다.
- 봇 스태미너: 플레이어의 탈진 누적 페널티(S15P31E107-318)를 `PlayerBot`에도 넣었다. 탈진마다 최대치 −10%, 최저 50%, 30초 동안 안 달리면 초당 1% 회복. 수치는 `PlayerBotSettings`. 평소 이동 중 탈진하면 남은 길은 걷고, 도망칠 때만 차는 대로 다시 달린다(사람이 쫓길 때 달리기를 연타하는 것과 같게).
- 측정: 판 종료 로그에 판 길이·결정 수·추격 수를 찍는다. `[MonsterTraining] N판 끝, 전원 사망, 268초, 결정 5회, 추격 10회`. 서버 학습 로그에서도 같은 줄을 센다.
- 에디터 측정(배속 10, 9판, Heuristic): 전부 전원 사망으로 끝남. 판 길이 165~454초(평균 283초), 결정 5~20회(평균 9.6회), 추격 3~10회. 10/23(판 96%가 180초 안 전원 사망, 결정 거의 0)보다 판당 결정이 10배쯤 늘었다. 600초를 버틴 판은 없다. 봇은 탈출을 못 하므로 판 끝은 항상 전원 사망이다.
- 알려진 로그: 봇이 죽을 때 `[PlayerRagdoll] Humanoid Animator가 없어 래그돌을 만들 수 없습니다.` 에러가 찍힌다. 캡슐 봇에 Humanoid Animator가 없어서이고 학습엔 영향 없다.

## 전체 구조

```
MonsterBrain ──MoveToNextWaypoint()──▶ IPatrolRoomPicker.Pick(후보 목록) ──▶ MonsterWaypoint
                                           ├─ HeuristicRoomPicker   지금 규칙 (기본값)
                                           ├─ BeliefMapRoomPicker   확률 지도 (규칙, 학습 없음)
                                           └─ LearnedRoomPicker     MonsterAgent(ML-Agents) + .onnx
```

- `MonsterSettings`에 `RoomPickMode`(Heuristic / BeliefMap / Learned)를 두고 `MonsterBrain.Start`에서 하나를 만든다. 기본값은 Heuristic이라 머지해도 기존 동작이 바뀌지 않는다.
- `LearnedRoomPicker`는 `Agent`를 상속한 `MonsterAgent`를 감싼다. ML-Agents는 `RequestDecision()` 다음 프레임에 행동을 주므로, 선택이 끝날 때까지 `MonsterBrain`은 제자리에서 기다린다(한 프레임, 사람 눈에는 안 보인다).
- 학습(Linux 서버 빌드)과 게임(호스트에서 추론) 모두 같은 `MonsterAgent`를 쓴다. 게임에서는 `Behavior Type: Inference Only`, 모델은 `Data/Monster/Learning/MonsterRoomChoice.onnx`.

## 결정 시점

| 시점 | 지금 코드 | 학습 후 |
| --- | --- | --- |
| 순찰 방 도착 후 2초 정지가 끝날 때 | `MoveToNextWaypoint` | `RequestDecision` |
| 조사·수색이 끝나 순찰로 돌아올 때 | `EnterPatrol` → `MoveToNextWaypoint` | 같음 |
| 등장 직후 | `EnterPatrol` | 같음 |

한 판(10분)에 결정은 20~40번이다. 매 프레임 결정하지 않으므로 `DecisionRequester`는 붙이지 않는다.

## 관측

후보 방을 **고정 8칸**으로 줄여서 넣는다. 맵마다 방 수(층당 최대 12칸 × 3~4층)가 달라도 입력 크기가 같아지고, 48개 방을 다 넣는 것보다 학습이 훨씬 빠르다.

후보 8칸을 고르는 규칙(학습 대상이 아니다): `CanPatrolTo`를 통과한 방 중에서 ① 관심도 높은 순 4개, ② 나머지 중 가까운 순 4개. 8개가 안 되면 빈 칸으로 두고 행동 마스크로 막는다.

칸마다 10개, 전체 공통 8개. 총 88개 값(`VectorSensor`). 모두 0~1로 정규화한다.

| 후보 칸 값(칸마다) | 계산 | 왜 |
| --- | --- | --- |
| 경로 거리 | NavMesh 경로 길이 / 120 m, 상한 1 | 가까운 방을 선호할지 판단 |
| 같은 층 | 0 / 1 | 환풍구 이동 6초 비용 |
| 층 차이 | 층 차이 / 3 | |
| 관심도 | `Interest` / 10 | 지금 규칙의 핵심 입력 |
| 최근 60초 소음 횟수 | 횟수 / 10, 상한 1 | 관심도보다 짧은 기억 |
| 마지막 소음 종류 | 걷기·달리기·전화·엘리베이터·기계·음성·경보를 0~1로 부호화 | 전화·기계는 플레이어가 머무는 신호 |
| 마지막 방문 뒤 시간 | 초 / 300, 상한 1 | 오래 안 간 방 |
| 방 종류 | 미션 방 / 전화부스 방 / 배터리 방 / 기타를 0~1로 부호화 | 플레이어가 갈 이유 |
| 플레이어 체류 통계 | 이 판에서 플레이어가 그 방에 있었던 시간 비율(아래 [습관 통계](#플레이어-습관-통계)) | 습관 |
| 직전 선택 | 지난 3번 안에 고른 방이면 1 | 같은 방만 도는 것 억제 |

| 공통 값 | 계산 |
| --- | --- |
| 등장 뒤 시간 | 초 / 600, 상한 1 |
| 생존 플레이어 수 | 수 / 4 |
| 괴물 층 | 층 / 3 |
| 마지막 조우 뒤 시간 | 초 / 300, 상한 1 |
| 마지막 사망 뒤 시간 | 초 / 300, 상한 1 (없으면 1) |
| 전체 소음 최근 60초 횟수 | 횟수 / 20 |
| 플레이어 평균 달리기 비율 | 이 판 통계 |
| 플레이어 평균 발화 비율 | 이 판 통계 |

**플레이어 위치는 관측에 넣지 않는다.** 등장 초반 플레이어 방 선택(70%)도 관측에서 빠지므로, 첫 조우를 빨리 만들지는 보상으로 유도한다. 지금 규칙을 보존하고 싶으면 `RoomPickMode` 별개로 `EarlyEncounter`는 `MonsterBrain`에 남겨 두고 학습 결정은 그 뒤에 쓰는 방식도 가능하다. 1차 학습은 완전히 끄고 비교한다.

## 행동

- 이산 행동 1개, 크기 8(후보 칸 번호).
- 빈 칸은 `WriteDiscreteActionMask`로 막는다.
- 선택한 칸의 `MonsterWaypoint`를 `MonsterBrain`에 돌려준다.

## 보상

결정 한 번에서 다음 결정까지를 한 구간으로 본다. 보상은 구간이 끝날 때 합산해 넣는다.

| 사건 | 보상 | 왜 |
| --- | --- | --- |
| 구간 중 추격 시작(`ReportTargetVisible`로 Chase 진입) | +1.0 | 목표. 발견이 핵심이다 |
| 구간 중 조사 진입(소리를 들음) | +0.2 | 플레이어 근처로 간 신호 |
| 도착한 방 10 m 안에 생존 플레이어 있음(발견 못 해도) | +0.3 | 압박감. 플레이어가 "지나갔다"를 느끼는 순간 |
| 구간 소요 시간 | -0.002 / 초 | 멀리 돌지 않게. 60초면 -0.12 |
| 직전 3번 안에 고른 방 다시 선택 | -0.2 | 예측 가능해지는 것 억제 |
| 플레이어 사망 뒤 120초 안에 또 사망 | -1.0 | 한 팀을 초반에 전멸시키는 것 억제 |
| 등장 뒤 180초 안에 첫 추격 | +0.5(한 번) | 기획의 "초반 조우" 의도 |

에피소드 종료: 생존 플레이어 0명, 또는 600초. 종료 시 추가 보상 없음.

보상 설계에서 경계할 꼼수: 전화부스 방만 도는 것(발견 보상은 높지만 -0.2 반복 선택과 시간 벌점으로 억제), 같은 플레이어를 반복해서 죽이는 것(-1.0). 1차 학습 뒤 결과 로그에서 방 선택 분포와 사망 간격을 꼭 본다.

## 학습 씬

`Scenes/Sandbox/MonsterTraining.unity`. `Gameplay` 씬은 맵 생성과 스폰이 Netcode 씬 로드 이벤트에 묶여 있어 그대로 못 쓴다(S15P31E107-265 조사). 네트워크 없이 도는 부품만 모은다.

| 구성 | 역할 | 근거 |
| --- | --- | --- |
| `MonsterTrainingBootstrap` | 에피소드마다 시드를 뽑아 `TempMapGenerator.Generate(seed, true)` 호출, `GeneratedMap`이 생기면 괴물과 봇을 놓고 에피소드 시작. 끝나면 맵을 지우고 다시 | `TempMapGenerator`는 런타임 생성·NavMesh 굽기·`MonsterWaypoint` 배치를 이미 한다. `internal`이라 같은 어셈블리에 둔다 |
| `VentGameplayPlacer` | 그대로 둔다. `GeneratedMap`을 기다려 `VentModule.prefab`(`MonsterVent` 포함)을 놓고, `MapSeedSync`가 없으면 맵 해시를 시드로 쓴다 | 오프라인에서도 동작하는 구조 |
| `Monster.prefab` | `MonsterSpawnPoint`에 Instantiate. `MonsterBrain`은 NetworkManager가 없으면 그냥 돈다 | `MonsterBrain.Start` 가드 |
| `PlayerBot` × 4 | `PlayerStart/Spot_1~4`에 생성 | 아래 봇 설계 |
| `MonsterAgent` | 괴물에 붙임. `Behavior Name: MonsterRoomChoice` | |
| `MatchLogger` | 로그 기록(선택, 학습 중엔 끔) | |

- Linux Dedicated Server 빌드로 서버에서 돌린다. `Editor/MlAgentsServerBuild.cs`에 이 씬 메뉴를 추가한다. 렌더링이 없어도 `MonsterVision`(Physics 레이캐스트)·NavMesh·Animator는 돈다.
- `--time-scale`은 10으로 시작한다. NavMeshAgent와 발소리 간격 계산이 시간 배속에서도 같은지 1회 확인한다(20에서 어긋나면 10 유지).
- `--num-envs` 8. 환경 하나가 맵 생성 때 수 초 걸리므로 에피소드 600초 기준 환경당 분당 1회 미만 재생성이다.
- 카메라·HUD·PauseMenu는 넣지 않는다.

## 플레이어 봇

괴물이 보는 것은 `MonsterTarget` 위치·`IsAlive`·`IsFlashlightOn`, `NoiseEvents`뿐이다. 그래서 봇은 `FirstPersonPlayerController`를 쓰지 않고 **NavMesh 캡슐**로 만든다. 1인칭 컨트롤러는 키보드·마우스에 직결돼 있고 네트워크 스폰 전에는 발소리를 내지 않기 때문이다.

구성: `CapsuleCollider`(높이 1.8 m, 괴물 시야가 보는 1.5 m 지점 포함) + `NavMeshAgent` + `MonsterTarget` + `PlayerHealth` + `PlayerBot`.

| 상태 | 행동 | 소음 |
| --- | --- | --- |
| 목표 고르기 | 성격 가중치로 미션 마커(생성기의 노란 마커 위치) / 배터리 자리 / 전화부스 자리 / 무작위 방 중 하나 | - |
| 이동 | 걷기 3 m/s, 성격의 달리기 확률로 5.5 m/s | 걷기 1.6 m마다 `Walk`, 달리기 2.2 m마다 `Run` |
| 작업 | 목표에서 10~40초 머무름. 미션이면 1.5초마다 `Machine`, 전화부스면 2초마다 `PhoneRing` 5회 뒤 `PhoneCall` | 기획 소음 표 그대로 |
| 도주 | 괴물이 15 m 안에 보이면(봇 전방 110°, 레이캐스트) 반대 방향 8초 달리기, 그 뒤 가장 먼 방으로 | `Run` |
| 숨 고르기 | 도주 뒤 10~20초 정지 | 없음 |
| 사망 | `PlayerHealth.IsDead`면 정지, `MonsterTarget.IsAlive = false`는 기존 코드가 처리 | 없음 |

성격 수치(에피소드마다 봇별로 무작위): 조심성 0.2~0.9(달리기·도주 거리에 반영), 소음 성향 0.1~0.8(달리기 확률), 발화 성향 0~0.6(3~8초 발화 묶음을 간격을 두고 반복, 발화 중 0.5초마다 `Voice`), 손전등 사용 0~1(켜진 동안 `MonsterTarget.IsFlashlightOn = true`), 동행 성향 0~0.5(다른 봇을 따라감).

봇의 목적은 "사람처럼 느껴지기"가 아니라 "괴물이 사람에게서 받는 입력과 같은 분포의 입력 만들기"다. 미션 시스템(S15P31E107-142, 144~149)이 머지되면 목표 고르기의 미션 마커를 실제 미션으로 바꾼다. 봇은 무서워하지 않으므로 봇 수치는 밸런스의 하한선이고, 재미 검증은 사람 플레이테스트로 한다.

## 플레이어 습관 통계

판 안에서 서버가 집계하는 값. 괴물 관측에 들어가고, 미메시스식 "적응" 연출의 바탕이 된다. 학습 씬에서는 봇으로, 게임에서는 사람으로 같은 코드가 돈다.

| 통계 | 계산 | 쓰는 곳 |
| --- | --- | --- |
| 방별 체류 비율 | 1초마다 생존 플레이어의 가장 가까운 `MonsterWaypoint`에 +1, 전체로 나눔 | 관측(후보 칸) |
| 달리기 비율 | `Run` 소음 수 / (`Walk` + `Run`) | 관측(공통) |
| 발화 비율 | `Voice` 소음이 있었던 초 / 경과 초 | 관측(공통) |
| 플레이어별 도주 방향 | 추격이 끝난 위치에서 수색 시작 위치까지 방향 누적 | 후속(수색 방향 보정) |

판 사이 기억(플레이어 ID별 저장)은 후속이다. Steam 도입 뒤 ID가 생기면 붙인다.

## 매치 로그

학습용·분석용 기록. 서버(호스트)만 쓴다. 학습 씬에서는 끈다(용량·속도).

- 형식: JSON Lines, 한 줄에 사건 하나. 파일 `Application.persistentDataPath/matchlogs/<UTC 시각>-<seed>.jsonl`.
- 첫 줄: `{"type":"match","seed":123,"players":4,"version":"<git 해시>","monsterMode":"Heuristic"}`
- 1초마다: `{"t":12.0,"type":"pos","who":"p1","room":"1F_3","x":..,"y":..,"z":..}` (플레이어 4명 + 괴물)
- 사건: `noise`(종류·위치·층), `monster`(상태 전환·고른 방·후보 8칸과 점수), `encounter`(추격 시작·대상), `damage`, `death`, `mission`(시작·완료, 미션 머지 뒤), `phone`(벨·통화), `end`(사유·생존자·경과)
- 10분 한 판에 약 2~4천 줄, 1 MB 미만.
- 업로드는 수동(zip → JupyterHub)으로 시작하고, 쌓이면 스크립트로 바꾼다.
- 용도: ① 봇 성격 범위 보정(사람의 달리기·발화·체류 분포), ② 세 가지 방 선택 방식 비교, ③ 판 사이 습관 통계의 원천.
- 음성 자체는 저장하지 않는다. 저장하려면 동의 화면이 먼저 필요하다. 발화 여부(초 단위)만 남긴다.

## 대안: 확률 지도

학습 없이 같은 자리에 끼우는 규칙. 1차 학습과 같은 봇 시뮬레이션으로 비교한다.

- 방마다 `P(플레이어 있음)` 추정값을 둔다. 합은 1로 유지한다.
- 소음이 들리면 가장 가까운 방에 종류별 가중치를 더한다(걷기 1, 달리기 2, 음성 2, 전화벨 3, 통화 3, 기계 3, 엘리베이터 2, 경보 4).
- 1초마다 각 방의 값이 이웃 방으로 10% 퍼지고(플레이어가 움직인다), 전체가 2% 줄어 균등 분포 쪽으로 돌아간다(모르면 어디든 있을 수 있다).
- 괴물이 어느 방을 확인하면 그 방은 0이 된다.
- 선택: `P × 거리 보정(1 / (1 + 경로 m / 30))`을 소프트맥스(온도 0.5)로 뽑는다. 같은 방 연속 선택은 제외.

지금의 관심도 규칙을 "방 사이로 번진다"와 "합이 1"로 바꾼 것이다. 미메시스·Alien: Isolation류가 쓰는 계열이고, 사람이 읽을 수 있어 디버깅이 쉽다.

## 평가 기준

세 방식(Heuristic / BeliefMap / Learned)을 같은 봇·같은 시드 200판(600초)으로 돌려 비교한다.

| 지표 | 목표 | 왜 |
| --- | --- | --- |
| 첫 추격까지 시간 | 중앙값 60~180초 | 기획의 초반 조우 |
| 10분당 추격 횟수 | 가장 높은 것 | 압박 |
| 판당 사망 수 | 1~2명(4인) | 전멸·무사 둘 다 아님 |
| 사망 간격 | 120초 미만 비율 10% 이하 | 공정성 |
| 방 선택 엔트로피 | Heuristic보다 낮지 않게 | 예측 불가 |

전환 기준: Learned가 추격 횟수에서 BeliefMap보다 15% 이상 높고 사망·엔트로피 기준을 지키면 게임 기본값을 Learned로 바꾼다. 아니면 BeliefMap을 기본값으로 두고 Learned는 발표용 비교 결과로만 쓴다.

## 학습 설정(초안)

`tools/monster-ai/configs/monster_room_choice.yaml`

```yaml
behaviors:
  MonsterRoomChoice:
    trainer_type: ppo
    hyperparameters:
      batch_size: 256
      buffer_size: 4096
      learning_rate: 3.0e-4
      beta: 1.0e-2
      epsilon: 0.2
      lambd: 0.95
      num_epoch: 3
      learning_rate_schedule: linear
    network_settings:
      normalize: true
      hidden_units: 128
      num_layers: 2
    reward_signals:
      extrinsic:
        gamma: 0.98
        strength: 1.0
    max_steps: 2000000
    time_horizon: 32
    summary_freq: 20000
```

결정이 드물어서(판당 20~40번) 한 스텝이 곧 한 결정이다. `max_steps` 200만이면 약 6만 판이고, 환경 8개·배속 10이면 서버에서 수 시간이다. 처음엔 20만 스텝으로 파이프라인만 확인한다.

## 구현 Task 후보

Jira에 만들 때는 이 순서로, 하나씩 MR을 낸다.

| 순서 | Task | 포인트 | 의존 |
| --- | --- | --- | --- |
| 1 | `[feat] 괴물 순찰 방 선택 인터페이스와 모드 스위치` (`IPatrolRoomPicker`, `RoomPickMode`, Heuristic 분리) | 5 | 없음 |
| 2 | `[feat] 괴물 학습 씬 오프라인 부트스트랩` (생성 맵 + NavMesh + 환풍구 + 괴물, 에피소드 재생성) | 10 | 없음 |
| 3 | `[feat] 학습용 플레이어 봇` (상태·성격·소음·손전등·사망) | 10 | 2 |
| 4 | `[feat] 확률 지도 방 선택` (`BeliefMapRoomPicker`) | 5 | 1 |
| 5 | `[feat] 플레이어 습관 통계 집계` | 5 | 없음 |
| 6 | `[feat] MonsterAgent 관측·행동·보상 구현` | 10 | 1, 2, 3, 5 |
| 7 | `[feat] 매치 로그 기록` | 5 | 없음 |
| 8 | `[chore] 학습 씬 서버 빌드 메뉴·학습 설정 추가` | 2 | 2, 6 |
| 9 | `[학습] 1차 학습과 세 방식 비교 리포트` | 10 | 4, 6, 8 |
| 10 | `[feat] 학습 모델 게임 연결` (`.onnx`, 호스트 추론, 기본 모드 결정) | 5 | 9 |

미션 시스템(S15P31E107-142, 144~149)과 승패 판정(160)이 머지되면 3의 목표 고르기와 7의 `mission` 사건을 실제 미션에 연결한다. 그 전 학습은 파이프라인·보상 검증용이고, 비교 리포트(9)는 미션 연결 뒤에 다시 돌린다.

## 후속(이 문서 범위 밖)

- 목소리 미끼: 플레이어 발화 몇 초를 서버 메모리에 두었다가 다른 플레이어 근처에서 괴물이 재생. 음성 합성이 아니라 재생이라 UniVoice 버퍼만 있으면 된다. 저장하지 않으므로 동의 문제가 작다.
- 판 사이 습관 기억: 플레이어 ID별 통계 저장과 불러오기.
- 수색 방향 보정: 플레이어별 도주 방향 통계를 `SearchLeadDistance` 방향에 반영.
