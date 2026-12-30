"""Bản thử dày hơn của bốn tiếng lớn, để nghe cạnh bản đang dùng trong docs/mcp/nghe-thu.html. Không đưa vào app.

    python tools/audio/trial.py

Khác bản đang dùng: có nền trầm và lớp dây kéo dài đỡ phía dưới, thêm tiếng gảy đàn tranh, và âm vang như trong phòng lớn.
"""
import subprocess
import sys
from pathlib import Path

import numpy as np

from build import LIMIT, SR, bell, chord, finish, hz, mix, modal, noise, pluck, swell, time, wood, flame, chest_open

OUT = Path(__file__).parents[2] / "docs" / "mcp" / "am-thu"
rng = np.random.default_rng(20261230)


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


SOUNDS = {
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

if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    OUT.mkdir(parents=True, exist_ok=True)
    for name, make in SOUNDS.items():
        x = finish(hall(make(), LIMIT[name]), LIMIT[name])
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-", "-map_metadata", "-1", "-c:a", "libvorbis", "-q:a", "5",
                        str(OUT / f"{name}.ogg")], input=x.astype(np.float32).tobytes(), check=True)
        print(name, f"{len(x) / SR:.2f} giây, đỉnh {np.abs(x).max():.2f}")
