# Git LFS와 외부 에셋

이미지·모델·음원 같은 대용량 바이너리는 Git LFS로 관리한다.
Git에는 작은 포인터 파일만 커밋되고, 실제 파일은 GitLab의 LFS 저장소에 올라간다.
그래서 수정 이력이 쌓여도 저장소와 clone 용량이 커지지 않는다.

## 왜 필요한가

- 일반 Git은 파일을 수정할 때마다 전체 복사본을 이력에 남긴다. 50MB 텍스처를 세 번 고치면 150MB가 남는다.
- 일반 Git에 한 번 들어간 대용량 파일은 삭제해도 이력에 남는다. 지우려면 강제 푸시가 필요하고, 이는 팀 규칙상 금지다.
- LFS는 같은 파일의 동시 수정 충돌을 해결하지 않는다. 같은 에셋·씬·프리팹은 동시에 편집하지 않는다.

## LFS 대상

최상위 `.gitattributes`에 등록된 확장자가 커밋 시 자동으로 LFS로 저장된다.

```text
이미지  png jpg jpeg tga tif tiff psd psb exr hdr
모델    fbx obj blend dae 3ds
오디오  wav mp3 ogg aif aiff flac
영상    mp4 mov
폰트    ttf otf
```

`.meta`, `.prefab`, `.unity`, `.mat`, `.asset` 같은 Unity 텍스트 파일은 LFS 대상이 아니다.
새 확장자를 추가할 때는 **해당 파일을 처음 커밋하기 전에** `.gitattributes`부터 수정한다.
이미 일반 Git으로 커밋된 파일은 규칙을 추가해도 자동으로 옮겨지지 않는다.

확장자 일치는 Windows에서 대소문자를 구분하지 않지만 macOS·Linux에서는 구분한다.
`.PNG`처럼 대문자 확장자 파일이 있으면 아래 확인 방법으로 LFS 적용 여부를 점검한다.
대문자 확장자는 `.gitattributes`에 따로 적는다(현재 `*.FBX`, `*.WAV`). 빠지면 Linux CI 빌드(`game-release`)가 포인터 파일로 빌드해 모델이 사라진다(1.0.3 바닥·벽, S15P31E107-398). 점검: `git lfs ls-files -n | git -c core.ignorecase=false check-attr --stdin filter | grep -v 'filter: lfs'`가 비어 있어야 한다.

## 팀원 최초 설치

PC당 한 번, Git Bash에서 실행한다. 실행 위치는 상관없다.

```sh
git lfs install --skip-repo
```

`--skip-repo`는 PC의 Git 설정에만 LFS를 등록하고 저장소의 훅은 건드리지 않는다.

> **주의.** 이 저장소는 `core.hooksPath`로 `tools/git-hooks`의 lint 훅을 쓴다.
> 저장소 안에서 `git lfs install`만 실행하면 `Hook already exists: pre-push` 오류가 난다.
> 이때 안내되는 `git lfs update --force`는 **lint 훅을 덮어쓰므로 실행하지 않는다.**
> LFS 업로드는 `tools/git-hooks/pre-push`가 이미 처리한다.

lint 훅 설치(`docs/development/code-quality.md`)가 아직이면 함께 실행한다.
훅이 등록되지 않으면 push 시 LFS 파일이 서버에 업로드되지 않는다.

```sh
dotnet run --project tools/unity-lint/UnityLint.csproj -- install
git config --get core.hooksPath   # tools/git-hooks 가 출력되면 정상
```

LFS 설치 전에 pull해서 에셋이 깨져 보이면 저장소 최상위에서 실행한다.

```sh
git lfs pull
```

## 외부 에셋 추가 절차

1. 추가 전에 팀에 에셋 이름과 대략적인 용량을 공유한다.
2. Package Manager의 Import 창에서 **필요한 폴더만 체크**해 가져온다. 데모 씬·샘플은 필요할 때만 넣는다.
3. 위치는 `Assets/ThirdParty/` 아래로 둔다. 제공자가 경로를 고정한 에셋은 그 경로를 유지한다.
4. 커밋 전 LFS 적용 여부와 용량을 확인한다.

   ```sh
   git add Assets/ThirdParty/에셋폴더
   git lfs status        # 대용량 파일이 "LFS:"로 표시되는지 확인
   git diff --cached --stat
   ```

   `Git:`으로 표시되는 대용량 파일이 있으면 커밋하지 말고 `.gitattributes`에 확장자를 추가한다.

5. 에셋 추가만 담은 커밋으로 올린다. 코드·씬 변경과 섞지 않는다.
6. push 후 `git lfs ls-files`로 LFS 파일 목록을 확인할 수 있다.

## 용량 확인

GitLab 프로젝트의 **Settings → Usage Quotas**에서 Repository·LFS 사용량을 본다.
SSAFY GitLab의 LFS 최대 한도는 일반 사용자 화면에 표시되지 않는다.
대형 에셋 팩은 한도에 걸려 push가 막힐 수 있으므로 필요한 파일만 올리고, 필요하면 운영진에 한도를 문의한다.
