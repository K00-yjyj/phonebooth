#!/usr/bin/env bash
# 서버 릴리스 목록(releases.win.json)을 읽어 이번 master 배포 버전을 출력한다.
# - CI 변수 GAME_VERSION이 있으면 그 값을 쓴다(minor·major 올릴 때).
# - 가장 높은 X.Y.Z가 베타(1.0.2-beta.5)만 있으면 정식 X.Y.Z, 이미 정식이 있으면 patch를 올린다.
# Velopack은 이전보다 큰 버전만 업데이트로 받으므로 낮은 값을 직접 넣지 않는다.
set -euo pipefail

feed="${1:?releases.win.json 경로가 필요합니다}"

if [ -n "${GAME_VERSION:-}" ]; then
  echo "$GAME_VERSION"
  exit 0
fi

versions=$(grep -o '"Version":"[^"]*"' "$feed" | cut -d'"' -f4 | sort -u)
if [ -z "$versions" ]; then
  echo "릴리스 목록에 버전이 없습니다. GAME_VERSION 변수로 첫 버전을 지정하세요." >&2
  exit 1
fi

base=$(echo "$versions" | sed 's/-.*//' | sort -V | tail -1)
if echo "$versions" | grep -qx "$base"; then
  IFS=. read -r major minor patch <<<"$base"
  echo "$major.$minor.$((patch + 1))"
else
  echo "$base"
fi
