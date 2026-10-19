# 팀 합의 기록

여러 사람과 AI가 나눠 작업해도 서로 맞춘 내용이 유지되도록 한곳에 기록한다.
코드만 봐서는 알 수 없는 **약속**과 **언젠가 지워야 할 임시 파일**을 적는다.

## 규칙

- 다른 담당자가 호출·참조하는 함수, 씬 이름, 설정값을 만들거나 바꾸면 같은 MR에서 [기능 간 약속](#기능-간-약속)을 갱신하고 사용하는 쪽 담당자에게 알린다.
- 임시 파일·설정을 추가하면 같은 MR에서 [임시 파일](#임시-파일)에 삭제 조건과 함께 적는다.
- 삭제 조건이 충족되는 MR에서 해당 파일과 이 문서의 줄을 함께 지운다. 약속이 없어지면 그 줄도 지운다.
- 한 줄에 한 항목만 쓰고, 관련 Jira 티켓 키를 남긴다. 자세한 설명은 코드·MR에 두고 여기에는 판단에 필요한 내용만 쓴다.

## 기능 간 약속

| 약속 | 제공 → 사용 | 내용 | 티켓 |
| --- | --- | --- | --- |
| `NetworkSession.StartHost()` | 네트워크 → `MainMenuController`(opening) | 릴레이 방을 만들고 `Lobby` 씬으로 이동한다. `Task`를 반환하며 실패 시 예외를 던진다. | S15P31E107-105 |
| `NetworkSession.JoinGame(string joinCode)` | 네트워크 → `MainMenuController`(opening) | 참가 코드로 방에 들어간다. `Task`를 반환하며 실패 시 예외를 던진다. | S15P31E107-105 |
| `NetworkSession.JoinCode` | 네트워크 → UI | 현재 방의 참가 코드. 방에 들어가기 전에는 `null`이다. | S15P31E107-105 |
| 씬 이름 `opening`, `Lobby` | 메인 메뉴·네트워크 | Bootstrap의 `First Scene Name`이 `opening`을, `NetworkSession`이 `Lobby`를 연다. 바꾸면 빌드 목록과 이 설정·코드도 함께 바꾼다. | S15P31E107-198 |
| `Bootstrap` 씬에서 Play 시작 | 네트워크 → 전원 | NetworkManager가 Bootstrap에만 있어서 다른 씬에서 바로 Play하면 네트워크가 동작하지 않는다. | S15P31E107-105 |
| 씬 이름 `Settings` | 설정 UI → 메인 메뉴 | `MainMenuController`가 Settings를 열고 뒤로 가기는 opening을 연다. 두 씬을 빌드 목록에 유지한다. | S15P31E107-202 |
| `GameSettings.Current`, `GetKey(GameControlAction)` | 설정 UI → 플레이어·카메라·음성 | 감도·변경 키·마이크 장치를 읽는다. `Changed` 이벤트로 미리보기와 적용을 받으며, 실제 소비 기능에서 연결한다. | S15P31E107-202 |
| `AudioVolumeBinding` | 설정 UI → 오디오 | AudioSource에 붙여 Music/Effects/Voice를 지정한다. 원래 소스 음량에 해당 채널 설정을 곱하며, 전체 음량은 AudioListener에 적용한다. | S15P31E107-202 |
| `Frontend`, `FrontendFonts` Localization 테이블 | 설정 UI → UI | 번역과 언어별 TMP 폰트를 관리한다. 새 텍스트는 LocalizeStringEvent와 LocalizedFontBinding을 연결하고 테이블 변경 후 Addressables 콘텐츠를 다시 빌드한다. | S15P31E107-202 |

## 임시 파일

| 경로·설정 | 이유 | 삭제 조건 | 티켓 |
| --- | --- | --- | --- |
| `Assets/_Project/Scripts/UI/LobbyRosterView.cs` | 참가자 목록·참가 코드를 IMGUI로 임시 표시 | 계약서 UI(S15P31E107-108)가 목록과 참가 코드를 표시하면 삭제한다. | S15P31E107-105 |
