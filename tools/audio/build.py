"""Dựng bộ âm thanh của VinaFlash: gõ gỗ (marimba) và chuông nhỏ, cùng một chất âm cho cả app.

    python tools/audio/build.py            cần numpy và ffmpeg
    python tools/audio/build.py recall_1   chỉ dựng những tiếng nêu tên
    python tools/audio/build.py --apple    đổi các tệp .ogg đang có sang .caf (ALAC) cho iPhone và Mac, chạy lại mỗi khi sửa .ogg
    python tools/audio/build.py --windows  đổi các tệp .ogg đang có sang .wav cho Windows, chạy lại mỗi khi sửa .ogg
    python tools/audio/build.py --check    kiểm độ dài, đỉnh âm, khoảng lặng đầu, tổng dung lượng

Muốn thay bằng file khác (ví dụ Kenney CC0): đặt file .ogg cùng tên vào Resources/Raw/sfx rồi ghi vào docs/ASSET_LICENSES.md.
"""
import subprocess
import sys
import tempfile
import wave
from pathlib import Path

import numpy as np

SR = 44100
OUT = Path(__file__).parents[2] / "src" / "VinaFlash.Mobile" / "Resources" / "Raw" / "sfx"
PEAK = 10 ** (-3 / 20)
# Độ dài tối đa (giây) theo mục 5.3
LIMIT = {
    "tap_soft": .08, "word_snap": .1, "correct": .45, "correct_2": .45, "correct_3": .45, "correct_4": .45, "correct_5": .45,
    "almost": .4, "wrong": .4, "combo_5": .9, "combo_10": .9, "lesson_done": 2.2, "lesson_perfect": 2.2, "count_tick": .04,
    "streak_ignite": 1.8, "streak_milestone": 1.8, "chest_shake": 1.2, "chest_open": 1.2, "coin": .2, "gem": .2,
    "badge": 1.8, "league_up": 1.8, "event_light": 1.8,
    "tap_soft_b": .08, "tap_soft_c": .08, "tap_soft_d": .08, "word_snap_b": .1, "word_snap_c": .1, "word_snap_d": .1,
    "count_tick_b": .04, "count_tick_c": .04, "coin_b": .2, "coin_c": .2, "correct_b": .45, "correct_c": .45,
    "card_flip": .18, "card_flip_b": .18, "card_flip_c": .18, "card_throw": .26, "card_throw_b": .26,
    "sheet_open": .24, "sheet_close": .2, "toggle": .09, "locked": .3, "reaction": .22, "record_start": .24, "record_stop": .24,
    "message": .45, "good": .7, "purchase": .7, "dress_up": .7, "gift_send": .8, "all_done": 1.5,
    "recall_1": .42, "recall_2": .42, "recall_3": .42, "recall_4": .42, "recall_5": .42, "forget": .36,
    "stat_1": .62, "stat_2": .62, "stat_3": .62,
    "energy_spend": .5, "energy_fill": 1.0, "redo": .5,
}
NOTE = {n: i for i, n in enumerate("C C# D D# E F F# G G# A A# B".split())}
rng = np.random.default_rng(20261224)


def hz(note):
    return 440 * 2 ** ((NOTE[note[:-1]] + (int(note[-1]) - 4) * 12 - 9) / 12)


def time(seconds):
    return np.arange(int(SR * seconds)) / SR


def modal(freq, seconds, partials, attack=.0015):
    """Tổng các dao động tắt dần: (bội tần số, biên độ, thời gian tắt)."""
    t = time(seconds)
    out = sum(a * np.exp(-t / d) * np.sin(2 * np.pi * freq * m * t) for m, a, d in partials if freq * m < SR * .45)
    return out * np.minimum(1, t / attack)


def knock(seconds=.02, low=900, high=4200, level=.35):
    """Tiếng dùi chạm gỗ: nhiễu ngắn đã lọc dải."""
    n = int(SR * seconds)
    spec = np.fft.rfft(rng.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / SR)
    spec *= np.exp(-((np.log(np.maximum(f, 1)) - np.log(np.sqrt(low * high))) / np.log(high / low) * 2) ** 2)
    x = np.fft.irfft(spec, n)
    return x / np.abs(x).max() * level * np.exp(-time(seconds)[:n] / (seconds / 4))


