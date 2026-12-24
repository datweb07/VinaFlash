"""Chặn file Lottie quá nặng hoặc dùng tính năng Skottie không vẽ được.

    python tools/animation/check.py
"""
import json
import sys
from pathlib import Path

ANIM = Path(__file__).parents[2] / "src" / "VinaFlash.Mobile" / "Resources" / "Raw" / "anim"
MAX_BYTES, MAX_SECONDS = 60 * 1024, 2.5
LOOPS = ("idle", "shake_loop")
SHAPES = {"gr", "sh", "el", "rc", "sr", "fl", "gf", "st", "gs", "tr", "tm"}


def walk(node, path=""):
    if isinstance(node, dict):
        yield path, node
        for key, value in node.items():
            yield from walk(value, f"{path}/{key}")
    elif isinstance(node, list):
        for index, value in enumerate(node):
            yield from walk(value, f"{path}[{index}]")


def problems(path):
    text = path.read_bytes()
    if len(text) > MAX_BYTES:
        yield f"nặng {len(text) / 1024:.0f} KB, tối đa {MAX_BYTES // 1024} KB"
    doc = json.loads(text)
    if any("p" in a for a in doc.get("assets", [])):
        yield "có ảnh nhúng"
    if doc.get("fonts") or doc.get("chars"):
        yield "có font chữ"
    for layer in doc["layers"]:
        if layer["ty"] not in (0, 3, 4):
            yield f"lớp {layer.get('nm')}: loại {layer['ty']} chưa hỗ trợ"
        if layer.get("ef"):
            yield f"lớp {layer.get('nm')}: có hiệu ứng (làm mờ, đổ bóng…)"
        if layer.get("ddd"):
            yield f"lớp {layer.get('nm')}: là lớp 3D"
    for where, node in walk(doc["layers"], "layers"):
        if isinstance(node.get("x"), str):
            yield f"{where}: có biểu thức"
        if isinstance(node.get("it"), list):
            for item in node["it"]:
                if item["ty"] not in SHAPES:
                    yield f"{where}: hình '{item['ty']}' chưa hỗ trợ"
        keys = node.get("k")
        if node.get("a") == 1 and isinstance(keys, list):
            times = [k["t"] for k in keys]
            if any(b <= a for a, b in zip(times, times[1:])):
                yield f"{where}: khung hình trùng hoặc lùi thời điểm, Skottie sẽ bỏ qua"
    for marker in doc["markers"]:
        seconds = marker["dr"] / doc["fr"]
        if seconds > MAX_SECONDS and not marker["cm"].startswith(LOOPS):
            yield f"đoạn {marker['cm']} dài {seconds:.1f}s, tối đa {MAX_SECONDS}s"


def main():
    sys.stdout.reconfigure(encoding="utf-8")  # bảng mã mặc định của Windows không in được tiếng Việt
    files, failed = sorted(ANIM.glob("*.json")), False
    if not files:
        sys.exit("Không thấy file hoạt họa nào")
    for path in files:
        found = list(problems(path))
        failed |= bool(found)
        print(f"{path.name}: {'đạt' if not found else ''} {path.stat().st_size / 1024:.1f} KB")
        for line in found:
            print("  -", line)
    sys.exit(failed)


if __name__ == "__main__":
    main()
