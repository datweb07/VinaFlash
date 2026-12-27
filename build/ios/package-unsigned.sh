#!/bin/bash
# Gói app iOS chưa ký thành .ipa để người dùng tự ký bằng AltStore, SideStore hoặc Sideloadly. Chạy sau khi đã dựng app:
#   dotnet build src/VinaFlash.Mobile/VinaFlash.Mobile.csproj -c Release -p:MobileTargetFramework=net10.0-ios \
#     -f net10.0-ios -r ios-arm64 -p:EnableCodeSigning=false -p:BuildIpa=false
#   bash build/ios/package-unsigned.sh 1.3.0 dist/release
set -euo pipefail

VERSION="${1:?Thiếu phiên bản, ví dụ 1.3.0}"
OUT="${2:?Thiếu thư mục đầu ra}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
BUILT="$(find "$ROOT/src/VinaFlash.Mobile/bin/Release/net10.0-ios/ios-arm64" -maxdepth 1 -name '*.app' | head -n 1)"
[ -n "$BUILT" ] || { echo "Không thấy .app trong bin/Release/net10.0-ios/ios-arm64. Dựng app trước." >&2; exit 1; }

plist() { /usr/libexec/PlistBuddy -c "Print :$1" "$BUILT/Info.plist"; }
[ "$(plist CFBundleShortVersionString)" = "$VERSION" ] || { echo "App ghi phiên bản $(plist CFBundleShortVersionString), cần $VERSION." >&2; exit 1; }
[ "$(lipo -archs "$BUILT/$(plist CFBundleExecutable)")" = "arm64" ] || { echo "Bản này không phải bản cho iPhone thật." >&2; exit 1; }
[ -f "$BUILT/PrivacyInfo.xcprivacy" ] || { echo "Thiếu PrivacyInfo.xcprivacy trong app." >&2; exit 1; }

mkdir -p "$OUT"
OUT="$(cd "$OUT" && pwd)"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
mkdir "$WORK/Payload"
ditto "$BUILT" "$WORK/Payload/VinaFlash.app"
rm -rf "$WORK/Payload/VinaFlash.app/_CodeSignature" "$WORK/Payload/VinaFlash.app/embedded.mobileprovision"

IPA="$OUT/VinaFlash-ios-unsigned-$VERSION.ipa"
rm -f "$IPA"
(cd "$WORK" && zip -qry "$IPA" Payload)
unzip -tq "$IPA"
shasum -a 256 "$IPA"
