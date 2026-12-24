"""Xuất ảnh nhiều khung của một hoạt họa để tự xem lại trước khi báo xong.

    python tools/animation/preview.py chest                 mỗi đoạn một dải khung, nền sáng và tối
    python tools/animation/preview.py chest --palettes      mỗi bảng màu một ô, kèm cỡ nhỏ 64 px
"""
import json
import os
import re
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).parent
ROOT = HERE.parents[1]
ANIM = ROOT / "src" / "VinaFlash.Mobile" / "Resources" / "Raw" / "anim"
OUT = ROOT / "docs" / "animation"
LIGHT, DARK = "#FFFFFF", "#131F24"


def browser():
    for base in (os.environ.get("ProgramFiles", ""), os.environ.get("ProgramFiles(x86)", "")):
        for exe in (r"Google\Chrome\Application\chrome.exe", r"Microsoft\Edge\Application\msedge.exe"):
            if (path := Path(base) / exe).exists():
                return str(path)
    return os.environ.get("CHROME", "google-chrome")


def shoot(html, target, width, height):
    with tempfile.TemporaryDirectory() as tmp:
        page = Path(tmp) / "page.html"
        page.write_text(html, encoding="utf-8")
        subprocess.run([browser(), "--headless=new", "--disable-gpu", "--hide-scrollbars", f"--user-data-dir={tmp}/profile",
                        f"--window-size={width},{height}", "--virtual-time-budget=8000", f"--screenshot={target}", page.as_uri()],
                       check=True, capture_output=True)
    print(target.relative_to(ROOT))


def page(cells, data, columns, size):
    player = (HERE / "node_modules" / "lottie-web" / "build" / "player" / "lottie.min.js").as_uri()
    boxes = "".join(f'<div class="c" style="background:{c["bg"]};color:{"#777" if c["bg"] == LIGHT else "#9ab"}">'
                    f'<div class="a" style="width:{c.get("px", size)}px;height:{c.get("px", size)}px"></div><span>{c["label"]}</span></div>' for c in cells)
    return f"""<!doctype html><meta charset="utf-8"><style>body{{margin:0;font:11px Segoe UI,sans-serif}}
.g{{display:grid;grid-template-columns:repeat({columns},{size}px)}}.c{{height:{size + 18}px;text-align:center;overflow:hidden}}
.a{{margin:0 auto}}</style><div class="g">{boxes}</div><script src="{player}"></script><script>
const docs={json.dumps(data)},cells={json.dumps(cells)};document.querySelectorAll('.a').forEach((el,i)=>{{
const c=cells[i];const a=lottie.loadAnimation({{container:el,renderer:'svg',loop:false,autoplay:false,animationData:JSON.parse(JSON.stringify(docs[c.doc]))}});
a.addEventListener('DOMLoaded',()=>a.goToAndStop(c.frame,true));}});</script>"""


def show(text, parts):
    """Bật các bộ phận tùy chọn (số sao trên cúp, mũ của Flashy), giống VfLottieView."""
    for part in parts:
        text = text.replace(f'"nm":"{part}","hd":true', f'"nm":"{part}","hd":false')
    return text


def main():
    sys.stdout.reconfigure(encoding="utf-8")  # bảng mã mặc định của Windows không in được tiếng Việt
    name = sys.argv[1]
    text = (ANIM / f"{name}.json").read_text(encoding="utf-8")
    parts = json.loads(text)["meta"].get("parts", {})
    extra = [a[7:] for a in sys.argv if a.startswith("--part=")]
    doc = json.loads(show(text, parts.get("", []) + extra))
    OUT.mkdir(parents=True, exist_ok=True)
    scenes = {m["cm"]: (m["tm"], m["dr"]) for m in doc["markers"]}

    if "--palettes" in sys.argv:
        docs, cells = [doc], []
        names = ["gốc"]
        for variant, colors in doc["meta"]["palettes"].items():
            # Thay một lượt: màu vừa thay không bị thay tiếp
            colored = re.sub("|".join(map(re.escape, colors)), lambda m: colors[m[0]], text) if colors else text
            docs.append(json.loads(show(colored, parts.get(variant, []))))
            names.append(variant)
        pose = next(p for p in ("open", "cheer", "assemble", "drop") if p in scenes)
        opened = scenes[pose][0] + (26 if pose == "cheer" else scenes[pose][1] - 1)
        for bg in (LIGHT, DARK):
            for frame, px in ((0, 160), (opened, 160), (0, 64)):
                cells += [{"doc": i, "bg": bg, "frame": frame, "px": px, "label": f"{n} {px}px"} for i, n in enumerate(names)]
        shoot(page(cells, docs, len(names), 160), OUT / f"{name}_palettes.png", 160 * len(names), 178 * 6)
        return

    picked = [a for a in sys.argv[2:] if not a.startswith("-")] or [s for s in scenes if scenes[s][1] > 2]
    columns, size = (10, 150) if len(picked) > 1 else (5, 300)
    for bg, suffix in ((LIGHT, "light"), (DARK, "dark")):
        cells = []
        for scene in picked:
            start, frames = scenes[scene]
            for i in range(10):
                f = start + min(frames - 0.01, frames * i / 9)
                cells.append({"doc": 0, "bg": bg, "frame": f, "label": f"{scene} {round((f - start) * 1000 / 60)}ms"})
        shoot(page(cells, [doc], columns, size), OUT / f"{name}{'_' + picked[0] if len(picked) == 1 else ''}{'_' + extra[0] if extra else ''}_{suffix}.png", columns * size, (size + 18) * len(cells) // columns)


if __name__ == "__main__":
    main()
