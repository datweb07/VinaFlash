"""Đọc hình gốc (rigs/*.svg) thành các bộ phận Lottie. Chỉ hỗ trợ phần SVG mà Skottie vẽ giống hệt:
path, rect, circle, ellipse; màu đặc, gradient tuyến tính, độ mờ, viền."""
import math
import re
import xml.etree.ElementTree as ET

NS = "{http://www.w3.org/2000/svg}"


def r(value, digits=2):
    value = round(float(value), digits)
    return int(value) if value == int(value) else value


def rgb(hex_color):
    h = hex_color.lstrip("#")
    if len(h) == 3:
        h = "".join(c * 2 for c in h)
    return [round(int(h[i:i + 2], 16) / 255, 4) for i in (0, 2, 4)]


def _arc(x1, y1, rx, ry, phi, large, sweep, x2, y2):
    """Cung tròn SVG -> các đoạn Bezier bậc ba."""
    if rx == 0 or ry == 0 or (x1 == x2 and y1 == y2):
        return [((x1, y1), (x2, y2), (x2, y2))]
    phi = math.radians(phi)
    cp, sp = math.cos(phi), math.sin(phi)
    dx, dy = (x1 - x2) / 2, (y1 - y2) / 2
    px, py = cp * dx + sp * dy, -sp * dx + cp * dy
    rx, ry = abs(rx), abs(ry)
    scale = px * px / (rx * rx) + py * py / (ry * ry)
    if scale > 1:
        rx, ry = rx * math.sqrt(scale), ry * math.sqrt(scale)
    num = rx * rx * ry * ry - rx * rx * py * py - ry * ry * px * px
    den = rx * rx * py * py + ry * ry * px * px
    k = (-1 if large == sweep else 1) * math.sqrt(max(0, num / den)) if den else 0
    cxp, cyp = k * rx * py / ry, -k * ry * px / rx
    cx, cy = cp * cxp - sp * cyp + (x1 + x2) / 2, sp * cxp + cp * cyp + (y1 + y2) / 2
    a1 = math.atan2((py - cyp) / ry, (px - cxp) / rx)
    a2 = math.atan2((-py - cyp) / ry, (-px - cxp) / rx)
    delta = a2 - a1
    if sweep and delta < 0:
        delta += 2 * math.pi
    if not sweep and delta > 0:
        delta -= 2 * math.pi
    steps = max(1, math.ceil(abs(delta) / (math.pi / 2) - 1e-9))
    out, seg = [], delta / steps
    alpha = 4 / 3 * math.tan(seg / 4)

    def point(a, da=0.0):
        x, y = rx * (math.cos(a) - da * math.sin(a)), ry * (math.sin(a) + da * math.cos(a))
        return cp * x - sp * y + cx, sp * x + cp * y + cy

    for i in range(steps):
        s, e = a1 + i * seg, a1 + (i + 1) * seg
        out.append((point(s, alpha), point(e, -alpha), point(e)))
    return out


def parse_path(d):
    """Trả về danh sách đường: (điểm, tay cầm vào, tay cầm ra, khép kín), tay cầm tương đối như Lottie."""
    tokens = re.findall(r"[A-Za-z]|-?(?:\d+\.\d+|\.\d+|\d+)(?:e-?\d+)?", d)
    paths, cur, i, cmd = [], None, 0, None
    x = y = sx = sy = 0.0

    def num():
        nonlocal i
        i += 1
        return float(tokens[i - 1])

    def curve(c1, c2, p):
        nonlocal x, y
        cur["o"][-1] = [c1[0] - x, c1[1] - y]
        cur["v"].append([p[0], p[1]])
        cur["i"].append([c2[0] - p[0], c2[1] - p[1]])
        cur["o"].append([0, 0])
        x, y = p

    while i < len(tokens):
        if tokens[i].isalpha():
            cmd = tokens[i]
            i += 1
        rel, op = cmd.islower(), cmd.upper()
        ox, oy = (x, y) if rel else (0, 0)
        if op == "M":
            x, y = ox + num(), oy + num()
            sx, sy = x, y
            cur = {"v": [[x, y]], "i": [[0, 0]], "o": [[0, 0]], "c": False}
            paths.append(cur)
            cmd = "l" if rel else "L"
        elif op == "L":
            p = (ox + num(), oy + num())
            curve((x, y), p, p)
        elif op == "H":
            p = (ox + num(), y)
            curve((x, y), p, p)
        elif op == "V":
            p = (x, oy + num())
            curve((x, y), p, p)
        elif op == "C":
            c1, c2, p = [(ox + num(), oy + num()) for _ in range(3)]
            curve(c1, c2, p)
        elif op == "Q":
            q, p = [(ox + num(), oy + num()) for _ in range(2)]
            curve((x + 2 / 3 * (q[0] - x), y + 2 / 3 * (q[1] - y)),
                  (p[0] + 2 / 3 * (q[0] - p[0]), p[1] + 2 / 3 * (q[1] - p[1])), p)
        elif op == "A":
            a = [num() for _ in range(5)]
            p = (ox + num(), oy + num())
            for c1, c2, e in _arc(x, y, *a, *p):
                curve(c1, c2, e)
        elif op == "Z":
            cur["c"] = True
            if len(cur["v"]) > 1 and math.dist(cur["v"][0], cur["v"][-1]) < 0.01:
                cur["i"][0] = cur["i"][-1]
                for key in "vio":
                    cur[key].pop()
            x, y = sx, sy
        else:
            raise ValueError(f"Lệnh path chưa hỗ trợ: {cmd}")
    return paths