def wood(note, seconds=.4, soft=1.0, click=.25):
    f = hz(note) if isinstance(note, str) else note
    decay = .16 * (440 / f) ** .35 * soft
    x = modal(f, seconds, [(1, 1, decay), (3.93, .28, decay * .32), (9.2, .08, decay * .12)])
    k = knock(level=click)
    x[:len(k)] += k
    return x


def bell(note, seconds=.8, bright=1.0):
    f = hz(note) if isinstance(note, str) else note
    d = .42 * (880 / f) ** .4
    return modal(f, seconds, [(1, .8, d), (2.0, .25, d * .7), (2.76, .3 * bright, d * .5), (5.4, .16 * bright, d * .25), (8.93, .06 * bright, d * .12)])


def noise(seconds, start, end, width=.6):
    """Nhiễu quét dải tần: tiếng gió, tiếng lửa."""
    n, hop = int(SR * seconds), 1024
    out, window = np.zeros(n + hop * 2), np.hanning(hop * 2)
    f = np.maximum(np.fft.rfftfreq(hop * 2, 1 / SR), 1)
    for i in range(0, n, hop):
        c = start * (end / start) ** (i / n)
        spec = np.fft.rfft(rng.standard_normal(hop * 2)) * np.exp(-(np.log2(f / c) / width) ** 2)
        out[i:i + hop * 2] += np.fft.irfft(spec) * window
    return out[:n] / np.abs(out).max()


def mix(seconds, *layers):
    out = np.zeros(int(SR * seconds))
    for at, level, x in layers:
        i = int(at * SR)
        part = x[:max(0, len(out) - i)]
        out[i:i + len(part)] += part * level
    return out


def room(x, amount=.12):
    """Vài phản xạ sớm để không khô cứng."""
    out = x.copy()
    for delay, gain in ((.011, .5), (.019, .38), (.031, .26), (.043, .17)):
        i = int(delay * SR)
        out[i:] += x[:-i] * gain * amount * 2
    return out


def swell(seconds, up):
    t = time(seconds)
    return np.minimum(1, (t / up) ** 2) * np.exp(-np.maximum(0, t - up) / ((seconds - up) / 3))


def correct(root, fifth, sparkle=0.0):
    layers = [(0, .8, wood(root, .3)), (.075, 1, wood(fifth, .37)), (.075, .28, bell(fifth, .37))]
    if sparkle:
        layers.append((.14, sparkle, bell(hz(fifth) * 2, .3)))
    return mix(.42, *layers)


def shake():
    # Ngoặt lắc 6 nhịp dày dần rồi thưa: khớp đoạn anticipate + shake_loop
    beats, out = [0, .1, .185, .255, .32, .385, .45, .515, .58], []
    for i, at in enumerate(beats):
        out.append((at, .55 + .4 * min(i, 4) / 4, wood(150 + 26 * (i % 2), .16, .5, .6)))
        out.append((at + .018, .10, bell(1900 + 240 * (i % 3), .1, 1.4)))
    return mix(.78, *out)


def chest_open():
    thunk = modal(118, .4, [(1, 1, .07), (2.3, .5, .045), (4.1, .25, .02)])
    k = knock(.03, 500, 3000, .8)
    thunk[:len(k)] += k
    notes = ["G4", "C5", "E5", "G5", "C6", "E6"]
    layers = [(0, .9, thunk), (.01, .2, noise(.5, 700, 5200, .7) * swell(.5, .16))]
    layers += [(.07 + .052 * i, .42 + .05 * i, wood(n, .5)) for i, n in enumerate(notes)]
    layers += [(.07 + .052 * i, .2 + .03 * i, bell(n, .8)) for i, n in enumerate(notes)]
    layers += [(.42 + .06 * i, .09, bell(f, .4)) for i, f in enumerate((2637, 3136, 3951, 3136))]
    return mix(1.18, *layers)


