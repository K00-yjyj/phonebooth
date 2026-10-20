# VentModule 설치 및 사용

- 원본 에셋은 **Airduct BMT 1.07b**다. 라이선스 공유 범위를 확인하기 전까지는 Git에 포함하지 않는다.
  저장소 포함 여부는 아직 결정되지 않았으므로, 각자 Unity Asset Store에서 임포트해야 한다.
- 임포트한 폴더는 `Assets/ThirdParty/Airduct BMT/` 경로로 유지한다.
  경로가 다르면 `VentPrototypeBuilder.AirductPath`가 원본 Prefab을 찾지 못해
  Build Prototype이 덕트 비주얼을 건너뛴다.
- `VentModule.prefab`은 프로젝트 전용 Wrapper다. 원본 Prefab과 Material은 수정하지 않는다.
- 프리팹과 `VentTest` 씬은 `Tools/PHONE BOOTH/Vents/Build Prototype` 메뉴로 다시 만든다.

## 계층 구조

```
VentRoot            벽면 위치. AudioSource(긁힘 소리)
├─ Visual           틀·덮개·AirductVisual
├─ NavAccess        MonsterVent. 괴물이 서는 자리 (로컬 +Z 1m)
├─ FacingDirection
├─ ClearanceCheck
└─ CollisionRoot    BoxCollider
```

- 환풍구 루트의 로컬 `+Z`가 방 안쪽, 즉 괴물이 접근하는 방향이다.
- **`MonsterVent`는 루트가 아니라 `NavAccess`에 붙인다.** `MonsterBrain`이 `MonsterVent.transform.position`으로
  걸어와 같은 좌표로 `NavMeshAgent.Warp`하는데, 벽면 좌표는 Agent Radius(0.5m) 때문에 NavMesh 밖이다.
  루트에 붙이면 `GetRemainingDistance can only be called on an active agent that has been placed on a NavMesh.`가 난다.
- `VentModule.HasRequiredReferences()`가 `MonsterVent`와 `EntryPoint`가 같은 오브젝트인지 검사한다.
- `ClearanceCheck`는 입구 앞 폭 1m, 깊이 1.5m 영역을 표시하고, `NavAccess`는 그 안 1m 지점이다.

## 배치 생성기

- `VentPlacementGenerator.TryGenerate(seed, out report)`를 호출하면 같은 Seed에서 같은 지점을 선택한다.
- 맵 생성기는 방마다 `VentPlacementPoint` 후보를 제공하고, 층별 후보를 최소 2개 이상 확보해야 한다.
- 후보 검사는 두 단계다. `IsValid()`는 기하 검사(진입 공간 겹침, 바닥 유무)만 하므로 NavMesh가 없는
  에디터 빌드 시점에도 쓸 수 있고, `TryGetNavAccess()`는 NavMesh가 구워진 뒤에만 의미가 있다.
- 생성기는 NavMesh가 없으면 NavMesh 검사를 건너뛰고 그 사실을 리포트에 남긴다.
- 생성은 `Start`에서 하고 `[DefaultExecutionOrder(-50)]`으로 `MonsterBrain.Start`보다 먼저 돌린다.
  NavMesh는 `MonsterSandboxNavMesh.Awake`에서 구워지므로 생성 시점에는 이미 존재한다.

## 열린 항목

- 현재 임시 맵 층 높이는 9m, 괴물 설정은 5m다. 두 기준이 합의되기 전에는 `FloorIndex`를 연동 기준으로 사용한다.
- `MonsterBrain`은 입구와 출구를 구분하지 않고 `MonsterVent` 한 지점만 쓴다. 그래서 `EntryPoint`와
  `ExitPoint`는 같은 `NavAccess`를 가리킨다. 구분이 생기면 `ExitPoint`만 옮기면 된다.
- `VentModule.ConnectedVent`는 생성기가 채우지만 `MonsterBrain`은 아직 사용하지 않는다.
