"""Flashy đọc sách, nghe nhạc, ôm quà. Đồ vật nằm ở rigs/flashy_props.svg; tách file để chỉ trang nào cần mới nạp."""
from outfits import OUTFITS

RIG = "flashy"
PALETTES = OUTFITS
EXTRA = "flashy_props"
DROP = ("hat_santa", "hat_khan", "hat_conical")  # các dáng này không đội mũ sự kiện
PAD = (50, 90, 50, 10)


def _held(value=(100, 100)):
    return {"opacity": [(0, 100, "hold")], "scale": [(0, list(value), "hold")]}


def _blink(*at):
    opacity = [(0, 0, "hold")]
    for t in at:
        opacity += [(t, 100, "hold"), (t + 7, 0, "hold")]
    return {"shut_left": {"opacity": opacity}, "shut_right": {"opacity": opacity}}


def _look(*keys):
    return {"pupil_left": {"move": list(keys)}, "pupil_right": {"move": list(keys)}}


def _breathe(end):
    return {"scale": [(0, [100, 100]), (end // 2, [101.2, 98.6]), (end, [100, 100])]}


def _float(start, end, dx):
    """Nốt nhạc bay lên rồi tan."""
    mid = (start + end) // 2
    return {"opacity": [(0, 0, "hold"), (start, 0), (start + 14, 100, "hold"), (mid + 10, 100), (end, 0, "hold")],
            "move": [(0, [0, 16], "hold"), (start, [0, 16], "linear"), (end, [dx, -44], "hold")],
            "rotate": [(0, -10, "hold"), (start, -10), (mid, 12), (end, -8, "hold")]}


SCENES = [
    {"name": "idle_read", "frames": 210, "tracks": {
        "book": {**_held(), "rotate": [(0, 0), (105, 1.5), (210, 0)]},
        **_blink(112),
        **_look((0, [-9, 10]), (62, [7, 10], "snap"), (76, [-9, 12]), (140, [7, 12], "snap"), (156, [-9, 10], "hold"), (210, [-9, 10])),
        "lid_left": {"move": [(0, [0, 9], "hold")]}, "lid_right": {"move": [(0, [0, 9], "hold")]},
        "body": _breathe(210),
        "head": {"rotate": [(0, -3), (70, 3), (84, -3), (150, 3), (210, -3)], "move": [(0, [0, 6], "hold")]},
        "wing_left": {"rotate": [(0, -44), (105, -41), (210, -44)]},
        "wing_right": {"rotate": [(0, 150), (105, 147), (210, 150)]},
        "crest": {"rotate": [(0, 3), (105, -4), (210, 3)]},
        "scarf_tail": {"rotate": [(0, -58), (110, -64), (210, -58)]},
    }},
    {"name": "idle_listen", "frames": 120, "tracks": {
        "headphones": _held(),
        "note_a": _float(4, 76, 14), "note_b": _float(50, 118, -12),
        "joy_left": _held(), "joy_right": _held(),
        "body": {"rotate": [(0, -3), (30, 3), (60, -3), (90, 3), (120, -3)], "scale": [(0, [102, 97]), (15, [99, 102]), (30, [102, 97]), (45, [99, 102]), (60, [102, 97]), (75, [99, 102]), (90, [102, 97]), (105, [99, 102]), (120, [102, 97])]},
        "head": {"rotate": [(0, 7), (30, -7), (60, 7), (90, -7), (120, 7)]},
        "wing_left": {"rotate": [(0, 8), (30, 30), (60, 8), (90, 30), (120, 8)]},
        "wing_right": {"rotate": [(0, 74), (30, 54), (60, 74), (90, 54), (120, 74)]},
        "foot_right": {"rotate": [(0, 0), (15, -14), (30, 0), (45, -14), (60, 0), (75, -14), (90, 0), (105, -14), (120, 0)]},
        "crest": {"rotate": [(0, -8), (34, 8), (64, -8), (94, 8), (120, -8)]},
        "scarf_tail": {"rotate": [(0, 6), (34, -8), (64, 6), (94, -8), (120, 6)]},
        "tail": {"rotate": [(0, 5), (30, -5), (60, 5), (90, -5), (120, 5)]},
    }},
    {"name": "idle_gift", "frames": 150, "tracks": {
        "present": {**_held(), "rotate": [(0, -3), (75, 3), (150, -3)]},
        "joy_left": _held(), "joy_right": _held(),
        "body": {"rotate": [(0, -3), (75, 3), (150, -3)]},
        "head": {"rotate": [(0, 6), (75, -6), (150, 6)], "move": [(0, [0, 4], "hold")]},
        "wing_left": {"rotate": [(0, -46), (75, -50), (150, -46)]},
        "wing_right": {"rotate": [(0, 154), (75, 158), (150, 154)]},
        "beak_lower": {"move": [(0, [0, 5], "hold")]},
        "crest": {"rotate": [(0, 5), (80, -6), (150, 5)]},
        "scarf_tail": {"rotate": [(0, -58), (80, -64), (150, -58)]},
        "tail": {"rotate": [(0, 6), (38, -6), (75, 6), (112, -6), (150, 6)]},
    }},
]