def flame(seconds):
    x = noise(seconds, 260, 1500, .9) * swell(seconds, .28)
    crackle = np.zeros(len(x))
    for at in rng.uniform(.25, seconds * .75, 16):
        k = knock(.012, 1200, 5000, rng.uniform(.15, .5))
        i = int(at * SR)
        crackle[i:i + len(k)] += k
    return x * .8 + crackle


def chord(names, seconds, spread=.0):
    return mix(seconds, *[(i * spread, .5, wood(n, seconds)) for i, n in enumerate(names)], *[(i * spread, .3, bell(n, seconds)) for i, n in enumerate(names)])


SOUNDS = {
    "tap_soft": lambda: wood("G5", .078, .22, .5),
    "word_snap": lambda: mix(.098, (0, 1, wood("D5", .09, .28, .9)), (.018, .5, wood("A5", .075, .2, .4))),
    "correct": lambda: correct("C5", "G5"),
    "correct_2": lambda: correct("D5", "A5"),
    "correct_3": lambda: correct("E5", "B5", .08),
    "correct_4": lambda: correct("G5", "D6", .11),
    "correct_5": lambda: correct("A5", "E6", .15),
    "almost": lambda: mix(.39, (0, .8, wood("E5", .3)), (.09, .8, wood("E5", .29, .8))),
    "wrong": lambda: mix(.39, (0, .9, wood("D#4", .3, .8, .12)), (.1, .8, wood("B3", .28, .9, .1))),
    "combo_5": lambda: mix(.88, *[(i * .065, .6 + .1 * i, wood(n, .5)) for i, n in enumerate(("C5", "E5", "G5", "C6"))], (.195, .35, bell("C6", .68)), (.26, .16, bell("G6", .6))),
    "combo_10": lambda: mix(.88, *[(i * .055, .5 + .07 * i, wood(n, .5)) for i, n in enumerate(("C5", "E5", "G5", "C6", "E6", "G6"))], (.275, .4, bell("E6", .6)), (.275, .3, bell("G6", .6))),
    "lesson_done": lambda: mix(2.1, (0, .7, wood("G4", .5)), (.12, .75, wood("C5", .5)), (.24, .8, wood("E5", .5)), (.42, 1, chord(("C5", "E5", "G5", "C6"), 1.6, .012)), (.62, .12, bell("G6", 1.2)), (.74, .1, bell("C7", 1.2))),
    "count_tick": lambda: wood("C6", .038, .12, .5),
    "streak_ignite": lambda: mix(1.6, (0, .55, flame(1.5)), (.26, .8, wood("A4", .6)), (.26, .5, bell("A4", 1.1)), (.36, .7, wood("E5", .6)), (.46, .85, wood("A5", .8)), (.46, .4, bell("A5", 1.1))),
    "chest_shake": shake,
    "coin": lambda: mix(.175, (0, .5, bell("B5", .1, 1.6)), (.045, 1, bell("E6", .15, 1.6))),
    "gem": lambda: mix(.175, (0, .7, bell("E6", .18, .6)), (.035, .8, bell("B6", .16, .6)), (.07, .5, bell("E7", .12, .5))),
    "badge": lambda: mix(1.7, (0, .22, noise(.4, 500, 4200, .7) * swell(.4, .25)), (.2, .8, wood("D5", .6)), (.3, .85, wood("F#5", .6)), (.4, 1, chord(("D5", "A5", "D6"), 1.25, .01)), (.55, .14, bell("A6", 1))),
    "event_light": lambda: mix(1.7, *[(i * .11, .4, bell(n, 1.2, .5)) for i, n in enumerate(("E5", "B5", "E6", "G#6"))], (0, .25, noise(1.1, 900, 3600, .5) * swell(1.1, .5))),
}


def snap(low, high):
    return mix(.098, (0, 1, wood(low, .09, .28, .9)), (.018, .5, wood(high, .075, .2, .4)))


def coin(low, high):
    return mix(.175, (0, .5, bell(low, .1, 1.6)), (.045, 1, bell(high, .15, 1.6)))


def flip(start, end, note):
    # Giấy bật cong rồi đập nhẹ xuống bàn
    return mix(.17, (0, .5, noise(.11, start, end, .8) * swell(.11, .05)), (.075, .8, wood(note, .09, .2, 1.2)))


