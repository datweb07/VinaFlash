"""Dựng tranh cho từ vựng và bìa truyện từ Fluent Emoji kiểu phẳng (MIT, Microsoft).

    python tools/pictures/build.py          dựng lại mọi tranh và bảng ảnh docs/mcp/tranh.png
    python tools/pictures/build.py --check  chỉ kiểm: không trùng tranh, đúng từ của khóa, dung lượng

Bộ hình: gói npm @iconify-json/fluent-emoji-flat giải nén ở vf-mcp/iconify (đổi chỗ bằng VF_MCP_HOME).
Kết quả: Resources/Raw/pictures/*.png và Resources/Raw/pictures.json (từ viết thường -> tên tệp, nghĩa trong khóa).
Chỉ gán tranh cho từ nhìn là đoán ra ngay. Tranh sai nghĩa hại hơn không có tranh, nên từ còn phân vân thì để trống.
"""
import io
import json
import os
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HOME = Path(os.environ.get("VF_MCP_HOME") or ROOT.parent / "vf-mcp")
RAW = ROOT / "src/VinaFlash.Mobile/Resources/Raw"
OUT = RAW / "pictures"
COURSE = ROOT / "src/VinaFlash.Infrastructure.Server/Persistence/Seed/course-48-vi.json"
TOKENS = ROOT / "design/tokens.json"
SIZE, LIMIT = 176, 900_000
# Đổi màu đúng truyện, hoặc cho hình đen thấy được trên nền tối: hình -> {màu gốc: màu mới}
PAINT = {"running-shirt": {"#44911b": "#e0282f"}, "musical-notes": {"#402a32": "#1899d6"}, "musical-note": {"#402a32": "#ffffff"},
         "rescue-workers-helmet": {"#9b9b9b": "none", "#990838": "none", "#fff": "none"}}

if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    try:
        import resvg_py
    except ImportError:
        python = HOME / "venv-giong/Scripts/python.exe"
        if not python.exists() or Path(sys.executable) == python:
            sys.exit(f"Chưa có môi trường dựng tranh ở {python}. Xem docs/mcp/CAI_DAT.md.")
        sys.exit(subprocess.run([str(python), "-X", "utf8", __file__, *sys.argv[1:]]).returncode)

from PIL import Image, ImageChops, ImageDraw, ImageFont  # noqa: E402

WORDS = {
    "hello": "waving-hand", "sorry": "person-bowing", "happy": "grinning-face-with-big-eyes", "city": "cityscape", "village": "houses",
    "grandfather": "old-man", "grandmother": "old-woman", "baby": "baby", "eyes": "eyes", "house": "house", "bedroom": "bed", "window": "window",
    "number": "input-numbers", "hour": "three-oclock", "birthday": "birthday-cake", "summer": "beach-with-umbrella",
    "winter": "snowman", "wake up": "alarm-clock", "breakfast": "cooking", "sleep": "sleeping-face",
    "water": "droplet", "coffee": "hot-beverage", "tea": "teapot", "milk": "glass-of-milk", "juice": "beverage-box", "rice": "cooked-rice",
    "noodles": "steaming-bowl", "bread": "baguette-bread", "meat": "cut-of-meat", "soup": "pot-of-food", "apple": "red-apple", "banana": "banana",
    "orange": "tangerine", "vegetable": "leafy-green", "mango": "mango", "delicious": "face-savoring-food", "spicy": "hot-pepper",
    "price": "label", "money": "money-bag", "buy": "shopping-cart", "shirt": "necktie", "dress": "dress", "trousers": "jeans", "shoes": "mans-shoe",
    "hat": "womans-hat", "color": "artist-palette", "blue": "blue-circle", "green": "green-circle", "fish": "fish",
    "bag": "handbag", "cash": "dollar-banknote", "card": "credit-card", "receipt": "receipt",
    "school": "school", "hospital": "hospital", "bank": "bank", "post office": "post-office", "left": "left-arrow",
    "right": "right-arrow", "straight": "up-arrow", "street": "motorway", "bus": "bus", "train": "high-speed-train", "taxi": "taxi",
    "motorbike": "motor-scooter", "ticket": "ticket", "luggage": "luggage",
    "flight": "airplane", "hotel": "hotel", "key": "key", "night": "night-with-stars",
    "teacher": "teacher", "doctor": "health-worker", "farmer": "farmer", "book": "open-book", "pen": "pen", "homework": "memo", "student": "student",
    "office": "office-building", "computer": "laptop", "report": "bar-chart", "schedule": "spiral-calendar", 
    "call": "telephone-receiver", "message": "speech-balloon", "email": "e-mail", "phone": "mobile-phone",
    "fever": "face-with-thermometer", "sick": "sneezing-face", "medicine": "pill", "healthy": "flexed-biceps", "weather": "sun-behind-cloud",
    "sunny": "sun", "rainy": "cloud-with-rain", "hot": "hot-face", "cold": "cold-face", "football": "soccer-ball", "swim": "person-swimming",
    "run": "person-running", "movie": "clapper-board", "music": "musical-notes", 
}

