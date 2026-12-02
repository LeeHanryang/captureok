#!/bin/bash
# 사용법: build-dmg.sh <CaptureOK.app 경로> <버전> <출력 폴더>
# 유니버설(x86_64 + arm64)인지 확인하고, 안쪽 코드부터 임시(ad-hoc) 서명한 뒤 앱 전체를 서명·검사해 dmg로 묶는다.
# 서명이 깨진 앱은 macOS가 "손상되었기 때문에 열 수 없습니다"만 띄우고 "그래도 열기"를 주지 않으므로 검사가 실패하면 멈춘다.
set -euo pipefail

APP="$1"
VERSION="$2"
OUT="$3"

if [ ! -d "$APP" ]; then
  echo "앱이 없습니다: $APP" >&2
  exit 1
fi

EXE_NAME="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$APP/Contents/Info.plist")"
EXE="$APP/Contents/MacOS/$EXE_NAME"
ARCHS="$(lipo -archs "$EXE")"
echo "실행 파일 구조: $ARCHS"
if [[ "$ARCHS" != *x86_64* || "$ARCHS" != *arm64* ]]; then
  echo "인텔·애플 실리콘 둘 다 들어 있지 않습니다: $ARCHS" >&2
  exit 1
fi

# 안쪽 Mach-O(dylib 등)부터 서명하고 마지막에 앱 묶음 전체를 서명한다.
while IFS= read -r -d '' f; do
  if file -b "$f" | grep -q "Mach-O"; then
    codesign --force --sign - --timestamp=none "$f"
  fi
done < <(find "$APP/Contents" -type f ! -path "$EXE" -print0)
codesign --force --sign - --timestamp=none "$APP"
codesign --verify --deep --strict --verbose=2 "$APP"
codesign -dv "$APP" 2>&1 | grep -E "Identifier|Signature|Format" || true

mkdir -p "$OUT"
STAGE="$(mktemp -d)"
cp -R "$APP" "$STAGE/CaptureOK.app"
ln -s /Applications "$STAGE/Applications"
DMG="$OUT/CaptureOK-$VERSION-mac.dmg"
rm -f "$DMG"
hdiutil create -volname "CaptureOK $VERSION" -srcfolder "$STAGE" -ov -format UDZO "$DMG"
rm -rf "$STAGE"
hdiutil verify "$DMG"
echo "만든 파일: $DMG"
