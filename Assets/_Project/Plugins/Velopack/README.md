# Velopack

게임 설치·자동 업데이트 라이브러리. `VelopackStartup`이 게임 시작 때 부른다.

- 파일: NuGet `Velopack` 1.2.161의 `lib/netstandard2.0/Velopack.dll` (MIT)
- 필요한 `Newtonsoft.Json`은 Unity 패키지 `com.unity.nuget.newtonsoft-json`(다른 패키지 의존성으로 이미 설치)을 쓴다. 따로 넣지 않는다.
- `Microsoft.Win32.Registry`·`System.Security.AccessControl`·`System.Security.Principal.Windows`는 Unity Mono에 들어 있어 넣지 않는다. NuGet의 `lib/netstandard2.0` 판은 Windows에서 동작하지 않는 빈 구현이라 넣으면 안 된다.
- 버전을 올릴 때는 이 DLL만 교체하고 위 버전을 고친다.
