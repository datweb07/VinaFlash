"""Xuất ảnh tĩnh SVG từ khung xương, để biểu tượng nhỏ và hoạt họa luôn là cùng một nhân vật, cùng một chiếc rương.

    python tools/animation/still.py            ghi vào src/VinaFlash.Mobile/Resources/Images
    python tools/animation/still.py --check    chỉ báo lỗi nếu ảnh lệch với nguồn
"""
import importlib.util
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

HERE = Path(__file__).parent
OUT = HERE.parents[1] / "src" / "VinaFlash.Mobile" / "Resources" / "Images"
NS = "{http://www.w3.org/2000/svg}"
FLASHY, CHEST, CUP, MEDAL = "8 0 304 304", "20 0 280 280", "40 44 240 240", "16 6 292 292"

# tên ảnh: (hình gốc, file hoạt họa, đoạn, khung hình, bảng màu, khung nhìn)
STILLS = {
    "flashy_happy": ("flashy", "flashy", "wave", 85, "", FLASHY),
    "flashy_hello": ("flashy", "flashy", "wave", 38, "", FLASHY),
    "flashy_cheer": ("flashy", "flashy", "cheer", 42, "", FLASHY),
    "flashy_celebrate": ("flashy", "flashy", "celebrate", 98, "", FLASHY),
    "flashy_thinking": ("flashy", "flashy_more", "idle_think", 60, "", FLASHY),
    "flashy_sleepy": ("flashy", "flashy_more", "idle_sleep", 90, "", FLASHY),
    "chest_locked": ("chest", "chest", "idle_locked", 0, "locked", CHEST),
    "chest_ready": ("chest", "chest", "idle_locked", 0, "", CHEST),
    "chest_open": ("chest", "chest", "idle_open", 0, "", CHEST),
    "flame": ("flame", "flame", "idle_on", 0, "", "14 22 212 212"),
    "flame_off": ("flame", "flame", "idle_off", 0, "", "14 22 212 212"),
    **{f"cup_{tier}": ("cup", "cup", "idle", 0, tier, CUP) for tier in ("bronze", "silver", "gold", "platinum", "diamond")},
    **{f"medal_{tier}": ("medal", "medal", "idle", 0, tier, MEDAL) for tier in ("bronze", "silver", "gold", "diamond")},
    "ev_gift": ("gift", "gift", "idle_locked", 0, "", "48 60 224 224"),
}
SKIP = {"shadow", "halo", "beam"}
REST = {"scale": [100, 100], "rotate": 0, "opacity": 100, "move": [0, 0]}


def at(keys, frame):
    previous = keys[0]
    for key in keys:
        if key[0] > frame:
            if len(previous) > 2 and previous[2] == "hold":
                return previous[1]
            k = (frame - previous[0]) / (key[0] - previous[0])
            a, b = previous[1], key[1]
            return [x + (y - x) * k for x, y in zip(a, b)] if isinstance(a, list) else a + (b - a) * k
        previous = key
    return previous[1]


def n(value):
    return f"{value:.2f}".rstrip("0").rstrip(".")


def build(name):
    rig, motion_name, scene_name, frame, palette, view = STILLS[name]
    spec = importlib.util.spec_from_file_location(motion_name, HERE / "motions" / f"{motion_name}.py")
    motion = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(motion)
    tracks = next(s for s in motion.SCENES if s["name"] == scene_name)["tracks"]
    if scene_name == "idle_open":  # đoạn này giữ nguyên tư thế cuối của đoạn mở nắp
        opened = next(s for s in motion.SCENES if s["name"] == "open")["tracks"]
        tracks = {part: {**{p: [(0, k[-1][1])] for p, k in opened.get(part, {}).items()}, **tracks.get(part, {})} for part in {*opened, *tracks}}

    root = ET.parse(HERE / "rigs" / f"{rig}.svg").getroot()
    groups = {g.get("id"): g for g in root.findall(NS + "g")}

    def pose(part, prop):
        keys = tracks.get(part, {}).get(prop)
        if keys:
            return at(keys, frame)
        return 0 if prop == "opacity" and groups[part].get("data-hidden") == "true" else REST[prop]

    def transform(part):
        px, py = (float(v) for v in groups[part].get("data-pivot").split(","))
        (dx, dy), angle, (sx, sy) = pose(part, "move"), pose(part, "rotate"), pose(part, "scale")
        if (dx, dy, angle, sx, sy) == (0, 0, 0, 100, 100):
            return ""
        return f"translate({n(px + dx)} {n(py + dy)}) rotate({n(angle)}) scale({n(sx / 100)} {n(sy / 100)}) translate({n(-px)} {n(-py)})"

    used, body = "", ""
    shown = getattr(motion, "PARTS", {}).get(palette, [])
    for part, group in groups.items():
        opacity = pose(part, "opacity")
        if group.get("data-matte") or (group.get("data-optional") == "true" and part not in shown):
            continue
        if part in SKIP or opacity <= 0 or not len(group):
            continue
        chain, link = [], part
        while link:
            chain.append(transform(link))
            link = groups[link].get("data-parent")
        shapes = "".join(re.sub(r' xmlns(:\w+)?="[^"]+"', "", ET.tostring(shape, encoding="unicode")).strip() for shape in group if isinstance(shape.tag, str))
        attributes = "".join([f' transform="{" ".join(t for t in reversed(chain) if t)}"' if any(chain) else "", f' opacity="{n(opacity / 100)}"' if opacity < 100 else ""])
        body += f"<g{attributes}>{shapes}</g>\n"
    for gradient in root.iter(NS + "linearGradient"):
        if f'url(#{gradient.get("id")})' in body:
            used += re.sub(r' xmlns(:\w+)?="[^"]+"', "", ET.tostring(gradient, encoding="unicode")).strip()

    size = 120 if rig == "flashy" else 72
    text = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="{view}">\n<!-- Sinh từ tools/animation/still.py, không sửa tay -->\n'
            + (f"<defs>{used}</defs>\n" if used else "") + body + "</svg>\n")
    text = text.replace("ns0:", "")
    colors = getattr(motion, "PALETTES", {}).get(palette, {})
    return re.sub("|".join(colors), lambda m: colors[m[0]], text) if colors else text


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    failed = False
    for name in STILLS:
        text, target = build(name), OUT / f"{name}.svg"
        if "--check" in sys.argv:
            same = target.exists() and target.read_text(encoding="utf-8") == text
            failed |= not same
            print(f"{name}: {'khớp' if same else 'LỆCH, hãy chạy lại still.py'}")
        else:
            target.write_text(text, encoding="utf-8", newline="\n")
            print(f"{name}: {len(text) / 1024:.1f} KB")
    sys.exit(failed)


if __name__ == "__main__":
    main()
