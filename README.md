# 협동 공포 탈출 게임

서로 떨어져 있기 때문에 협력해야 하고, 협력하기 위해 위험한 장소를 찾아가야 하는 1~4인 협동 공포 탈출 게임.

Windows PC를 우선 지원하며, 팀 Unity 버전은 `6000.3.26f1`이다. 기획의 렌더링 목표는 URP다.

## 개발 문서

- [게임 기획 기준과 미정 항목](docs/design/game-design.md)
- [폴더 구조와 파일 배치 규칙](docs/development/project-structure.md)
- [Unity C# 코드 품질과 검사 명령](docs/development/code-quality.md)
- [Codex의 Unity MCP 연결](docs/development/unity-mcp.md)
- [develop → master 배포 MR과 Squash 설정 복원](docs/development/release-workflow.md)
- [기능 간 약속과 임시 파일 목록](docs/development/team-agreements.md)
- [괴물 AI 구성과 확인한 동작](docs/development/monster-ai.md)
- [시작화면과 설정 화면](docs/development/frontend-settings.md)
- [팀 역할표](docs/team/README.md)
- [프로젝트 작업 규칙](AGENTS.md)

게임 에셋은 `Assets/_Project/`, 외부 에셋은 `Assets/ThirdParty/`에서 관리한다.
URP와 Netcode for GameObjects·Multiplayer Services가 설정되어 있다. 시작화면·설정, 방 만들기·참가, 임시 맵 생성, 괴물 AI가 구현되어 있으며 각 기능의 상태는 위 개발 문서와 [팀 역할표](docs/team/README.md)를 따른다.
음성 패키지는 아직 정하지 않았다. 패키지·공통 설정 변경은 먼저 팀과 확인한다.
