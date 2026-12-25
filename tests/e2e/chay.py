"""Chạy các luồng kiểm thử trên máy ảo và ghi docs/kiem-thu/MA_TRAN.csv.

    python chay.py            chạy tất cả
    python chay.py cuahang    chỉ chạy một nhóm

Mỗi ca ghi kỳ vọng trước, bấm như người dùng, rồi đối chiếu màn hình và database.
"""
import sys
import nhom  # noqa: F401  nạp các nhóm ca
from chung import GROUPS, adb

if __name__ == "__main__":
    adb("logcat", "-c")
    for name in sys.argv[1:] or list(GROUPS):
        print(f"== {name}", flush=True)
        try:
            GROUPS[name]()
        except Exception as e:
            print(f"!! nhóm {name} dừng: {type(e).__name__}: {e}")
