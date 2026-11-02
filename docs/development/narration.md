# 시설 안내 방송 (S15P31E107-380)

게임 상황마다 시설 자동 안내 시스템이 방송한다. 안내음("삐- 치지직") → 녹음(있으면) 순서로 나오고, 화면 아래에 자막이 뜬다. 녹음이 없으면 안내음과 자막만 나온다.

## 구성

| 파일 | 역할 |
| --- | --- |
| `Settings/Resources/Narration.asset` (`NarrationScript`) | 대사(한영)와 재생 설정. 대사·수치는 여기서만 고친다 |
| `Audio/Narration/NarrationVoice_TempTTS.asset` (`NarrationVoice`) | 지금 대본에 연결된 임시 음성(아래 [임시 TTS 음성](#임시-tts-음성)) |
| `Audio/Narration/NarrationVoice_Default.asset` (`NarrationVoice`) | 녹음 칸만 있는 빈 성우 에셋. 새 성우 녹음을 채울 틀 |
| `Scripts/Audio/Narration/Narrator.cs` | Gameplay 씬이 열리면 피어마다 자동 생성. 조건을 보고 재생·자막 표시 |
| `Scripts/Audio/Narration/NarrationTones.cs` | 안내음을 코드로 만든다. 대본의 `Chime`에 클립을 넣으면 그쪽을 쓴다 |

- 네트워크 메시지를 따로 보내지 않는다. 모든 피어가 이미 동기화된 같은 상태 변화(미션 완료 수, 탈출 개방, 사망, 결과 화면)를 보고 각자 재생한다.
- 소리는 2D이고 설정의 효과음 볼륨을 따른다. 자막은 결과 화면 위(정렬 30600), 핫바 바로 위에 배경 상자 없이 뜬다. 폰트는 `FrontendFonts`(타자기 질감)이고 흰 글자에 번진 검은 외곽선을 둘러 밝은 벽 앞에서도 읽힌다.
- 안내가 겹치면 순서대로 재생하고, 같은 안내가 밀려 있으면 최신 값으로 바꾼다. 결과 안내는 하던 안내를 끊고 바로 나온다.
- 내 캐릭터가 죽으면 하던 안내를 끊고, 그 뒤로는 결과 안내(탈출 성공·실패)만 나온다. 다른 피어는 그대로 듣는다.

## 대사와 발생 조건

`{0}` 완료한 작업 수, `{1}` 목표 수, `{2}` 남은 작업 수. 생존 인원 안내만 `{0}`이 생존 인원이다.

| 상황(`NarrationCue`) | 발생 조건 | 한국어 | 영어 |
| --- | --- | --- | --- |
| `RoundStart` 첫 구역 시작 | 첫 판에서 시작 엘리베이터 입장 연출이 끝나 문이 처음 열릴 때(판마다 1번) | 안녕하십니까. 본 시설의 자동 안내 시스템입니다. / 안전 수칙을 준수하며 작업을 하시기 바랍니다. / 모든 작업을 완료한 후 탈출할 수 있습니다. | Greetings. This is the facility's automated announcement system. / Please observe all safety regulations while working. / Exit will be permitted once all tasks are complete. |
| `NextZoneStart` 다음 구역 시작 | 탈출 성공 뒤 "다음 구역으로 이동"으로 넘어온 판에서 문이 처음 열릴 때(난이도가 첫 판보다 높음) | 다음 구역에 도착했습니다. / 본 구역의 정비 작업을 시작하십시오. / 작업량이 이전 구역보다 늘어났습니다. | You have arrived at the next sector. / Begin maintenance work in this sector. / The workload has increased. |
| `MissionProgress` 진행 안내 | 미션 완료 수가 늘었고 아직 목표 미만일 때. 대본의 `Progress Every`(기본 1)개 완료마다. 마지막 작업은 아래 탈출 개방이 대신한다 | 안내 말씀드립니다. / 현재 {0}개의 작업이 완료되었습니다. / 빠르게 마무리해 주시기 바랍니다. | Attention. / Tasks completed: {0}. / Please finish promptly. |
| `EscapeUnlocked` 탈출 개방 | 필수 미션을 모두 완료해 탈출 목표에 처음 닿을 때 | 안내 말씀드립니다. / 모든 필수 정비 작업이 완료되었습니다. / 탈출용 엘리베이터의 잠금이 해제되었습니다. / 시간 내에 엘리베이터를 통해 탈출하시기 바랍니다. | Attention. / All required maintenance tasks are complete. / The escape elevator has been unlocked. / Please evacuate via the elevator in time. |
| `WrongInput` 오입력 경보 | 정보 교환형 미션(밸브·보안 코드 등)에서 오입력 경보가 울릴 때. 대본의 쿨다운(기본 20초) 안에는 1번만 | 경고. 잘못된 입력이 감지되었습니다. / 해당 장치가 일시적으로 잠깁니다. | Warning. Invalid input detected. / The device has been temporarily locked. |
| `WorkerLost` 작업자 사망 | 살아 있던 플레이어가 죽었고 아직 생존자가 2명 이상 남았을 때. 게임 중 들어와 바로 시체가 된 사람은 세지 않는다 | 안내 말씀드립니다. / 작업자 한 명의 생체 신호가 소실되었습니다. / 남은 인원은 작업을 계속하십시오. | Attention. / One worker's vital signs have been lost. / Remaining personnel, continue working. |
| `LastSurvivor` 마지막 생존자 | 2명 이상 판에서 사망으로 생존자가 1명이 됐을 때(판마다 1번, 이때는 작업자 사망 안내 대신 나온다) | 생존 작업자 1명. / 단독 작업은 권장되지 않습니다. / 작업을 계속하십시오. | One worker remaining. / Working alone is not recommended. / Continue working. |
| `EscapeSucceeded` 탈출 성공 | 결과 화면이 성공(1명 이상 탈출)으로 뜰 때 | 탈출이 확인되었습니다. / 작업 기록을 저장합니다. 수고하셨습니다. | Evacuation confirmed. / Saving work records. Thank you for your service. |
| `AliveCount` 생존 인원 | 문이 처음 열린 뒤 대본의 `Alive Count Interval Seconds`(기본 60초)마다. 결과가 나오면 멈춘다. 0이면 끈다 | 안내 말씀드립니다. / 현재 생존 작업자는 {0}명입니다. | Attention. / Workers alive: {0}. |
| `EscapeFailed` 탈출 실패 | 결과 화면이 실패(전원 사망 또는 탈출자 0명)로 뜰 때 | 탈출 인원이 확인되지 않았습니다. / 작업을 종료합니다. | No evacuees confirmed. / Terminating operations. |

자막 앞에는 `[시설 안내]`(영어 `[FACILITY]`)가 붙는다. 대본의 `Speaker Korean`·`Speaker English`에서 바꾸거나 비운다.

## 성우 교체·녹음 추가

1. `Audio/Narration/`에 녹음 파일을 넣는다.
2. 성우 에셋(`NarrationVoice`)의 `Recordings`에서 상황별로 `Korean`·`English` 클립을 끼운다. 한쪽 언어만 있으면 그 녹음을 두 언어에서 쓴다.
3. 진행 안내처럼 숫자가 들어가는 대사는 `Count`에 완료 수(1, 2, 3 …)를 넣은 녹음을 숫자별로 둘 수 있다. 숫자가 맞는 녹음이 없으면 `Count` 0 녹음을, 그것도 없으면 자막만 쓴다.
4. 다른 성우로 바꿀 때는 `Create > Factory Escape > Narration Voice`로 새 성우 에셋을 만들고 대본의 `Voice` 칸만 바꾼다.

녹음이 있으면 자막은 녹음 길이만큼, 없으면 글자 수 × 0.07초(최소 3초) 동안 뜬다.

### 임시 TTS 음성

S15P31E107-384. 성우 녹음 전까지 쓰는 기계음 음성이다.

- Windows 기본 TTS 여성 음성(한국어 Microsoft Heami, 영어 Microsoft Zira)으로 속도 -2에서 만들었다. 숫자는 "한 개", "one"처럼 말로 풀어 읽혔다.
- 기계음 처리: 링 모듈레이션 28% 섞기(95 Hz), 5.5 ms 빗살 지연, 11 kHz 샘플·9비트 양자화, 260 Hz~3.8 kHz 대역 제한, 앞뒤 무음 자르기, 최고 음량 -1.4 dB.
- 진행 안내는 완료 수 1~7개를 따로 만들었다(`Count` 1~7). 8개 이상은 녹음이 없어 자막만 나온다.
- 생존 인원 안내(`AliveCount`)는 S15P31E107-406에서 같은 음성·처리로 생존 1~4명을 따로 만들었다(`Count` 1~4). 개발 테스트 전용이다.
- 파일: `Audio/Narration/TempTTS/{ko|en}_{상황}[_{완료 수·생존 인원}].wav` 38개.
- **공개 배포 전에 교체한다.** Windows 내장 음성으로 만든 소리를 게임에 넣어 배포해도 되는지 라이선스가 확인되지 않았다. 성우 녹음이나 상업 이용이 허락된 TTS로 바꾸고 대본의 `Voice`만 새 에셋으로 바꾼다.

### 목소리 방향

포탈 2의 GLaDOS 같은 여성 기계 음성. 딱딱하고 감정 없는 억양, 문장 사이 짧은 끊김. 녹음 뒤 피치 보정(살짝 계단식)·포먼트 이동·약한 링 모듈레이션이나 보코더를 걸고, 방송 스피커 느낌으로 대역을 좁힌다(약 300 Hz~4 kHz). 효과는 녹음 파일에 미리 입혀 넣는다(게임에는 오디오 믹서가 없다).

## 확인 방법

로컬 호스트로 Gameplay를 시작하면 문이 열릴 때 시작 안내가 나온다. 진행·탈출 개방·오입력·결과 안내는 실제 미션을 하거나, 에디터에서 `MissionDirector`의 완료 수를 올려 확인한다. 작업자 사망·마지막 생존자 안내는 2명 이상 접속해야 나온다.
