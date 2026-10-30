# Velopack 설치·자동 업데이트 (S15P31E107-382)

게임을 `Setup.exe`로 설치하고 새 버전을 자동으로 받게 하는 도구다. 이번 단계는 Unity에서 Velopack C# 라이브러리가 동작하는지 검증까지 했다. 패키징·업데이트 확인·배포 서버 연결은 다음 단계다.

## 검증 결과: 가능

| 항목 | 결과 |
| --- | --- |
| 에디터 컴파일 | 오류 0 (코드는 `UNITY_STANDALONE_WIN && !UNITY_EDITOR` 안이라 에디터에서는 빠진다) |
| Windows 64비트 플레이어 스크립트 컴파일 | 67개 어셈블리 성공, `Assembly-CSharp`가 `VelopackApp`을 참조 |
| 개발 빌드 실행(Mono, 배치 모드·일반 창 모드) | 5초 안에 `[Velopack] 시작 처리 완료. 설치 버전: 설치본 아님` 로그, 예외 없음. 창 모드로 40초 동안 응답 유지 |

빌드 폴더에서 바로 켜면 설치본이 아니므로 버전이 비어 있는 것이 정상이다.

## 넣은 것

- `Assets/_Project/Plugins/Velopack/Velopack.dll`: NuGet `Velopack` 1.2.161의 `lib/netstandard2.0` 판(216 KB, MIT). 이유는 같은 폴더 `README.md`.
- `Assets/_Project/Scripts/Core/VelopackStartup.cs`: `SubsystemRegistration` 시점(씬보다 먼저)에 `VelopackApp.Build().Run()`을 부른다. 설치기가 설치·업데이트·제거 때 게임 exe를 특별 인자로 실행하므로 가장 먼저 처리해야 한다. 실패해도 게임은 켜진다.
- 의존성: `Newtonsoft.Json`은 이미 설치된 Unity 패키지(3.2.2), `Microsoft.Win32.Registry` 등은 Unity Mono 내장을 쓴다. NuGet의 `lib/netstandard2.0` 레지스트리 DLL은 Windows에서 동작하지 않는 빈 구현이라 넣지 않는다.
- 패키징 도구는 각자 PC에 설치한다: `dotnet tool install -g vpk --version 1.2.161`(라이브러리와 버전을 맞춘다).

## 주의

- `VelopackStartup`보다 먼저 실행되는 코드를 추가하지 않는다. 설치기 인자를 처리하기 전에 게임이 무거운 초기화를 하면 설치·업데이트가 느려지거나 멈춘다.
- IL2CPP로 바꾸면 다시 검증한다. 이번 결과는 Mono 기준이다.
- 에디터가 스크립트 변경을 다 반영하지 않은 상태에서 빌드하면 미션 프리팹 스크립트가 빠져 실행 직후 `sharedassets0.assets is corrupted`로 꺼질 수 있다. Velopack과 무관하다. Assets 새로고침(Ctrl+R) 후 컴파일이 끝나면 다시 빌드한다.

## 설치본 만들어 서버에 올리기 (S15P31E107-393)

결과물은 EC2 `game-server/downloads/`에 두고 `https://k15e107.p.ssafy.io/downloads/`로 내려받는다.

| 파일 | 용도 |
| --- | --- |
| `PhoneBooth-win-Setup.exe` | 설치기. `%LocalAppData%\PhoneBooth`에 깔고 바로 실행한다 |
| `PhoneBooth-win-Portable.zip` | 설치 없이 풀어서 실행 |
| `PhoneBooth-<버전>-full.nupkg`, `releases.win.json`, `RELEASES`, `assets.win.json` | 업데이트용 패키지와 목록. 다음 버전부터 자동 업데이트가 읽는다 |

1. 최신 `develop`에서 Unity 컴파일이 끝난 뒤 Windows 64비트로 빌드한다. 출력은 Git이 제외하는 `Builds/Velopack/PhoneBooth/S15P31E107.exe`.
2. `S15P31E107_BurstDebugInformation_DoNotShip` 폴더는 빌드 폴더 밖으로 옮긴다(배포 금지 디버그 정보).
3. 패키징한다. `packId`를 바꾸면 기존 설치본이 업데이트를 못 받으므로 `PhoneBooth`로 고정한다. 버전은 이전보다 커야 한다.

   ```sh
   cd Builds/Velopack
   vpk pack --packId PhoneBooth --packVersion <버전> --packTitle "PHONE BOOTH" --packAuthors S15P31E107 \
     --packDir PhoneBooth --mainExe S15P31E107.exe --outputDir Releases
   ```

   다음 버전은 `--outputDir`을 같은 `Releases`로 두면 이전 패키지와 비교한 차이 패키지(delta)도 만든다.
4. 서버에 올린다(`~/.ssh/config`의 `ec2`). `downloads/`는 root 소유라 홈에 올린 뒤 옮긴다.

   ```sh
   scp Releases/* ec2:~/velopack-upload/
   ssh ec2 "sudo cp ~/velopack-upload/* /home/ubuntu/game-server/downloads/ && rm -rf ~/velopack-upload"
   ```
5. `https://k15e107.p.ssafy.io/downloads/releases.win.json`이 새 버전을 보여 주는지 확인한다.

버전은 `master` 태그(`V1.0.1`)와 겹치지 않게 `develop` 빌드는 프리릴리스(`1.0.2-beta.1`, `-beta.2` …)를 쓴다. 코드 서명은 하지 않아 설치할 때 Windows SmartScreen 경고가 뜬다(추가 정보 → 실행).

| 버전 | 기준 커밋 | 올린 날 |
| --- | --- | --- |
| 1.0.2-beta.1 | `develop` 7d44a704(베타 서버 확인 S15P31E107-392 포함) | 2026-10-30 |

## 다음 단계

1. 게임이 켜질 때 `https://k15e107.p.ssafy.io/downloads/`에서 새 버전을 확인하고 받는 코드(`UpdateManager`)를 넣는다. 지금 설치본은 업데이트를 확인하지 않는다.
2. 설치 시 `phonebooth://play` 주소를 Windows에 등록하고 제거 시 해제한다(Velopack 설치·제거 훅). 사이트 GAME START 버튼이 이 주소를 쓴다.
3. 사이트 다운로드 페이지를 `downloads/PhoneBooth-win-Setup.exe`로 연결한다.
