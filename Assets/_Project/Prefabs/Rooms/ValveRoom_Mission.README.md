# ValveRoom_Mission 미션용 밸브실 (18 x 12m)

플레이어가 밸브와 압력계를 조작하는 미션용 방이다.
12 x 12m 탐색용 `ValveRoom_A` 와 **완전히 분리된** 파일·경로·머티리얼을 쓴다.

| 메뉴 | 하는 일 |
|---|---|
| `Tools/PHONE BOOTH/Rooms/Build ValveRoom_Mission` | 머티리얼 19개 → 프리팹 → 테스트 씬 → 자동 검증 → 보고서 |
| `Tools/PHONE BOOTH/Rooms/Validate ValveRoom_Mission` | 다시 만들지 않고 지금 프리팹만 검사 |

몇 번을 눌러도 결과가 같다. 씬을 매번 처음부터 다시 만들고, 인스턴스가 둘 이상이면
하나만 남긴다. 실행 전에 덮어쓸 파일 목록을 확인 창으로 보여 준다.
**ValveRoom_A 와 그 머티리얼·씬은 이 도구가 건드리지 않는다.**

## 전용 파일

```
Assets/_Project/Prefabs/Rooms/ValveRoom_Mission.prefab
Assets/_Project/Scenes/Sandbox/ValveRoomMissionTest.unity
Assets/_Project/Art/Materials/ValveRoomMission/VRM_*.mat   (19개)
Assets/_Project/Prefabs/Rooms/ValveRoom_Mission.Report.md  (자동 생성)
```

머티리얼 접두사가 `VRM_` 라 `ValveRoom_A` 의 `VR_` 와 섞이지 않는다.
검증에 "VR_ 머티리얼이 섞이면 FAIL" 항목이 있다.

## 맵 생성기 호환

`TempMapGenerator` 는 비정사각 방을 이미 지원한다(`Warehouse_A` 3x3, `Corridor_A` 1x3,
`ControlRoom_A` 2x1). 생성기 수정 없이 3x2 칸이 그대로 들어간다.

| 규칙 | 이 방의 값 |
|---|---|
| 방 크기 | `round(maxX/6)+1` x `round(maxZ/6)+1` = 3 x 2 칸 = 18 x 12m |
| 바닥 타일 | `Structure` 직계, y = 0, (0/6/12) x (0/6) 6장 |
| 경계 벽 | 동서 2칸씩 + 남북 3칸씩 = 10장 |
| 층 | 단층 (모든 Point 의 y = 0) |

### DoorPoint 3개 — 서·북·동 서로 다른 벽

| DoorPoint | 위치 | yaw | forward | Wall Door 피벗 | 벽 yaw |
|---|---|---|---|---|---|
| DoorPoint_01 | (0, 0, 3) | -90 | (-1, 0, 0) | (0, 0, 0) | 0 |
| DoorPoint_02 | (9, 0, 12) | 0 | (0, 0, 1) | (6, 0, 12) | 90 |
| DoorPoint_03 | (18, 0, 9) | 90 | (1, 0, 0) | (18, 0, 6) | 0 |

`wall.position + wall.rotation * (0,0,3)` 이 DoorPoint 와 정확히 일치한다(오차 0).

남쪽 벽 3칸은 통째로 막혀 있어 환풍구 후보로 남는다.

**회전 0/90/180/270**: DoorPoint 가 "한 축은 6의 배수, 다른 축은 6의 배수 + 3" 위에 있으면
네 회전 모두 격자에 맞는다. 세 문 모두 이 조건을 만족한다(검증 항목 `90도 회전 호환`).

### 스폰 지점

| 이름 | 위치 |
|---|---|
| MissionSpawnPoint_01 | (9, 0, 2.6) — 밸브 조작면 바로 앞 |
| ItemSpawnPoint_01 | (1.9, 0, 10.2) |
| ItemSpawnPoint_02 | (16.1, 0, 1.8) |
| MonsterSpawnPoint_01 | (16.4, 0, 10.4) — 순찰 지점 겸용 |

## 중앙 미션 설비

`Props/MissionSkid`, 점유 범위 x 6~12 / z 4~8 (6 x 4m).
동서로 6m, 남북으로 4m 링이 통로로 남는다.

- **주 헤더관** (z 4.55, y 0.8) 에 밸브 휠 3개가 지선으로 이어진다
- **중간관** (z 5.4, y 1.9), **상단 리턴관** (z 7.4, y 2.6) 으로 3단 구성
- 세로 연결관 2개 + 천장 라이저로 관이 끊겨 보이지 않는다
- **벽 연결관 3개** (북 3.4m / 서 2.9m / 동 3.1m) 가 설비를 건물에 물린다. 전부 머리 위다