def _gradient(el):
    stops = el.findall(NS + "stop")
    offsets = [float(s.get("offset")) for s in stops]
    colors = [v for o, s in zip(offsets, stops) for v in (r(o, 3), *rgb(s.get("stop-color")))]
    alphas = [float(s.get("stop-opacity", 1)) for s in stops]
    if any(a < 1 for a in alphas):
        colors += [v for o, a in zip(offsets, alphas) for v in (r(o, 3), a)]
    points = [float(el.get(k)) for k in ("x1", "y1", "x2", "y2")]
    return {"count": len(stops), "k": colors, "s": points[:2], "e": points[2:]}


def _shape(el, gradients):
    tag = el.tag.replace(NS, "")
    get = lambda k, d=0: float(el.get(k, d))
    items = []
    if tag == "path":
        for p in parse_path(el.get("d")):
            k = {key: [[r(a), r(b)] for a, b in p[key]] for key in "iov"}
            items.append({"ty": "sh", "ks": {"a": 0, "k": {**k, "c": p["c"]}}})
    elif tag in ("circle", "ellipse"):
        rx, ry = (get("r"), get("r")) if tag == "circle" else (get("rx"), get("ry"))
        items.append({"ty": "el", "p": {"a": 0, "k": [r(get("cx")), r(get("cy"))]}, "s": {"a": 0, "k": [r(rx * 2), r(ry * 2)]}})
    elif tag == "rect":
        w, h = get("width"), get("height")
        items.append({"ty": "rc", "p": {"a": 0, "k": [r(get("x") + w / 2), r(get("y") + h / 2)]},
                      "s": {"a": 0, "k": [r(w), r(h)]}, "r": {"a": 0, "k": r(get("rx"))}})
    else:
        raise ValueError(f"Phần tử chưa hỗ trợ: {tag}")

    fill = el.get("fill", "#000000")
    if fill.startswith("url("):
        g = gradients[fill[5:-1]]
        items.append({"ty": "gf", "o": {"a": 0, "k": r(get("fill-opacity", 1) * 100)}, "r": 1, "t": 1,
                      "g": {"p": g["count"], "k": {"a": 0, "k": g["k"]}},
                      "s": {"a": 0, "k": g["s"]}, "e": {"a": 0, "k": g["e"]}})
    elif fill != "none":
        items.append({"ty": "fl", "c": {"a": 0, "k": rgb(fill) + [1]}, "o": {"a": 0, "k": r(get("fill-opacity", 1) * 100)}, "r": 1})
    if el.get("stroke"):
        caps = {"butt": 1, "round": 2, "square": 3}
        items.append({"ty": "st", "c": {"a": 0, "k": rgb(el.get("stroke")) + [1]}, "o": {"a": 0, "k": r(get("stroke-opacity", 1) * 100)},
                      "w": {"a": 0, "k": r(get("stroke-width", 1))}, "lc": caps[el.get("stroke-linecap", "butt")], "lj": 2})
    items.append({"ty": "tr", "p": {"a": 0, "k": [0, 0]}, "a": {"a": 0, "k": [0, 0]}, "s": {"a": 0, "k": [100, 100]},
                  "r": {"a": 0, "k": 0}, "o": {"a": 0, "k": 100}})
    return {"ty": "gr", "it": items}


def load(path):
    """Các bộ phận theo thứ tự vẽ (dưới lên trên)."""
    root = ET.parse(path).getroot()
    gradients = {g.get("id"): _gradient(g) for g in root.iter(NS + "linearGradient")}
    size = [float(v) for v in root.get("viewBox").split()][2:]
    parts = []
    for g in root.findall(NS + "g"):
        pivot = [float(v) for v in g.get("data-pivot").split(",")]
        shapes = [_shape(el, gradients) for el in g if isinstance(el.tag, str)]
        parts.append({"id": g.get("id"), "pivot": pivot, "parent": g.get("data-parent"),
                      "hidden": g.get("data-hidden") == "true", "optional": g.get("data-optional") == "true",
                      "matte": g.get("data-matte"), "after": g.get("data-after"), "shapes": shapes[::-1]})
    return size, parts
