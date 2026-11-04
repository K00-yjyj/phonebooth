# 시작화면과 설정 화면

관련 작업: S15P31E107-202, S15P31E107-210

## 실행과 편집

- `Assets/_Project/Scenes/Frontend/Bootstrap.unity`에서 Play → 시작화면 → SETTINGS. 네트워크 방 만들기·참가는 Bootstrap에서 시작해야 한다.
- 빌드에서는 기존 Bootstrap 씬이 `opening`으로 이동한다.
- 설정 씬: `Assets/_Project/Scenes/Frontend/Settings.unity`.
- Canvas 아래 ControlsPage, AudioPage, DisplayPage가 각 탭이다. UI는 씬에 저장되어 있어 Hierarchy에서 편집할 수 있다.
- 시작화면 오른쪽 위 언어 버튼 하나를 누르면 한국어와 영어가 번갈아 적용되고 자동 저장된다. 버튼에는 현재 언어 이름이 표시된다.
- 설정 화면 오른쪽 위 언어 선택은 즉시 미리보기로 반영된다. APPLY로 저장한다.
- BACK에서 저장하지 않은 변경이 있으면 저장하고 돌아가기 / 변경 취소 / 계속 설정을 선택한다.
- RESET TAB은 현재 탭을 기본값으로 돌린다. 언어는 유지하며, 저장하려면 APPLY를 누른다.

## 앉기 설정

앉기 키와 홀드·토글은 조작 탭에서 설정한다. 기본값은 왼쪽 Ctrl과 홀드이며, 저장·취소·초기화와 실제 입력에 연결된다. 기존 키 저장값은 유지한다. 규격과 검증은 [앉기 설정 문서](crouch-settings.md)를 따른다(S15P31E107-227).

## 설정과 HUD 키 안내 연결 (S15P31E107-210)

- 설정 화면에는 이동 4개·달리기·상호작용·앉기, 총 7개의 키만 제공한다. 구형 인벤토리 1~4번의 라벨·버튼을 숨기고 재설정 요청도 거부한다. 저장 호환성을 위해 `Slot1`~`Slot4` enum 값과 키 배열의 인덱스 6~9는 유지하며, 이 자리는 중복 키 검사에서 제외한다.
- `GameSettings.FormatKey`를 설정 버튼과 HUD가 함께 사용한다. 숫자 키는 `1`, 수정 키는 `L CTRL`·`R CTRL`처럼 표시한다. `IsConfigurableAction`은 설정에서 제공하는 행동만 판별한다.
- `HUDCanvas/InteractionPrompt`의 `KeyBindingHint`가 `LocalizeStringEvent`의 Smart String 문자열 변수 `key`를 갱신한다. 설정 미리보기·저장·초기화와 HUD 재활성화 때 현재 키를 읽고, 비활성화 때 구독을 해제한다. 기존 `HudController.SetInteractionVisible`과 전화부스의 대상 표시 판정은 유지한다.
- 적용·뒤로 가기는 키 대기와 대기 문구를 끝낸다. Escape는 키 재설정 취소로 사용한다. 중복된 현재 행동 키·마우스·정의되지 않은 키는 지정할 수 없다.
- S15P31E107-228의 게임 중 Additive 설정 화면 닫기와 마이크 테스트 숨김을 유지한다. 이번 변경에서 맵·플레이어·괴물 코드, 해당 씬·프리팹·데이터를 수정하지 않는다.

### PDA 범위 분리 (2026-10-21)

PDA 화면과 조작 기능이 아직 구현되지 않았으므로 실제 PDA 키 안내·저장 복원 연결은 S15P31E107-140의 후속 범위로 분리했다. 이번 푸시는 설정과 기존 HUD 연결만 포함한다. F 손전등·R 충전·G 버리기·Tab PDA는 소비 기능과 합의가 준비된 뒤 추가하며, 키 목록을 먼저 늘리지 않는다. PDA UI에서 확정된 행동을 안내할 때 `KeyBindingHint`를 재사용할 수 있다.

### 검증 기록과 남은 확인