def whoosh(seconds, start, end, peak=.4):
    return noise(seconds, start, end, .7) * swell(seconds, seconds * peak)


SOUNDS |= {
    "tap_soft_b": lambda: wood("F#5", .078, .22, .5),
    "tap_soft_c": lambda: wood("A5", .078, .2, .45),
    "tap_soft_d": lambda: wood("E5", .078, .22, .55),
    "word_snap_b": lambda: snap("E5", "B5"),
    "word_snap_c": lambda: snap("C5", "G5"),
    "word_snap_d": lambda: snap("D5", "B5"),
    "count_tick_b": lambda: wood("B5", .038, .12, .5),
    "count_tick_c": lambda: wood("D6", .038, .12, .5),
    "coin_b": lambda: coin("C6", "F6"),
    "coin_c": lambda: coin("A5", "D6"),
    # Cùng quãng năm với "correct" nên vẫn nhận ra ngay là đúng, chỉ khác cách rải nốt
    "correct_b": lambda: mix(.42, (0, .7, wood("C5", .3)), (.05, .6, wood("E5", .3)), (.1, 1, wood("G5", .33)), (.1, .25, bell("G5", .32))),
    "correct_c": lambda: mix(.42, (0, .8, wood("G4", .3)), (.075, 1, wood("C5", .35)), (.075, .5, wood("G5", .35)), (.075, .25, bell("C6", .34))),
    "card_flip": lambda: flip(900, 3200, "D5"),
    "card_flip_b": lambda: flip(1100, 3700, "E5"),
    "card_flip_c": lambda: flip(800, 2800, "C5"),
    "card_throw": lambda: whoosh(.25, 700, 3400),
    "card_throw_b": lambda: whoosh(.25, 900, 4200),
    "sheet_open": lambda: mix(.24, (0, .4, whoosh(.2, 400, 1800, .6)), (.09, .6, wood("C5", .14, .4)), (.13, .5, wood("G5", .1, .3))),
    "sheet_close": lambda: mix(.2, (0, .35, whoosh(.16, 1600, 420, .3)), (.05, .6, wood("G4", .14, .4))),
    "toggle": lambda: mix(.09, (0, .8, wood("A5", .06, .15, 1)), (.03, .7, wood("E6", .055, .12, .6))),
    "locked": lambda: mix(.26, (0, 1, wood(210, .12, .35, 1.2)), (.07, .3, bell(1450, .07, 1.5)), (.105, .9, wood(188, .14, .35, 1.1)), (.17, .25, bell(1320, .07, 1.5))),
    "reaction": lambda: mix(.22, (0, .7, wood("E5", .12, .4)), (.05, .9, wood("B5", .16, .5)), (.05, .3, bell("B5", .16))),
    "record_start": lambda: mix(.2, (0, .7, bell("G5", .16, .4)), (.06, .9, bell("C6", .14, .4))),
    "record_stop": lambda: mix(.2, (0, .7, bell("C6", .16, .4)), (.06, .9, bell("G5", .14, .4))),
    "message": lambda: mix(.44, (0, .7, bell("E6", .3, .6)), (.1, .9, bell("A6", .33, .5)), (.1, .3, wood("A5", .2))),
    "good": lambda: mix(.68, (0, .7, wood("D5", .3)), (.09, .8, wood("F#5", .3)), (.18, .9, wood("A5", .45)), (.18, .35, bell("D6", .48))),
    "purchase": lambda: mix(.68, (0, .8, wood(170, .12, .4, 1.4)), (.05, .5, bell("B5", .12, 1.6)), (.11, .8, bell("E6", .3, 1.4)), (.2, .5, wood("G5", .3)), (.28, .6, wood("C6", .38)), (.28, .3, bell("G6", .38))),
    "dress_up": lambda: mix(.68, (0, .35, whoosh(.32, 600, 3000, .5)), *[(.14 + .055 * i, .5, bell(n, .4, .6)) for i, n in enumerate(("D6", "F#6", "A6", "D7"))], (.14, .6, wood("D5", .35))),
    "gift_send": lambda: mix(.78, (0, .7, wood("G4", .25)), (.08, .7, wood("C5", .25)), (.16, .5, whoosh(.45, 500, 3600, .5)), (.4, .6, bell("G6", .36, .7)), (.47, .5, bell("C7", .3, .6))),
    "all_done": lambda: mix(1.48, *[(i * .085, .65 + .06 * i, wood(n, .5)) for i, n in enumerate(("G4", "B4", "D5", "G5"))], (.36, .9, chord(("G4", "D5", "G5", "B5"), 1.1, .01)), *[(.5 + .08 * i, .13, bell(n, .7)) for i, n in enumerate(("D6", "G6", "B6"))]),
}


