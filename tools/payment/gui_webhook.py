"""Giả lập SePay báo có tiền vào, ký HMAC đúng chuẩn. Chỉ gửi tới localhost.

python tools/payment/gui_webhook.py --secret ... --account 0123456789 --code VFABCDEFGH23 --amount 19000
"""
import argparse, hashlib, hmac, json, sys, time, urllib.error, urllib.request
from datetime import datetime, timedelta, timezone

sys.stdout.reconfigure(encoding="utf-8")
p = argparse.ArgumentParser()
p.add_argument("--secret", required=True)
p.add_argument("--account", required=True)
p.add_argument("--code", required=True, help="Mã đơn trong app, hoặc nội dung bất kỳ")
p.add_argument("--amount", type=int, required=True)
p.add_argument("--port", type=int, default=8080)
p.add_argument("--repeat", type=int, default=1, help="Gửi cùng một giao dịch nhiều lần")
a = p.parse_args()

now = int(time.time())
body = json.dumps({
    "id": now, "gateway": "MBBank", "accountNumber": a.account, "subAccount": None, "code": a.code,
    "transactionDate": datetime.now(timezone(timedelta(hours=7))).strftime("%Y-%m-%d %H:%M:%S"),
    "content": f"{a.code} GD {now}", "transferType": "in", "transferAmount": a.amount,
    "accumulated": 0, "referenceCode": f"FT{now}", "description": "thu o may",
}, ensure_ascii=False).encode()
sign = hmac.new(a.secret.encode(), f"{now}.".encode() + body, hashlib.sha256).hexdigest()

for _ in range(a.repeat):
    request = urllib.request.Request(f"http://localhost:{a.port}/api/payments/sepay/webhook", body, {
        "Content-Type": "application/json", "X-SePay-Timestamp": str(now), "X-SePay-Signature": f"sha256={sign}"})
    try:
        with urllib.request.urlopen(request, timeout=20) as response:
            print(response.status, response.read().decode())
    except urllib.error.HTTPError as error:
        print(error.code, error.read().decode())
