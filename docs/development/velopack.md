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
4. 서버에 올린다(`~/.ssh/config`의 `ec2`). `downloads/`는 root 소유라 홈에 다 올린 뒤 `mv`로 바꾼다. `cp`로 덮어쓰면 받는 중인 사람이 잘린 Setup.exe를 받아 "Zip error: Could not find EOCD"가 난다. `mv`는 이름만 바꿔서, 받는 중인 사람은 끝까지 이전 파일을 받는다. 목록(`releases.win.json`)은 패키지가 다 옮겨진 뒤 마지막에 바꾼다.

   ```sh
   scp Releases/* ec2:~/velopack-upload/
   ssh ec2 'cd ~/velopack-upload && D=/home/ubuntu/game-server/downloads && sudo chown root:root * &&
     for f in *.nupkg *.exe *.zip RELEASES assets.win.json releases.win.json; do sudo mv -f "$f" "$D/$f"; done && rmdir ~/velopack-upload'
   ```
5. `https://k15e107.p.ssafy.io/downloads/releases.win.json`이 새 버전을 보여 주는지 확인한다.

버전은 `master` 태그(`V1.0.1`)와 겹치지 않게 `develop` 빌드는 프리릴리스(`1.0.2-beta.1`, `-beta.2` …)를 쓴다. 코드 서명은 하지 않아 설치할 때 Windows SmartScreen 경고가 뜬다(추가 정보 → 실행).

| 버전 | 기준 커밋 | 올린 날 |
| --- | --- | --- |
| 1.0.2-beta.1 | `develop` 7d44a704(베타 서버 확인 S15P31E107-392 포함) | 2026-10-30 |
| 1.0.2-beta.2 | S15P31E107-394 브랜치(GAME START 주소 등록·자동 업데이트) | 2026-10-30 |
| 1.0.2-beta.5 | S15P31E107-395 브랜치(설치 훅 바로 종료). beta.3(종료 코드 -1)·beta.4(ExitProcess 멈춤)는 배포 전 교체. **아직 업로드 전**, 설치 훅 확인 필요 | 2026-10-30 |

## master 자동 배포 (game-release)

`develop → master` 머지마다 CI `game-release`가 위 수동 절차를 대신한다. 웹(프런트·백엔드)은 `develop`에서만 배포한다.

1. EC2 러너(`backend-linux`)가 GameCI 이미지 `unityci/editor:ubuntu-6000.3.26f1-windows-mono-3.2.2`로 그 master 커밋을 받는다(LFS 포함). 작업 폴더와 `Library`는 다음 배포에서 재사용한다.
2. `tools/ci/game-release/next-version.sh`가 서버 `releases.win.json`에서 버전을 정한다. 최신이 베타(`1.0.2-beta.5`)면 `1.0.2`, 정식이면 patch +1. minor·major를 올릴 때는 파이프라인 변수 `GAME_VERSION`을 준다.
3. `build-windows.sh`가 `WindowsReleaseBuild.Build`(Windows 64비트, Mono, 빌드 목록의 켜진 씬)로 `Builds/Velopack/PhoneBooth/`에 빌드하고 Burst 디버그 폴더를 지운다.
4. 빌드를 서버 `game-server/.game-build/<파이프라인 ID>`로 넘기고, 다음 작업 `game-release-pack`(.NET SDK 이미지 `mcr.microsoft.com/dotnet/sdk:8.0-noble`)이 `publish-velopack.sh`로 서버의 이전 전체 패키지를 받아 `vpk [win] pack`(packId `PhoneBooth`, 채널 `win`)으로 전체·delta 패키지와 Setup.exe를 만들고, 패키지 → 설치 파일 → `releases.win.json` 순서로 `mv`해 올린다. 사이트 버튼과 설치본 자동 업데이트가 이 목록을 읽는다. 작업을 나눈 이유: Linux vpk는 delta를 시스템 zstd로 만드는데 Unity 이미지(Ubuntu 22.04)의 zstd 1.4.8은 수십 바이트 파일(Addressables `catalog.hash`)에서 "Parameter is out of bound"로 실패한다. Ubuntu 24.04의 1.5.5는 된다(1.0.2-beta.2 → 1.0.2 delta 6.6 MB).