| 오브젝트 | 위치 | 비고 |
|---|---|---|
| ValveWheel_01 | (7.2, 1.25, 4.55) | 조작 가능 높이 |
| ValveWheel_02 | (9.0, 1.25, 4.55) | |
| ValveWheel_03 | (10.8, 1.25, 4.55) | |
| PressureGauge_01 | (8.1, 1.6, 4.2) | 눈높이, 남쪽을 향함 |
| PressureGauge_02 | (9.9, 1.6, 4.2) | 9도 기울임 |
| InlineValve_01 / ValveHandle_01 | 헤더·중간관 | 장식 |

## 미션 연동 준비

실제 미션 로직·판정·UI·네트워크 동기화는 **구현하지 않았다.** 지점만 준비했다.

루트의 `Interactions` 그룹에 빈 GameObject 5개가 있다. 생성기는 `Structure` 와 `Points`
만 읽으므로 이 그룹은 맵 생성에 전혀 영향을 주지 않는다.

```
ValveWheel_01_Interact   (7.2, 0, 3.3)   플레이어가 서는 자리
ValveWheel_02_Interact   (9.0, 0, 3.3)
ValveWheel_03_Interact   (10.8, 0, 3.3)
PressureGauge_01_Read    (8.1, 1.6, 3.4) 압력계를 읽는 지점
PressureGauge_02_Read    (9.9, 1.6, 3.4)
```

이름이 밸브 휠과 1:1 로 맞춰져 있어 어느 밸브의 자리인지 바로 알 수 있다.
미션 담당자는 여기에 상호작용 스크립트를 붙이면 된다.

## 동선

중앙 6 x 4m 설비를 가운데 두고 동서 6m, 남북 4m 링이 통로다.
세 문 사이를 양방향으로 돌 수 있어 괴물에게 쫓길 때 막다른 길에 몰리지 않는다.
문 앞 1.6m 안에는 소품을 두지 않고, 바닥 소품은 링 통로를 2.0m 이상 남긴다.
Builder 가 실제 바운즈를 재서 자동으로 밀어내므로 좌표를 손으로 맞출 필요가 없다.

## 조명과 머티리얼

`ValveRoom_A` 와 같은 원칙이다. 이 프로젝트의 URP 설정은
`m_AdditionalLightsRenderingMode: 1` (Per Vertex) 이라 큰 벽·바닥 판에는 Point/Spot 빛이
거의 들지 않는다. 화면 밝기는 사실상 **알베도 x 환경광 + 발광**이다.

| | 알베도 | 발광 |
|---|---|---|
| 벽·바닥·천장·기둥 | 0.68 | 없음 |
| 배관·받침·캡·볼트 | 원본 x 0.86 | 없음 |
| 밸브 휠 · 인라인 밸브 | 원본 그대로 | (0.36, 0.26, 0.09) |
| 압력계 | 원본 그대로 | (0.42, 0.41, 0.35) |

Point Light 는 Range 를 좁혀 중앙 설비만 덮게 했다. 정점이 많은 작은 메시(배관·밸브)에는
Per Vertex 조명도 제대로 들지만, 6m 짜리 벽 판에는 들지 않는다.

| 조명 | 위치 | Intensity | Range |
|---|---|---|---|
| PointLight_Work | (9, 4.3, 5.4) | 2.8 | 6.5 |
| PointLight_Valve | (9, 1.7, 3.9) | 2.0 | 4.0 |
| PointLight_Dim | (3.2, 4.6, 10) | 0.8 | 6.0 |
| SpotLight_Emergency | (16.8, 5.4, 11) 붉은색 | 2.4 | 10 |

조명 기구 6개 중 **불이 들어오는 것은 4개**(정상 3 + 비상 1)다.
남동 구역(x 13~18, z 0~4)에는 조명을 두지 않아 가장 어둡다.

## 열린 항목

- `RoomCatalog.asset` 등록은 하지 않았다. 등록은 맵 생성 담당(준성)과 협의 후 진행한다.
  등록 전까지 생성기는 이 방을 인식하지 않는다.
- 미션 로직·밸브 상호작용·네트워크 동기화 미구현.
- Pipeline Pack 은 라이선스 확인 전까지 Git 에 포함하지 않는다. 각자 임포트한다.
