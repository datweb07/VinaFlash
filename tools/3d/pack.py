"""Nén ảnh Blender vừa kết xuất sang .webp rồi chép vào app. Cần Pillow.

    python tools/3d/pack.py          thêm --web để thay luôn rương mở và ngọn lửa trên trang giới thiệu
"""
import os
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE = Path(os.environ.get("VF_MCP_HOME") or ROOT.parent / "vf-mcp") / "3d"
APP = ROOT / "src/VinaFlash.Mobile/Resources/Raw/clay"
WEB = ROOT / "web/admin/public/clay"
FOR_WEB = {"chest-open", "flame"}

if __name__ == "__main__":
    APP.mkdir(parents=True, exist_ok=True)
    total = 0
    for png in sorted(SOURCE.glob("*.png")):
        folders = [APP] if png.stem != "chest-open" else []
        if png.stem in FOR_WEB and "--web" in sys.argv:
            folders.append(WEB)
        for folder in folders:
            out = folder / f"{png.stem}.webp"
            Image.open(png).save(out, quality=86, alpha_quality=92, method=6)
            total += out.stat().st_size if folder == APP else 0
    print(f"{len(list(APP.glob('*.webp')))} ảnh trong app, {total / 1024:.0f} KB")
