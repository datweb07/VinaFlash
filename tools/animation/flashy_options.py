"""Ghép ba phương án vẽ Flashy vào một ảnh để chọn: cỡ lớn, nền sáng/tối và cỡ 64."""
from pathlib import Path

from preview import DARK, LIGHT, OUT, shoot

RIGS = Path(__file__).parent / "rigs" / "flashy"
NAMES = {"a": "A · Tròn trịa, giữ dáng hiện tại", "b": "B · Đầu to, thân nhỏ", "c": "C · Dáng bay, mào tia chớp"}


def main():
    cells = ""
    for bg, ink in ((LIGHT, "#4B4B4B"), (DARK, "#FFFFFF")):
        for key, name in NAMES.items():
            uri = (RIGS / f"flashy_{key}.svg").as_uri()
            cells += (f'<div style="background:{bg};color:{ink}"><img src="{uri}" width="360"><img src="{uri}" width="64" style="margin-left:8px">'
                      f"<p>{name}</p></div>")
    shoot(f'<!doctype html><meta charset="utf-8"><style>body{{margin:0;display:grid;grid-template-columns:repeat(3,460px);font:700 20px Segoe UI}}'
          f'div{{text-align:center;padding:12px 0 4px}}p{{margin:4px 0 12px}}</style>{cells}', OUT / "flashy_options.png", 1380, 860)


if __name__ == "__main__":
    main()
