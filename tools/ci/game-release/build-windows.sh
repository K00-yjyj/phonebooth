#!/usr/bin/env bash
# GameCI 이미지(unityci/editor:*-windows-mono-*) 안에서 Unity 라이선스를 활성화하고
# Windows 64비트 Mono 빌드를 Builds/Velopack/PhoneBooth/ 에 만든다.
# 라이선스는 CI 변수로 받는다: Pro·Build Server면 UNITY_SERIAL·UNITY_EMAIL·UNITY_PASSWORD,
# Personal이면 UNITY_EMAIL·UNITY_PASSWORD. UNITY_LICENSE(Unity_lic.ulf 내용)도 받지만
# Unity 6은 다른 기기에서 만든 ulf를 기기 정보가 달라 거부한다.
set -euo pipefail

: "${RELEASE_VERSION:?RELEASE_VERSION이 필요합니다}"
build_dir=Builds/Velopack/PhoneBooth

# LFS 본문 대신 포인터 파일이 체크아웃되면 Unity는 오류 없이 빈 모델·텍스처·음원으로 빌드한다(1.0.3에서 .FBX
# 바닥·벽이 사라졌다). .gitattributes가 바뀌어도 이미 받은 포인터 파일은 다시 받지 않으므로 직접 채우고 전부 검사한다.
git lfs pull
pointers=$(git lfs ls-files -n | while IFS= read -r file; do
  if head -c 40 "$file" | grep -q '^version https://git-lfs'; then echo "$file"; fi
done)
if [ -n "$pointers" ]; then
  echo "LFS 본문을 받지 못했습니다(포인터 파일 $(echo "$pointers" | wc -l)개):"; echo "$pointers" | head -5; exit 1
fi

return_license() {
  unity-editor -batchmode -nographics -quit -logFile - -returnlicense \
    -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" || true
}

# Personal을 계정으로 활성화하고 끝나면 반납한다. 컨테이너마다 새 기기로 잡혀 반납하지 않으면 활성화 수가 찬다.
licensing_client=/opt/unity/Editor/Data/Resources/Licensing/Client/Unity.Licensing.Client
deactivate_personal() {
  "$licensing_client" --deactivate-all --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" || true
}

if [ -n "${UNITY_SERIAL:-}" ]; then
  unity-editor -batchmode -nographics -quit -logFile - \
    -serial "$UNITY_SERIAL" -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD"
  trap return_license EXIT
elif [ -n "${UNITY_EMAIL:-}" ] && [ -n "${UNITY_PASSWORD:-}" ]; then
  # Unity 6은 다른 기기에서 만든 ulf를 기기 정보가 달라 거부한다. 계정 로그인으로 이 컨테이너에 활성화한다.
  trap deactivate_personal EXIT
  status=0
  "$licensing_client" --activate-all --include-personal --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" \
    || status=$?
  # batchmode 빌드에는 headless 권한이 필요하다. 없으면 Unity가 원인 없이 "라이선스 없음"만 남기므로 여기서 멈춘다.
  if ! "$licensing_client" --showEntitlements 2>&1 | grep -q 'com.unity.editor.headless'; then
    echo "Unity 계정 활성화 실패(종료 코드 $status). 받은 권한 목록:"
    "$licensing_client" --showEntitlements 2>&1 | tail -n 20 || true
    echo "라이선스 클라이언트 로그:"
    tail -n 40 "$HOME/.config/unity3d/Unity/Unity.Licensing.Client.log" 2>/dev/null \
      | grep -v -i -E 'password|token' || true
    exit 1
  fi
elif [ -n "${UNITY_LICENSE:-}" ]; then
  # GitLab Masked 변수는 한 줄만 받으므로 ulf(XML)를 Base64로 넣는다. 원문 XML도 받는다.
  mkdir -p "$HOME/.local/share/unity3d/Unity"
  ulf="$HOME/.local/share/unity3d/Unity/Unity_lic.ulf"
  case "$UNITY_LICENSE" in
    "<"*) printf '%s' "$UNITY_LICENSE" > "$ulf" ;;
    *) printf '%s' "$UNITY_LICENSE" | base64 -d > "$ulf" ;;
  esac
else
  echo "Unity 라이선스 변수(UNITY_EMAIL·UNITY_PASSWORD, UNITY_SERIAL 또는 UNITY_LICENSE)가 없습니다. GitLab Settings → CI/CD → Variables에 등록하세요."
  exit 1
fi

rm -rf "$build_dir"
# 첫 빌드는 에셋 가져오기 로그만 수 MB라 GitLab 작업 로그 한도를 넘겨 끝부분(실패 원인)이 잘린다.
# 전체 로그는 파일(작업 아티팩트)로 남기고 화면에는 오류와 끝부분만 보인다.
unity_log=Builds/unity-build.log
mkdir -p Builds
status=0
unity-editor -batchmode -nographics -logFile "$unity_log" \
  -projectPath "$CI_PROJECT_DIR" -buildTarget Win64 \
  -executeMethod WindowsReleaseBuild.Build -releaseVersion "$RELEASE_VERSION" || status=$?
grep -E 'error CS|Exception|\[WindowsReleaseBuild\]|Error building|Build Finished' "$unity_log" | head -n 60 || true
if [ "$status" -ne 0 ]; then
  echo "Unity 빌드 실패(종료 코드 $status). 로그 끝부분:"
  tail -n 80 "$unity_log"
  exit "$status"
fi

test -f "$build_dir/S15P31E107.exe" || { echo "빌드 결과 exe가 없습니다."; exit 1; }
# 배포 금지 디버그 정보. 패키지에 들어가지 않게 지운다.
rm -rf "$build_dir"/*_BurstDebugInformation_DoNotShip
du -sh "$build_dir"
