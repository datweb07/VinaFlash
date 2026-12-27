#!/bin/bash
# Nạp chứng thư ký vào một chùm khóa tạm trên máy CI và in ra tên của nó. Đọc CERT (p12 dạng base64) và CERT_PASS từ môi trường.
#   IDENTITY=$(bash build/apple/import-certificate.sh "Developer ID Application")
set -euo pipefail

KIND="${1:?Thiếu loại chứng thư}"
CHAIN="$RUNNER_TEMP/vinaflash.keychain-db"
P12="$RUNNER_TEMP/cert.p12"
trap 'rm -f "$P12"' EXIT
PASS="$(uuidgen)"
{
  security create-keychain -p "$PASS" "$CHAIN"
  security set-keychain-settings -lut 7200 "$CHAIN"
  security unlock-keychain -p "$PASS" "$CHAIN"
  echo "$CERT" | base64 -d > "$P12"
  security import "$P12" -k "$CHAIN" -P "$CERT_PASS" -T /usr/bin/codesign
  security set-key-partition-list -S apple-tool:,apple:,codesign: -s -k "$PASS" "$CHAIN"
  security list-keychains -d user -s "$CHAIN" "$HOME/Library/Keychains/login.keychain-db"
} >/dev/null

IDENTITY="$(security find-identity -v -p codesigning "$CHAIN" | sed -n "s/.*\"\($KIND[^\"]*\)\".*/\1/p" | head -n 1)"
[ -n "$IDENTITY" ] || { echo "Tệp p12 không có chứng thư loại $KIND." >&2; exit 1; }
echo "$IDENTITY"
