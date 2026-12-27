#!/bin/bash
# Dựng bản App Store (ẩn hết lối nạp tiền ngoài Apple), ký thật và gửi lên TestFlight. Chỉ chạy trên CI khi đã có đủ khóa,
# xem docs/da-nen-tang/APP_STORE.md. Không tự nộp duyệt.
set -euo pipefail

BUILD="${1:?Thiếu số bản dựng}"; OUT="${2:?Thiếu thư mục đầu ra}"
IDENTITY="$(bash build/apple/import-certificate.sh "Apple Distribution")"

PROFILE_FILE="$RUNNER_TEMP/vinaflash.mobileprovision"
echo "$PROFILE" | base64 -d > "$PROFILE_FILE"
security cms -D -i "$PROFILE_FILE" > "$RUNNER_TEMP/profile.plist"
PROFILE_UUID="$(/usr/libexec/PlistBuddy -c 'Print :UUID' "$RUNNER_TEMP/profile.plist")"
PROFILE_NAME="$(/usr/libexec/PlistBuddy -c 'Print :Name' "$RUNNER_TEMP/profile.plist")"
# Xcode mới và cũ tìm ở hai chỗ khác nhau
for dir in "$HOME/Library/MobileDevice/Provisioning Profiles" "$HOME/Library/Developer/Xcode/UserData/Provisioning Profiles"; do
  mkdir -p "$dir"
  cp "$PROFILE_FILE" "$dir/$PROFILE_UUID.mobileprovision"
done

dotnet publish src/VinaFlash.Mobile/VinaFlash.Mobile.csproj -c Release \
  -p:MobileTargetFramework=net10.0-ios -f net10.0-ios -r ios-arm64 \
  -p:VfAppStore=true -p:ArchiveOnBuild=true -p:ApplicationVersion="$BUILD" \
  -p:CodesignKey="$IDENTITY" -p:CodesignProvision="$PROFILE_NAME"

mkdir -p "$OUT"
IPA="$(find src/VinaFlash.Mobile/bin/Release/net10.0-ios/ios-arm64 -name '*.ipa' | head -n 1)"
[ -n "$IPA" ] || { echo "Không thấy .ipa sau khi dựng." >&2; exit 1; }
cp "$IPA" "$OUT/VinaFlash-appstore.ipa"

mkdir -p "$HOME/.appstoreconnect/private_keys"
echo "$KEY" | base64 -d > "$HOME/.appstoreconnect/private_keys/AuthKey_$KEY_ID.p8"
xcrun altool --validate-app -f "$OUT/VinaFlash-appstore.ipa" -t ios --apiKey "$KEY_ID" --apiIssuer "$ISSUER_ID"
xcrun altool --upload-app -f "$OUT/VinaFlash-appstore.ipa" -t ios --apiKey "$KEY_ID" --apiIssuer "$ISSUER_ID"
