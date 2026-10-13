# Unity C# 코드 품질

게임 코드를 사람이 읽기 쉬운 양식으로 유지하고, 잘못된 코드를 커밋·푸시하기 전에 찾는다.
이 프로젝트의 검사기는 CSharpier와 Roslyn을 사용하는 별도 C# 도구다.
[dmmulroy/anti-slop](https://github.com/dmmulroy/anti-slop)은 JS/TS용이며, 여기에는 원본 플러그인이나 설치 스킬을 복사하지 않았다.
Unity 버전·패키지·씬·프리팹 설정은 검사 도구 설치로 변경하지 않는다.

## 파일 위치

```text
docs/ai/                         공용 AI 지침
docs/development/                개발 도구 사용법
tools/git-hooks/                 커밋·푸시 훅
tools/unity-lint/config/         format.json: 양식, rules.json: 검사 규칙
tools/unity-lint/src/            C# 검사기 코드
tools/unity-lint/tests/          훅 동작 테스트
```

`UnityLint.csproj`와 `packages.lock.json`은 `tools/unity-lint/`에 있다.
자동 인식에 필요한 `AGENTS.md`, `CLAUDE.md`, `.editorconfig`, `.gitattributes`, `.gitignore`는 최상위에 유지한다.
Codex·Claude의 스킬 진입점도 각 도구가 검색하는 `.agents/skills/`, `.claude/skills/`에 유지한다.

## 팀원 최초 설치

Git과 [.NET 8 이상의 SDK](https://dotnet.microsoft.com/download)가 필요하다. Unity에 포함된 Mono만으로는 실행되지 않는다.
저장소를 clone한 뒤 최상위에서 한 번 실행한다.

```sh
dotnet run --project tools/unity-lint/UnityLint.csproj -- install
```

첫 실행은 NuGet 패키지를 복원한다. 패키지 버전과 간접 의존성은 `UnityLint.csproj`와 `packages.lock.json`에 고정돼 있다.
설치는 이 clone의 `core.hooksPath`를 `tools/git-hooks`로 설정한다. Git은 clone 시 훅 설정을 자동 활성화하지 않으므로 팀원마다 설치 명령이 필요하다.
Linux·macOS에서는 설치 명령이 훅의 실행 권한도 설정한다. Windows에서는 Git for Windows의 shell로 실행한다.
이전에 이 도구를 `.githooks`로 활성화한 경우에도 설치 명령을 다시 실행하면 새 위치로 갱신한다.
다른 기존 훅이나 `hooksPath`가 있으면 덮어쓰지 않고 중단한다. 기존 훅의 책임을 확인한 뒤 `tools/git-hooks/pre-commit`·`pre-push`를 연결한다.

등록 확인은 `git config --get core.hooksPath`를 실행한다. `tools/git-hooks`가 출력되면 완료다.

## 검사와 포맷 수정

```sh
# 작업 폴더의 팀 소유 Assets C# 검사
dotnet run --project tools/unity-lint/UnityLint.csproj -- check

# 지정한 파일의 포맷 수정과 규칙 검사
dotnet run --project tools/unity-lint/UnityLint.csproj -- format Assets/Scripts/PlayerMovement.cs

# 전체 검사 대상의 포맷 수정과 규칙 검사
dotnet run --project tools/unity-lint/UnityLint.csproj -- format

# 실제 커밋할 Git index 검사
dotnet run --project tools/unity-lint/UnityLint.csproj -- staged
```

커밋 훅은 추가·수정·이름 변경된 C#의 **스테이징된 본문**을 읽는다. 작업 폴더에서만 고친 코드는 통과 근거가 되지 않는다.
훅은 파일을 수정하거나 자동 stage 하지 않는다. 오류를 수정한 후 필요한 변경만 다시 stage 한다.
푸시 훅은 Git이 전달한 ref와 SHA를 읽고, 해당 원격에 아직 없는 각 커밋의 C# 본문을 검사한다. 현재 HEAD나 작업 폴더만 검사하지 않는다.
새 브랜치·여러 ref·HEAD가 아닌 브랜치·커밋을 가리키는 태그·삭제 푸시를 처리한다. 같은 경로의 같은 blob은 한 번만 검사한다.
중간 커밋의 오류를 나중에 고쳤어도 그 중간 커밋을 처음 전송하면 차단한다. 원격의 이전 커밋 객체가 로컬에 없으면 먼저 `git fetch origin`을 실행한다.

## 양식과 규칙 확인·변경

### 포맷

`tools/unity-lint/config/format.json`이 자동 포맷 기준이다.

- `indentSize`: 들여쓰기 폭. 기본 공백 4칸.
- `printWidth`: 줄바꿈 목표 폭. 기본 100열이며 문자열 등 모든 줄에 강제되는 상한은 아니다.
- `useTabs`: 탭 사용 여부. 기본 `false`.
- `endOfLine`: 줄바꿈. 기본 `lf`.

중괄호 위치와 표현식 배치는 CSharpier의 일관된 양식을 따른다. 모든 배치를 설정으로 바꾸는 도구는 아니다.
`.editorconfig`는 IDE의 입력·진단 기준이다. 들여쓰기·줄바꿈·줄 길이를 바꾸면 이 파일도 함께 맞춘다.
`.gitattributes`는 훅과 C# 파일의 Git 줄바꿈을 LF로 유지한다. C# 줄바꿈 양식을 바꾸면 이 파일의 `*.cs eol` 설정도 함께 맞춘다.

### 코드 규칙

오류는 `경로(줄,열): error 규칙ID: 수정 안내`로 표시한다.

- **UL001 포맷:** CSharpier 출력과 동일해야 한다. `format`으로 수정할 수 있다.
- **UL002 중괄호:** 조건문·반복문·using·lock 본문에 중괄호를 사용한다. `else if`는 허용한다.
- **UL003 예외:** 빈 `catch`를 금지한다. 실제 처리 또는 다시 던지기가 필요하다.
- **UL004 이름:** 타입·메서드·프로퍼티·이벤트·열거값·상수·비공개가 아닌 필드는 `PascalCase`, 매개변수·지역 변수는 `camelCase`, private 필드는 `_camelCase`를 사용한다. 레코드의 위치 매개변수는 생성되는 프로퍼티에 맞춰 `PascalCase`를 사용한다. 일부 이름 선언의 구문만 검사하며 참조 이름을 자동으로 변경하지 않는다.
- **UL005 Unity 필드:** `MonoBehaviour`·`ScriptableObject`를 직접 상속한 클래스의 변경 가능한 public 인스턴스 필드를 금지한다. Inspector 값은 `[SerializeField] private`와 필요에 따른 읽기 전용 프로퍼티로 노출한다. 간접 상속·별칭은 타입 분석 없이 판단하지 않는다.
- **UL006 조건 표현식:** 중첩 삼항식은 `if` 또는 `switch`로 표현한다.
- **UL007 namespace:** Unity C# 9에서 사용할 수 있도록 중괄호가 있는 namespace를 사용한다.

규칙 구현은 `tools/unity-lint/src/CodeRules.cs`에 있다. `UL001`은 같은 폴더의 `Program.cs`, 포맷 옵션 변환은 `Settings.cs`에 있다.
새 규칙을 추가하면 `Settings.cs`의 `RuleIds`에도 ID를 등록하고, 해당 동작의 테스트와 이 설명서를 갱신한다.
`tools/unity-lint/config/rules.json`에서 특정 규칙을 끄려면 `disabledRules`에 해당 ID를 넣는다. 예: `"disabledRules": ["UL006"]`.
팀 기준 변경으로 리뷰하며 검사 실패를 숨기는 임시 우회로 사용하지 않는다. 알 수 없는 규칙 ID는 설정 오류로 처리한다.

`excludedPaths`는 `Assets/` 아래의 정확한 파일 또는 `/`로 끝나는 폴더 경로다. glob은 사용하지 않는다.
외부 에셋 코드를 팀이 관리하지 않을 때만 해당 경로를 지정한다. 예: `"excludedPaths": ["Assets/ThirdParty/"]`.
기본 제외는 없으며 `Assets/**/*.cs`가 대상이다. `.g.cs`, `.generated.cs`, 생성 코드 헤더 주석이 있는 파일은 제외한다.
`check`·`format`에 파일을 명시하면 그 파일을 직접 검사하므로 제외 경로의 파일도 검토할 수 있다.

`preprocessorSymbolSets`는 규칙을 검사할 전처리 심볼 조합이다. 기본은 플레이어 쪽 `[]`와 에디터 쪽 `["UNITY_EDITOR"]`다.
플랫폼·기능 심볼을 사용하는 팀은 필요한 조합을 추가한다. 지정하지 않은 조합까지 모든 분기를 검사한다고 보장하지 않는다.
구문 검사와 포맷 검사만 수행하며 Unity API 타입 검사·컴파일·씬 연결·실행 성능은 판단하지 않는다.

## 사람이 검토할 기준

이름은 `PlayerMovement`, `moveDirection`, `_moveSpeed`처럼 게임의 역할과 상태를 드러낸다.
분기와 상태 전환을 읽는 순서대로 배치하고, 생명주기 메서드는 호출 시점을 이해할 수 있게 유지한다.
한 번 쓰는 동작에 불필요한 계층이나 래퍼를 만들지 않는다. 주석은 이유·제약·주의할 점에만 쓴다.
Inspector 필드의 이름·타입 변경, Unity 이벤트 연결, 클래스·파일 이름 변경은 직렬화와 참조를 확인한 뒤 진행한다.
반복 할당·LINQ·검색 API를 기계적으로 금지하거나 최적화하지 않는다. 실제 호출 빈도와 측정 결과로 판단한다.
이 기준은 스킬의 검토 항목이며 정적 검사가 모두 증명하는 것은 아니다.

## 공용 AI 스킬

두 스킬 모두 Codex와 Claude Code에서 같은 지침을 사용한다.

| 스킬 | Codex 호출 | Claude Code 호출 |
| --- | --- | --- |
| Unity 코드 품질 | `$unity-code-quality` | `/unity-code-quality` |
| 완료 전 검증 | `$verification-before-completion` | `/verification-before-completion` |

Codex는 `.agents/skills/<스킬 이름>/SKILL.md`를 사용한다.
Claude Code는 `.claude/skills/<스킬 이름>/SKILL.md`로 같은 공용 파일을 읽는다.
원칙과 절차는 `.agents`의 파일 한 곳에 유지한다. 새로 받은 스킬이 목록에 없으면 프로젝트에서 새 세션을 시작한다.
스킬은 코드 검토와 도구 실행을 안내하고, Git 훅은 AI 사용 여부와 관계없이 동일하게 동작한다.

`verification-before-completion`은 [obra/superpowers 원본](https://github.com/obra/superpowers/blob/main/skills/verification-before-completion/SKILL.md)을 수정 없이 설치했다.
해당 스킬 폴더의 `LICENSE`에 MIT 라이선스, `UPSTREAM.md`에 정확한 원본 버전을 기록했다.

## 검증과 한계

도구·규칙을 변경했다면 다음을 실행한다. 테스트용 Python은 팀원의 일반 lint 실행에는 필요 없다.

```sh
dotnet build tools/unity-lint/UnityLint.csproj
python -m unittest discover -s tools/unity-lint/tests -v
```

로컬 훅은 `--no-verify`나 Git 설정 변경으로 우회할 수 있다. 서버가 강제하는 검사가 필요하면 팀 GitLab CI에 같은 검사 명령을 별도로 연결한다.
lint 통과 후에도 팀 Unity 버전에서 컴파일·플레이를 확인하고, 하지 못한 검증은 MR에 미검증으로 적는다.

## 출처

- [CSharpier API](https://csharpier.com/docs/API): 포맷 엔진 `CSharpier.Core` 1.3.0, MIT 라이선스. NuGet 패키지로 사용하며 소스를 복사하지 않았다.
- [Git hooks](https://git-scm.com/docs/githooks): pre-commit index 검사와 pre-push stdin 프로토콜.
- [Unity 6.3 C# 버전](https://docs.unity3d.com/6000.3/Documentation/Manual/csharp-compiler.html): Unity 프로젝트는 C# 9 기준이다. 검사 도구의 .NET 런타임과 Unity 런타임은 별개다.
- [Codex 스킬](https://developers.openai.com/codex/skills/)·[Claude Code 스킬](https://code.claude.com/docs/en/skills): 저장소 공용 스킬의 발견·호출 방식.
