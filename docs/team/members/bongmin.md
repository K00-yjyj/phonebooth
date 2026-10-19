# Bongmin

- 팀: Monster·Player
- Git 작성자: `bongmin`

## 맡은 영역

- 괴물 AI: `Assets/_Project/Scripts/Monster/`, `Data/Monster/`, `Scenes/Sandbox/MonsterSandbox`
- 소음 이벤트: `Assets/_Project/Scripts/Audio/`의 `NoiseEvents`·`NoiseEvent`·`NoiseType`·`NoiseSettings`

## 할 일

Jira 상태가 기준이다. 시작·완료할 때 이 목록도 함께 고친다.

- S15P31E107-156 환풍구 이동 소리·흔들림 연출

## 한 일

- S15P31E107-150 소리 이벤트 시스템 구현
- S15P31E107-205 플레이어 동작 에셋 추가 및 손전등 자세 구성
- S15P31E107-151 괴물 행동 상태머신 구현 (`docs/development/monster-ai.md`)
- S15P31E107-152 괴물 시각 감지 구현
- S15P31E107-153 괴물 청각 감지 및 플레이어 음성 연동
- S15P31E107-154 초반 조우 가중치 적용
- S15P31E107-155 환풍구 노드 기반 층간 이동 구현

## 작업 메모

인수인계와 다음 작업 때 지킬 것. 자세한 규칙은 `AGENTS.md`와 `docs/`가 기준이다.

- Jira: 이 PC의 Claude·Jira MCP 로그인은 문성웅 계정이다. 내 Task는 `assignee = "이봉민"`으로 찾는다.
- 작업 순서: Task를 진행 중 스프린트에 넣고 `In Progress` → 최신 `develop`에서 `feat/S15P31E107-<키>-<작업명>` → 커밋·MR 제목 끝에 티켓 키 → MR 본문은 템플릿, 마지막 줄 `Closes <키>`.
- MR마다 이 파일의 할 일·한 일, 남이 쓰는 함수·씬·설정은 `docs/development/team-agreements.md`를 같은 MR에서 고친다.
- 수치는 코드에 넣지 않고 ScriptableObject 에셋(`Assets/_Project/Data/Monster/`)에 둔다. 기본값은 `docs/design/game-design.md`.
- `Resources`·asmdef·테스트 어셈블리·새 패키지는 팀과 정하기 전에 추가하지 않는다.
- 괴물 판정은 서버(호스트)에서만 한다. 소리는 `NoiseEvents.Emit(종류, 위치, 층)`, 듣기 판정은 `NoiseSettings.CanHear`.
- 검증: lint(`dotnet run --project tools/unity-lint/UnityLint.csproj -- check`), Unity 컴파일·Play. 못 한 검증은 MR에 미검증으로 쓴다. 단독 테스트는 `Scenes/Sandbox`에 두고 임시 파일로 등록한다.
- develop을 받은 뒤 컴파일 오류가 나면 먼저 Package Manager에서 패키지를 다시 받는다(Localization 사례).
- 미정: 층 번호 기준(기획 층 높이 5 m, 임시 맵 생성기는 9 m), 음성 솔루션(`IVoiceService` 미구현). 괴물 프리팹 `Prefabs/Monsters/Apocalyptic character`는 S15P31E107-199에서 만들어졌다.
- 커밋·MR·코드에 AI 작성 표시를 남기지 않는다.
