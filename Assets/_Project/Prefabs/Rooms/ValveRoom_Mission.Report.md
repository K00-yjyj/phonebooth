# ValveRoom_Mission 자동 검증 보고서

이 파일은 `Tools/PHONE BOOTH/Rooms/Build ValveRoom_Mission` 가 자동으로 덮어쓴다.
손으로 고치지 않는다.

- 생성 시각: 2026-10-23 12:36:10
- 대상: `Assets/_Project/Prefabs/Rooms/ValveRoom_Mission.prefab`
- Unity: 6000.3.26f1

**PASS 41 / FAIL 0 / NOT TESTED 9**

| 결과 | 항목 | 내용 |
|---|---|---|
| PASS | 계층 구조 | Structure / Props / Lights / Points / Interactions |
| PASS | 방 크기 18x12m | LoadTemplates 공식으로 3x2칸 = 18x12m |
| PASS | 격자 3x2칸 | 바닥 타일 6장 모두 y=0 |
| PASS | 문 3개 | DoorPoint_01, DoorPoint_02, DoorPoint_03 |
| PASS | 문 forward 방향 | 전부 방 바깥쪽 |
| PASS | Wall Door 대응 | Wall Door 3장과 1:1 대응 |
| PASS | 문이 서로 다른 벽 | 서, 북, 동 |
| PASS | 경계 벽 10장 | 동서 2칸 x 2면 + 남북 3칸 x 2면, 중복 없음 |
| PASS | 90도 회전 호환 | 모든 DoorPoint 가 6m 벽 정중앙 — 0/90/180/270 모두 격자에 맞음 |
| PASS | SpawnPoint 3종 | MissionSpawnPoint 1개, ItemSpawnPoint 2개, MonsterSpawnPoint 1개 |
| PASS | 스폰 이름 규칙 | 모두 종류_번호 형식 |
| PASS | 밸브 휠 개수 | 3개 (요구 2~3개) — ValveWheel_01, ValveWheel_02, ValveWheel_03 |
| PASS | 압력계 개수 | 2개 (요구 1~2개) — PressureGauge_01, PressureGauge_02 |
| PASS | 배관 구성 | 파이프 조각 266개로 밸브와 연결 |
| PASS | 설비 점유 범위 | 지면 높이 조각이 x 6~12, z 4~8 안 |
| PASS | 벽 연결관 | 일부 배관이 설비 밖 벽까지 뻗어 있음(의도) |
| PASS | 상호작용 지점 | 5개 — ValveWheel_01_Interact, ValveWheel_02_Interact, ValveWheel_03_Interact, PressureGauge_01_Read, PressureGauge_02_Read |
| PASS | 배관 연결 | 밸브·압력계가 배관 조각 178개와 맞닿음 |
| PASS | 배관 끝점 | 직선관 끝점 154개가 모두 조각 또는 벽에 맞닿음 |
| PASS | 배관 방 범위 | 조각 121개가 모두 18x12m 안 |
| PASS | 벽 관통 마감 | 마감 디스크 4개가 모두 벽 안쪽 면 앞 |
| PASS | 드러난 관 입구 | 관 입구 154개가 모두 가려짐 |
| NOT TESTED | 장치 시인성 | 씬에 카메라가 없습니다(검증 전용 임시 씬). |
| PASS | Collider | 활성 171개 / 전체 171개, 바닥 포함 |
| PASS | Missing Prefab | 끊어진 프리팹 참조 없음 |
| PASS | Missing Script | 끊어진 스크립트 참조 없음 |
| PASS | 머티리얼 누락 | 머티리얼 슬롯 316개 모두 정상 |
| PASS | 전용 머티리얼 적용 | VRM_ 머티리얼이 슬롯 305개에 적용됨 |
| PASS | ValveRoom_A 분리 | VR_ 머티리얼 없음 — 두 방이 서로 독립 |
| PASS | 미션 장치 밝기 | 밸브·압력계가 배경(0.67)보다 밝음 |
| PASS | 미션 장치 자체 발광 | 밸브 3종과 압력계에 약한 Emission 적용 |
| PASS | 조명 활성화 | 4개 모두 활성 — PointLight_Work(2.8/6.5), PointLight_Valve(2/4), PointLight_Dim(0.8/6), SpotLight_Emergency(2.4/10) |
| PASS | 정상등/고장등 혼합 | VRM_Lamp_Dead, VRM_Lamp_Emergency, VRM_Lamp_Live |
| PASS | 문 앞 통행 여유 | 세 문 앞 1.6m 안에 장애물 없음 |
| PASS | 링 통로 폭 | 모든 소품이 통로 2.0m 이상 남김 |
| NOT TESTED | 카메라 내부 배치 | 씬에 카메라가 없습니다(검증 전용 임시 씬). |
| PASS | NavMesh 생성 | Collider 168개에서 NavMesh 생성 |
| PASS | 문 앞 NavMesh | 3개 문 모두 접근 지점이 NavMesh 위 |
| PASS | NavMesh 세 문 사이 연결 | 3개 문 모든 조합 경로 완전 |
| PASS | 중앙 순환 동선 | 링 4지점(서·북·동·남) 모든 조합 경로 완전 |
| PASS | 설비 관통 경로 없음 | 링 지점 모든 조합의 경로가 설비 사각형 밖으로 지나감 (최소 우회율 북쪽↔동쪽 100 %) |
| PASS | 설비 내부 진입 불가 | 설비 한가운데에 NavMesh 가 없음 |
| NOT TESTED | 카메라 통행 가능 위치 | 씬에 카메라가 없습니다. |
| PASS | 기존 파일 무변경 | 보호 대상 16개 모두 그대로 |
| NOT TESTED | 실제 화면 밝기 | URP 설정이 Additional Lights = Per Vertex 라 Point/Spot 이 거의 보이지 않는다. 체감 밝기는 Game 뷰에서 사람이 봐야 한다. |
| NOT TESTED | Z-fighting | 렌더링 결과라 코드로 판정할 수 없다. Scene 뷰에서 확인한다. |
| NOT TESTED | 분위기 적절성 | 어둡다/무섭다 같은 판단은 자동화 대상이 아니다. |
| NOT TESTED | Play 중 추격 동선 | 괴물 AI 와 플레이어 조작이 함께 있어야 확인할 수 있다. |
| NOT TESTED | 실제 맵 연결 | RoomCatalog.asset 에 등록해야 확인된다. 등록은 이번 작업 범위 밖이다. |
| NOT TESTED | 미션 로직 | 밸브 조작·압력 판정·네트워크 동기화는 구현하지 않았다. 지점만 준비했다. |
