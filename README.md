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
- [프로젝트 작업 규칙](AGENTS.md)

게임 에셋은 `Assets/_Project/`, 외부 에셋은 `Assets/ThirdParty/`에서 관리한다.
현재는 개발 폴더 구조만 준비된 상태이며 게임 기능·씬은 아직 구현되지 않았다.
`Packages/manifest.json`이 없고 기존 GraphicsSettings에는 렌더 파이프라인이 연결되어 있지 않다.
Unity 프로젝트 초기화와 URP·네트워크·음성 패키지 선정 및 설정은 구현 시작 전에 팀과 확인한다.