- 2026-10-20 원래 작업 폴더에서 Unity 6000.3.26f1 컴파일과 UI Play 검사 43개를 통과했다. 키 미리보기·적용·취소·초기화·저장 캐시 재로딩·Play 재시작·설정 화면 재진입과 한영 전환을 확인했다.
- HUD 재표시 20회 뒤 설정 구독 1개, 씬 종료 뒤 파괴된 HUD의 구독 0개를 확인했다. 숫자·수정 키의 설정/HUD 표기 일치와 한영 전환 10회, 두 언어의 실제 문구·폰트·텍스트 넘침 없음을 확인했다. 사용자 PlayerPrefs 원문은 복원했다.
- 2026-10-21 최신 develop의 `8bf1ecd`에서 별도 작업 브랜치를 만들고 이번 UI 변경만 통합했다. 기존 앉기 설정 S15P31E107-227, 전화부스 안내 S15P31E107-134, ESC 메뉴 S15P31E107-228은 유지한다. Unity 6000.3.26f1의 새 작업 폴더 전체 컴파일은 종료 코드 0으로 성공했고, 스테이징한 UI C# 4개 lint 오류는 0개다. ESC 설정 닫기와 `SetInteractionVisible` 함수가 최신 develop과 같은 것을 비교했다. 원래 폴더의 보호 대상 232개 파일은 변경되지 않았다. 이 통합본에서 Play 검사를 다시 실행하지는 않았다.
- 실제 이동·달리기·앉기·마우스 감도와 게임 대상 상호작용, 두 PC 동기화, Windows 빌드는 이번에 미검증이다. Unity의 입력 시뮬레이터는 현재 프로젝트의 Legacy Input 주입을 지원하지 않았으며, Windows 자동 키 입력으로도 실제 움직임을 확인하지 못했다. 검증을 위해 입력 패키지나 프로젝트 설정을 바꾸지 않았다.
- 2026-10-20 원래 로컬 컨트롤러에는 최신 상호작용 코드가 빠져 있었으나 이번 통합본은 최신 develop의 플레이어 코드를 그대로 사용한다. 실제 입력·시점 반영은 플레이어 담당 윤지와 수동 확인해야 한다. 이 항목을 검증 완료로 표시하지 않고 210번을 진행 중으로 유지한다.
- 로컬 검증 기록·스크린샷은 작업 공간의 `outputs/settings-hud-210/`에 보관한다. 번역·폰트 테이블은 이번 변경에 포함하지 않는다.

## 한국어와 영어

화면을 언어별로 복제하지 않는다. Unity Localization의 `Frontend` String Table과 `FrontendFonts` Asset Table을 사용한다.

- 번역: `Assets/_Project/Settings/Localization/Frontend_en.asset`, `Frontend_ko.asset`.
- 폰트: `Assets/_Project/UI/Fonts/Frontend-English.asset`, `Frontend-Korean.asset`.
- 새 TMP 텍스트에는 `LocalizedFontBinding`을 붙이고 `LocalizeStringEvent`를 번역 키에 연결한다. 문자열 변경 이벤트는 해당 TMP 텍스트의 `text`에 연결한다.
- 한국어 UI 폰트는 송명(Song Myung, `Fonts/Typewriter/SongMyung-OFL.txt`)이고, 송명에 없는 글자와 PDA는 Nanum Gothic(`NanumGothic-OFL.txt`)을 쓴다. 두 언어 모두 타자기 질감 셰이더를 쓴다(S15P31E107-377).
- 번역과 폰트 테이블 변경 후 Addressables 콘텐츠를 다시 빌드한다.
- 시작화면의 언어 이름은 두 언어에서 항상 읽을 수 있도록 한국어 폰트를 고정 사용한다. `GameSettings.SaveLanguage`는 언어만 저장하며 다른 미저장 설정은 저장하지 않는다.

## 게임 기능에서 설정 사용하기

설정은 `FactoryEscape.UI.GameSettings`에서 읽는다. APPLY 시 PlayerPrefs의 `FactoryEscape.Settings.v1`에 저장하며 다음 실행에서도 불러온다.

```csharp
var forwardKey = GameSettings.GetKey(GameControlAction.MoveForward);
var sensitivity = GameSettings.Current.MouseSensitivity;
```

`FirstPersonPlayerController`는 이동·달리기·앉기 키와 마우스 감도를 이 값에서 읽는다. 앉기 방식은 `GameSettings.Current.ToggleCrouch`를 따른다.

