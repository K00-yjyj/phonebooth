#!/usr/bin/env bash
# factory_aec.dll(WebRTC AEC3 래퍼)을 다시 빌드한다. Windows SDK·MSVC 없이 Zig로 빌드한다.
# 필요: Python 3, Git Bash. 결과는 Assets/_Project/Plugins/Windows/x86_64/factory_aec.dll에 덮어쓴다.
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
WORK="${WORK:-$HERE/.build}"
VERSION=2.1
SRC="$WORK/webrtc-audio-processing-$VERSION"
ABSEIL="$SRC/subprojects/abseil-cpp-20240722.0"

python -m pip install --user -q meson ninja ziglang
export PATH="$PATH:$(python -c 'import sysconfig; print(sysconfig.get_path("scripts", "nt_user"))')"

mkdir -p "$WORK"
if [ ! -d "$SRC" ]; then
  curl -sL "https://freedesktop.org/software/pulseaudio/webrtc-audio-processing/webrtc-audio-processing-$VERSION.tar.xz" \
    | tar xJ -C "$WORK"
fi

PY="$(cygpath -m "$(command -v python)")"
cat > "$WORK/zig.ini" <<INI
[binaries]
c = ['$PY', '-m', 'ziglang', 'cc', '-target', 'x86_64-windows-gnu']
cpp = ['$PY', '-m', 'ziglang', 'c++', '-target', 'x86_64-windows-gnu']
ar = ['$PY', '-m', 'ziglang', 'ar']
ranlib = ['$PY', '-m', 'ziglang', 'ranlib']
INI

if [ ! -d "$WORK/build" ]; then
  (cd "$SRC" && python -m mesonbuild.mesonmain setup "$WORK/build" --native-file "$WORK/zig.ini" \
    --buildtype=release -Ddefault_library=static)
fi

# MinGW 헤더에는 windows.globalization.h가 없다. APM이 쓰지 않는 abseil 로컬 시간대 조회만 끈다.
sed -i 's/    (_WIN32_WINNT >= _WIN32_WINNT_WINXP)$/    (_WIN32_WINNT >= _WIN32_WINNT_WINXP) \&\& !defined(__MINGW32__)/' \
  "$ABSEIL/absl/time/internal/cctz/src/time_zone_lookup.cc"
ninja -C "$WORK/build"

python -m ziglang c++ -target x86_64-windows-gnu -shared -O2 -s -std=c++17 \
  -DNDEBUG -DNOMINMAX -DWEBRTC_APM_DEBUG_DUMP=0 -DWEBRTC_WIN -D_WIN32 -D_USE_MATH_DEFINES -D_WINSOCKAPI_ \
  -I"$SRC" -I"$SRC/webrtc" -I"$ABSEIL" "$HERE/factory_aec.cc" \
  -Wl,--start-group "$WORK/build/webrtc/modules/audio_processing/libwebrtc-audio-processing-2.a" \
  "$WORK"/build/subprojects/abseil-cpp-20240722.0/*.a -Wl,--end-group -lwinmm \
  -o "$ROOT/Assets/_Project/Plugins/Windows/x86_64/factory_aec.dll"
# 링커가 함께 만드는 가져오기 라이브러리는 Unity에 필요 없다.
rm -f "$ROOT/Assets/_Project/Plugins/Windows/x86_64/factory_aec.lib"
