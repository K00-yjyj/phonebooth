# 장치 외형·상태 피드백

작업: S15P31E107-350, S15P31E107-361.

수리·보안 코드·교환기를 낡은 올리브색 철제 장치로 통일한다. 외형 변경은 기존 입력·서버 완료 판정·생성 인원 조건을 유지한다.

## 동작과 외형

- 수리: 열린 왼쪽 문, 보호등, 세라믹 실린더 3개, 오른쪽 백분율과 붉은 분할 막대, 공구 표식이다. `RepairProgressDisplay`는 `RepairMission.Progress`에 따라 아래부터 초록색으로 차오른다. 한 사람의 최대 기여 50%와 Hold 입력은 유지한다. 새 접속자는 현재 높이로 표시하고 이후 변경을 보간한다.
- 코드 입력: 차양과 돌출된 키캡, C/OK 테두리를 갖춘다. 숫자 0~9·C·OK 충돌체를 표시와 일치시키며 4자리 입력·지우기·오답 잠금·정답 완료는 기존 RPC를 사용한다. 한영 결과는 `오답/ERROR`, `완료/COMPLETE`다.
- 교환기: 도형 쪽 고정점과 반대쪽 자유 끝, 금속 끝마개와 짧은 구리 가닥 3개를 사용한다. `CableTubeRenderer`는 기존 연결 곡선을 원형 단면으로 표시한다. 네 선을 모두 꽂은 순간 서버가 전체를 판정한다. 오답 연결도 유지해 잠금 후 다시 수정할 수 있다. 패널 전체가 맞으면 녹색 완료가 되며 두 패널이 모두 맞아야 한 미션을 완료한다.
- 경보: 오답 한 번당 `SharpWarning.wav`의 1.9 kHz / 1.9 kHz / 2.7 kHz 경고음과 `NoiseType.Alarm` 한 번이다. Alarm 청각 반경 60 m(실효 거리)와 Effects 음량 설정을 따른다. 3D 음원은 선형 감쇠 2~30m다.
- 재질: 1024px Albedo, Metal/Smoothness, Normal을 사용해 올리브 도장·철재·회색 보조함·산화 황동·붉은 도장·세라믹을 구분한다. 마모는 모서리와 불규칙한 영역에 분포한다. 전역 조명·렌더 파이프라인은 변경하지 않는다.

## 재생성과 검증 도구

Unity 메뉴 `Factory Escape/Missions/Apply Device Feedback Designs` 또는 `CoreMissionArtBuilder.BuildApprovedFeedback()`를 사용한다. 3종, 총 4개 프리팹(교환기는 두 개)의 루트와 GUID를 유지한다. 움직이는 부분과 `Feedback housing`은 정적 메시 결합에서 제외하며 TMP 임시 메시를 ScanGlow에 넣지 않는다. 저장된 Netcode 해시와 등록 해시 중복을 확인한다.

`tools/gimmick-checks/DeviceFeedbackChecks.cs`는 Pipeline에서 실행하며 빌드에 포함하지 않는다. `ValidatePrefabs`는 참조·저장 메시·Netcode 식별값을 검사한다. `RepairFill`은 진행도 fixture로 50%→100% 보간을 검사하므로 실제 두 사람의 Hold 입력 검증을 대신하지 않는다. `Keypad`·`KeypadCorrect`·`Wiring`·`WireSide`는 기존 상호작용/RPC 경로를 검사한다.

임시 A/B 테스트장과 전용 검사 스크립트는 로컬에만 보관하며 커밋하지 않는다. 키보드 물리 입력, 두 사람의 실제 음성 청취, 인터넷 지연, 여러 맵의 동선·밸런스는 별도 플레이 검증 대상이다.

기존 실제 Unity 이미지와 실행 기록은 저장소 밖 `../outputs/device-reference-361/`에 보관한다. AI 예상 이미지를 게임 에셋으로 넣지 않는다.
