# ValveRoom_A 산업용 밸브실

맵 생성기에 넣을 일반 랜덤 방이다. 12 x 12m(6m 격자 2 x 2칸), 단층, 출입구 3개.

- `RoomCatalog.asset` 등록은 아직 하지 않았다. 등록은 맵 생성 담당(준성)과 협의 후 진행한다.

## 메뉴 두 개로 끝난다

| 메뉴 | 하는 일 |
|---|---|
| `Tools/PHONE BOOTH/Rooms/Build ValveRoom_A` | 머티리얼 19개 → 프리팹 → 테스트 씬 → 자동 검증 → 보고서 |
| `Tools/PHONE BOOTH/Rooms/Validate ValveRoom_A` | 다시 만들지 않고 지금 프리팹만 검사 |

Build 는 **몇 번을 눌러도 결과가 같다.** 씬을 매번 처음부터 다시 만들고,
ValveRoom_A 인스턴스가 둘 이상이면 하나만 남긴다. Inspector 에서 손으로 고친 값은
다음 Build 에서 전부 사라진다 — 실행 전에 무엇이 덮어써지는지 확인 창이 먼저 뜬다.

실행 전에 작업 중인 씬 저장 여부를 묻고, 도중에 실패하면 **원인과 복구 방법을
Console 에 출력**한다. 조명·배치·머티리얼 값은 전부 `ValveRoomBuilder.cs` 상단 상수라
Unity 에서 손으로 고치지 말고 그쪽을 바꾼 뒤 다시 Build 한다.

## 자동 검증

`ValveRoomValidator.cs` 가 Build 끝에 자동으로 돈다. 결과는 Console 과
`ValveRoom_A.Report.md` 두 곳에 PASS / FAIL / NOT TESTED 로 남는다.
보고서 파일은 자동으로 덮어쓰므로 손으로 고치지 않는다.

자동 검사 항목: 방 크기 · 바닥 타일 4장 · DoorPoint 3개와 forward · Wall Door 대응 ·
벽 슬롯 중복 · SpawnPoint 3종과 이름 규칙 · Collider · Missing Prefab / Script /
Material · 전용 머티리얼 적용 · 조명 활성화와 세기 · 발광 머티리얼 적용 ·
문 앞 여유 · 링 통로 폭 · **NavMesh 생성과 세 문 사이 경로** · **중앙 순환 동선** ·
보호 대상 파일 무변경.

NavMesh 는 정적 계산이 아니라 **실제로 구워서** 확인한다. `NavMeshBuilder` 로
임시 NavMesh 를 만들고 `NavMesh.CalculatePath` 로 경로를 계산한 뒤 걷어 낸다.
서쪽↔동쪽 경로가 직선보다 15% 이상 길어야 통과시킨다. 직선과 같으면 중앙 설비
Collider 가 빠져 뚫고 지나간다는 뜻이다.

자동으로 못 하는 것(NOT TESTED): 실제 화면 밝기, Z-fighting, 분위기 적절성,
Play 중 추격 동선, 회전 연결. 전부 사람이 눈으로 봐야 하는 항목이다.

## 필요한 외부 에셋

| 에셋 | 경로 | 비고 |
|---|---|---|
| SciFi Warehouse Kit | `Assets/ThirdParty/SciFiWarehouseKit/` | 벽·바닥·천장·문·조명 |
| Modular Pipeline Pack | `Assets/3D Models/Props/Industrial/Pipeline/` | 밸브·배관·압력계 |

Modular Pipeline Pack은 **라이선스 공유 범위를 확인하기 전까지 Git에 포함하지 않는다.**
저장소 포함 여부는 아직 결정되지 않았으므로, 그때까지는 각자 Unity Asset Store에서 임포트한다.
경로가 다르면 Builder가 원본 프리팹을 찾지 못하고 중단한다.

## 계층 구조

```
ValveRoom_A
├─ Structure     Floor Tile x4(01/02/03/04 혼합), Wall Plain x5, Wall Door x3,
│                Ceiling Closed x4, Pillar x8
├─ Props         CentralSkid(배관·밸브·압력계), CeilingClutter(덕트·보·스프링클러),
│                FloorClutter(드럼통·팔레트·상자·쓰레기통), 벽면 배관, Fusebox x2,
│                Wall Support x2, Exit Sign
├─ Lights        Hanging Light x2, Wall Light x2, PointLight x2, SpotLight x1
└─ Points        DoorPoint x3, MissionSpawnPoint, ItemSpawnPoint, MonsterSpawnPoint
```

