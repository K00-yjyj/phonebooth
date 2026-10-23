# Unity 프로젝트 폴더 구조

게임 콘텐츠를 `Assets/_Project/`에 모으고, 그 아래를 에셋 종류별로 나눈다.
스크립트는 기획의 기능별로 구분해 관련 코드가 한곳에 모이도록 한다.
이 구조는 이 프로젝트의 팀 규칙이며 Unity가 강제하는 단일 표준은 아니다.
Unity의 [프로젝트 정리 가이드](https://unity.com/how-to/organizing-your-project)에 따라
자체/외부 에셋을 분리하고, 실험 씬을 분리하며, 공백 없는 이름과 폴더 메타 파일을 사용한다.

## 실제 에셋 폴더

```text
Assets/
├── ThirdParty/
└── _Project/
    ├── Art/
    │   ├── Animations/
    │   ├── Materials/
    │   ├── Models/
    │   ├── Shaders/
    │   ├── Textures/
    │   └── VFX/
    ├── Audio/
    │   ├── Ambience/
    │   ├── Mixers/
    │   ├── Music/
    │   └── SFX/
    ├── Data/
    │   ├── Contracts/
    │   ├── Crafting/
    │   ├── Items/
    │   ├── Missions/
    │   ├── Monster/
    │   ├── Player/
    │   ├── Rooms/
    │   └── Telephone/
    ├── Editor/
    ├── Prefabs/
    │   ├── Environment/
    │   ├── Items/
    │   ├── Missions/
    │   ├── Monsters/
    │   ├── Players/
    │   ├── Rooms/
    │   ├── Telephone/
    │   └── UI/
    ├── Scenes/
    │   ├── Frontend/
    │   ├── Gameplay/
    │   └── Sandbox/
    ├── Scripts/
    │   ├── Audio/
    │   ├── Core/
    │   ├── Crafting/
    │   ├── Escape/
    │   ├── Exploration/
    │   ├── Interaction/
    │   ├── Inventory/
    │   ├── Items/
    │   ├── MapGeneration/
    │   ├── Missions/
    │   ├── Monster/
    │   ├── Networking/
    │   ├── Player/
    │   ├── Telephone/
    │   ├── UI/
    │   └── Voice/
    ├── Settings/
    │   ├── Input/
    │   └── Rendering/
    └── UI/
        ├── Fonts/
        └── Sprites/
```

## 스크립트의 역할

| Scripts 하위 폴더 | 담당 기능 |
| --- | --- |
| `Core` | 한 판 상태, Ready/계약 진행과 결과 흐름 |
| `Networking` | 방 생성/접속, 연결 상태, 게임 상태 동기화 |
| `Player` | 이동, 손전등, 스태미너, 사망/관전 |
| `Interaction` | 상호작용 감지와 공통 상호작용 계약 |
| `Inventory` | 기본 장비(PDA·손전등)와 아이템 1칸, 획득/사용/버리기 |
| `Items` | 월드 아이템(배터리)과 아이템 사용 동작 |
| `Telephone` | 부스 상호작용, 발신/수신, 부재중 표시, 고장 부스 수리 |
| `Voice` | 거리 기반 음성, 전화 통화·사망자 채널 음성 경로 |
| `Exploration` | 개인 탐색 기록, 지도 표시용 정보와 동기화 |
| `Crafting` | 제작. 후순위 확장 기능이며 MVP에서는 구현하지 않음 |
| `Missions` | 일반/배터리/협동/정보 교환 미션과 수리 목표 판정 |
| `MapGeneration` | 방 조합, 출입구 연결, 배치/접근 가능 검증 |
| `Monster` | 시야/청각, 순찰/추격/탐색, 층간 이동 |
| `Escape` | 엘리베이터 이동, 층 해금, 탈출 조건/문/탑승/부분 탈출 |
| `UI` | 계약/로비, 최소 HUD, PDA 지도, 관전·결과 화면 |
| `Audio` | 소음 이벤트, 층간 감쇠, 게임 소리 재생 |

`Core`는 게임 전체의 진행에 필요한 코드만 둔다. 모든 기능을 모으는 Managers/Utils 폴더로 사용하지 않는다.
스태미너·사망/관전은 우선 `Player`에서 관리하고 실제 코드 규모가 커질 때 하위 폴더를 만든다.
네트워크 SDK 전용 연결 코드는 `Networking`, 각 기능의 동기화 코드는 해당 기능 폴더에 둔다.
네트워크는 Netcode for GameObjects와 Unity Multiplayer Services로 정했다. 음성은 UniVoice(`com.adrenak.univoice`, npmjs 레지스트리)를 쓴다. 에코 제거가 없어 헤드셋이 필요하고, 근거리 3D 감쇠·플레이어별 볼륨은 직접 연결한다.
빈 폴더는 구현된 기능이나 패키지 설치를 뜻하지 않는다.

## 콘텐츠 배치

- `Scenes/Frontend`: 메인 메뉴·방 생성/접속·계약/Ready 화면의 씬.
- `Scenes/Gameplay`: 실제 한 판 플레이 씬. 생성 맵의 Room은 씬 대신 `Prefabs/Rooms`에 둔다.
- `Scenes/Sandbox`: 기능 단독 검증·임시 실험 씬. 출시용 씬에서 실험 에셋을 참조하지 않는다. 임시로 두는 파일은 [팀 합의 기록](team-agreements.md#임시-파일)에 삭제 조건과 함께 적는다.
- `Prefabs`: 기능별 재사용 오브젝트. 예: `Rooms/Warehouse_A.prefab`, `Telephone/TelephoneBooth.prefab`.
- `Data`: ScriptableObject 등 기획 데이터 **인스턴스**. 데이터 타입을 정의하는 C#은 해당 `Scripts` 기능 폴더에 둔다.
- `Data/Contracts`: 미션 후보/계약 구성, `Data/Missions`: 미션 정의, `Data/Rooms`: Room 선택/배치 데이터.
- `Art`: 모델·머티리얼·텍스처·애니메이션·셰이더·VFX.
- `Audio`: 환경음·효과음·음악·AudioMixer 에셋. 실시간 마이크 음성의 구현 코드는 `Scripts/Voice`에 둔다.
- `UI`: 화면에서 쓰는 스프라이트·폰트. 화면 프리팹은 `Prefabs/UI`, 동작 코드는 `Scripts/UI`에 둔다.
- `Settings`: 프로젝트가 소유하는 렌더링/Input 설정 **에셋**. 루트의 `ProjectSettings`를 대신하지 않는다.
- `Editor`: 에디터 전용 도구 C#. 런타임 코드는 에디터 코드를 참조하지 않는다.
- `ThirdParty`: 외부 에셋. 경로 의존성이 있는 패키지는 제공자의 필수 경로를 유지한다.

예를 들어 전화부스의 C#은 `Scripts/Telephone`, 프리팹은 `Prefabs/Telephone`,
설정 데이터는 `Data/Telephone`, 벨소리는 `Audio/SFX`에 둔다.
전화 UI는 `UI`, 음성 전송은 `Voice`, 탐색 정보 병합은 `Exploration`,
소음 이벤트는 `Audio`가 담당하도록 구현 시 역할을 나눈다.

## 파일 이름과 협업

- 폴더는 PascalCase, 파일은 역할이 드러나는 영문 이름을 쓴다. 공백을 쓰지 않는다.
- C#은 `TelephoneBooth.cs`처럼 클래스와 파일 이름을 일치시키고 기존 코드 품질 규칙을 따른다.
- C# namespace는 `FactoryEscape.Telephone`처럼 프로젝트 접두사+기능을 권장한다. `FactoryEscape`는 코드 식별용이며 게임명 확정이 아니다.
- Room 변형은 기획 예시처럼 `Warehouse_A`, `Warehouse_B`를 사용한다.
- 씬은 `MainMenu`, `Lobby`, `Factory`, `TelephoneSandbox`처럼 목적을 이름에 표시한다. 현재 실제 씬 파일은 없다.
- 에셋과 `.meta`는 함께 관리한다. 이동·이름 변경은 Unity Project 창에서 수행한다.
- 같은 씬·프리팹을 동시에 편집하지 않고 작업 시작/종료를 공유한다. Room 단위 프리팹으로 작업을 나눈다.
- 빈 폴더의 `.gitkeep`은 Git에 폴더를 유지하기 위한 파일이다. Unity가 무시하는 점으로 시작하는 파일이다.
- 실제 파일이 들어온 폴더의 `.gitkeep`은 제거할 수 있으나 폴더 `.meta`의 GUID는 보존한다.
- `Resources`, `StreamingAssets`, Addressables, asmdef 및 테스트 어셈블리는 실제 사용 방식이 정해질 때 추가한다.
- 루트 `.agents`, `.claude`, `docs/ai`, `tools`는 기존 스킬/개발 도구 경로를 그대로 사용한다.

## 초기 상태와 다음 구현 순서

현재는 폴더 골격과 문서만 존재한다. 엔진 버전과 기존 ProjectSettings는 변경하지 않았다.
`Packages/manifest.json`은 없고, GraphicsSettings의 `m_CustomRenderPipeline`은 미지정이다.
Unity 앱 연결이나 폴더 선택만으로 패키지 및 URP 초기화가 완료되었다고 간주하지 않는다.

다음 순서는 개발 제안이며 기능이 구현되었다는 뜻이 아니다.

1. 팀 Unity `6000.3.26f1`에서 프로젝트 초기화 상태 확인, URP·NGO·Multiplayer Services 설치 공유.
2. 1~4인 세션 생성/접속, 서명 → 시작, 이동/상호작용의 최소 멀티플레이 검증.
3. 소규모 고정 공장에서 거리 음성 단절 → 부스 통화 → 소음으로 괴물 유인의 핵심 경험 검증.
4. 장비/배터리, 미션, 탐색 지도/부스 동기화, 사망/관전, 부분 탈출 연결.
5. Room 모듈 생성/연결/접근성 검증, 층 이동과 협동 미션 및 1인 예외 검증.

미정 수치나 시스템 선택은 [기획 기준](../design/game-design.md)의 미정 항목을 따른다.

## 참고

- [Unity 프로젝트 정리 가이드](https://unity.com/how-to/organizing-your-project)
- [Unity 6.3 에셋 메타데이터](https://docs.unity.com/en-us/engine/6000.3/manual/assets-and-media/import-assets/asset-metadata)