전체 음량은 `AudioListener.volume`에 적용된다. 개별 소리에는 `AudioVolumeBinding`을 AudioSource에 추가하고 Music / Effects / Voice를 지정한다. 원래 소스 음량에 설정 비율을 곱한다. 향후 생성되는 소스에도 이 컴포넌트를 연결해야 한다.

마이크 장치 선택은 `GameSettings.Current.MicrophoneDevice`에 저장된다. 빈 문자열은 시스템 기본 장치다. 음성 채팅 구현에서 이 값을 사용해야 한다. 마이크 테스트는 버튼을 눌렀을 때만 입력 크기를 확인하고, 테스트 종료·탭 이동·화면 종료 시 중지한다. 녹음 파일을 저장하거나 네트워크로 전송하지 않는다.

밝기는 화면 위의 제한된 색상 오버레이로 적용한다. 최저 0%에서는 불투명도 80%의 검정 필터, 25%에서는 40%의 검정 필터를 적용한다(S15P31E107-223). 기본 50%에서는 투명하며, 최고 100%에서는 기존과 같이 불투명도 8%의 흰색 필터를 적용한다. 월드 조명이나 AI 판정은 바꾸지 않는다. 프레임 제한은 VSync를 끄고 `Application.targetFrameRate`에 적용한다. 무제한은 VSync를 켜 모니터 주사율에 맞춘다(S15P31E107-464, 무제한에서 VSync까지 끄면 메인 화면이 수천 FPS로 돌며 리소스를 다 썼다). 실제 FPS는 기기 성능에 따라 제한값보다 낮을 수 있다.

S15P31E107-223 검증(2026-10-20): 실제 설정 슬라이더 0/10/25/50/75/100%, 적용·저장, 미저장 변경 확인·취소·버리기, 화면 탭 초기화, Play 재시작 후 저장값 복원을 확인했다. Bootstrap에서 시작한 최종 Play 검증의 Console 경고·오류는 0개였고, 수정 C# lint와 Unity 컴파일이 통과했다. Windows 64비트 빌드는 성공했다(오류 0개, Unity Services 프로젝트 연결·개발용 Pipeline 설정 관련 경고 2개). 빌드 실행 파일에서 실제 게임 화면의 밝기 체감 비교는 후속 확인이 필요하다. 테스트 후 사용자 저장값과 원래 씬을 복원했다.

추가 관찰: Settings 씬을 편집 모드에서 열어 둔 상태로 Play를 종료할 때 Localization의 `LoadSubAssetOperation`에서 폰트 로딩 예외가 발생했다. Bootstrap에서 시작한 최종 검증에서는 재발하지 않았으며, 이번 밝기 수정에는 폰트 코드 변경을 포함하지 않았다.

적용 버튼은 저장 후 비활성화될 때도 기본 배경색을 유지한다. 기존 비활성 틴트(회색, 불투명도 50%)를 기본 틴트로 맞췄으며, 변경사항이 있을 때만 누를 수 있는 동작은 유지한다. 밝기 0/25/50/87/100%에서 적용 전 활성화·적용 후 비활성화, 저장값과 버튼 틴트의 불투명도 100% 유지를 확인했다. 화면 전체에 적용되는 밝기 필터는 버튼을 포함한 설정 UI에도 계속 적용된다.

적용 버튼 수정 후 Windows 빌드도 성공했다. 이 빌드 보고서에는 빌드 중 자동화 API의 메인 스레드 요청 시간 초과 1건과 기존 설정 경고 2건이 기록됐으며, 컴파일·패키징 실패는 없었다.

`Gameplay`의 기본 조명은 맵팀 `ProcGenTest`를 기준으로 맞춘다(S15P31E107-223). 환경광은 단색 `(0.04, 0.045, 0.05)`, 반사 강도는 `0.25`, 주 조명 색상은 `(1, 0.96, 0.88)`, 강도는 `1.2`이며 Sun Source는 Gameplay의 기존 Directional Light에 연결한다. 맵팀 테스트 씬·맵 생성 코드·방 프리팹·RoomCatalog는 수정하지 않는다. 조명 설정 6개 항목만 바뀌었고 그 밖의 Gameplay 씬 데이터는 동일함을 확인했다. Gameplay Play에서 시드 `20261020`으로 생성한 맵을 밝기 50%의 추가 보정 없는 카메라 렌더로 확인했으며, 맵팀 파일 28개의 SHA-256은 수정 전후 동일했다. 화면 캡처 API는 분홍색 이미지를 반환해 검증에 사용하지 않았다. 이번 조명 변경 후 Windows 빌드는 다시 생성하지 않았다.