`Wall Light`는 이름이 `Wall`로 시작하지만 **Props 아래**에 둔다.
`TempMapGenerator.ResolveOverlappingWalls`가 `Structure` 직계 자식 중 `Wall`로 시작하는 것을
전부 벽으로 보고 같은 슬롯이면 하나를 꺼 버리기 때문이다.

## 좌표 규격

방 원점은 (0,0,0)이고 x, z 모두 0~12m를 쓴다.

| 요소 | 좌표 |
|---|---|
| Floor Tile | (0,0,0) (6,0,0) (0,0,6) (6,0,6) |
| Ceiling Closed | 같은 x/z, y = 9 |
| Pillar | x, z ∈ {0, 6, 12} 중 중앙 (6,6) 제외 → 8개 |
| 중앙 설비 | x 4~8, z 4~8 (사방 통로 폭 4m) |

### DoorPoint와 Wall Door

`DoorPoint`는 방 경계면 위 6m 벽의 정중앙에 두고 forward는 방 바깥을 향한다.
`Wall Door`의 피벗은 벽 한쪽 끝이라 `wall.position + wall.rotation * (0,0,3)`이
`DoorPoint` 위치와 같아야 한다.

| DoorPoint | 위치 | yaw | forward | Wall Door 피벗 | 벽 yaw |
|---|---|---|---|---|---|
| DoorPoint_01 | (0, 0, 3) | -90 | (-1, 0, 0) | (0, 0, 0) | 0 |
| DoorPoint_02 | (3, 0, 12) | 0 | (0, 0, 1) | (0, 0, 12) | 90 |
| DoorPoint_03 | (12, 0, 9) | 90 | (1, 0, 0) | (12, 0, 6) | 0 |

서·북·동 서로 다른 벽이라 막다른 길이 생기지 않는다. 남쪽 벽은 막혀 있어 환풍구 후보로 쓸 수 있다.
회전 0/90/180/270도는 생성기가 방 전체에 적용하므로 따로 대응할 것이 없다.

### 스폰 지점

| 이름 | 위치 | 용도 |
|---|---|---|
| MissionSpawnPoint_01 | (6, 0, 2.8) | 밸브 조작 자리 앞. 수리 미션(FR-MIS-01) 배치용 |
| ItemSpawnPoint_01 | (1.6, 0, 10.2) | 북서 구석 |
| MonsterSpawnPoint_01 | (10.4, 0, 10.4) | 북동 구석. 생성기가 순찰 지점으로도 쓴다 |

`TelephoneSpawnPoint`는 두지 않았다. 생성기가 층당 하나만 고르고, 기획상 밸브실은
전화를 받는 쪽이 아니라 밸브를 조작하는 쪽이다.

## 분위기 연출

테스트룸처럼 밝고 깔끔해 보이지 않도록 아래를 의도적으로 설계했다.

### ⚠️ 먼저 알아야 할 것 — 이 프로젝트에서는 Point/Spot 조명이 거의 안 보인다

`Assets/_Project/Settings/Rendering/URP_PC.asset` 설정:

```
m_MainLightRenderingMode:          1   Directional = Per Pixel
m_AdditionalLightsRenderingMode:   1   Point/Spot  = Per Vertex   ← 중요
m_AdditionalLightShadowsSupported: 0   Point/Spot 그림자 없음
m_SoftShadowsSupported:            0
```

Renderer 는 Forward(`m_RenderingMode: 0`)라 이 설정이 그대로 적용된다.

Per Vertex 조명은 **메시 정점에서만** 빛을 계산한다. 이 방의 바닥·벽·천장은 6x6m 짜리
거대한 저폴리 판이라 정점이 가장자리에만 있고, 방 한가운데에 둔 Point Light 는
그 정점들까지 거리가 멀어 기여가 거의 0이다. **Intensity 를 4 로 올려도 눈에 띄지 않는다.**
`LightShadows.Soft` 지정도 무시된다.

천장(`Ceiling Closed`)은 `m_CastShadows = 1` 이라 Directional 직사광도 실내로 들어오지 않는다.
결국 실내 밝기는 사실상 **알베도 x 환경광(0.04)** 으로 정해진다.

따라서 이 방의 분위기는 **조명이 아니라 발광(Emission) 대비**로 만든다.
Emission 은 표면 셰이딩이라 Additional Lights 설정과 무관하게 Per Pixel 로 그려진다.
다만 **발광은 주변을 실제로 비추지 않는다.** 바닥을 비추는 역할은 Point Light 몫이고,
그쪽은 URP 설정이 Per Pixel 로 바뀌기 전까지는 효과가 약하다.

