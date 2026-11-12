# 전화부스 문 효과음 (S15P31E107-307, S15P31E107-399)

`TelephoneBoothDoor`의 기존 문 상태 동기화와 공통 상호작용을 사용한다. 열 때는 맨 앞의 기존 열림음에 자연스러운 경첩음이 이어지고, 닫을 때는 경첩음 뒤에 기존 닫힘 충격음이 난다. 닫힘 충격음은 실제 닫힌 각도에 도착한 순간 한 번 재생한다. 개폐 시간은 기존 약 0.909초다.

## 현재 적용 음원 (S15P31E107-399)

- 승인본은 `opening-first-open-close-v13.wav` 미리듣기다. 열림·닫힘 회전 구간과 닫힘 충격음을 분리한 뒤 다시 연결하면 승인본의 PCM과 샘플 단위로 일치한다. 미리듣기의 0.65초 대기와 끝의 0.12초 무음은 게임 에셋에 포함하지 않는다.
- 경첩 원음: CastIronCarousel, [Slow gentle close of squeaky wooden door](https://freesound.org/people/CastIronCarousel/sounds/216877/), **CC0 1.0**. 공개 HQ MP3 SHA-256: `49ee8a68a7df8e7832aedbe43f44b0c1879ac9087fa3894256562001ade5f070`.
- 사용자가 고른 A 시안의 실제 녹음 0.600~1.440초 구간을 사용한다. 850~6700 Hz 대역과 약한 잡음 제거를 적용한 A의 원음에서 연속 구간을 골라 음량 변화만 고르게 맞췄다. 고정 음 합성·반복·속도/음높이 변환은 사용하지 않는다. 40 ms 구간의 음량 차이는 8.29 dB에서 0.90 dB로 줄이고, 믹스에서 경첩 게인은 0.85를 사용한다.
- 열림은 기존 게임 열림 WAV의 0.370~0.470초·0.570~0.680초 구간을 맨 앞 0~0.210초에 연결한다. A 경첩음은 0.210~0.890초에 이어진다. 닫힘 경첩음은 0.050~0.890초에 재생하고 기존 충격음은 문 접촉 때 재생한다.
- 세 에셋은 모두 **48 kHz·16 bit·모노 WAV**, PCM·Decompress On Load·Preload로 가져온다. 클리핑은 0개다.

| 에셋 | 재생 내용 | 길이 | SHA-256 |
| --- | --- | --- | --- |
| `Telephone_BoothDoorOpen.wav` | 맨 앞 기존 열림음 → A 경첩음 | 43,636샘플, 0.909083초 | `c4c66819cdab809d19f9f9a6320438553db4d6c85bca395257549920bf2192db` |
| `Telephone_BoothDoorHinge.wav` | 닫는 동안의 A 경첩음 | 43,636샘플, 0.909083초 | `81dbe5486ca0784d248607045fe23e178d3e957df56393a8dc629c82e1d114df` |
| `Telephone_BoothDoorClose.wav` | 기존 닫힘 충격음 | 16,911샘플, 0.352313초 | `e95bdb028a3d6a512669d588decc4b80f5ed7f39d0b5b7aca55887923c663df4` |

- 기존 열림 GUID `88c8eb00fd495f74da48acc3f2047ccb`와 닫힘 GUID `1dd7a76bb7f9e754bafc18323e659458`를 유지한다. 새 닫힘 경첩 GUID는 `2edc4f2f2aed2d24ebad7aee323d68bb`이며 프리팹의 `_closingHingeClip`에 연결한다.
- 작업 브랜치는 `fix/S15P31E107-399-sharp-phone-hinge`이며, MR 준비 시 최신 `develop`의 `87267c48`을 반영했다. 원본·가공 도구·검사·미리듣기는 저장소 밖 `FPJT/outputs/booth-hinge/`에 둔다.

## 최초 적용 음원과 가공 (S15P31E107-307)

- 원본: SoundReality, [Open and Closed Door](https://pixabay.com/sound-effects/film-special-effects-open-and-closed-door-156814/). 사용자가 제공한 `soundreality-open-and-closed-door-156814.mp3`에서 가공했다.
- 라이선스: [Pixabay Content License](https://pixabay.com/service/license-summary/). 프로젝트의 문 동작에 통합한 편집본을 사용한다. 원본 다운로드 파일과 가공 도구는 저장소에 포함하지 않는다.
- 원본 SHA-256: `9d3e8b2eea701aae7faf8c3449df4f82862e995b64b67cb28b6c666fa8b2fc91`.
- 열기 `Telephone_BoothDoorOpen.wav`: 원본 0.530~1.035초. 앞쪽 손잡이 충격을 제외하고 경첩 구간을 0.60배 속도로 늘렸다. 150 Hz 이하·6.5 kHz 이상을 줄이고 약한 잡음 제거, 앞 8 ms·뒤 약 70 ms 페이드를 적용했다. 최종 **0.818초**, 최대 음량 **-8 dBFS**.
- 닫기 `Telephone_BoothDoorClose.wav`: 원본 3.795~4.220초. 닫힘 충격음을 1.25배 속도로 줄였다. 125 Hz 이하·7 kHz 이상과 약한 잡음을 줄이고 앞 2 ms·뒤 약 90 ms 페이드를 적용했다. 최종 **0.352초**, 최대 음량 **-4.5 dBFS**.
- 두 파일은 48 kHz·16 bit·모노 WAV이며 `Audio/SFX/Telephone/`에 저장한다. Git LFS 대상이다. Unity는 PCM·Decompress On Load·Preload로 가져온다.

## 연결과 타이밍

- 프리팹: `Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab`.
- `Visual/DoorPivot/DoorAudio`는 문 가운데에 붙고, 3D 로그 거리 감쇠(0.8 m부터), 기본 음량 0.75, Doppler 0, Loop/Play On Awake 꺼짐을 사용한다. `AudioVolumeBinding`의 Effects 설정을 따른다.
- 열림·경첩·닫힘 충격음은 활성 AudioListener가 부스와 같은 층에 있고 문 소리 위치에서 `Max Distance`(9 m) 이내일 때 들린다. 부스의 기존 층 판정을 쓰며 재생 시작 전과 재생 중에 청취 조건을 갱신한다.
- 문은 기존 100° 회전을 초당 110°로 움직인다(약 0.909초). 열기 시작에는 `_openClip`, 닫기 시작에는 `_closingHingeClip`을 재생한다. 닫힌 각도와 오차 0.1° 미만이면 움직임 경첩음을 멈추고 `_closeClip`을 `PlayOneShot`으로 한 번 재생한다. 일부만 열었다 닫아도 경첩음이 닫힌 뒤에 남지 않는다. 열림 각도에서도 남은 재생을 멈춘다.
- 방향 반전 시 기존 재생을 멈추고 새 방향의 클립을 시작한다. 닫는 중 다시 열면 대기 중인 닫힘 충격음을 취소한다. 빠른 반전에서도 열림의 앞쪽 기계음이 닫힘 구간에 섞이지 않는다.
- 각 피어는 기존 `_open` NetworkVariable의 변경을 받아 자기 화면의 문 애니메이션과 소리를 실행한다. 효과음용 별도 RPC는 추가하지 않는다.
- 늦게 접속한 클라이언트는 현재 문 각도만 적용하고 이전 개폐 소리를 재생하지 않는다. 네트워크 디스폰 때 상태 구독과 소리를 정리한다.

## 청취 범위 검증 (S15P31E107-574)

- Unity 6000.3.26f1에서 `PhoneBoothTest` 검증용 사본을 Windows 개발 빌드로 실행했다. 호스트와 별도 클라이언트를 로컬로 연결한 뒤 호스트가 문을 개폐하고 클라이언트의 AudioListener 출력 샘플을 측정했다.
- 같은 층 2m와 8.9m에서 열림음·경첩음·닫힘 충격음이 모두 출력됐다. 같은 층 9.1m와 인접 층 8.12m에서는 세 소리 모두 출력이 0이었다.

## 승인한 v13 적용 검증 (S15P31E107-399, 2026-11-02)

- 승인 미리듣기와 세 게임 클립을 재구성한 PCM이 정확히 일치한다. WAV 형식·클리핑 0개·기존 닫힘음 SHA-256을 확인했다.
- Unity 에셋·프리팹 22개 조건 통과. 기존 열림/닫힘 GUID, 새 경첩 연결, 세 클립 길이·가져오기 데이터, 초당 110° 회전, 3D·Effects 연결·거리·음량과 괴물 문 열기 API를 확인했다. Unity로 가져온 세 클립과 WAV의 최대 샘플 차이는 0이다.
- Unity 컴파일 오류 0개, 변경 C# 1개 lint 오류 0개.
- 최신 `develop` 반영 후 `LocalGameplay` 배치 Host에서 556프레임 동안 25개 조건 통과. 스폰된 부스 9개의 경첩 참조를 확인했고, 열림 약 0.917초·닫힘 약 0.916초에 도착했다. 열림에는 v13 전체 클립, 닫는 중에는 전용 경첩 클립이 재생되며, 닫힌 각도에서 경첩을 멈추고 기존 충격음이 한 번 이어졌다.
- 닫는 중 다시 여는 빠른 반전에서 이전 재생·대기 충격음을 취소했다. 일부만 연 뒤 닫는 경우 약 0.200초 만에 닫힌 각도에 도착했고, 그 순간 움직임 경첩이 멈추며 기존 충격음만 이어지는 것을 확인했다. 종료 후 반복 재생은 없었다.
- 최신 `develop` 반영 전 GUI Host에서는 안내 대상과 실행 대상이 문으로 일치하고, 공개 `TryInteract` 경로로 열기·닫기가 가능한 3개 조건을 확인했다. 최종 배치 Host는 커서 잠금을 지원하지 않아 해당 입력 경로를 재검증하지 못했다. 공통 입력·안내 코드는 이번 변경에 포함하지 않는다.
- 검증은 별도 `booth-hinge-399` 프로젝트에서 실행했다. 물리 키보드·별도 Client·추가 Windows 빌드는 이번 검증에 포함하지 않았다.

## 최초 적용 검증 (S15P31E107-307)

- Host Play: **31개 조건 통과**, **305프레임** 진행. 공통 상호작용으로 열림음 시작·샘플 진행, 닫는 중 무음, 닫힌 각도 접촉 후 닫힘음, 반복 없음, 방향 반전 시 닫힘음 취소, Effects 음량·3D·거리 감쇠 설정을 확인했다. 닫힘음 시작은 조작 후 **0.919초**였다.
- 별도 Windows Client: Host가 연 문에 늦게 접속해 `open=True, playing=False`로 과거 소리가 재생되지 않는 것을 확인했다. 이후 실제 두 피어 연결에서 Client의 열림음 시작과 닫힘음 재생을 로그로 확인했고, 닫힘음의 문 각도는 매번 닫힌 각도와 **0°**였다. 두 부스 모두에서 재생됐으며 Effects 설정 0.8에서 AudioSource 음량 **0.6(0.75×0.8)**을 확인했다. Client 로그에 예외 없음, Host 현재 콘솔 오류·경고 0개.
- Unity 컴파일과 변경 C# lint 오류 0개. Windows 개발 빌드 **Succeeded, 38.379초, 오류 0개·경고 491개**. 기존 패키지·서비스·셰이더 등의 빌드 경고를 포함하며 이번 문 효과음 작업에서 해결한 것은 아니다. Client 재생 시점 확인용 임시 관찰 코드는 검증 빌드에만 포함하고 프로젝트에서 제거했다.