S15P31E107-252(2026-10-22): 실내 맵에서 매 프레임 전체 그림자 패스를 만들던 Gameplay의 Directional Light를 제거했다. Sun Source는 비어 있고 환경광(단색 `(0.04, 0.045, 0.05)`)·반사 강도 0.25는 그대로다. Lobby 씬의 기본 Directional Light도 제거했다(렌더러 없음). 밝기 설정은 화면 오버레이라 영향이 없다.

최신 develop의 방 만들기(`NetworkSession.StartHost`)·참가(`NetworkSession.JoinGame`) 연결, 참가 코드 입력창과 접속 중 버튼 잠금을 유지한다. 참가 코드 입력창의 고정 문구도 한국어·영어로 표시한다.

## 화면 모드와 해상도 (S15P31E107-465)

Display 페이지에 화면 모드(테두리 없는 창·전체 화면·창)와 해상도 드롭다운이 있다. 값은 `GameSettingsData.DisplayMode`(0 테두리 없는 창, 1 전체 화면, 2 창)와 `ResolutionWidth`·`ResolutionHeight`(둘 다 0이면 모니터 기본)에 저장되고, `GameSettingsRuntime.ApplyDisplay`가 시작 시와 설정 변경 시 `Screen.SetResolution`으로 적용한다(이미 같은 상태면 건드리지 않는다). 해상도 목록은 `Screen.resolutions`를 가로×세로 중복 없이 큰 순으로 보여 주고 0번이 "모니터 기본"이다. 에디터는 `Screen.SetResolution`이 Game 뷰에 반영되지 않으므로 실제 동작은 빌드에서 확인한다. 창 모드에서 창 크기를 바꿀 수 있게 `Resizable Window`를 켰고, Alt+Enter 전환(`Allow Fullscreen Switch`)은 그대로다. 페이지 배치는 밝기 보정 블록을 위로 줄여 두 줄을 넣었다.

## 확인한 동작

2026-10-18, Unity 6000.3.26f1 Editor Play Mode:

- Bootstrap → 시작화면 → 설정 → 뒤로, EXIT 실행 종료.
- 한국어·영어 전환, 두 언어의 조작·음향·화면 표시, 언어 드롭다운.
- 슬라이더 포인터 입력, 전체 음량·개별 소스 음량 비율, 밝기·프레임 제한 즉시 반영.
- 키 중복 거절, 키 변경, Esc로 변경 대기 취소.
- 적용, 저장 확인창의 취소·변경 취소·저장 후 이동, 탭 초기화.
- Play 재시작 후 언어·변경한 키·감도 복원. 검증 후 기존 사용자 저장값 복원.
- 번역 112개 항목 누락 없음, 화면에서 누락 글리프 없음, 폰트 Material 저장 확인.
- 1920×1080 및 1280×1024 화면 범위 확인.
- Addressables 콘텐츠 빌드 성공. 변경한 C# 7개 lint 오류 0개.

2026-10-19 추가 오디오 확인:

- Cresyn USB C Earphones 마이크의 입력 위치 증가와 입력 막대 반응을 확인했다. 사용자가 말할 때 막대가 움직인다고 확인했고, 측정한 최대 막대 값은 약 0.287이었다.
- 마이크 테스트 중지 시 장치 녹음이 종료되고 버튼이 테스트 시작 상태로 복원되는 것을 확인했다.
- 실행 중 장치 목록을 1초 간격으로 갱신하며, 새 장치 목록으로 바뀌면 진행 중인 테스트를 중지한다. 저장한 장치가 없으면 시스템 기본 장치로 테스트한다.
- 임시 AudioSource 3개로 Music / Effects / Voice 각 음량의 0% 음소거, 100% 비율, 다른 채널과의 독립성을 확인했다. 전체 음량 0%는 AudioListener에 적용된다.
- 사용자가 배경음·효과음·팀원 음성 채널의 임시 테스트 소리를 직접 듣고 각 슬라이더의 음소거와 음량 변화가 작동한다고 확인했다. 전체 음량도 청취 확인했다. 테스트 후 임시 소스와 클립을 정리하고 사용자가 조절한 설정값을 유지했다.
- 언어 변경 시 테스트 상태와 저장 상태가 고정 번역에 덮어써지던 연결을 제거했다. 긴 마이크 이름은 한 줄 안에서 축소하거나 말줄임표로 표시한다.