필요한 설정(한 번):

- GitLab **Settings → CI/CD → Variables**에 Unity 라이선스. Personal은 `UNITY_EMAIL`·`UNITY_PASSWORD`(Unity 계정, 2단계 인증 끔). 작업마다 컨테이너에 활성화하고 끝나면 반납한다. 다른 PC에서 만든 `Unity_lic.ulf`(`UNITY_LICENSE`)는 Unity 6이 기기 정보가 달라 거부한다, Pro·Build Server는 `UNITY_SERIAL`·`UNITY_EMAIL`·`UNITY_PASSWORD`. Masked로 등록하고, 첫 확인이 끝나면 Protected로 바꾼다.
- 러너 `config.toml`은 웹 배포와 같은 `/home/ubuntu/game-server` 볼륨을 쓰므로 바꿀 것이 없다.

주의:

- 첫 빌드는 `Library`가 없어 에셋 전체를 임포트하므로 오래 걸린다(제한 3시간). EC2는 4코어·15 GB·스왑 없음이고 DB·백엔드와 같은 서버라, 빌드 중 메모리가 모자라면 서비스 컨테이너가 OOM으로 꺼질 수 있다.
- 작업 브랜치에서 파이프라인을 수동 실행(Build → Pipelines → Run pipeline)하면 `GAME_RELEASE_DRY_RUN=1`로 빌드·패키징까지만 하고 서버에 올리지 않는다.
- Linux에서 만든 Setup.exe는 서명이 없고(기존과 같음) 이전 목록 중 마지막 전체 패키지만 이어서 남긴다. 오래된 `.nupkg`는 서버에 남으므로 디스크가 차면 직접 지운다.
- 수동 베타 업로드도 같은 `win` 채널에 올라가 정식 사용자에게 배포된다. master 배포와 섞지 않는다.
- 되돌리기: 문제 버전보다 큰 버전으로 이전 커밋을 다시 배포한다(`GAME_VERSION`). Velopack은 낮은 버전으로 내려가지 않는다.

## 사이트 다운로드·GAME START·자동 업데이트 (S15P31E107-394)

- **다운로드**: 사이트(`frontend/src/lib/release.ts`)가 `/downloads/releases.win.json`에서 마지막 전체 패키지 버전·크기를 읽어 버튼에 보여 주고 `PhoneBooth-win-Setup.exe`를 내려받게 한다. 목록이 없으면 "준비 중"으로 보인다. 새 버전을 올리면 사이트는 다시 배포하지 않아도 바뀐다.
- **GAME START**: 설치·업데이트 때 `VelopackStartup`이 `HKCU\Software\Classes\phonebooth`에 `"<설치 폴더>\current\S15P31E107.exe" "%1"`을 등록하고, 제거 때 지운다. 사이트 버튼은 `phonebooth://play`를 연다. 프로젝트가 .NET Standard 프로필이라 레지스트리는 `reg.exe`로 쓴다.
- **자동 업데이트(S15P31E107-397)**: 설치본은 켜질 때 `https://k15e107.p.ssafy.io/downloads/`를 확인한다. 새 버전이 있으면 `Bootstrap` 씬이 메뉴로 넘어가기 전에 진행률 화면(IMGUI)을 띄워 받고, `WaitExitThenApplyUpdates` 후 게임을 끄면 Velopack이 적용해 새 버전으로 다시 켠다. 서버 버전과 다른 클라이언트로 방에 들어가지 않게 하려는 것이다. 확인이 10초 안에 안 끝나거나 실패하면 지금 버전으로 켠다. `ApplyUpdatesAndRestart`는 끝에 `Environment.Exit`을 불러 Unity에서 멈추므로 쓰지 않는다. 이 기능 전 버전(1.0.2 이하)은 받아 둔 뒤 다음 실행에 적용하고, 1.0.2-beta.1에는 업데이트 기능이 없어 새로 설치해야 한다.
- **설치 훅 종료(S15P31E107-395)**: 훅 뒤 Velopack은 `Environment.Exit`으로 끝내는데 Unity 플레이어에서는 멈춘다. 그러면 설치기가 30초 기다렸다 강제 종료하고 "설치가 부분적으로 성공했습니다" 창을 띄운 뒤 30초 더 지나 게임을 켰다. 훅마다 일을 마치면 `TerminateProcess(..., 0)`으로 바로 끝낸다. `Process.Kill`은 종료 코드가 -1이라 같은 창이 뜨고, `ExitProcess(0)`은 `Environment.Exit`처럼 멈춰서 쓰지 않는다. 확인은 `--silent` 없이 Setup.exe를 실행해 창이 안 뜨는지로 한다.
- 위 코드는 `UNITY_STANDALONE_WIN && !UNITY_EDITOR` 안이라 에디터 컴파일로는 검사되지 않는다. 고치면 Windows 빌드까지 해서 확인한다.

