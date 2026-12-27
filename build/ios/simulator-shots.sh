#!/bin/bash
# Mở app trên một máy ảo, đi qua các màn chính bằng kịch bản có sẵn trong bản thử (LabScript) và chụp từng màn.
#   bash build/ios/simulator-shots.sh "iPhone 17" <đường dẫn .app> <thư mục ảnh> [light|dark|big]
# Trả lỗi nếu app sập hoặc kịch bản không đi tới cuối.
set -uo pipefail

DEVICE="${1:?Thiếu tên máy ảo}"; APP="${2:?Thiếu .app}"; OUT="${3:?Thiếu thư mục ảnh}"; LOOK="${4:-light}"
BUNDLE="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$APP/Info.plist")"
UDID="$(xcrun simctl list devices available | grep -F "    $DEVICE (" | tail -n 1 | grep -oE '[0-9A-F-]{36}')"
[ -n "$UDID" ] || { echo "::error::Không có máy ảo $DEVICE"; exit 1; }
NAME="$(echo "$DEVICE" | tr ' ' '-' | tr -d '()')-$LOOK"
mkdir -p "$OUT"

xcrun simctl boot "$UDID" 2>/dev/null
xcrun simctl bootstatus "$UDID" -b >/dev/null
[ "$LOOK" = dark ] && xcrun simctl ui "$UDID" appearance dark || xcrun simctl ui "$UDID" appearance light
[ "$LOOK" = big ] && xcrun simctl ui "$UDID" content_size accessibility-large || xcrun simctl ui "$UDID" content_size large
xcrun simctl status_bar "$UDID" override --time 9:41 --batteryState charged --batteryLevel 100
xcrun simctl uninstall "$UDID" "$BUNDLE" 2>/dev/null
xcrun simctl install "$UDID" "$APP" || exit 1

FAILED=0
D=$([ "$LOOK" = dark ] && echo 1 || echo 0)
shot() { # tên màn, kịch bản đi tới màn đó, 0 nếu muốn thấy phần chào mừng
  local log="/tmp/vf-$UDID-$1.log" i
  rm -f "$log"
  SIMCTL_CHILD_VF_SCRIPT="dark:$D;welcomed:$3;$2;wait:2500;where" SIMCTL_CHILD_VF_LOG="$log" \
    xcrun simctl launch --terminate-running-process "$UDID" "$BUNDLE" >/dev/null || FAILED=1
  for i in $(seq 1 60); do grep -qE '[0-9]+ end$' "$log" 2>/dev/null && break; sleep 0.5; done
  xcrun simctl io "$UDID" screenshot "$OUT/$NAME-$1.png" >/dev/null 2>&1
  if ! grep -qE '[0-9]+ end$' "$log" 2>/dev/null; then echo "::error::$NAME $1: kịch bản không chạy hết"; FAILED=1; fi
  if grep -q 'Exception' "$log" 2>/dev/null; then echo "::error::$NAME $1: có lỗi trong nhật ký"; FAILED=1; fi
  if ! xcrun simctl spawn "$UDID" launchctl list | grep -q "$BUNDLE"; then echo "::error::$NAME $1: app đã sập"; FAILED=1; fi
  echo "== $1"; cat "$log" 2>/dev/null
}

shot 1-chao-mung "wait:500" 0
shot 2-lo-trinh "wait:1500" 1
shot 3-cau-hoi "learn" 1
shot 4-tra-loi-sai "learn;wait:1500;answer:wrong" 1
shot 5-go-chu "learn;wait:1500;answer:right;wait:1500;continue" 1
shot 6-luyen-tap "open:practice-center" 1
shot 7-cai-dat "open:settings" 1
shot 8-nhac-hoc "open:notifications" 1
shot 9-ho-so "open:profile" 1
shot 10-cua-hang "open:shop" 1

# Trọn một bài học, có quay phim
xcrun simctl io "$UDID" recordVideo --codec h264 --force "$OUT/$NAME-bai-hoc.mp4" >/dev/null 2>&1 &
MOVIE=$!
sleep 1
shot 11-xong-bai "learn;wait:1500;finish;wait:3000" 1
kill -INT $MOVIE; wait $MOVIE 2>/dev/null

# Ảnh chụp lúc app sập nằm ở đây, giữ lại để đọc
find ~/Library/Logs/DiagnosticReports -name 'VinaFlash*' -newer "$APP" -exec cp {} "$OUT/" \; 2>/dev/null
xcrun simctl shutdown "$UDID"
exit $FAILED
