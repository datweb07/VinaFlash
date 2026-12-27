#!/bin/bash
# Ký VinaFlash.app rồi đóng thành .dmg. Chạy trên máy Mac, sau khi đã dựng app:
#   dotnet build src/VinaFlash.Mobile/VinaFlash.Mobile.csproj -c Release -p:MobileTargetFramework=net10.0-maccatalyst \
#     -f net10.0-maccatalyst -p:VfUniversal=true -p:EnableCodeSigning=false
#   bash build/macos/package.sh 1.3.0 dist/release
#
# Không có gì thêm: ký tạm (ad-hoc), người dùng phải bấm Open Anyway ở lần mở đầu.
# Có MAC_SIGN_IDENTITY ("Developer ID Application: ..."): ký thật. Có thêm APPLE_API_KEY_PATH, APPLE_API_KEY_ID,
# APPLE_API_ISSUER_ID: gửi Apple xác nhận (notarize) rồi gắn xác nhận vào tệp, người dùng mở được ngay.
set -euo pipefail

VERSION="${1:?Thiếu phiên bản, ví dụ 1.3.0}"
OUT="${2:?Thiếu thư mục đầu ra}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
ENTITLEMENTS="$ROOT/src/VinaFlash.Mobile/Platforms/MacCatalyst/Entitlements.plist"
BUILT="$(find "$ROOT/src/VinaFlash.Mobile/bin/Release/net10.0-maccatalyst" -maxdepth 1 -name '*.app' | head -n 1)"
[ -n "$BUILT" ] || { echo "Không thấy .app trong bin/Release/net10.0-maccatalyst. Dựng app trước." >&2; exit 1; }

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
STAGE="$WORK/VinaFlash"
APP="$STAGE/VinaFlash.app"
mkdir -p "$STAGE" "$OUT"
ditto "$BUILT" "$APP"

BINARY="$APP/Contents/MacOS/$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$APP/Contents/Info.plist")"
ARCHS="$(lipo -archs "$BINARY")"
echo "Chip: $ARCHS"
for arch in arm64 x86_64; do
  case " $ARCHS " in *" $arch "*) ;; *) echo "Thiếu $arch, bản phát hành phải chạy cả chip Apple và chip Intel." >&2; exit 1 ;; esac
done
IN_APP="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleShortVersionString' "$APP/Contents/Info.plist")"
[ "$IN_APP" = "$VERSION" ] || { echo "App ghi phiên bản $IN_APP, cần $VERSION." >&2; exit 1; }

if [ -n "${MAC_SIGN_IDENTITY:-}" ]; then
  # Hardened runtime là điều kiện để được Apple xác nhận
  SIGN=(codesign --force --timestamp --options runtime --sign "$MAC_SIGN_IDENTITY")
else
  # Ký tạm không có mã nhóm, bật hardened runtime thì app không nạp được thư viện của chính nó
  SIGN=(codesign --force --sign -)
fi
# Ký từ trong ra ngoài: thư viện trước, app sau cùng
find "$APP/Contents" -name '*.dylib' -print0 | while IFS= read -r -d '' lib; do "${SIGN[@]}" "$lib"; done
find "$APP/Contents" -depth -name '*.framework' -print0 | while IFS= read -r -d '' fw; do "${SIGN[@]}" "$fw"; done
"${SIGN[@]}" --entitlements "$ENTITLEMENTS" "$APP"
codesign --verify --deep --strict --verbose=2 "$APP"

ln -s /Applications "$STAGE/Applications"
if [ -z "${MAC_SIGN_IDENTITY:-}" ]; then
  cat > "$STAGE/Mở lần đầu.txt" <<'TXT'
MỞ VINAFLASH LẦN ĐẦU

1. Kéo VinaFlash vào thư mục Applications rồi mở.
2. Máy báo chưa xác nhận được ứng dụng: bấm Done, đừng bấm Move to Trash.
3. Vào System Settings, mục Privacy & Security, kéo xuống phần Security, bấm Open Anyway.
4. Bấm Open Anyway lần nữa rồi nhập mật khẩu máy hoặc Touch ID.

Chỉ cần làm một lần cho mỗi bản. Không cần tắt lớp bảo vệ nào của máy.
TXT
fi

DMG="$OUT/VinaFlash-macos-universal-$VERSION.dmg"
rm -f "$DMG"
hdiutil create -volname "VinaFlash $VERSION" -srcfolder "$STAGE" -fs HFS+ -format UDZO -ov "$DMG"

if [ -n "${MAC_SIGN_IDENTITY:-}" ]; then
  codesign --force --timestamp --sign "$MAC_SIGN_IDENTITY" "$DMG"
  if [ -n "${APPLE_API_KEY_PATH:-}" ]; then
    xcrun notarytool submit "$DMG" --key "$APPLE_API_KEY_PATH" --key-id "$APPLE_API_KEY_ID" --issuer "$APPLE_API_ISSUER_ID" --wait --timeout 30m
    xcrun stapler staple "$DMG"
    spctl --assess --type open --context context:primary-signature --verbose=2 "$DMG"
  fi
fi

hdiutil verify "$DMG"
shasum -a 256 "$DMG"
