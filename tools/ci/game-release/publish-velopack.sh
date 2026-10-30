#!/usr/bin/env bash
# 빌드 결과를 기존 Velopack 구성(packId PhoneBooth, 채널 win)으로 패키징해 서버 downloads/ 에 올린다.
# Linux 러너에서 Windows 패키지를 만들려고 vpk [win] 지시자를 쓴다. 코드 서명은 하지 않는다(기존과 같음).
# DOWNLOADS_DIR은 러너 config.toml이 작업 컨테이너에 넘기는 서버 폴더다.
set -euo pipefail

: "${RELEASE_VERSION:?RELEASE_VERSION이 필요합니다}"
: "${DOWNLOADS_DIR:?DOWNLOADS_DIR이 필요합니다}"
vpk_version=1.2.161   # Assets/_Project/Plugins/Velopack/Velopack.dll 과 맞춘다
releases=Builds/Velopack/Releases

# .NET SDK와 vpk는 작업 폴더에 한 번 설치하고 다음 배포에서 재사용한다(GIT_CLEAN_FLAGS가 남겨 둔다).
export DOTNET_ROOT="$CI_PROJECT_DIR/.dotnet"
export PATH="$DOTNET_ROOT:$DOTNET_ROOT/tools:$PATH"
# ICU가 없는 이미지에서도 vpk가 뜨게 한다.
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
if ! command -v dotnet >/dev/null; then
  curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
  bash /tmp/dotnet-install.sh --channel 8.0 --install-dir "$DOTNET_ROOT"
fi
if [ "$(vpk --help 2>/dev/null | grep -o 'Velopack CLI [0-9.]*' || true)" != "Velopack CLI $vpk_version" ]; then
  dotnet tool uninstall --tool-path "$DOTNET_ROOT/tools" vpk >/dev/null 2>&1 || true
  dotnet tool install --tool-path "$DOTNET_ROOT/tools" vpk --version "$vpk_version"
fi

# 이전 목록을 받아 와야 이력이 이어지는 releases.win.json이 만들어진다.
# 차이 패키지(delta)는 만들지 않는다. Linux vpk는 시스템 zstd로 만드는데 이미지(Ubuntu 22.04)의 zstd 1.4.8은
# 수십 바이트 파일(Addressables catalog.hash)에서 "Parameter is out of bound"로 실패한다(1.5.5는 성공).
# 그래서 업데이트도 전체 패키지를 받는다.
rm -rf "$releases"
mkdir -p "$releases"
# download는 [win]이 있어도 Linux에서 linux 채널을 찾으므로 채널을 직접 준다. 못 찾으면 경고만 내고 성공한다.
vpk "[win]" download local --channel win --path "$DOWNLOADS_DIR" --outputDir "$releases"
vpk "[win]" pack --channel win --runtime win-x64 --delta none --packId PhoneBooth --packVersion "$RELEASE_VERSION" \
  --packTitle "PHONE BOOTH" --packAuthors S15P31E107 --packDir Builds/Velopack/PhoneBooth \
  --mainExe S15P31E107.exe --outputDir "$releases"
test -f "$releases/PhoneBooth-$RELEASE_VERSION-full.nupkg" || { echo "새 전체 패키지가 없습니다."; exit 1; }
grep -q "\"Version\":\"$RELEASE_VERSION\"" "$releases/releases.win.json" || { echo "목록에 새 버전이 없습니다."; exit 1; }
# 이전 목록을 못 읽으면 새 목록이 이번 버전 하나만 남겨 이력과 차이 패키지가 사라진다.
previous=$(grep -o '"FileName":"[^"]*-full.nupkg"' "$DOWNLOADS_DIR/releases.win.json" | head -1 || true)
if [ -n "$previous" ] && ! grep -q "$previous" "$releases/releases.win.json"; then
  echo "새 목록에 이전 릴리스($previous)가 없습니다. download 단계를 확인하세요."; exit 1
fi

if [ "${GAME_RELEASE_DRY_RUN:-}" = "1" ]; then
  echo "시험 실행: 서버에 올리지 않습니다. 결과물:"; ls -l "$releases"
  exit 0
fi

# 같은 폴더 안에서 mv로 바꾼다. cp로 덮으면 받는 중인 사람이 잘린 Setup.exe를 받는다.
# 패키지를 먼저 옮기고 목록(releases.win.json)은 마지막에 바꿔야 업데이트가 없는 파일을 찾지 않는다.
stage="$DOWNLOADS_DIR/.ci-upload-$CI_PIPELINE_ID"
trap 'rm -rf "$stage"' EXIT
mkdir -p "$stage"
# 이미 서버에 있는 패키지(download로 받아 온 이전 버전)는 다시 올리지 않는다.
for file in "$releases"/*.nupkg; do
  name=$(basename "$file")
  if [ ! -e "$DOWNLOADS_DIR/$name" ]; then cp "$file" "$stage/$name"; fi
done
for name in PhoneBooth-win-Setup.exe PhoneBooth-win-Portable.zip RELEASES assets.win.json releases.win.json; do
  if [ -f "$releases/$name" ]; then cp "$releases/$name" "$stage/$name"; fi
done
for name in $(cd "$stage" && ls -- *.nupkg 2>/dev/null) PhoneBooth-win-Setup.exe PhoneBooth-win-Portable.zip \
  RELEASES assets.win.json releases.win.json; do
  if [ -f "$stage/$name" ]; then mv -f "$stage/$name" "$DOWNLOADS_DIR/$name"; fi
done

echo "배포 완료: PhoneBooth $RELEASE_VERSION → $DOWNLOADS_DIR"
ls -l "$DOWNLOADS_DIR"