> 근본 해결은 `m_AdditionalLightsRenderingMode` 를 2(Per Pixel)로 바꾸는 것이지만,
> 모든 씬과 성능에 영향을 주는 공용 설정이라 맵 담당(준성)과 팀 논의가 필요하다.

### 발광 기구 — 밝고 어두운 대비를 만드는 주 수단

| 기구 | 위치 | 머티리얼 |
|---|---|---|
| Hanging Light (Live) | (6, 8.8, 5.2) | VR_Lamp_Live — 탁한 노랑 |
| Hanging Light (Dead) | (9.6, 8.8, 9.6) | VR_Lamp_Dead — 발광 없음 |
| Wall Light (Live) | (0.3, 4.2, 9.5) | VR_Lamp_Live |
| Wall Light (Dead) | (11.7, 4.2, 2.5) | VR_Lamp_Dead |
| Wall Light (Emergency) | (11.7, 4.6, 10.6) | VR_Lamp_Emergency — 붉은색 |
| Exit Sign | (0.35, 3.1, 3) | VR_Emergency_Red |

기구 5개 중 **불이 들어오는 것은 3개**다. 나머지는 고장 난 기구로 남겨 방치된 느낌을 만든다.

### 실시간 조명 — 기존 방과 같은 수준으로만

| 조명 | 위치 | 색 | Intensity | Range |
|---|---|---|---|---|
| PointLight_Work | (6, 4.3, 5.2) | 탁한 노랑 | 1.2 | 8 |
| PointLight_Dim | (2.6, 4.6, 10.2) | 흐린 전구색 | 0.8 | 6 |
| SpotLight_Emergency | (11, 5.4, 11) | 붉은색 | 2.4 | 10 (95도) |

기존 방 `PointLight` 가 intensity 0.8 / range 7 이므로 그 수준에 맞췄다.
지금은 효과가 약하지만, URP 설정이 Per Pixel 로 바뀌면 **코드를 고치지 않아도 그대로 살아난다.**
`bounceIntensity = 0` 이라 간접광이 어두운 구역을 다시 밝히지 않는다.

**남동 구역(x 8~12, z 0~4)에는 조명을 두지 않는다.** 가장 어두운 구역이고,
Fusebox 2개와 팔레트가 그 그림자에 놓인다.

### 중앙 설비

일부러 좌우 대칭을 피했다. 낮은 런 2줄(길이 4.0m / 3.0m)을 높이와 z를 달리해 겹치고,
높은 런은 더 짧게(3.6m) 깔았다. 받침 간격도 어긋나게 두었다(x 4.4 / 6.9 / 7.4).
라이저가 천장 쪽으로 올라가고, 거기서 북쪽 벽과 서쪽 벽으로 연결관이 뻗어
설비가 건물에 물려 있는 느낌을 준다. 압력계는 2개이고 하나는 14도 기울여 달았다.

### 머티리얼

SciFi Warehouse Kit 구조물 머티리얼은 **다른 방도 함께 쓰므로 원본을 건드리지 않고**
살짝 깎은 사본을 만들어 이 방 인스턴스에만 덮어쓴다.
BaseColor (0.78, 0.77, 0.74), Smoothness 0.35, SpecColor x 0.7.
Pipeline 사본은 BaseColor x 0.9, Smoothness x 0.72.

처음에는 BaseColor 0.46 / Smoothness 0.22 로 훨씬 어둡게 깎았는데,
위에 적은 이유로 실내 밝기가 알베도에 거의 전부 의존하는 구조라
방이 음침한 게 아니라 **까맣게 뭉개져서** 되돌렸다.
노란 밸브와 붉은 Exit Sign은 포인트 색으로 남겨 두었다.

### 테스트 씬

`ValveRoomTest.unity` 의 환경 설정은 **`ProcGenTest` / `Gameplay` 와 같은 값**으로 맞춘다
(설정은 씬에만 저장되고 프로젝트 설정은 건드리지 않는다).

```
ambientMode   Flat,  ambientLight (0.04, 0.045, 0.05)
fog           OFF
reflection    0.25
Directional   intensity 1.2,  색 (1, 0.96, 0.88),  회전 (50, 210, 0)
```

이 프로젝트에서 Per Pixel 로 그려지는 조명은 Directional 하나뿐이라,
여기서 그 값을 낮추면 **테스트 씬에서 보이는 것과 실제 맵에서 보이는 것이 달라진다.**
그래서 일부러 실제 맵과 동일하게 맞췄다.

## 동선

