"""Flashy cầm cúp, đi mua đồ, cầm dây mạng bị rút. Đồ vật nằm ở rigs/flashy_props.svg."""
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


SCENES = [
    {"name": "idle_cup", "frames": 150, "tracks": {
        "trophy": {**_held(), "move": [(0, [0, 0]), (38, [0, -7]), (75, [0, 0]), (112, [0, -7]), (150, [0, 0])], "rotate": [(0, -3), (75, 5), (150, -3)]},
        "joy_left": _held(), "joy_right": _held(),
        "body": _breathe(150),
        "head": {"rotate": [(0, 5), (75, 1), (150, 5)]},
        "wing_right": {"rotate": [(0, 0), (38, -6), (75, 0), (112, -6), (150, 0)]},
        "wing_left": {"rotate": [(0, 34), (75, 40), (150, 34)]},
        "beak_lower": {"move": [(0, [0, 6], "hold")]},
        "crest": {"rotate": [(0, 4), (75, -5), (150, 4)]},
        "scarf_tail": {"rotate": [(0, 0), (80, -7), (150, 0)]},
    }},
    {"name": "idle_shop", "frames": 180, "tracks": {
        "bag": {**_held(), "rotate": [(0, 5), (45, -5), (90, 5), (135, -5), (180, 5)]},
        "money": {"opacity": [(0, 100, "hold")], "move": [(0, [0, 0], "hold"), (96, [0, 0], "out"), (112, [0, -34], "in"), (128, [0, 0], "hold"), (180, [0, 0])],
                  "scale": [(0, [100, 100], "hold"), (96, [100, 100]), (104, [12, 100]), (112, [100, 100]), (120, [12, 100]), (128, [100, 100], "hold"), (180, [100, 100])]},
        **_blink(58),
        **_look((0, [4, -4], "hold"), (90, [4, -4]), (110, [6, -12]), (130, [4, -4]), (180, [4, -4])),
        "body": _breathe(180),
        "head": {"rotate": [(0, 4), (90, 6), (180, 4)]},
        "wing_right": {"rotate": [(0, 2), (90, 6, "out"), (98, -8), (128, 6), (180, 2)]},
        "wing_left": {"rotate": [(0, -4), (90, 2), (180, -4)]},
        "beak_lower": {"move": [(0, [0, 4], "hold")]},
        "crest": {"rotate": [(0, 4), (90, -5), (180, 4)]},
        "scarf_tail": {"rotate": [(0, 0), (90, -5), (180, 0)]},
    }},
    {"name": "idle_unplugged", "frames": 210, "tracks": {
        "cable": _held(), "socket": _held(), "plug": {**_held(), "rotate": [(0, 0), (52, 7), (105, 0), (210, 0)]},
        **_blink(104, 196),
        **_look((0, [9, -8], "hold"), (92, [9, -8]), (112, [-10, 10], "hold"), (190, [-10, 10]), (210, [9, -8])),
        "body": _breathe(210),
        "head": {"rotate": [(0, 7, "hold"), (88, 7), (114, -8, "hold"), (186, -8), (210, 7)]},
        "wing_right": {"rotate": [(0, 0), (52, 5), (105, 0), (210, 0)]},
        "wing_left": {"rotate": [(0, 0), (110, 0), (150, 5), (210, 0)]},
        "crest": {"rotate": [(0, -4), (94, -4), (122, 8), (190, 5), (210, -4)]},
        "scarf_tail": {"rotate": [(0, 0), (105, -5), (210, 0)]},
    }},
]