def recall(note):
    # Gảy một nốt gỗ trầm kèm quãng tám: nhớ liên tiếp thì đi lên thang năm cung
    f = hz(note)
    return mix(.41, (0, 1, wood(f, .4, 1.2, .35)), (.012, .5, wood(f * 2, .32, .8, .1)), (.03, .22, bell(f * 4, .3, .5)))


def stat(note, third):
    # Con số đóng vào khung: tiếng dập khẽ rồi chuông mở ra
    f = hz(note)
    return mix(.6, (0, .55, wood(f / 2, .16, .5, .9)), (.02, .8, bell(f, .56, .7)), (.02, .45, wood(f, .3)), (.085, .45, bell(hz(third), .48, .6)))


SOUNDS |= {
    "recall_1": lambda: recall("D4"),
    "recall_2": lambda: recall("E4"),
    "recall_3": lambda: recall("G4"),
    "recall_4": lambda: recall("A4"),
    "recall_5": lambda: recall("D5"),
    "forget": lambda: mix(.35, (0, 1, wood("A3", .3, .9, .2)), (.09, .8, wood("F3", .25, .9, .15))),
    "stat_1": lambda: stat("G5", "B5"),
    "stat_2": lambda: stat("A5", "D6"),
    "stat_3": lambda: stat("D6", "G6"),
}


def pluck(note, seconds):
    # Dây tơ gảy kiểu đàn tranh: nhiều bồi âm sáng, tắt nhanh, cuối tiếng hơi nhấn lên
    f = hz(note) * (1 + .006 * np.exp(-time(seconds) * 9))
    phase = 2 * np.pi * np.cumsum(f) / SR
    x = sum(a * np.sin(n * phase) * np.exp(-time(seconds) * d) for n, a, d in ((1, 1, 5), (2, .55, 7), (3, .4, 9), (4, .22, 12), (5, .14, 15), (7, .07, 20)))
    return x * np.minimum(1, time(seconds) / .0012)


def pour(seconds):
    # Nước rót vào chum: bọt nổi lên, chum càng đầy tiếng càng cao
    drops = [(i * seconds / 9, .5 - .02 * i, modal(210 + 46 * i, .13, ((1, 1, .045), (1.52, .35, .028)), .006)) for i in range(8)]
    return mix(seconds, *drops)


SOUNDS |= {
    "energy_spend": lambda: mix(.49, *[(i * .05, .75 - .08 * i, pluck(n, .3)) for i, n in enumerate(("D6", "B5", "A5", "F#5"))]),
    "energy_fill": lambda: mix(.98, (0, .7, pour(.72)), *[(.28 + .075 * i, .5 + .06 * i, pluck(n, .45)) for i, n in enumerate(("D5", "F#5", "A5", "B5", "D6"))]),
    "redo": lambda: mix(.49, (0, .8, pluck("A5", .35)), (.11, .7, pluck("F#5", .35)), (.22, .8, pluck("A5", .26))),
}


# ---------------------------------------------------------------- Bốn tiếng lớn: nền trầm, dây kéo dài, tiếng gảy đàn tranh, âm vang phòng lớn

