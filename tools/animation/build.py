"""Dựng Lottie từ hình gốc (rigs/*.svg) và kịch bản chuyển động (motions/*.py).

    python tools/animation/build.py            dựng mọi hoạt họa
    python tools/animation/build.py --check    chỉ báo lỗi nếu file đã sinh lệch với nguồn
"""
import importlib.util
import json
import sys
from pathlib import Path

import svgrig

HERE = Path(__file__).parent
OUT = HERE.parents[1] / "src" / "VinaFlash.Mobile" / "Resources" / "Raw" / "anim"
FPS = 60

# Đường cong giữa hai khung hình chính: (x1, y1, x2, y2) như cubic-bezier
EASE = {
    "linear": (0, 0, 1, 1),
    "out": (0.2, 0.7, 0.3, 1),
    "in": (0.6, 0, 0.9, 0.4),
    "inout": (0.45, 0, 0.55, 1),
    "snap": (0.1, 0.9, 0.25, 1),
}
PROPS = {"scale": "s", "rotate": "r", "opacity": "o", "move": "p"}
REST = {"scale": [100, 100], "rotate": [0], "opacity": [100], "move": [0, 0]}


def _value(part, prop, value):
    value = list(value) if isinstance(value, (list, tuple)) else [value]
    if prop == "move":
        dx, dy = part.get("shift", (0, 0))
        value = [value[0] + part["pivot"][0] + dx, value[1] + part["pivot"][1] + dy]
    return [svgrig.r(v) for v in value]


def _track(part, prop, scenes):
    """Nối khung hình của mọi đoạn thành một dải; đoạn không nhắc tới bộ phận thì giữ tư thế đứng yên."""
    rest = [0] if prop == "opacity" and part["hidden"] else REST[prop]
    keys, offset, last = [], 0, rest
    for scene in scenes:
        track = scene["tracks"].get(part["id"], {}).get(prop)
        if track is None:
            pose = last if scene.get("keep") else rest
            track = [(0, pose, "hold")]
        for index, key in enumerate(track):
            # Skottie bỏ khung trùng thời điểm: khung cuối đoạn phải đứng trước khung đầu đoạn kế
            frame, value = min(key[0], scene["frames"] - 0.02), key[1]
            ease = key[2] if len(key) > 2 else "inout"
            if index == len(track) - 1:
                ease = "hold"  # hết đoạn: không trôi sang đoạn kế
            keys.append((offset + frame, _value(part, prop, value), ease))
        last = track[-1][1]
        offset += scene["frames"]

    if all(k[1] == keys[0][1] for k in keys):
        k = keys[0][1]
        return {"a": 0, "k": k if len(k) > 1 else k[0]}

    out = []
    for index, (frame, value, ease) in enumerate(keys):
        if ease == "hold" and out and out[-1]["s"] == value and out[-1].get("h") == 1:
            continue  # vẫn giữ nguyên thì không cần thêm khung
        item = {"t": svgrig.r(frame), "s": value}
        if index < len(keys) - 1:
            if ease == "hold":
                item["h"] = 1
            else:
                x1, y1, x2, y2 = EASE[ease]
                n = len(value) if prop == "scale" else 1
                item["o"] = {"x": [x1] * n, "y": [y1] * n}
                item["i"] = {"x": [x2] * n, "y": [y2] * n}
        out.append(item)
    out[-1].pop("h", None)
    return {"a": 1, "k": out}


