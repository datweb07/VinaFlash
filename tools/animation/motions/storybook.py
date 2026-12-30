"""Bìa truyện lật: quyển truyện nảy nhẹ, bìa quay quanh gáy sang trái, trang trái mở ra, ba dòng chữ chạy ra."""
RIG = "storybook"


def _line(at):
    return {"scale": [(0, [0, 100], "hold"), (at, [0, 100], "out"), (at + 14, [100, 100], "hold")]}


def _spark(at):
    return {"opacity": [(0, 0, "hold"), (at, 0, "out"), (at + 5, 100), (at + 24, 100, "in"), (at + 34, 0, "hold")],
            "scale": [(0, [0, 0], "hold"), (at, [0, 0], "snap"), (at + 10, [125, 125]), (at + 22, [100, 100], "in"), (at + 34, [30, 30], "hold")]}


# Sách đóng thì đứng giữa khung; bìa mở sang trái tới đâu, cả quyển dịch sang phải tới đó
CLOSED = [-68, 0]

SCENES = [
    {"name": "idle_closed", "frames": 2, "tracks": {
        "root": {"move": [(0, CLOSED, "hold")]}, "shadow": {"scale": [(0, [60, 100], "hold")]},
        "line_a": {"scale": [(0, [0, 100], "hold")]}, "line_b": {"scale": [(0, [0, 100], "hold")]}, "line_c": {"scale": [(0, [0, 100], "hold")]}}},

    {"name": "open", "frames": 84, "tracks": {
        "root": {"move": [(0, CLOSED, "hold"), (12, CLOSED, "inout"), (40, [0, 0], "hold")],
                 "scale": [(0, [100, 100], "out"), (6, [103, 94]), (14, [97, 104]), (24, [100, 100], "hold"), (42, [100, 100], "out"), (48, [103, 97]), (58, [100, 100], "hold")]},
        "shadow": {"scale": [(0, [60, 100], "hold"), (12, [60, 100]), (40, [100, 100], "hold")]},
        "cover": {"scale": [(0, [100, 100], "hold"), (12, [100, 100], "in"), (27, [0, 107], "hold")], "opacity": [(0, 100, "hold"), (27, 0, "hold")]},
        "left": {"opacity": [(0, 0, "hold"), (27, 100, "hold")], "scale": [(0, [0, 107], "hold"), (27, [0, 107], "out"), (42, [100, 100], "hold")]},
        "line_a": _line(38), "line_b": _line(44), "line_c": _line(50),
        "spark_a": _spark(42), "spark_b": _spark(48)}},

    {"name": "idle", "frames": 2, "keep": True, "tracks": {}},
]
