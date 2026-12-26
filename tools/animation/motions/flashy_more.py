"""Flashy, các trạng thái ít gặp. Tách file để mỗi file dưới 60 KB và chỉ nạp khi cần."""
from outfits import OUTFITS

RIG = "flashy"
PALETTES = OUTFITS
PAD = (50, 90, 50, 10)

_FLAP = [(0, 70), (7, -8), (15, 70), (22, -8), (30, 70), (37, -8), (45, 70), (52, -8), (60, 70)]


def _held(value, opacity=100):
    return {"opacity": [(0, opacity, "hold")], "scale": [(0, value, "hold")]}


SCENES = [
    {"name": "idle_think", "frames": 150, "tracks": {
        "head": {"rotate": [(0, 9), (75, 12), (150, 9)]},
        "body": {"scale": [(0, [100, 100]), (75, [101, 98.6]), (150, [100, 100])], "rotate": [(0, -2, "hold")]},
        "pupil_left": {"move": [(0, [6, -11]), (60, [7, -12]), (90, [-6, -12]), (130, [-5, -11]), (150, [6, -11])]},
        "pupil_right": {"move": [(0, [6, -11]), (60, [7, -12]), (90, [-6, -12]), (130, [-5, -11]), (150, [6, -11])]},
        "wing_right": {"rotate": [(0, -46), (30, -40), (60, -46), (90, -40), (120, -46), (150, -46)], "move": [(0, [-26, 6], "hold")]},
        "crest": {"rotate": [(0, 6), (80, -3), (150, 6)]},
        "scarf_tail": {"rotate": [(0, 0), (80, -5), (150, 0)]},
    }},
    {"name": "idle_sleep", "frames": 180, "tracks": {
        "shut_left": _held([100, 100]), "shut_right": _held([100, 100]),
        "body": {"scale": [(0, [103, 95]), (90, [100, 100]), (180, [103, 95])]},
        "head": {"rotate": [(0, 10), (90, 7), (180, 10)], "move": [(0, [6, 14]), (90, [5, 8]), (180, [6, 14])]},
        "wing_right": {"rotate": [(0, 104), (90, 99), (180, 104)]},
        "wing_left": {"rotate": [(0, -12), (90, -7), (180, -12)]},
        "crest": {"rotate": [(0, 14), (100, 9), (180, 14)]},
        "scarf_tail": {"rotate": [(0, 0), (100, 3), (180, 0)]},
    }},
    # Vỗ cánh tại chỗ; app tự đưa cả hình bay ngang hoặc thò ra
    {"name": "idle_fly", "frames": 60, "tracks": {
        "root": {"move": [(0, [0, -14]), (15, [0, -24]), (30, [0, -14]), (45, [0, -24]), (60, [0, -14])], "rotate": [(0, 9, "hold")]},
        "shadow": {"opacity": [(0, 0, "hold")]},
        "joy_left": _held([100, 100]), "joy_right": _held([100, 100]),
        "wing_right": {"rotate": _FLAP},
        "wing_left": {"rotate": [(t, 112 - v) for t, v in _FLAP]},
        "head": {"rotate": [(0, -7), (30, -4), (60, -7)]},
        "crest": {"rotate": [(0, -12), (15, -6), (30, -12), (45, -6), (60, -12)]},
        "scarf_tail": {"rotate": [(0, -40), (17, -30), (32, -42), (47, -30), (60, -40)]},
        "tail": {"rotate": [(0, -10), (30, 2), (60, -10)]},
        "beak_lower": {"move": [(0, [0, 6], "hold")]},
        "foot_left": {"rotate": [(0, 24), (30, 32), (60, 24)]},
        "foot_right": {"rotate": [(0, 24), (30, 30), (60, 24)]},
    }},
]
