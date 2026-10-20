# 시작화면과 설정 화면

관련 작업: S15P31E107-202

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

## 한국어와 영어

화면을 언어별로 복제하지 않는다. Unity Localization의 `Frontend` String Table과 `FrontendFonts` Asset Table을 사용한다.

- 번역: `Assets/_Project/Settings/Localization/Frontend_en.asset`, `Frontend_ko.asset`.
- 폰트: `Assets/_Project/UI/Fonts/Frontend-English.asset`, `Frontend-Korean.asset`.
- 새 TMP 텍스트에는 `LocalizedFontBinding`을 붙이고 `LocalizeStringEvent`를 번역 키에 연결한다. 문자열 변경 이벤트는 해당 TMP 텍스트의 `text`에 연결한다.
- 한국어 폰트는 Nanum Gothic이며 라이선스는 같은 폴더의 `NanumGothic-OFL.txt`에 있다.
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

밝기는 화면 위의 제한된 색상 오버레이로 적용한다. 최저 0%에서는 불투명도 80%의 검정 필터, 25%에서는 40%의 검정 필터를 적용한다(S15P31E107-223). 기본 50%에서는 투명하며, 최고 100%에서는 기존과 같이 불투명도 8%의 흰색 필터를 적용한다. 월드 조명이나 AI 판정은 바꾸지 않는다. 프레임 제한은 VSync를 끄고 `Application.targetFrameRate`에 적용한다. 실제 FPS는 기기 성능에 따라 제한값보다 낮을 수 있다.

S15P31E107-223 검증(2026-10-20): 실제 설정 슬라이더 0/10/25/50/75/100%, 적용·저장, 미저장 변경 확인·취소·버리기, 화면 탭 초기화, Play 재시작 후 저장값 복원을 확인했다. Bootstrap에서 시작한 최종 Play 검증의 Console 경고·오류는 0개였고, 수정 C# lint와 Unity 컴파일이 통과했다. Windows 64비트 빌드는 성공했다(오류 0개, Unity Services 프로젝트 연결·개발용 Pipeline 설정 관련 경고 2개). 빌드 실행 파일에서 실제 게임 화면의 밝기 체감 비교는 후속 확인이 필요하다. 테스트 후 사용자 저장값과 원래 씬을 복원했다.

추가 관찰: Settings 씬을 편집 모드에서 열어 둔 상태로 Play를 종료할 때 Localization의 `LoadSubAssetOperation`에서 폰트 로딩 예외가 발생했다. Bootstrap에서 시작한 최종 검증에서는 재발하지 않았으며, 이번 밝기 수정에는 폰트 코드 변경을 포함하지 않았다.

적용 버튼은 저장 후 비활성화될 때도 기본 배경색을 유지한다. 기존 비활성 틴트(회색, 불투명도 50%)를 기본 틴트로 맞췄으며, 변경사항이 있을 때만 누를 수 있는 동작은 유지한다. 밝기 0/25/50/87/100%에서 적용 전 활성화·적용 후 비활성화, 저장값과 버튼 틴트의 불투명도 100% 유지를 확인했다. 화면 전체에 적용되는 밝기 필터는 버튼을 포함한 설정 UI에도 계속 적용된다.

적용 버튼 수정 후 Windows 빌드도 성공했다. 이 빌드 보고서에는 빌드 중 자동화 API의 메인 스레드 요청 시간 초과 1건과 기존 설정 경고 2건이 기록됐으며, 컴파일·패키징 실패는 없었다.

`Gameplay`의 기본 조명은 맵팀 `ProcGenTest`를 기준으로 맞춘다(S15P31E107-223). 환경광은 단색 `(0.04, 0.045, 0.05)`, 반사 강도는 `0.25`, 주 조명 색상은 `(1, 0.96, 0.88)`, 강도는 `1.2`이며 Sun Source는 Gameplay의 기존 Directional Light에 연결한다. 맵팀 테스트 씬·맵 생성 코드·방 프리팹·RoomCatalog는 수정하지 않는다. 조명 설정 6개 항목만 바뀌었고 그 밖의 Gameplay 씬 데이터는 동일함을 확인했다. Gameplay Play에서 시드 `20261020`으로 생성한 맵을 밝기 50%의 추가 보정 없는 카메라 렌더로 확인했으며, 맵팀 파일 28개의 SHA-256은 수정 전후 동일했다. 화면 캡처 API는 분홍색 이미지를 반환해 검증에 사용하지 않았다. 이번 조명 변경 후 Windows 빌드는 다시 생성하지 않았다.

최신 develop의 방 만들기(`NetworkSession.StartHost`)·참가(`NetworkSession.JoinGame`) 연결, 참가 코드 입력창과 접속 중 버튼 잠금을 유지한다. 참가 코드 입력창의 고정 문구도 한국어·영어로 표시한다.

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
