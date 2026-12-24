"""Ngọn lửa chuỗi ngày (mục 6.3): idle_off -> ignite -> idle_on. Khiên cứu chuỗi: thaw -> idle_on."""
RIG = "flame"
PAD = (30, 50, 30, 10)

HOT = ("outer", "middle", "core")
EMBERS = {"ember_a": (-34, -70, 20), "ember_b": (30, -64, 23), "ember_c": (10, -46, 21), "ember_d": (-46, -52, 25), "ember_e": (44, -60, 27)}


def burst(start):
    """Lửa bật cao rồi lắng; ba lớp lệch nhau khoảng 50 ms, tàn lửa văng theo."""
    tracks = {}
    for i, (part, peak) in enumerate(zip(HOT, (128, 122, 116))):
        s = start + i * 3
        tracks[part] = {
            "opacity": [(0, 0, "hold"), (s, 100, "hold")],
            "scale": [(0, [30, 12], "hold"), (s, [30, 12], "snap"), (s + 10, [92, peak]), (s + 19, [108, 90]), (s + 28, [97, 105]), (s + 38, [100, 100])],
            "rotate": [(0, 0, "hold"), (s, 0, "out"), (s + 10, -4 + i * 3), (s + 20, 4 - i * 2), (s + 32, 0)],
        }
    for name, (dx, dy, delay) in EMBERS.items():
        t = start + delay - 18
        tracks[name] = {
            "opacity": [(0, 0, "hold"), (t, 100, "hold"), (t + 14, 100, "in"), (t + 34, 0)],
            "move": [(0, [0, 40], "hold"), (t, [0, 40], "out"), (t + 34, [dx, dy])],
            "scale": [(0, [130, 130], "hold"), (t, [130, 130], "in"), (t + 34, [40, 40])],
        }
    tracks["halo"] = {"opacity": [(0, 0, "hold"), (start, 0, "out"), (start + 10, 100), (start + 40, 70)],
                      "scale": [(0, [40, 40], "hold"), (start, [40, 40], "snap"), (start + 14, [116, 116]), (start + 34, [100, 100])]}
    return tracks


def flicker(low, high, phase):
    return [(0, [100, 100]), (30 + phase, [100 - low, 100 + high]), (62 + phase, [100 + low, 100 - high * 0.6]), (92, [100 - low * 0.6, 100 + high * 0.5]), (120, [100, 100])]


SCENES = [
    {"name": "idle_off", "frames": 2, "tracks": {}},

    # Xám rung nhẹ, chụm lại 200 ms rồi bùng cháy ở khung 30: tiếng, rung và số ngày bám vào đây
    {"name": "ignite", "frames": 90, "tracks": {
        **burst(30),
        "cold": {"rotate": [(0, 0), (4, -3), (8, 3), (12, -3), (16, 2), (19, 0)],
                 "scale": [(0, [100, 100], "hold"), (18, [100, 100], "out"), (30, [122, 58], "hold")],
                 "opacity": [(0, 100, "hold"), (30, 0, "hold")]},
        "shadow": {"scale": [(0, [100, 100], "hold"), (18, [100, 100], "out"), (30, [118, 100], "snap"), (40, [86, 100]), (62, [100, 100])]},
    }},

    # Cháy đều: thân, ruột và lõi lệch pha nhau
    {"name": "idle_on", "frames": 120, "tracks": {
        "cold": {"opacity": [(0, 0, "hold")]},
        "halo": {"opacity": [(0, 70), (60, 100), (120, 70)], "scale": [(0, [100, 100]), (60, [105, 105]), (120, [100, 100])]},
        "outer": {"opacity": [(0, 100, "hold")], "scale": flicker(2.5, 5, 0), "rotate": [(0, 0), (34, -1.6), (78, 1.8), (120, 0)]},
        "middle": {"opacity": [(0, 100, "hold")], "scale": flicker(3, 7, 5), "rotate": [(0, 0), (42, 2), (86, -2), (120, 0)]},
        "core": {"opacity": [(0, 100, "hold")], "scale": flicker(4, 9, 9)},
        "ember_c": {"opacity": [(0, 0, "hold"), (20, 0, "out"), (30, 100), (66, 0)], "move": [(0, [0, 20], "hold"), (20, [0, 20], "out"), (66, [12, -34])]},
        "ember_a": {"opacity": [(0, 0, "hold"), (64, 0, "out"), (74, 90), (108, 0)], "move": [(0, [10, 24], "hold"), (64, [10, 24], "out"), (108, [-10, -30])]},
    }},

    # Lửa đang đóng băng: nứt (khung 34), vỡ (khung 62), lửa bùng lại
    {"name": "thaw", "frames": 120, "tracks": {
        **burst(62),
        "root": {"rotate": [(0, 0, "hold"), (22, 0, "out"), (26, -2.5), (30, 2.5), (34, -1.5), (38, 0, "hold"), (48, 0, "out"), (52, 3), (56, -3), (60, 0)]},
        "cold": {"scale": [(0, [84, 84], "hold")], "opacity": [(0, 100, "hold"), (62, 0, "hold")]},
        "ice_left": {"opacity": [(0, 100, "hold"), (62, 100, "in"), (88, 0)], "move": [(0, [0, 0], "hold"), (62, [0, 0], "out"), (88, [-64, 26])],
                     "rotate": [(0, 0, "hold"), (62, 0, "out"), (88, -38)]},
        "ice_right": {"opacity": [(0, 100, "hold"), (62, 100, "in"), (88, 0)], "move": [(0, [0, 0], "hold"), (62, [0, 0], "out"), (88, [66, 20])],
                      "rotate": [(0, 0, "hold"), (62, 0, "out"), (88, 42)]},
        "ice_base": {"opacity": [(0, 100, "hold"), (62, 100, "in"), (84, 0)], "move": [(0, [0, 0], "hold"), (62, [0, 0], "out"), (84, [0, 14])]},
        "crack": {"opacity": [(0, 0, "hold"), (34, 0, "out"), (38, 100, "hold"), (62, 0, "hold")], "scale": [(0, [100, 20], "hold"), (34, [100, 20], "snap"), (44, [100, 100])]},
    }},
]
