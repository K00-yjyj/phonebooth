# 전화부스 문 효과음 (S15P31E107-307)

`TelephoneBoothDoor`의 기존 문 상태 동기화와 공통 상호작용을 그대로 사용한다. 문이 열리기 시작하면 경첩음을 재생하고, 닫힐 때는 문 회전이 닫힌 각도에 도착한 순간 닫힘음을 한 번 재생한다. 닫는 도중 다시 열면 대기 중인 닫힘음을 취소한다.

## 음원과 가공

- 원본: SoundReality, [Open and Closed Door](https://pixabay.com/sound-effects/film-special-effects-open-and-closed-door-156814/). 사용자가 제공한 `soundreality-open-and-closed-door-156814.mp3`에서 가공했다.
- 라이선스: [Pixabay Content License](https://pixabay.com/service/license-summary/). 프로젝트의 문 동작에 통합한 편집본을 사용한다. 원본 다운로드 파일과 가공 도구는 저장소에 포함하지 않는다.
- 원본 SHA-256: `9d3e8b2eea701aae7faf8c3449df4f82862e995b64b67cb28b6c666fa8b2fc91`.
- 열기 `Telephone_BoothDoorOpen.wav`: 원본 0.530~1.035초. 앞쪽 손잡이 충격을 제외하고 경첩 구간을 0.60배 속도로 늘렸다. 150 Hz 이하·6.5 kHz 이상을 줄이고 약한 잡음 제거, 앞 8 ms·뒤 약 70 ms 페이드를 적용했다. 최종 **0.818초**, 최대 음량 **-8 dBFS**.
- 닫기 `Telephone_BoothDoorClose.wav`: 원본 3.795~4.220초. 닫힘 충격음을 1.25배 속도로 줄였다. 125 Hz 이하·7 kHz 이상과 약한 잡음을 줄이고 앞 2 ms·뒤 약 90 ms 페이드를 적용했다. 최종 **0.352초**, 최대 음량 **-4.5 dBFS**.
- 두 파일은 48 kHz·16 bit·모노 WAV이며 `Audio/SFX/Telephone/`에 저장한다. Git LFS 대상이다. Unity는 PCM·Decompress On Load·Preload로 가져온다.

## 연결과 타이밍

- 프리팹: `Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab`.
- `Visual/DoorPivot/DoorAudio`는 문 가운데에 붙고, 3D·로그 거리 감쇠(0.8~9 m), 기본 음량 0.75, Doppler 0, Loop/Play On Awake 꺼짐을 사용한다. `AudioVolumeBinding`의 Effects 설정을 따른다.
- 문은 기존 100° 회전을 초당 110°로 움직인다. 닫힘음은 닫힌 각도와 오차 0.1° 미만일 때 한 번 재생한다. 열림음은 열림 각도에 도착하면 남은 재생을 멈춘다.
- 각 피어는 기존 `_open` NetworkVariable의 변경을 받아 자기 화면의 문 애니메이션과 소리를 실행한다. 효과음용 별도 RPC는 추가하지 않는다.
- 늦게 접속한 클라이언트는 현재 문 각도만 적용하고 이전 개폐 소리를 재생하지 않는다. 네트워크 디스폰 때 상태 구독과 소리를 정리한다.

## 검증

- Host Play: **31개 조건 통과**, **305프레임** 진행. 공통 상호작용으로 열림음 시작·샘플 진행, 닫는 중 무음, 닫힌 각도 접촉 후 닫힘음, 반복 없음, 방향 반전 시 닫힘음 취소, Effects 음량·3D·거리 감쇠 설정을 확인했다. 닫힘음 시작은 조작 후 **0.919초**였다.
- 별도 Windows Client: Host가 연 문에 늦게 접속해 `open=True, playing=False`로 과거 소리가 재생되지 않는 것을 확인했다. 이후 실제 두 피어 연결에서 Client의 열림음 시작과 닫힘음 재생을 로그로 확인했고, 닫힘음의 문 각도는 매번 닫힌 각도와 **0°**였다. 두 부스 모두에서 재생됐으며 Effects 설정 0.8에서 AudioSource 음량 **0.6(0.75×0.8)**을 확인했다. Client 로그에 예외 없음, Host 현재 콘솔 오류·경고 0개.
- Unity 컴파일과 변경 C# lint 오류 0개. Windows 개발 빌드 **Succeeded, 38.379초, 오류 0개·경고 491개**. 기존 패키지·서비스·셰이더 등의 빌드 경고를 포함하며 이번 문 효과음 작업에서 해결한 것은 아니다. Client 재생 시점 확인용 임시 관찰 코드는 검증 빌드에만 포함하고 프로젝트에서 제거했다.
