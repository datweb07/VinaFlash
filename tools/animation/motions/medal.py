"""Huy hiệu (mục 6.5): rơi xuống, xoay một vòng, vệt sáng quét qua."""
RIG = "medal"
PAD = (20, 20, 20, 0)

_BASE = ["#FFF4E6", "#FFE9D2", "#F7C08F", "#E39A55", "#CD7F32", "#B56A24", "#9E5A1C", "#8A4C14", "#7A430F"]
PALETTES = {
    "bronze": {},
    "silver": dict(zip(_BASE, ["#FFFFFF", "#FFFFFF", "#EDF3F6", "#C9D4DA", "#AEBCC4", "#94A4AD", "#7D8E97", "#6F8089", "#55656D"])),
    "gold": dict(zip(_BASE, ["#FFFBEA", "#FFF6D6", "#FFEB9C", "#FFD43B", "#FFC800", "#E9AC00", "#D08E00", "#B87400", "#935A00"])),
    "diamond": dict(zip(_BASE, ["#FFFFFF", "#FBF0FF", "#EBCBFF", "#D79BFF", "#CE82FF", "#B067E6", "#8F48C4", "#7C39B0", "#5B2487"])),
}


def _turn(start, end, lift=0):
    """Một vòng quanh trục dọc: bề ngang co về 0, lật mặt, rồi mở lại."""
    q = (end - start) / 4
    return [(0, [100, 100], "hold"), (start, [100, 100], "in"), (start + q, [2, 100 + lift], "out"), (start + 2 * q, [-100, 100 + lift], "in"),
            (start + 3 * q, [2, 100 + lift], "out"), (end, [108, 97]), (end + 9, [97, 101.5]), (end + 18, [100, 100])]


def _sweep(a, b):
    return {"opacity": [(0, 0, "hold"), (a, 100, "hold"), (b, 0, "hold")], "move": [(0, [-170, 0], "hold"), (a, [-170, 0], "inout"), (b, [170, 0], "hold")]}


def _twinkle(start):
    return {f"spark_{k}": {"opacity": [(0, 0, "hold"), (start + i * 6, 0, "out"), (start + 7 + i * 6, 100), (start + 28 + i * 4, 0)],
                           "scale": [(0, [20, 20], "hold"), (start + i * 6, [20, 20], "snap"), (start + 12 + i * 6, [120, 120]), (start + 28 + i * 4, [30, 30])]}
            for i, k in enumerate("abc")}


SCENES = [
    # Treo yên: đung đưa rất nhẹ, giữa vòng vệt sáng quét một lần
    {"name": "idle", "frames": 240, "tracks": {
        "root": {"rotate": [(0, 0), (60, 1.3), (180, -1.3), (240, 0)]},
        "disc": {"rotate": [(0, 0), (72, 1.2), (192, -1.2), (240, 0)]},
        "sheen": _sweep(110, 152), **_twinkle(128)}},

    # Rơi (0-16; đường rơi do màn hình kéo từ mép trên, xem Motion.DropIn), chạm và nảy, xoay một vòng (24-60), vệt sáng (76-104). Đỉnh ở khung 16.
    {"name": "drop", "frames": 114, "tracks": {
        "root": {"move": [(0, [0, 0], "hold"), (16, [0, 14], "out"), (24, [0, -16]), (33, [0, 5]), (42, [0, 0])],
                 "rotate": [(0, -9, "in"), (16, 5, "out"), (27, -4), (40, 2.4), (54, -1), (68, 0)]},
        "ribbon": {"scale": [(0, [100, 108], "in"), (16, [104, 92], "out"), (24, [98, 104]), (34, [100, 100])]},
        "disc": {"scale": [(0, [100, 100], "in"), (16, [112, 90], "out"), (22, [96, 105]), *_turn(27, 63, 3)[1:]],
                 "rotate": [(0, 8, "in"), (16, -7, "out"), (28, 4), (42, 0)]},
        "shadow": {"opacity": [(0, 0, "hold"), (11, 0, "in"), (16, 100)], "scale": [(0, [50, 60], "in"), (16, [112, 100], "out"), (26, [92, 96]), (42, [100, 100])]},
        "sheen": _sweep(72, 104), **_twinkle(64)}},
]
