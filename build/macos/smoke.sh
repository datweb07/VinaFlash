#!/bin/bash
# Lấy app từ .dmg ra như người dùng, mở lên, đi qua vài màn bằng kịch bản có sẵn (cần bản dựng với -p:VfLab=true) và chụp ảnh.
#   bash build/macos/smoke.sh dist/VinaFlash-macos-universal-1.3.0.dmg shots
# Trả lỗi nếu app sập hoặc kịch bản không đi tới cuối.
set -uo pipefail

DMG="${1:?Thiếu .dmg}"; OUT="${2:?Thiếu thư mục ảnh}"
WORK="$(mktemp -d)"; MOUNT="$WORK/dmg"
mkdir -p "$OUT" "$MOUNT"
hdiutil attach "$DMG" -mountpoint "$MOUNT" -nobrowse -readonly -quiet || exit 1
ditto "$MOUNT/VinaFlash.app" "$WORK/VinaFlash.app"
hdiutil detach "$MOUNT" -quiet
codesign --verify --deep --strict "$WORK/VinaFlash.app" || exit 1
BINARY="$WORK/VinaFlash.app/Contents/MacOS/$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$WORK/VinaFlash.app/Contents/Info.plist")"

FAILED=0
shot() { # tên màn, kịch bản đi tới màn đó, 0 nếu muốn thấy phần chào mừng
  local log="$WORK/$1.log" pid since i
  since=$(date +%s)
  VF_SCRIPT="welcomed:$3;$2;wait:2500;where;wait:6000" VF_LOG="$log" "$BINARY" >"$WORK/$1.out" 2>&1 &
  pid=$!
  for i in $(seq 1 80); do grep -q '> where' "$log" 2>/dev/null && break; kill -0 $pid 2>/dev/null || break; sleep 0.5; done
  screencapture -x "$OUT/mac-$1.png" || echo "::warning::Không chụp được màn hình (máy ảo chưa cho quyền)"
  if ! kill -0 $pid 2>/dev/null; then
    echo "::error::$1: app đã sập"; FAILED=1; tail -n 60 "$WORK/$1.out"
    for i in $(seq 1 10); do python3 build/apple/why-crashed.py ~/Library/Logs/DiagnosticReports "$since" "$OUT" && break; sleep 2; done
  fi
  if ! grep -q '> where' "$log" 2>/dev/null; then echo "::error::$1: kịch bản không chạy hết"; FAILED=1; fi
  if grep -q 'Exception' "$log" 2>/dev/null; then echo "::error::$1: có lỗi trong nhật ký"; FAILED=1; fi
  echo "== $1"; cat "$log" 2>/dev/null
  kill $pid 2>/dev/null; wait $pid 2>/dev/null
}

shot 1-chao-mung "wait:500" 0
shot 2-hep "size:420x700;learn" 1
shot 3-cau-hoi "size:1100x800;learn" 1
shot 4-tra-loi "size:1100x800;learn;wait:1500;answer:right" 1
shot 5-toi "dark:1;size:1100x800;wait:1500" 1
shot 6-cai-dat "size:1100x800;open:settings" 1
shot 7-xong-bai "size:1100x800;learn;wait:1500;finish;wait:3000" 1

rm -rf "$WORK"
exit $FAILED