def build(name):
    spec = importlib.util.spec_from_file_location(name, HERE / "motions" / f"{name}.py")
    motion = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(motion)
    size, parts = svgrig.load(HERE / "rigs" / f"{motion.RIG}.svg")
    # EXTRA = hình đồ vật ghép thêm, để file không dùng tới khỏi phải mang theo
    if hasattr(motion, "EXTRA"):
        for part in svgrig.load(HERE / "rigs" / f"{motion.EXTRA}.svg")[1]:
            if not any(part["id"] in scene["tracks"] for scene in motion.SCENES):
                continue
            at = next((i for i, p in enumerate(parts) if p["id"] == part["after"]), len(parts) - 1)
            parts.insert(at + 1, part)
    # DROP = bộ phận không bao giờ hiện trong file này
    parts = [p for p in parts if p["id"] not in getattr(motion, "DROP", ())]
    # PAD = (trái, trên, phải, dưới): chừa chỗ quanh hình để nhảy, giơ tay không bị khung cắt
    left, top, right, bottom = getattr(motion, "PAD", (0, 0, 0, 0))
    size = [size[0] + left + right, size[1] + top + bottom]
    for part in parts:
        if not part["parent"]:
            part["shift"] = (left, top)
    known = {p["id"] for p in parts}
    for scene in motion.SCENES:
        unknown = set(scene["tracks"]) - known
        if unknown:
            raise SystemExit(f"{name}/{scene['name']}: không có bộ phận {unknown}")

    total = sum(s["frames"] for s in motion.SCENES)
    index = {p["id"]: i + 1 for i, p in enumerate(reversed(parts))}
    layers = []
    for part in reversed(parts):  # Lottie vẽ lớp đầu tiên ở trên cùng
        ks = {key: _track(part, prop, motion.SCENES) for prop, key in PROPS.items()}
        ks["a"] = {"a": 0, "k": [svgrig.r(v) for v in part["pivot"]]}
        layer = {"ty": 4 if part["shapes"] else 3, "nm": part["id"], **({"hd": True} if part["optional"] else {}), "ind": index[part["id"]], "ks": ks,
                 "ip": 0, "op": total, "st": 0}
        if part["parent"]:
            layer["parent"] = index[part["parent"]]
            # Vị trí của lớp con tính theo gốc tọa độ của lớp cha
        if part["shapes"]:
            layer["shapes"] = part["shapes"]
        if part["matte"]:
            # Khuôn cắt: bản sao hình của bộ phận cha, đứng yên theo cha, đặt ngay trên lớp bị cắt
            mask = next(p for p in parts if p["id"] == part["matte"])
            still = {"s": {"a": 0, "k": [100, 100]}, "r": {"a": 0, "k": 0}, "o": {"a": 0, "k": 100},
                     "p": {"a": 0, "k": [0, 0]}, "a": {"a": 0, "k": [0, 0]}}
            layers.append({"ty": 4, "nm": f"{part['id']}_matte", "ind": 100 + index[part["id"]], "parent": index[part["matte"]], "td": 1,
                           "ks": still, "ip": 0, "op": total, "st": 0, "shapes": mask["shapes"]})
            layer["tt"] = 1
        layers.append(layer)

    markers, offset = [], 0
    for scene in motion.SCENES:
        markers.append({"cm": scene["name"], "tm": offset, "dr": scene["frames"]})
        offset += scene["frames"]

    palettes = {variant: {",".join(str(v) for v in svgrig.rgb(a)): ",".join(str(v) for v in svgrig.rgb(b)) for a, b in colors.items()}
                for variant, colors in getattr(motion, "PALETTES", {}).items()}
    doc = {"v": "5.9.0", "fr": FPS, "ip": 0, "op": total, "w": int(size[0]), "h": int(size[1]), "nm": name, "ddd": 0,
           "meta": {"g": "vinaflash tools/animation", "palettes": palettes,
                                                                      **({"parts": motion.PARTS} if hasattr(motion, "PARTS") else {})}, "assets": [], "markers": markers, "layers": layers}
    return json.dumps(doc, separators=(",", ":"), ensure_ascii=False)


def main():
    sys.stdout.reconfigure(encoding="utf-8")  # bảng mã mặc định của Windows không in được tiếng Việt
    check, failed = "--check" in sys.argv, False
    OUT.mkdir(parents=True, exist_ok=True)
    for path in sorted((HERE / "motions").glob("*.py")):
        text, target = build(path.stem), OUT / f"{path.stem}.json"
        if check:
            same = target.exists() and target.read_text(encoding="utf-8") == text
            print(f"{path.stem}: {'khớp' if same else 'LỆCH, hãy chạy lại build.py'}")
            failed |= not same
        else:
            target.write_text(text, encoding="utf-8", newline="\n")
            print(f"{path.stem}: {len(text.encode()) / 1024:.1f} KB")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
