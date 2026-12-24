"""Dựng bộ âm thanh của VinaFlash: gõ gỗ (marimba) và chuông nhỏ, cùng một chất âm cho cả app.

    python tools/audio/build.py            cần numpy và ffmpeg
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
    "lesson_perfect": lambda: mix(2.18, (0, .7, wood("G4", .5)), (.1, .75, wood("C5", .5)), (.2, .8, wood("E5", .5)), (.3, .85, wood("G5", .5)), (.46, 1, chord(("C5", "G5", "C6", "E6"), 1.65, .012)), *[(.66 + .07 * i, .15, bell(n, 1)) for i, n in enumerate(("G6", "C7", "E7", "C7", "G6"))]),
    "count_tick": lambda: wood("C6", .038, .12, .5),
    "streak_ignite": lambda: mix(1.6, (0, .55, flame(1.5)), (.26, .8, wood("A4", .6)), (.26, .5, bell("A4", 1.1)), (.36, .7, wood("E5", .6)), (.46, .85, wood("A5", .8)), (.46, .4, bell("A5", 1.1))),
    "streak_milestone": lambda: mix(1.78, (0, .45, flame(1.2)), *[(.24 + .09 * i, .65 + .07 * i, wood(n, .7)) for i, n in enumerate(("A4", "C#5", "E5", "A5"))], (.6, .8, chord(("A4", "E5", "A5", "C#6"), 1.15, .01))),
    "chest_shake": shake,
    "chest_open": chest_open,
    "coin": lambda: mix(.175, (0, .5, bell("B5", .1, 1.6)), (.045, 1, bell("E6", .15, 1.6))),
    "gem": lambda: mix(.175, (0, .7, bell("E6", .18, .6)), (.035, .8, bell("B6", .16, .6)), (.07, .5, bell("E7", .12, .5))),
    "badge": lambda: mix(1.7, (0, .22, noise(.4, 500, 4200, .7) * swell(.4, .25)), (.2, .8, wood("D5", .6)), (.3, .85, wood("F#5", .6)), (.4, 1, chord(("D5", "A5", "D6"), 1.25, .01)), (.55, .14, bell("A6", 1))),
    "league_up": lambda: mix(1.78, *[(i * .1, .7 + .06 * i, wood(n, .6)) for i, n in enumerate(("C5", "F5", "A5"))], (.32, .9, chord(("F5", "A5", "C6"), .6, .008)), (.62, 1, chord(("G5", "C6", "E6"), 1.15, .01)), (.8, .13, bell("G6", .9))),
    "event_light": lambda: mix(1.7, *[(i * .11, .4, bell(n, 1.2, .5)) for i, n in enumerate(("E5", "B5", "E6", "G#6"))], (0, .25, noise(1.1, 900, 3600, .5) * swell(1.1, .5))),
}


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


def main():
    sys.stdout.reconfigure(encoding="utf-8")  # bảng mã mặc định của Windows không in được tiếng Việt
    if "--check" in sys.argv:
        check()
    OUT.mkdir(parents=True, exist_ok=True)
    assert SOUNDS.keys() == LIMIT.keys()
    for name, render in SOUNDS.items():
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
