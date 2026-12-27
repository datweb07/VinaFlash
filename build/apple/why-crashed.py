"""In phần đáng đọc của báo cáo sập (.ips) ra nhật ký, để không phải tải tệp về mới biết app sập vì sao.

    python3 build/apple/why-crashed.py <thư mục báo cáo> <mốc thời gian, giây> [thư mục chép báo cáo]

Chỉ in báo cáo của VinaFlash ghi sau mốc thời gian đó. Không có báo cáo nào thì trả mã 1.
"""
import json
import shutil
import sys
from pathlib import Path


def frames(report, rows, limit=30):
    images = report.get("usedImages", [])
    for row in rows[:limit]:
        at = row.get("imageIndex", -1)
        image = images[at].get("name", "?") if 0 <= at < len(images) else "?"
        yield f"    {image}  {row.get('symbol') or hex(row.get('imageOffset', 0))}"


def show(path):
    print(f"--- {path.name}")
    text = path.read_text(encoding="utf-8", errors="replace")
    try:
        report = json.loads(text.split("\n", 1)[1])
    except (IndexError, ValueError):
        print(text[:4000])
        return
    for key in ("exception", "termination", "asi", "ktriageinfo"):
        if report.get(key):
            print(f"  {key}: {json.dumps(report[key], ensure_ascii=False)[:1500]}")
    if report.get("lastExceptionBacktrace"):
        print("  Nơi ném lỗi:")
        print("\n".join(frames(report, report["lastExceptionBacktrace"])))
    threads = report.get("threads", [])
    at = report.get("faultingThread", 0)
    if at < len(threads):
        print(f"  Luồng sập ({threads[at].get('queue') or threads[at].get('name') or at}):")
        print("\n".join(frames(report, threads[at].get("frames", []))))


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    folder, since = Path(sys.argv[1]).expanduser(), float(sys.argv[2])
    found = sorted((f for f in folder.glob("VinaFlash*") if f.is_file() and f.stat().st_mtime >= since), key=lambda f: f.stat().st_mtime)
    for path in found:
        show(path)
        if len(sys.argv) > 3:
            shutil.copy(path, sys.argv[3])
    return 0 if found else 1


sys.exit(main())
