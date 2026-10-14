# Codex의 Unity MCP 연결

이 저장소의 `.codex/config.toml`은 Codex용 Unity MCP 서버를 등록한다.
Claude Code용 `.mcp.json`과 같은 `unity mcp` 서버를 사용하며, 서버 이름은
`unity-editor`로 통일한다. 같은 이름의 Codex 전역 설정이 있으면 프로젝트 설정이 우선한다.

## 준비

1. Unity CLI를 설치하고 `unity --version`으로 실행 여부를 확인한다.
   설치 방법은 [Unity CLI 공식 문서](https://docs.unity.com/ko-kr/unity-cli/use-unity-cli)를 참고한다.
2. Unity `6000.3.26f1`로 이 프로젝트를 열고 패키지 로딩이 끝날 때까지 기다린다.
   `com.unity.pipeline`은 이미 `Packages/manifest.json`에 등록되어 있다.
3. 저장소 루트에서 Codex를 실행하고 프로젝트를 신뢰한다.
   설정을 추가하기 전에 실행한 Codex는 재시작한다.

설정은 `PATH`의 `unity`를 실행하므로 PC별 절대 경로를 저장하지 않는다.
Codex를 하위 폴더에서 실행해도 이 저장소의 실행 중인 Unity 에디터를 찾는다.

## 연결 확인

저장소 루트에서 실행한다.

```powershell
unity status --format json
codex mcp get unity-editor --json
```

Unity 상태의 `project`가 이 저장소이고 `state`가 `ready`인지 확인한다.
Codex 설정의 `enabled`는 `true`, 실행 명령은 `unity`, 인자는 `mcp`여야 한다.
Codex의 `/mcp`에서 `unity-editor`를 확인하고 에디터 상태 조회를 요청한다.

`.codex/config.toml`의 네트워크 설정은 Unity CLI가 생성하는 localhost 연결 설정을 따른다.
워크스페이스 네트워크와 네트워크 프록시를 켜고 `localhost`, `127.0.0.1`, `::1`을 허용한다.
조직의 관리 정책이 연결을 차단하는 경우 해당 정책이 우선한다.

연결 실패 시 `unity pipeline list --format json`으로 Safe Mode 여부를 확인한다.
Safe Mode에서는 컴파일 오류를 해결해야 Pipeline 서버가 동작한다.

Codex의 프로젝트 설정·신뢰 조건은 [공식 MCP 문서](https://developers.openai.com/codex/mcp/)를 참고한다.