# Bìa truyện 360x200. Mỗi hình: (tên, tâm x, tâm y, cỡ, góc xoay, lật ngang). Nền: (màu trời, màu đất, kiểu đất)
COVERS = {
    "meo-mu": (("Gold", "Warning", "table"), [("cat-face", 180, 88, 108, 0, 0), ("rescue-workers-helmet", 180, 134, 136, 180, 0)]),
    "pho-la": (("ErrorSoft", "Error", "table"), [("steaming-bowl", 150, 110, 128, 0, 0), ("coin", 262, 142, 46, 0, 0), ("coin", 290, 128, 46, 0, 0), ("red-question-mark", 268, 62, 54, 10, 0)]),
    "ga-trong": (("WarningSoft", "Primary", "hill"), [("sun", 292, 62, 70, 0, 0), ("rooster", 128, 104, 124, 0, 1), ("alarm-clock", 246, 146, 56, 8, 0)]),
    "ao-do": (("PrimarySoft", "PrimaryShadow", "flat"), [("goal-net", 268, 108, 112, 0, 0), ("running-shirt", 118, 92, 118, -6, 0), ("soccer-ball", 200, 154, 46, 0, 0)]),
    "taxi-ba-ngoai": (("SecondarySoft", "TextSecondary", "road"), [("taxi", 210, 124, 124, 0, 0), ("old-woman", 74, 118, 88, 0, 0), ("speech-balloon", 122, 48, 54, 0, 1)]),
    "khach-san-13": (("QuestHeader", "QuestProgressPartner", "flat"), [("door", 180, 104, 138, 0, 0), ("musical-note", 266, 74, 46, 12, 0), ("musical-note", 304, 112, 34, -8, 0)]),
    "dam-cuoi": (("Achievement", "QuestProgress", "flat"), [("studio-microphone", 180, 110, 122, 0, 0), ("bouquet", 78, 128, 86, -10, 0), ("clinking-glasses", 286, 124, 84, 6, 0)]),
    "xe-om": (("CelebrationScrimColor", "TextPrimary", "road"), [("crescent-moon", 298, 52, 58, 0, 0), ("motor-scooter", 168, 124, 120, 0, 0), ("star", 70, 46, 22, 0, 0), ("star", 232, 34, 16, 0, 0), ("round-pushpin", 304, 138, 46, 0, 0)]),
    "hop-online": (("Secondary", "SecondaryShadow", "table"), [("desktop-computer", 180, 104, 156, 0, 0), ("duck", 180, 82, 62, 0, 0)]),
    "chia-khoa": (("SecondarySoft", "WarningText", "table"), [("baguette-bread", 158, 116, 136, 0, 0), ("key", 256, 74, 78, 20, 0), ("sparkles", 306, 40, 40, 0, 0)]),
    "may-anh": (("PrimarySoft", "Secondary", "table"), [("camera", 140, 114, 122, -5, 0), ("framed-picture", 266, 84, 82, 9, 0), ("sparkles", 306, 146, 38, 0, 0)]),
    "chuyen-tau": (("StreakFrozen", "PrimaryShadow", "rail"), [("cloud", 74, 46, 62, 0, 0), ("locomotive", 214, 114, 122, 0, 1), ("zzz", 118, 74, 50, 0, 0), ("house", 60, 128, 68, 0, 0)]),
}


def tokens():
    flat = {}
    for group in json.loads(TOKENS.read_text(encoding="utf-8"))["color"]:
        flat |= group["items"]

    def of(name):
        v = flat[name]
        return of(v[1:-1]) if isinstance(v, str) else v.get("light") or v["value"]
    return {k: of(k) for k in flat}


