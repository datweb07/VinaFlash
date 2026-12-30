"""Kim cương về ví sau khi nạp: ba viên rơi nối nhau, mỗi viên vào ví thì ví nhún một cái, viên cuối đọng lại ở miệng ví."""
RIG = "wallet"


def _fall(start, spin):
    """Rơi từ trên mép khung, chìm vào ví rồi nổi lên lại một chút. Mười hai khung sau khi rơi thì chạm."""
    hit = start + 16
    return {"opacity": [(0, 0, "hold"), (start, 0, "out"), (start + 4, 100, "hold")],
            "move": [(0, [0, -210], "hold"), (start, [0, -210], "in"), (hit, [0, 26], "out"), (hit + 12, [0, -5]), (hit + 22, [0, 0], "hold")],
            "rotate": [(0, spin, "hold"), (start, spin, "in"), (hit, 0, "out"), (hit + 12, -spin / 5), (hit + 22, 0, "hold")]}


def _bump(*hits):
    scale, shadow = [(0, [100, 100], "hold")], [(0, [100, 100], "hold")]
    for hit, deep in hits:
        scale += [(hit - 1, [100, 100], "out"), (hit + 5, [100 + deep, 100 - deep]), (hit + 12, [100 - deep * 0.4, 100 + deep * 0.5])]
        shadow += [(hit - 1, [100, 100], "out"), (hit + 5, [100 + deep, 100]), (hit + 12, [98, 100])]
    end = hits[-1][0] + 24
    return {"root": {"scale": [*scale, (end, [100, 100])]}, "shadow": {"scale": [*shadow, (end, [100, 100])]}}


def _spark(at):
    return {"opacity": [(0, 0, "hold"), (at, 0, "out"), (at + 5, 100), (120, 85)],
            "scale": [(0, [0, 0], "hold"), (at, [0, 0], "snap"), (at + 10, [128, 128]), (at + 20, [100, 100])]}


SCENES = [
    {"name": "arrive", "frames": 120, "tracks": {
        "gem_a": _fall(4, -40), "gem_b": _fall(22, 35), "gem_c": _fall(42, -30),
        **_bump((20, 5), (38, 6), (58, 9)),
        "clasp": {"rotate": [(0, 0, "hold"), (58, 0, "out"), (64, 6), (72, -4), (82, 0)]},
        "spark_a": _spark(62), "spark_b": _spark(67), "spark_c": _spark(73)}},

    {"name": "idle", "frames": 150, "keep": True, "tracks": {
        "root": {"scale": [(0, [100, 100]), (75, [100.8, 98.8]), (150, [100, 100])]},
        "gem_c": {"opacity": [(0, 100, "hold")], "move": [(0, [0, 0]), (75, [0, -5]), (150, [0, 0])], "rotate": [(0, 0), (75, 3), (150, 0)]},
        "spark_a": {"opacity": [(0, 85), (40, 15), (85, 100), (150, 85)], "scale": [(0, [100, 100]), (40, [46, 46]), (85, [112, 112]), (150, [100, 100])]},
        "spark_b": {"opacity": [(0, 85), (25, 100), (80, 10), (150, 85)], "scale": [(0, [100, 100]), (25, [110, 110]), (80, [40, 40]), (150, [100, 100])]},
        "spark_c": {"opacity": [(0, 85), (60, 100), (110, 12), (150, 85)], "scale": [(0, [100, 100]), (60, [116, 116]), (110, [44, 44]), (150, [100, 100])]}}},
]
