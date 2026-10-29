# Device feedback audio

S15P31E107-350에서 직접 합성한 mono 44.1 kHz / 16-bit PCM WAV. 외부 녹음·음원·생성형 서비스의 음성을 사용하지 않았다.

- SharpWarning.wav: 1.9 kHz 0.31초 → 0.19초 쉼 → 1.9 kHz 0.31초 → 0.19초 쉼 → 2.7 kHz 0.18초. 고조파와 짧은 공격음을 포함하며 peak 0.84, 클리핑 없음. 사이렌 스윕이 아니다.
- MechanicalClick.wav: 짧은 감쇠 잡음과 780/320 Hz 공명으로 만든 두 번의 기계 체결음.
- PressureRelease.wav: 0.9초의 감쇠 잡음으로 만든 잔압 배출음.

SwitchboardPanel은 경고음을 재생하면서 서버에서 NoiseType.Alarm을 한 번 발생시킨다. RestartDeviceMotion은 준비 상태의 변화 때만 조작음을 재생하며 최초 동기화 시에는 재생하지 않는다. Effects 음량 설정과 3D 감쇠는 프리팹의 AudioSource/AudioVolumeBinding을 따른다.
