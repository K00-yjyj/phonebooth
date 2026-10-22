# ValveRoom_A 자동 검증 보고서

이 파일은 `Tools/PHONE BOOTH/Rooms/Build ValveRoom_A` 가 자동으로 덮어쓴다.
손으로 고치지 않는다.

- 생성 시각: 2026-10-21 17:26:55
- 대상: `Assets/_Project/Prefabs/Rooms/ValveRoom_A.prefab`
- Unity: 6000.3.26f1

**PASS 30 / FAIL 0 / NOT TESTED 5**

| 결과 | 항목 | 내용 |
|---|---|---|
| PASS | 계층 구조 | Structure / Points / Props / Lights 확인 |
| PASS | 방 크기 12x12m | LoadTemplates 공식으로 2x2칸 = 12x12m |
| PASS | 바닥 타일 4장 | 4장 모두 y=0 |
| PASS | DoorPoint 3개 | DoorPoint_01, DoorPoint_02, DoorPoint_03 |
| PASS | DoorPoint forward 방향 | 3개 모두 방 바깥쪽 |
| PASS | Wall Door 대응 | Wall Door 3장과 1:1 대응 |
| PASS | 벽 슬롯 중복 | 벽 8장, 같은 자리 없음 |
| PASS | SpawnPoint 3종 | MissionSpawnPoint 1개, ItemSpawnPoint 1개, MonsterSpawnPoint 1개 |
| PASS | 스폰 이름 규칙 | 모두 종류_번호 형식 |
| PASS | Collider | 활성 79개 / 전체 79개, 바닥 포함 |
| PASS | Missing Prefab | 끊어진 프리팹 참조 없음 |
| PASS | Missing Script | 끊어진 스크립트 참조 없음 |
| PASS | Missing Material | 머티리얼 슬롯 132개 모두 정상 |
| PASS | 전용 머티리얼 적용 | VR_ 머티리얼이 슬롯 122개에 적용됨 |
| PASS | 조명 활성화 | 4개 모두 활성 — PointLight_Work(Point, 2.8/6.5), PointLight_Valve(Point, 1.8/3.5), PointLight_Dim(Point, 0.8/6), SpotLight_Emergency(Spot, 2.4/10) |
| PASS | 조명 세기 범위 | 0.3 ~ 6 사이 (작업등은 Range 를 좁혀 중앙 설비만 덮는다) |
| PASS | 발광 머티리얼 적용 | VR_Emergency_Red, VR_Lamp_Dead, VR_Lamp_Emergency, VR_Lamp_Live |
| PASS | 문 앞 여유 | 세 문 앞 1.6m 안에 장애물 없음 |
| PASS | 링 통로 폭 | 모든 소품이 통로 2.0m 이상 남김 |
| PASS | 미션 장치 밝기 | 밸브·압력계 알베도가 배경(0.67)보다 밝음 |
| PASS | 미션 장치 자체 발광 | 밸브 3종과 압력계에 약한 Emission 적용 |
| PASS | 카메라 방 안 | 방 로컬 (1.5, 1.7, 2.9) — 벽과 천장 안쪽 |
| PASS | 카메라 간섭 | 반경 0.3m 안에 콜라이더 없음 |
| PASS | 카메라 시야 | 중앙 설비가 화면 안 (거리 5.6m) |
| PASS | NavMesh 생성 | Collider 76개에서 NavMesh 생성 |
| PASS | 문 앞 NavMesh | 3개 문 모두 접근 지점이 NavMesh 위 |
| PASS | 세 문 사이 이동 | 3개 문 모든 조합 경로 완전 |
| PASS | 중앙 순환 동선 | 링 4지점 모두 연결, 서↔동 경로 10.3m (직선 8.0m) — 설비를 돌아감 |
| PASS | 카메라 통행 가능 위치 | NavMesh 까지 0.28m |
| PASS | 기존 파일 무변경 | 보호 대상 16개 모두 그대로 |
| NOT TESTED | 실제 화면 밝기 | URP 설정이 Additional Lights = Per Vertex 라 Point/Spot 이 거의 보이지 않는다. 체감 밝기는 Game 뷰에서 사람이 봐야 한다. |
| NOT TESTED | Z-fighting | 렌더링 결과라 코드로 판정할 수 없다. Scene 뷰에서 확인한다. |
| NOT TESTED | 분위기 적절성 | 어둡다/밝다, 무섭다 같은 판단은 자동화 대상이 아니다. |
| NOT TESTED | Play 중 추격 동선 | 괴물 AI 와 플레이어 조작이 함께 있어야 확인할 수 있다. Play 모드에서 본다. |
| NOT TESTED | 회전 0/90/180/270 연결 | 맵 생성기가 방 전체에 회전을 적용하므로 규칙만 맞으면 성립한다. 실제 연결은 ProcGenTest 에 등록한 뒤에야 확인된다. |
