# 교환기 경고음

`SharpWarning.wav`는 1.9 kHz / 1.9 kHz / 2.7 kHz의 분리된 짧은 경고음 3회다. 외부 음원 없이 합성했다.

`SwitchboardPanel`은 오답 경고음을 재생하면서 서버에서 `NoiseType.Alarm`을 한 번 발생시킨다. Effects 음량 설정과 3D 감쇠는 프리팹의 AudioSource/AudioVolumeBinding을 따른다.
