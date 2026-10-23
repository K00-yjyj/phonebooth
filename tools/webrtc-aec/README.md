# factory_aec (WebRTC AEC3 래퍼)

`Assets/_Project/Plugins/Windows/x86_64/factory_aec.dll`의 원본이다. `EchoCanceller`가 P/Invoke로 부른다.

- 원본: [webrtc-audio-processing](https://gitlab.freedesktop.org/pulseaudio/webrtc-audio-processing) 2.1 (WebRTC BSD-3-Clause), abseil-cpp 20240722.0 (Apache-2.0)
- 래퍼: `factory_aec.cc`. 10 ms 모노 float 프레임을 받는 C 함수 4개만 내보낸다.
- 다시 빌드: Git Bash에서 `bash tools/webrtc-aec/build.sh`. Python만 있으면 되고 Windows SDK·MSVC는 필요 없다(Zig 사용).
- Windows x64용만 있다. Mac·Linux에서는 `ProximityVoice`가 울림 제거를 끈다.