class Icons:
    def __init__(self):
        self.all = json.loads((HOME / "iconify/package/icons.json").read_text(encoding="utf-8"))

    def body(self, name):
        icon = self.all["icons"].get(name)
        if icon is None:
            raise KeyError(f"Bộ hình không có {name}")
        if re.search(r"<(image|foreignObject|script)\b", icon["body"]):
            raise ValueError(f"{name} có ảnh nhúng")
        # Hai hình đặt cạnh nhau không được trùng mã của dải màu
        tag = re.sub(r"\W", "", name)
        body = re.sub(r'id="([^"]+)"', rf'id="{tag}\1"', icon["body"])
        for old, new in PAINT.get(name, {}).items():
            body = body.replace(old, new)
        return re.sub(r'url\(#([^)]+)\)', rf'url(#{tag}\1)', re.sub(r'href="#([^"]+)"', rf'href="#{tag}\1"', body)), icon.get("width", self.all.get("width", 32))


def render(svg, width):
    import resvg_py
    return Image.open(io.BytesIO(bytes(resvg_py.svg_to_bytes(svg_string=svg, width=width)))).convert("RGBA")


def weighed(icons, name):
    """Khung vuông, phần có hình chiếm 90% bề lớn nhất, và không hình nào nặng mắt hơn hẳn các hình khác."""
    body, box = icons.body(name)
    big = render(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {box} {box}">{body}</svg>', 512)
    big = big.crop(big.getchannel("A").getbbox())
    ink = sum(big.getchannel("A").histogram()[128:]) / max(big.size) ** 2
    side = SIZE * min(0.94, max(0.78, 0.94 - 0.2 * (ink - 0.55)))
    big.thumbnail((side, side), Image.LANCZOS) if max(big.size) > side else None
    out = Image.new("RGBA", (SIZE, SIZE))
    out.alpha_composite(big, ((SIZE - big.width) // 2, (SIZE - big.height) // 2))
    return out


def cover(icons, story, color):
    (sky, ground, kind), items = COVERS[story]
    a, b = color[sky], color[ground]
    land = {
        "table": f'<rect y="152" width="360" height="48" fill="{b}"/><rect y="152" width="360" height="6" fill="#fff" opacity=".22"/>',
        "hill": f'<ellipse cx="110" cy="214" rx="230" ry="72" fill="{b}"/><ellipse cx="330" cy="216" rx="150" ry="52" fill="{b}" opacity=".75"/>',
        "flat": f'<rect y="158" width="360" height="42" fill="{b}"/>',
        "road": f'<rect y="154" width="360" height="46" fill="{b}"/>' + "".join(f'<rect x="{x}" y="175" width="34" height="6" rx="3" fill="#fff" opacity=".75"/>' for x in range(14, 360, 62)),
        "rail": f'<rect y="162" width="360" height="38" fill="{b}"/><rect y="164" width="360" height="5" fill="#fff" opacity=".5"/>' + "".join(f'<rect x="{x}" y="169" width="10" height="9" fill="#fff" opacity=".35"/>' for x in range(6, 360, 28)),
    }[kind]
    art = ""
    for name, x, y, size, turn, flip in items:
        body, box = icons.body(name)
        k = size / box
        art += f'<g transform="translate({x} {y}) rotate({turn}) scale({-k if flip else k} {k}) translate({-box / 2} {-box / 2})">{body}</g>'
    extra = ""
    if story == "ao-do":
        extra = '<g transform="translate(118 98) rotate(-6)"><path d="M-14 -16H15V-7L1 20H-11L3 -5H-14Z" fill="#fff"/></g>'
    if story == "khach-san-13":
        extra = '<g transform="translate(180 66)"><rect x="-22" y="-14" width="44" height="28" rx="6" fill="#FFC800"/><path d="M-12 -8H-5V9H-9V-4H-12Z M1 -8H13V9H1V5H9V2.5H3V-1.5H9V-4H1Z" fill="#101B20"/></g>'
    return render(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 360 200"><rect width="360" height="200" fill="{a}"/>'
                  f'<circle cx="180" cy="96" r="112" fill="#fff" opacity=".13"/>{land}{art}{extra}</svg>', 540)


def save(img, path):
    if img.getchannel("A").getextrema()[0] == 255:
        img = img.convert("RGB").quantize(160, dither=Image.Dither.NONE)
    else:
        img = img.quantize(200, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE)
    img.save(path, optimize=True)


def sheet(words, stories):
    """Bảng xem nhanh: mỗi tranh trên nền sáng và nền tối, kèm từ và nghĩa."""
    font = ImageFont.truetype(str(ROOT / "src/VinaFlash.Mobile/Resources/Fonts/Nunito-Bold.ttf"), 15)
    cols, w, h = 9, 176, 128
    rows = -(-len(words) // cols)
    out = Image.new("RGB", (cols * w, rows * h + 20 + -(-len(stories) // 4) * 246), "#fff")
    d = ImageDraw.Draw(out)
    for i, (word, meaning) in enumerate(words):
        x, y = i % cols * w, i // cols * h
        pic = Image.open(OUT / f"{word.replace(' ', '-')}.png").convert("RGBA").resize((72, 72), Image.LANCZOS)
        d.rectangle((x + 88, y + 4, x + 170, y + 84), fill="#202F36")
        for dx in (8, 93):
            out.paste(pic, (x + dx, y + 8), pic)
        d.text((x + 88, y + 88), word, font=font, fill="#1c2b33", anchor="ma")
        d.text((x + 88, y + 106), meaning, font=font, fill="#777", anchor="ma")
    for i, (story, title) in enumerate(stories):
        x, y = i % 4 * 396 + 4, rows * h + 20 + i // 4 * 246
        out.paste(Image.open(OUT / f"story-{story}.png").convert("RGB").resize((380, 211), Image.LANCZOS), (x, y))
        d.text((x + 190, y + 216), title, font=font, fill="#1c2b33", anchor="ma")
    path = ROOT / "docs/mcp/tranh.png"
    out.quantize(200, dither=Image.Dither.NONE).save(path, optimize=True)


def main():
    meanings = {}
    for unit in json.loads(COURSE.read_text(encoding="utf-8-sig"))["units"]:
        for lesson in unit["lessons"]:
            for v in lesson["vocabulary"]:
                meanings.setdefault(v["frontText"].lower(), v["backText"])
    text = (ROOT / "src/VinaFlash.Application/Content/stories.txt").read_text(encoding="utf-8")
    stories = [tuple(c.strip() for c in line[2:].split("|"))[:2] for line in text.splitlines() if line.startswith("==")]
    faults = [f"{w} không có trong khóa" for w in WORDS if w not in meanings]
    faults += [f"trùng tranh: {i}" for i in set(WORDS.values()) if list(WORDS.values()).count(i) > 1]
    faults += [f"thiếu bìa: {s}" for s, _ in stories if s not in COVERS]
    if "--check" not in sys.argv and not faults:
        icons, color = Icons(), tokens()
        OUT.mkdir(parents=True, exist_ok=True)
        for old in OUT.glob("*.png"):
            old.unlink()
        for word, icon in WORDS.items():
            save(weighed(icons, icon), OUT / f"{word.replace(' ', '-')}.png")
        for story, _ in stories:
            save(cover(icons, story, color), OUT / f"story-{story}.png")
        (RAW / "pictures.json").write_text(json.dumps({w: [w.replace(" ", "-"), meanings[w]] for w in sorted(WORDS)}, ensure_ascii=False, indent=0), encoding="utf-8", newline="\n")
        sheet([(w, m) for w, m in meanings.items() if w in WORDS], stories)
    files = {p.stem for p in OUT.glob("*.png")}
    faults += [f"thiếu tệp {w}" for w in {*(w.replace(' ', '-') for w in WORDS), *(f"story-{s}" for s, _ in stories)} - files]
    size = sum(p.stat().st_size for p in OUT.glob("*.png"))
    if size > LIMIT:
        faults.append(f"nặng {size / 1000:.0f} KB, quá {LIMIT / 1000:.0f}")
    print("\n".join(faults))
    print(f"{len(WORDS)} trên {len(meanings)} từ có tranh, {len(stories)} bìa, {size / 1000:.0f} KB")
    print("LỖI" if faults else "ĐẠT")
    sys.exit(bool(faults))


if __name__ == "__main__":
    main()
