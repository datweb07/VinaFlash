"""Sinh token cho app và web từ design/tokens.json.

    python design/generate_tokens.py            ghi lại các file được sinh
    python design/generate_tokens.py --check    báo lỗi nếu file được sinh lệch với nguồn (CI dùng)
"""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).parents[1]
STYLES = ROOT / "src" / "VinaFlash.Mobile" / "Resources" / "Styles"
CSS = ROOT / "web" / "admin" / "src" / "app" / "globals.css"
START, END = "/* TOKENS:START */", "/* TOKENS:END */"
NOTE = "File được sinh từ design/tokens.json. Không sửa tay; chạy: python design/generate_tokens.py"


def resolve(tokens):
    """[(nhóm, tên, {light, dark} hoặc {value}, [biến css])], đã thay các tên dùng chung giá trị."""
    raw = {name: spec for group in tokens["color"] for name, spec in group["items"].items()}

    def find(name, seen=()):
        if name in seen:
            raise SystemExit(f"Token màu trỏ vòng: {' -> '.join((*seen, name))}")
        spec = raw[name]
        return find(spec[1:-1], (*seen, name)) if isinstance(spec, str) else {k: spec[k] for k in ("light", "dark", "value") if k in spec}

    for group in tokens["color"]:
        for name, spec in group["items"].items():
            css = [] if isinstance(spec, str) else spec.get("css", [])
            yield group["group"], name, find(name), [css] if isinstance(css, str) else css


def xaml(body):
    return ('<?xml version="1.0" encoding="UTF-8" ?>\n<?xaml-comp compile="true" ?>\n'
            f"<!-- {NOTE} -->\n"
            '<ResourceDictionary\n    xmlns="http://schemas.microsoft.com/dotnet/2021/maui"\n'
            f'    xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml">\n{body}\n</ResourceDictionary>\n')


def colors_xaml(tokens):
    lines, group = [], None
    for name_group, name, value, _ in resolve(tokens):
        if name_group != group:
            group = name_group
            lines += ["", f"    <!-- {group} -->"]
        if "value" in value:
            lines.append(f'    <Color x:Key="{name}">{value["value"]}</Color>')
        else:
            lines += [f'    <Color x:Key="{name}{theme.title()}">{value[theme]}</Color>' for theme in ("light", "dark")]
    lines += ["", '    <!-- Mặt và bóng nút. Bộ "HC" (tương phản cao, chữ trắng đạt >= 4,5:1) được DesignTheme chép đè khi bật -->']
    for family, spec in tokens["button"].items():
        for part in ("face", "shadow"):
            key = f"Button{family}{part.title()}"
            lines += [f'    <Color x:Key="{key}">{spec[part]}</Color>', f'    <Color x:Key="{key}Normal">{spec[part]}</Color>',
                      f'    <Color x:Key="{key}HC">{spec[part + "HC"]}</Color>']
    return xaml("\n".join(lines))


def tokens_xaml(tokens):
    lines = ["", "    <!-- Khoảng cách -->"]
    lines += [f'    <x:Double x:Key="Space{v}">{v}</x:Double>' for v in tokens["space"]]
    lines += ["", "    <!-- Bo góc -->"]
    for name, v in tokens["radius"].items():
        lines.append(f'    <x:Int32 x:Key="Radius{name}">{v}</x:Int32>')
    lines += ["", "    <!-- Viền, độ lún của nút, vùng chạm tối thiểu -->"]
    lines += [f'    <x:Double x:Key="Size{name}">{v}</x:Double>' for name, v in tokens["size"].items()]
    lines += ["", "    <!-- Cỡ chữ của sáu kiểu Vf -->"]
    lines += [f'    <x:Double x:Key="Font{name}">{v}</x:Double>' for name, v in tokens["font"].items()]
    return xaml("\n".join(lines))


def tokens_cs(tokens):
    def const(name, value, note=""):
        return ([f"    /// <summary>{note}</summary>"] if note else []) + [f"    public const double {name} = {value};"]

    motion = [line for name, spec in tokens["motion"].items() for line in const(name, spec["ms"], f"{spec['use']} (ms).")]
    motion += [line for name, v in tokens["motionScale"].items() for line in const(name, v)]
    design = [line for v in tokens["space"] for line in const(f"Space{v}", v)]
    for prefix, key in (("Radius", "radius"), ("Size", "size"), ("Font", "font")):
        design += [line for name, v in tokens[key].items() for line in const(prefix + name, v)]
    return "\n".join([f"// {NOTE}", "namespace VinaFlash.Mobile.Components;", "", "/// <summary>Thời lượng chuyển động.</summary>",
                      "public static class MotionTokens", "{", *motion, "}", "", "/// <summary>Khoảng cách, bo góc, cỡ chữ cho giao diện dựng bằng C#.</summary>",
                      "public static class DesignTokens", "{", *design, "}", ""])


def css(tokens):
    themes = {"light": [], "dark": []}
    for _, _, value, names in resolve(tokens):
        for name in names:
            for theme, out in themes.items():
                out.append(f"  {name}: {value.get(theme, value.get('value')).lower()};")
    for name, spec in tokens["cssOnly"].items():
        for theme, out in themes.items():
            out.append(f"  {name}: {tokens['radius'][spec[8:-1]]}px;" if isinstance(spec, str) else f"  {name}: {spec[theme]};")
    block = "\n".join([f"/* {NOTE} */", ":root {", *themes["light"], "}", "", ".dark {", *themes["dark"], "}"])
    text = CSS.read_text(encoding="utf-8")
    if START not in text or END not in text:
        raise SystemExit(f"{CSS} thiếu {START} … {END}")
    head, tail = text.split(START)[0], text.split(END)[1]
    return f"{head}{START}\n{block}\n{END}{tail}"


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    tokens = json.loads((ROOT / "design" / "tokens.json").read_text(encoding="utf-8"))
    outputs = {STYLES / "Colors.xaml": colors_xaml(tokens), STYLES / "Tokens.xaml": tokens_xaml(tokens),
               STYLES / "MotionTokens.g.cs": tokens_cs(tokens), CSS: css(tokens)}
    stale = [p for p, text in outputs.items() if not p.exists() or p.read_text(encoding="utf-8") != text]
    if "--check" in sys.argv:
        for path in stale:
            print("Lệch với design/tokens.json:", path.relative_to(ROOT))
        sys.exit(1 if stale else print("Token khớp với nguồn"))
    for path in stale:
        path.write_text(outputs[path], encoding="utf-8", newline="\n")
        print("Đã ghi", path.relative_to(ROOT))


if __name__ == "__main__":
    main()