한국어 전환 시 영문 폰트에서 한글 글리프를 찾던 경고도 수정했다. `LocalizedFontBinding`은 Canvas가 텍스트를 그리기 전에 현재 언어와 로드된 폰트를 확인한다. 새 폰트를 기다리는 동안에는 원래 텍스트 활성 상태를 보관했다가 복원한다. 이 상태는 Editor 도메인 재로드에도 유지되며, 이전 폰트 요청의 지연 콜백은 적용하지 않는다.

최종 Play 확인에서 한영 전환 20회, 잘못된 영문 폰트가 붙은 한국어 텍스트의 렌더 전 복구, 설정 세 탭의 글자 표시가 통과했고 Console 경고·오류는 0개였다. 시작화면에서도 반복 전환 후 글자가 모두 표시됨을 확인했다. 테스트 후 사용자가 조절한 미저장 설정을 복원했다.

시작화면 언어 버튼은 하나로 구성했다. 버튼을 누를 때마다 현재 언어를 바꾸며, 설정 화면에서는 기존 드롭다운으로 선택할 수 있다.

단일 버튼의 포인터 도달, 한국어 → 영어 → 한국어 전환과 버튼 문구 갱신, Play 재시작 후 영어 복원을 확인했다. 언어만 저장하고 다른 저장값과 미저장 미리보기를 보존하는 것도 확인했고, 검증 후 사용자 저장값을 복원했다. 최종 Console 경고·오류와 변경한 C# 2개 lint 오류는 0개였다.

Windows 실행 파일 빌드는 미검증이다. 플레이어·카메라·실제 BGM/효과음/음성 채팅과의 연동은 각 기능 구현 후 확인해야 한다.

S15P31E107-202 MR 준비 시 최신 develop(e0357a1)을 기준으로 다시 통합했다. Bootstrap → opening → Settings → opening 이동 중 NetworkManager 유지, 참가 코드 창 열기·닫기와 한국어 문구, 단일 언어 버튼 전환, 음량·밝기·120 FPS 적용, 미저장 변경 확인과 사용자 저장값 복원을 확인했다. 번역은 60개 키 × 2개 언어이며 Addressables 콘텐츠 빌드는 성공(6.36초)했다. 최종 Play Console 경고·오류 0개와 변경 C# 7개 lint 오류 0개를 확인했다.

MR 생성 직전 추가된 develop(7971aa8)의 URP 17.3.0·캐릭터 변경도 반영했다. Package Manager로 Localization 1.5.13과 URP 의존성을 함께 해석했다. URP_PC에서 시작화면·설정 표시, 참가 창, 화면 왕복과 저장값 복원을 다시 확인했고 Play 경고·오류는 0개였다. URP 반영 후 Addressables 콘텐츠 빌드도 성공(9.45초)했다.

검증 화면 캡처: `outputs/review/frontend-settings/`.

## 새 키 행동 자동 등록 (S15P31E107-259)

조작 탭은 기존 7개 키와 `Resources/ControlActions`의 `GameKeyAction` 항목을 함께 제공한다. 손전등 켜기/끄기(기본 F), 배터리 교체(기본 R), PDA 지도(기본 Tab)를 연결했으며, 새 행동도 같은 규격의 에셋을 추가하면 항목이 자동 생성된다. 기존 저장 키 배열의 인덱스는 유지하고 새 행동은 고유 ID로 저장한다. 기존/새 키 사이의 중복 검사, 미리보기·적용·취소·조작 탭 초기화에 함께 포함한다. [기능 담당자용 연결 방법과 검증 범위](interaction-actions.md)를 따른다.
