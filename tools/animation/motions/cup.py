"""Cúp giải đấu (mục 6.5). Lên hạng: cúp cũ chạy shatter, cúp mới chạy assemble rồi idle.

Hết shatter, các mảnh dừng đúng chỗ assemble bắt đầu, nên đổi từ cúp này sang cúp kia không thấy giật.
"""
import math

RIG = "cup"
PAD = (30, 30, 30, 10)

_BASE = ["#FFF3C4", "#FFE27A", "#FFC800", "#E09A00", "#B87400"]
PALETTES = {
    "bronze": dict(zip(_BASE, ["#FFE3C9", "#F2B37E", "#D48A42", "#A9641F", "#7A430F"])),
    "silver": dict(zip(_BASE, ["#FFFFFF", "#E6EDF1", "#BCC9D0", "#8E9FA8", "#64757E"])),
    "gold": {},
    "platinum": dict(zip(_BASE, ["#E4F7FF", "#A6E4FF", "#45BFF8", "#1690D2", "#0C608E"])),
    "diamond": dict(zip(_BASE, ["#F8E8FF", "#EBCBFF", "#CE82FF", "#A25BD6", "#6B2FA0"])),
}
# Số sao theo hạng: người khó phân biệt màu vẫn nhận ra
PARTS = {"bronze": ["stars_1"], "silver": ["stars_2"], "gold": ["stars_3"], "platinum": ["stars_4"], "diamond": ["stars_5"], "": ["stars_3"]}

WHOLE = ["shadow", "handles", "foot", "bowl"]
# Chỗ lơ lửng của từng mảnh so với vị trí trong cúp, và góc xoay
RING = [(-78, -34, -80), (6, -72, 60), (82, -40, 95), (-88, 24, 70), (-20, -30, -120), (86, 30, -70), (-66, 62, 110), (64, 58, -95), (4, 26, 45)]


def _shards(kind):
    tracks = {}
    for i, (x, y, turn) in enumerate(RING):
        lag = (i * 5) % 9 / 2
        if kind == "shatter":
            tracks[f"shard_{i}"] = {
                "opacity": [(0, 0, "hold"), (15, 100, "hold")],
                "move": [(0, [0, 0], "hold"), (15, [0, 0], "snap"), (30 + lag, [x * 1.22, y * 1.22]), (48, [x, y])],
                "rotate": [(0, 0, "hold"), (15, 0, "out"), (48, turn)],
                "scale": [(0, [100, 100], "hold"), (15, [100, 100], "out"), (48, [62, 62])]}
        else:
            tracks[f"shard_{i}"] = {
                "opacity": [(0, 100, "hold"), (22, 0, "hold")],
                "move": [(0, [x, y], "inout"), (6 + lag, [x * 1.14, y * 1.14], "in"), (21, [0, 0], "hold")],
                "rotate": [(0, turn, "inout"), (21, 0, "hold")],
                "scale": [(0, [62, 62], "in"), (21, [100, 100], "hold")]}
    return tracks


def _twinkle(start):
    return {f"spark_{k}": {"opacity": [(0, 0, "hold"), (start + i * 6, 0, "out"), (start + 7 + i * 6, 100), (start + 26 + i * 4, 0)],
                           "scale": [(0, [20, 20], "hold"), (start + i * 6, [20, 20], "snap"), (start + 12 + i * 6, [118, 118]), (start + 26 + i * 4, [30, 30])]}
            for i, k in enumerate("abc")}


SWEEP = {"opacity": lambda a, b: [(0, 0, "hold"), (a, 100, "hold"), (b, 0, "hold")]}

SCENES = [
    # Đứng yên: thở nhẹ, giữa vòng có vệt sáng quét và ba đốm lấp lánh
    {"name": "idle", "frames": 210, "tracks": {
        "root": {"scale": [(0, [100, 100]), (52, [100.8, 98.8]), (105, [99.6, 100.8]), (210, [100, 100])]},
        "sheen": {"opacity": SWEEP["opacity"](96, 134), "move": [(0, [-130, 0], "hold"), (96, [-130, 0], "inout"), (134, [130, 0], "hold")]},
        **_twinkle(112)}},

    # Cúp cũ rung lên, lóe sáng rồi vỡ thành các mảnh lơ lửng
    {"name": "shatter", "frames": 48, "tracks": {
        "root": {"rotate": [(0, 0, "out"), (3, -2.4), (6, 2.8), (9, -3.4), (12, 3.6), (15, 0, "hold")],
                 "scale": [(0, [100, 100], "in"), (12, [94, 95], "out"), (15, [104, 104], "hold"), (16, [100, 100], "hold")]},
        "flash": {"opacity": [(0, 0, "in"), (14, 100, "hold"), (15, 100, "out"), (24, 0)], "scale": [(0, [100, 100], "hold"), (15, [100, 100], "out"), (24, [118, 118])]},
        **{part: {"opacity": [(0, 100, "hold"), (15, 0, "hold")]} for part in WHOLE},
        **{f"stars_{n}": {"opacity": [(0, 100, "hold"), (15, 0, "hold")]} for n in range(1, 6)},
        **_shards("shatter")}},

    # Mảnh sáng hút vào nhau, lóe lên, cúp mới bật ra vượt đà rồi đứng yên. Đỉnh ở khung 22.
    {"name": "assemble", "frames": 84, "tracks": {
        "root": {"scale": [(0, [100, 100], "hold"), (22, [84, 84], "snap"), (32, [112, 112]), (41, [96, 95]), (50, [101.6, 102]), (60, [100, 100])],
                 "rotate": [(0, 0, "hold"), (22, 0, "out"), (32, -3), (42, 2), (52, 0)]},
        "flash": {"opacity": [(0, 0, "hold"), (13, 0, "in"), (22, 100, "out"), (32, 0)], "scale": [(0, [100, 100], "hold")]},
        **{part: {"opacity": [(0, 0, "hold"), (22, 100, "hold")]} for part in WHOLE},
        **{f"stars_{n}": {"opacity": [(0, 0, "hold"), (22, 100, "hold")],
                          "scale": [(0, [30, 30], "hold"), (26, [30, 30], "snap"), (37, [120, 120]), (46, [94, 94]), (54, [100, 100])]} for n in range(1, 6)},
        "handles": {"opacity": [(0, 0, "hold"), (22, 100, "hold")], "scale": [(0, [86, 100], "hold"), (22, [86, 100], "snap"), (34, [106, 98]), (46, [98, 101]), (56, [100, 100])]},
        "sheen": {"opacity": SWEEP["opacity"](46, 74), "move": [(0, [-130, 0], "hold"), (46, [-130, 0], "inout"), (74, [130, 0], "hold")]},
        **_shards("assemble"), **_twinkle(34)}},

    # Trụ hạng, xuống hạng: cúp nhô lên nhẹ nhàng, không vỡ, không lóe
    {"name": "rise", "frames": 48, "tracks": {
        "root": {"move": [(0, [0, 46], "out"), (20, [0, -5]), (32, [0, 1]), (42, [0, 0])], "scale": [(0, [88, 88], "out"), (20, [102, 102]), (32, [99, 100]), (42, [100, 100])]},
        **{part: {"opacity": [(0, 0, "out"), (10, 100, "hold")]} for part in WHOLE},
        **{f"stars_{n}": {"opacity": [(0, 0, "hold"), (6, 0, "out"), (16, 100, "hold")]} for n in range(1, 6)}}},
]