## 하나만 실행 (S15P31E107-599)

`SingleInstance`가 `BeforeSplashScreen`에서 이름 있는 뮤텍스를 잡는다. 이미 잡혀 있으면 Windows 오류 알림 창(`MessageBoxW`, 게임 언어 설정을 읽기 전이라 한국어·영어 함께)으로 중복 실행을 알리고, 확인을 누르면 같은 이름 프로세스의 창을 앞으로 가져온 뒤(최소화돼 있으면 복원) `TerminateProcess(..., 0)`으로 끝난다. 설치·업데이트·제거 훅은 그보다 앞선 `VelopackStartup`에서 프로세스를 끝내므로 영향이 없다. 업데이트 적용 뒤 재시작은 이전 게임이 꺼진 뒤라 막히지 않는다. 개발 빌드는 검사하지 않는다. 이 코드도 `UNITY_STANDALONE_WIN && !UNITY_EDITOR` 안이라 에디터 컴파일로는 검사되지 않는다.

## 게임 아이콘 갱신 (S15P31E107-452)

`VelopackStartup`의 `OnFirstRun`·`OnRestarted`에서 `SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW | SHCNF_FLUSHNOWAIT, ...)`로 현재 실행 파일과 사용자 바탕화면·시작 메뉴의 기본 `PHONE BOOTH.lnk` 변경을 알린다. Windows의 알려진 폴더 경로를 사용하므로 바탕화면 위치 변경을 따른다. 없는 바로가기는 만들지 않으며, 알림 실패는 로그만 남기고 게임을 시작한다.

Velopack 1.2.161은 업데이트 완료 fast callback **뒤에** 바로가기를 저장한다. 따라서 알림은 그 callback에서 보내지 않고, 저장을 마친 뒤 새 게임 프로세스가 시작되는 callback에서 보낸다. 설치·업데이트 훅의 기존 `TerminateProcess(..., 0)` 처리는 유지한다. 아이콘 캐시 파일 삭제, Explorer 재시작, 관리자 권한, 백신 설정 변경은 사용하지 않는다.

검증 시 이전 버전에서 새 버전으로 업데이트한 뒤 바탕화면·시작 메뉴 표시, 게임 정상 시작, 플레이어 로그의 `Windows 게임 아이콘 갱신 알림`을 함께 확인한다. 새 설치도 확인한다. 이 알림은 Windows에 갱신을 요청하는 것이며, 사용자 지정 바로가기·작업 표시줄 고정 캐시나 V3/SmartScreen 신뢰도 경고 해소를 보장하지 않는다.

근거: [Velopack 1.2.161 업데이트 순서](https://github.com/velopack/velopack/blob/1.2.161/src/bins/src/commands/apply_windows_impl.rs), [Microsoft SHChangeNotify](https://learn.microsoft.com/en-us/windows/win32/api/shlobj_core/nf-shlobj_core-shchangenotify).

## 다음 단계

1. 코드 서명 인증서를 붙여 설치할 때 SmartScreen 경고를 없앤다.
