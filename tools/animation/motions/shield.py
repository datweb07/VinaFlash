"""Khiên giữ chuỗi: gió thổi làm ngọn lửa rạp xuống, khiên băng áp vào chắn, lửa đứng thẳng lại phía sau khiên."""
RIG = "shield"

_FLICKER = {"scale": [(0, [100, 100]), (20, [96, 104]), (44, [102, 98]), (70, [97, 103]), (96, [101, 99]), (120, [100, 100])],
            "rotate": [(0, 0), (30, 2), (64, -2), (92, 1.5), (120, 0)]}


# Độ mờ không truyền từ khiên sang phần bên trong nên từng lớp phải tự hiện cùng lúc
_SHOWN = {"opacity": [(0, 0, "hold"), (38, 100, "hold")]}


def _gust(start):
    return {"opacity": [(0, 0, "hold"), (start, 0, "out"), (start + 6, 80), (start + 18, 80, "in"), (start + 26, 0, "hold")],
            "move": [(0, [30, 0], "hold"), (start, [30, 0], "linear"), (start + 26, [-120, 0], "hold")]}


def _spark(at):
    return {"opacity": [(0, 0, "hold"), (at, 0, "out"), (at + 5, 100), (110, 80)],
            "scale": [(0, [0, 0], "hold"), (at, [0, 0], "snap"), (at + 10, [128, 128]), (at + 20, [100, 100])]}


SCENES = [
    {"name": "guard", "frames": 110, "tracks": {
        "gust_a": _gust(2), "gust_b": _gust(9),
        "flame": {"rotate": [(0, 0, "out"), (10, -14), (16, -20), (22, -16), (30, -24), (36, -10, "hold")],
                  "scale": [(0, [100, 100], "out"), (16, [92, 78]), (30, [86, 62]), (38, [84, 70], "hold")],
                  "opacity": [(0, 100, "hold"), (38, 0, "hold")]},
        "ice": _SHOWN,
        "shield": {**_SHOWN,
                   "scale": [(0, [126, 126], "hold"), (34, [126, 126], "in"), (43, [94, 94], "out"), (51, [105, 105]), (60, [99, 99]), (68, [100, 100], "hold")],
                   "rotate": [(0, -7, "hold"), (34, -7, "in"), (43, 2, "out"), (52, -1.5), (62, 0, "hold")]},
        "inner": {**_SHOWN, "scale": [(0, [84, 62], "hold"), (44, [84, 62], "snap"), (58, [94, 114]), (68, [104, 94]), (80, [100, 100], "hold")],
                  "rotate": [(0, -14, "hold"), (44, -14, "snap"), (58, 5), (70, -2), (80, 0, "hold")]},
        "root": {"scale": [(0, [100, 100], "hold"), (42, [100, 100], "out"), (47, [105, 94]), (56, [98, 102]), (66, [100, 100], "hold")]},
        "shine": {"opacity": [(0, 0, "hold"), (62, 0, "out"), (66, 100), (84, 100, "in"), (90, 0, "hold")], "move": [(0, [-90, 0], "hold"), (62, [-90, 0], "inout"), (90, [150, 0], "hold")]},
        "spark_a": _spark(48), "spark_b": _spark(56)}},

    {"name": "idle", "frames": 120, "keep": True, "tracks": {
        "inner": {**_FLICKER, "opacity": [(0, 100, "hold")]},
        "spark_a": {"opacity": [(0, 80), (40, 10), (80, 100), (120, 80)], "scale": [(0, [100, 100]), (40, [44, 44]), (80, [114, 114]), (120, [100, 100])]},
        "spark_b": {"opacity": [(0, 80), (30, 100), (76, 10), (120, 80)], "scale": [(0, [100, 100]), (30, [112, 112]), (76, [40, 40]), (120, [100, 100])]}}},
]