def strings(notes, seconds, up=.18):
    """Nhiều dây kéo cùng một nốt, mỗi dây lệch nhau chút xíu nên nghe dày và ấm."""
    t, x = time(seconds), np.zeros(int(SR * seconds))
    for note in notes:
        for detune in (-.0035, -.0012, .0014, .0038):
            f = hz(note) * (1 + detune) * (1 + .0018 * np.sin(2 * np.pi * 5.2 * t + rng.uniform(0, 6)))
            phase = 2 * np.pi * np.cumsum(f) / SR + rng.uniform(0, 6)
            x += sum(np.sin(n * phase) / n ** 1.7 for n in range(1, 7))
    return x / np.abs(x).max() * np.minimum(1, t / up) ** 1.5 * np.minimum(1, (seconds - t) / (seconds * .45))


def drum(freq=72, seconds=.45):
    """Trống trầm: cao độ tụt nhanh rồi tắt."""
    t = time(seconds)
    return np.sin(2 * np.pi * np.cumsum(freq * (1 + 1.4 * np.exp(-t * 34))) / SR) * np.exp(-t * 9)


def hall(x, seconds, wet=.22):
    """Âm vang: tiếng dội ngẫu nhiên tắt dần, bớt phần cao như tường gỗ."""
    n = int(SR * .9)
    tail = rng.standard_normal(n) * np.exp(-np.arange(n) / SR * 6.5)
    spec = np.fft.rfft(tail) * np.exp(-np.fft.rfftfreq(n, 1 / SR) / 3800)
    tail = np.fft.irfft(spec, n)
    size = len(x) + n
    echo = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(tail, size), size)[:len(x)]
    out = x / np.abs(x).max() + wet * echo / np.abs(echo).max()
    end = int(SR * .2)
    out[-end:] *= np.linspace(1, 0, end)
    return out


def run(notes, at, step, level=.5, seconds=.6):
    return [(at + step * i, level + .04 * i, pluck(n, seconds)) for i, n in enumerate(notes)]


BIG = {
    "chest_open": lambda: mix(1.18, (0, .9, chest_open()), (0, .8, drum()), (.12, .3, strings(("C4", "G4", "E5"), 1.05, .1)), *run(("C5", "D5", "E5", "G5", "A5", "C6"), .1, .05, .22)),
    "league_up": lambda: mix(1.78, (0, .7, drum(66)), (.6, 1, drum(82, .6)), (0, .3, strings(("F3", "C4", "A4"), .75, .06)), (.6, .45, strings(("C3", "G4", "C5", "E5"), 1.15, .06)),
                             *[(i * .1, .6, wood(n, .6)) for i, n in enumerate(("C5", "F5", "A5"))], (.32, .7, chord(("F5", "A5", "C6"), .6, .008)), (.62, .95, chord(("G5", "C6", "E6"), 1.15, .01)),
                             *run(("G5", "A5", "C6", "D6", "E6", "G6"), .74, .06, .2), (.62, .12, noise(.7, 5200, 8200, .5) * swell(.7, .04))),
    "streak_milestone": lambda: mix(1.78, (0, .45, flame(1.3)), (0, .5, drum(62)), (.58, .95, drum(78, .6)), (.05, .3, strings(("A3", "E4", "C#5"), .75, .4)), (.58, .42, strings(("A3", "E4", "A4", "C#5"), 1.2, .05)),
                                    *[(.24 + .09 * i, .6 + .06 * i, wood(n, .7)) for i, n in enumerate(("A4", "C#5", "E5", "A5"))], (.6, .8, chord(("A4", "E5", "A5", "C#6"), 1.15, .01)), *run(("E6", "C#6", "A5", "E6"), .82, .08, .2)),
    "lesson_perfect": lambda: mix(2.18, (.44, .85, drum(76, .6)), (0, .22, strings(("C4", "G4"), .6, .25)), (.44, .42, strings(("C3", "G4", "C5", "E5"), 1.7, .05)),
                                  *[(i * .1, .7 + .05 * i, wood(n, .5)) for i, n in enumerate(("G4", "C5", "E5", "G5"))], *run(("G4", "C5", "E5", "G5"), 0, .1, .25), (.46, .95, chord(("C5", "G5", "C6", "E6"), 1.65, .012)),
                                  *[(.66 + .07 * i, .16, bell(n, 1)) for i, n in enumerate(("G6", "C7", "E7", "C7", "G6"))], (1.05, .1, bell("C7", 1.1))),
}
SOUNDS |= {name: lambda name=name, make=make: hall(make(), LIMIT[name]) for name, make in BIG.items()}


