---
name: unity-code-quality
description: Unity C# 코드의 포맷과 가독성을 검토하고 프로젝트 공용 lint를 실행한다. Unity 스크립트 작성·수정, 코드 스타일 변경, 커밋·푸시 준비, 팀원 검사 도구 설치 시 사용한다.
---

# Unity 코드 품질

프로젝트 최상위의 `AGENTS.md`와 `docs/development/code-quality.md`를 읽는다.
포맷 기준은 `tools/unity-lint/config/format.json`, 규칙 활성화·제외 경로·전처리 심볼은 `tools/unity-lint/config/rules.json`이다.

## 코드 작성과 검토

- 사람이 게임 동작을 따라갈 수 있도록 역할과 상태가 드러나는 이름을 쓴다. 구현을 설명하는 중복 주석, 의미 없는 래퍼, 요청하지 않은 확장 지점을 추가하지 않는다.
- Unity 생명주기 메서드는 시점을 보여 주고, 분리는 해당 동작에 실제 이름을 붙일 수 있을 때만 한다. 메서드 길이를 줄이기 위한 기계적인 분리는 피한다.
- Inspector 설정은 `[SerializeField] private`를 우선한다. 기존 직렬화 필드 이름·타입, MonoBehaviour 이름·파일 경로, Unity 이벤트 연결은 임의로 변경하지 않는다. 이름 변경이 필요하면 참조와 직렬화 마이그레이션을 확인한다.
- `Update`·`FixedUpdate`의 반복 할당, LINQ, 검색 API는 사용 맥락을 검토한다. 캐싱이나 루프 전환은 측정 또는 명확한 필요가 있을 때 한다. lint가 성능을 증명한다고 표현하지 않는다.
- Unity 객체 수명과 null 처리, 코루틴 종료, 이벤트 해제는 해당 코드의 실제 사용 경로로 확인한다. 기계 검사로 판단할 수 없는 항목은 직접 검토한다.

## 실행

저장소 최상위에서 실행한다.

```sh
dotnet run --project tools/unity-lint/UnityLint.csproj -- install
dotnet run --project tools/unity-lint/UnityLint.csproj -- check
dotnet run --project tools/unity-lint/UnityLint.csproj -- format Assets/Scripts/PlayerMovement.cs
dotnet run --project tools/unity-lint/UnityLint.csproj -- staged
```

- `install`은 이 clone의 Git 훅을 `tools/git-hooks/`로 등록한다. 이 도구의 이전 `.githooks` 설치는 새 위치로 갱신한다. 다른 기존 훅이 있으면 연결 방법을 검토하고 기존 동작을 보존한다.
- 검사 실패 시 파일·위치·규칙 ID를 보고 원인을 수정한다. 통과를 위해 규칙을 끄거나 파일을 제외하지 않는다. 사용자가 팀 기준 변경을 요청했을 때만 설정을 변경한다.
- `format`은 지정 파일의 작업 폴더 내용만 수정한다. 커밋 검사 대상은 Git index이므로 결과를 확인하고 다시 stage 해야 한다. 부분 스테이징을 임의로 합치지 않는다.
- lint 통과는 Unity 컴파일·플레이·성능 검증을 대신하지 않는다. 실행하지 않은 Unity 검증은 미검증으로 보고한다.
- 사용자가 요청하지 않은 커밋·푸시·머지는 수행하지 않는다.

이 스킬과 검사기는 프로젝트 전용 C# 구현이다. `dmmulroy/anti-slop`의 공식 스킬이나 C# 포트가 아니다.