중앙 4 x 4m 설비를 가운데 두고 사방 4m 링이 통로다. 바닥 소품은 벽 쪽 구석에만 두고,
Builder가 남은 통로 폭이 2.0m 미만이면 경고한다(`ValidateRingWidth`). 세 문 사이를 양방향으로 돌 수 있어
괴물에게 쫓길 때 막다른 길에 몰리지 않는다. 문 앞 1.6m 안에는 소품을 두지 않는다.
벽면 배관은 머리 위 2.6m 이상에 달아 이동을 막지 않는다.

## URP 머티리얼

Modular Pipeline Pack의 원본 머티리얼 9개는 Built-in `Standard (Specular setup)`이라
URP에서 분홍색으로 나온다. **원본은 수정하지 않고** `Assets/_Project/Art/Materials/ValveRoom/`
아래에 URP/Lit 사본을 만들어 이 방에 놓인 Renderer에만 덮어쓴다.

Metallic이 아니라 Specular 워크플로를 유지해야 금속 질감이 바뀌지 않는다.
Builder가 `_WorkflowMode = 0`과 `_SPECULAR_SETUP` 키워드를 설정하고
`_MainTex → _BaseMap`, `_BumpMap`, `_SpecGlossMap`, `_OcclusionMap`을 그대로 옮긴다.
텍스처는 원본 PNG를 참조하므로 추가 용량이 없다.

| 신규 머티리얼 | 원본 |
|---|---|
| VR_Valve_Yellow_01 | Valve_Yellow_01 |
| VR_Valve_Yellow_02 | Valve_Yellow_02 |
| VR_PipeValve_Yellow_01 | PipeValve_Yellow_01 |
| VR_Pipe_Yellow | Pipe_0_Yellow |
| VR_Cap_Yellow | Cap_0_Yellow |
| VR_Bolt_Yellow | Bolt_Yellow |
| VR_Support_01 | Support_01 |
| VR_Support_02 | Support_02 |
| VR_Manometr | Manometr |

SciFi Warehouse Kit 구조물용 그라임 사본 6개도 같은 폴더에 만든다.

| 신규 머티리얼 | 원본 | 적용 대상 |
|---|---|---|
| VR_Walls_Grime | Walls | Wall Plain, Wall Door |
| VR_Floor_Grime | Floor Tile Mat | Floor Tile x4 |
| VR_Ceiling_Grime | Ceiling Mat | Ceiling Closed x4 |
| VR_Pillar_Grime | Ducts Pillars Mat | Pillar x8, 천장 덕트 |
| VR_StructureProps_Grime | Structure Props Mat | 벽면 배관, Fusebox, 보, 스프링클러 |
| VR_Structure_Grime | Structure Mat | Wall Door 프레임 |

발광 사본 4개는 따로 만든다.

| 신규 머티리얼 | 원본 | EmissionColor | 적용 대상 |
|---|---|---|---|
| VR_Lamp_Live | Light Mat | (3.0, 2.16, 1.14) | 살아 있는 Hanging / Wall Light |
| VR_Lamp_Dead | Light Mat | (0, 0, 0), `_EMISSION` 끔 | 고장 난 기구 |
| VR_Lamp_Emergency | Light Mat | (4.0, 0.72, 0.40) | 비상등 기구 |
| VR_Emergency_Red | Sign Red | (4.0, 0.72, 0.40) | Exit Sign |

기구용과 표지판용을 나눈 이유: `Sign Red` 사본을 전구에 쓰면 출구 표지판 텍스처가
전구에 입혀진다. `Light Fixture Mat`(기구 몸체)은 깎지 않는다.

## 테스트 씬

`Assets/_Project/Scenes/Sandbox/ValveRoomTest.unity`

`SandboxNavMesh`(= `MonsterSandboxNavMesh`) 아래에 방을 두었다. Play를 누르면 자식 콜라이더에서
NavMesh를 굽는다. 이 프로젝트에는 AI Navigation 패키지가 없어 에디터 Bake 버튼이 없으므로,
NavMesh 확인은 Play 모드에서 Navigation 오버레이로 한다.

## 열린 항목

- `RoomCatalog.asset` 등록 미완료. 등록 전까지 생성기는 이 방을 인식하지 않는다.
- 밸브 상호작용·압력 로직·네트워크 동기화는 미구현. 이번에는 배치 공간과
  `MissionSpawnPoint`만 준비했다.
- Pipeline 텍스처가 4096 x 4096이라 방 하나 치고 무겁다. 공유 방식이 정해지면
  Import Max Size 조정을 별도로 논의한다.