def finish(x, seconds):
    x = room(x)
    fade = min(int(.012 * SR), len(x) // 4)
    x[-fade:] *= np.linspace(1, 0, fade) ** 2
    loud = np.flatnonzero(np.abs(x) > np.abs(x).max() * .015)
    x = x[loud[0]:][:int(seconds * SR)]  # không có khoảng lặng ở đầu
    return x / np.abs(x).max() * PEAK


def decode(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-f", "f32le", "-ac", "1", "-ar", str(SR), "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32)


def check():
    failed, total = False, 0
    for name, limit in LIMIT.items():
        path = OUT / f"{name}.ogg"
        x = decode(path)
        total += path.stat().st_size
        peak = 20 * np.log10(np.abs(x).max())
        lead = np.argmax(np.abs(x) > .01) / SR * 1000
        bad = [m for ok, m in ((len(x) / SR <= limit + .002, "quá dài"), (-4.5 < peak < -1, "đỉnh lệch"), (lead < 8, "lặng ở đầu")) if not ok]
        failed |= bool(bad)
        print(f"{name:18}{len(x) / SR * 1000:6.0f} ms  đỉnh {peak:5.1f} dB  đầu {lead:4.1f} ms  {path.stat().st_size / 1024:5.1f} KB  {', '.join(bad)}")
    print(f"Tổng {total / 1024:.0f} KB")
    sys.exit(failed or total > 600 * 1024)


def apple():
    """iPhone và Mac không đọc được .ogg: đổi từng tệp sang ALAC trong .caf (không mất tiếng, không thêm lặng ở đầu)."""
    folder = OUT.parent.parent / "RawApple" / "sfx"
    folder.mkdir(parents=True, exist_ok=True)
    for name in SOUNDS:
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(OUT / f"{name}.ogg"), "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact",
                        "-c:a", "alac", "-sample_fmt", "s16p", str(folder / f"{name}.caf")], check=True)
    files = list(folder.glob("*.caf"))
    print(f"{len(files)} tệp cho iPhone và Mac, {sum(f.stat().st_size for f in files) / 1024:.0f} KB")
    sys.exit({f.stem for f in files} != set(SOUNDS))


def windows():
    """Windows mở .ogg mỗi lần mất 0,3 giây trở lên, và máy thiếu gói Web Media thì câm: dùng sẵn sóng âm thô."""
    folder = OUT.parent.parent / "RawWindows" / "sfx"
    folder.mkdir(parents=True, exist_ok=True)
    for name in SOUNDS:
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(OUT / f"{name}.ogg"), "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact",
                        "-ac", "1", "-ar", str(SR), "-c:a", "pcm_s16le", str(folder / f"{name}.wav")], check=True)
    files = list(folder.glob("*.wav"))
    print(f"{len(files)} tệp cho Windows, {sum(f.stat().st_size for f in files) / 1024:.0f} KB")
    sys.exit({f.stem for f in files} != set(SOUNDS))


def main():
    sys.stdout.reconfigure(encoding="utf-8")  # bảng mã mặc định của Windows không in được tiếng Việt
    if "--check" in sys.argv:
        check()
    if "--apple" in sys.argv:
        apple()
    if "--windows" in sys.argv:
        windows()
    OUT.mkdir(parents=True, exist_ok=True)
    assert SOUNDS.keys() == LIMIT.keys()
    wanted = sys.argv[1:] or list(SOUNDS)
    for name, render in SOUNDS.items():
        if name not in wanted:
            continue
        data = (finish(render(), LIMIT[name]) * 32767).astype(np.int16)
        with tempfile.TemporaryDirectory() as tmp:
            wav = Path(tmp) / "x.wav"
            with wave.open(str(wav), "wb") as w:
                w.setnchannels(1), w.setsampwidth(2), w.setframerate(SR)
                w.writeframes(data.tobytes())
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(wav), "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact",
                            "-c:a", "libvorbis", "-q:a", "4", str(OUT / f"{name}.ogg")], check=True)
    check()


if __name__ == "__main__":
    main()
