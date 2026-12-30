"""Dựng giọng đọc của khóa học bằng Kokoro-82M chạy trên CPU, rồi cho Vosk nghe lại từng tệp.

    python tools/voice/build.py            dựng phần chữ mới hoặc đã đổi, viết lại index.json và trang nghe thử
    python tools/voice/build.py --check    chỉ kiểm các tệp đang có: đủ, không rỗng, không vỡ, đều tiếng, nghe ra đúng chữ
    python tools/voice/build.py --retry    dựng lại theo cách khác những tệp máy còn nghe lệch
    python tools/voice/build.py --jobs 3   số tiến trình chạy cùng lúc

Mô hình, môi trường Python và tiếng gốc nằm ngoài repo, trong thư mục vf-mcp cạnh repo (đổi chỗ bằng VF_MCP_HOME):
    kokoro/kokoro-v1.0.onnx  kokoro/voices-v1.0.bin  venv-giong  voice-wav
Tệp trong app: Resources/Raw/voice/*.aac và index.json (chữ tiếng Anh viết thường -> các bản đọc).
Mỗi bản đọc là [tệp, vị trí chữ, độ dài, mili giây, ...]: n đọc thường, s đọc chậm, g giọng Anh.
"""
import argparse
import difflib
import hashlib
import json
import os
import re
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HOME = Path(os.environ.get("VF_MCP_HOME") or ROOT.parent / "vf-mcp")
OUT = ROOT / "src/VinaFlash.Mobile/Resources/Raw/voice"
COURSE = ROOT / "src/VinaFlash.Infrastructure.Server/Persistence/Seed/course-48-vi.json"
CONTENT = ROOT / "src/VinaFlash.Application/Content"
TAKES = Path(__file__).with_name("takes.json")
VOSK = Path(os.environ.get("VF_VOSK_MODEL") or ROOT / "src/VinaFlash.Mobile/obj/speech/vosk-model-small-en-us-0.15")
WAVS = HOME / "voice-wav"
MODEL = {"kokoro-v1.0.onnx": "7d5df8ecf7d4b1878015a32686053fd0eebe2bc377234608764cc0ef3636a6c5",
         "voices-v1.0.bin": "bca610b8308e8d99f32e6fe4197e7ec01679264efed0cac9140fe9c29f1fbf7d"}

COURSE_VOICE, SPARE_VOICE = "af_heart", "af_bella"
STRANGERS_US = ["am_michael", "af_bella", "am_fenrir", "af_sarah", "am_puck"]
STRANGERS_GB = ["bf_emma", "bm_george", "bf_isabella", "bm_fable"]
SPEED, SLOW_WORD, SLOW_LINE = 0.95, 0.6, 0.72
RATE, BITRATE = 24000, "28k"
LOUD, PEAK = -19.0, 10 ** (-1.5 / 20)
LIMIT_BYTES = 6_000_000
# Tên riêng Việt: Vosk chỉ biết tiếng Anh nên nghe ra chữ khác là bình thường
NAMES = set("nam lan mai hoa minh hue hanoi nang da bay vietnam vietnamese linh tuan".split())
SPOKEN = {"mr": "mister", "mrs": "missus", "ok": "okay"}

if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    try:
        import kokoro_onnx  # noqa: F401
    except ImportError:
        python = HOME / "venv-giong/Scripts/python.exe"
        if not python.exists() or Path(sys.executable) == python:
            sys.exit(f"Chưa có môi trường Kokoro ở {python}. Xem docs/mcp/CAI_DAT.md.")
        sys.exit(subprocess.run([str(python), "-X", "utf8", __file__, *sys.argv[1:]]).returncode)

import numpy as np  # noqa: E402


# ---------- Danh sách cần đọc ----------

def course_texts():
    """Mọi chuỗi tiếng Anh khóa học đọc lên, kèm việc có cần bản đọc chậm không."""
    slow = {}
    for unit in json.loads(COURSE.read_text(encoding="utf-8-sig"))["units"]:
        for lesson in unit["lessons"]:
            for w in lesson["vocabulary"]:
                slow[w["frontText"]] = True
                slow.setdefault(w["exampleSentence"], False)
            for e in lesson["exercises"]:
                p = e["payload"]
                for key in ("audioText", "ttsText", "targetSentence"):
                    if p.get(key):
                        slow[p[key]] = slow.get(p[key], False) or key == "ttsText"  # câu nghe có nút đọc chậm
                if e["type"] == "TranslateEnToVi":
                    slow.setdefault(p["sourceText"], False)
                for pair in p.get("pairs", []) if e["type"] == "MatchPairs" else []:
                    slow.setdefault(pair["left"], False)
    return {t.strip(): s for t, s in slow.items()}


def ear_lines():
    for line in (CONTENT / "real-ear.txt").read_text(encoding="utf-8").splitlines():
        if line.strip() and not line.startswith("#"):
            clear, fast = [c.strip() for c in line.split("|")][:2]
            yield clear, fast


def wanted():
    """{chữ viết thường: {kiểu: (chữ, giọng, tốc độ, chữ rõ)}}"""
    out = {}
    for text, slow in course_texts().items():
        takes = out.setdefault(text.lower(), {})
        takes["n"] = (text, COURSE_VOICE, SPEED, text)
        if slow:
            takes["s"] = (text, COURSE_VOICE, SLOW_LINE if " " in text and len(text) > 14 else SLOW_WORD, text)
    for i, (clear, fast) in enumerate(ear_lines()):
        us, gb = STRANGERS_US[i % len(STRANGERS_US)], STRANGERS_GB[i % len(STRANGERS_GB)]
        a = out.setdefault(clear.lower(), {})
        a.setdefault("n", (clear, us, 1.0, clear))
        a.setdefault("s", (clear, us, SLOW_LINE, clear))
        a.setdefault("g", (clear, gb, 1.0, clear))
        b = out.setdefault(fast.lower(), {})
        b.setdefault("n", (fast, us, 1.05, clear))
        b.setdefault("g", (fast, gb, 1.05, clear))
    return out


def name_of(kind, text, voice, speed):
    slug = re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-")[:28].strip("-")
    return f"{slug}-{kind}-{hashlib.sha256(f'{text}|{voice}|{speed}'.encode()).hexdigest()[:6]}"


# ---------- Âm thanh ----------

def active_db(x, rate):
    n = rate // 50
    rms = np.sqrt(np.mean(x[:len(x) // n * n].reshape(-1, n) ** 2, axis=1) + 1e-12)
    return 20 * np.log10(np.sqrt(np.mean(rms[rms > rms.max() * 0.1] ** 2)))


def tidy(x):
    """Cắt lặng hai đầu nhưng chừa đủ cho phụ âm nhẹ, chỉnh độ to, ghìm đỉnh cho khỏi vỡ."""
    x = np.asarray(x, np.float32)
    n = RATE // 100
    env = np.sqrt(np.convolve(x ** 2, np.ones(n) / n, "same"))
    loud = np.flatnonzero(env > env.max() * 0.012)
    a, b = max(0, loud[0] - RATE * 40 // 1000), min(len(x), loud[-1] + RATE * 110 // 1000)
    x = x[a:b].copy()
    ramp = min(len(x) // 4, RATE * 12 // 1000)
    x[:ramp] *= np.linspace(0, 1, ramp)
    x[-ramp * 2:] *= np.linspace(1, 0, ramp * 2)
    for _ in range(3):
        x *= 10 ** ((LOUD - active_db(x, RATE)) / 20)
        over = np.abs(x) > PEAK * 0.7
        x[over] = np.sign(x[over]) * PEAK * (0.7 + 0.3 * np.tanh((np.abs(x[over]) / PEAK - 0.7) / 0.3))
    return x


def save_wav(path, x):
    import soundfile as sf
    path.parent.mkdir(parents=True, exist_ok=True)
    sf.write(path, x, RATE, subtype="PCM_16")


def ffmpeg(*args, data=None):
    return subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-y", *map(str, args)], input=data, capture_output=True, check=True).stdout


def decode(path, rate):
    return np.frombuffer(ffmpeg("-i", path, "-f", "f32le", "-ac", "1", "-ar", rate, "-"), np.float32)


# ---------- Vosk nghe lại ----------

def words_of(text):
    """[(chữ để so, vị trí, độ dài)]"""
    return [(SPOKEN.get(m[0].lower().strip("'"), m[0].lower().strip("'")), m.start(), len(m[0])) for m in re.finditer(r"[A-Za-z']+", text) if m[0].strip("'")]


def edits(a, b):
    row = list(range(len(b) + 1))
    for i, x in enumerate(a, 1):
        prev, row[0] = row[0], i
        for j, y in enumerate(b, 1):
            prev, row[j] = row[j], min(row[j] + 1, row[j - 1] + 1, prev + (x != y))
    return row[-1]


class Ears:
    def __init__(self):
        import vosk
        from kokoro_onnx.tokenizer import Tokenizer
        vosk.SetLogLevel(-1)
        self.vosk, self.model, self.tok, self.known = vosk, vosk.Model(str(VOSK)), Tokenizer(), {}
        self.words = sorted({w for t in course_texts() if len(words_of(t)) <= 2 for w, _, _ in words_of(t)})

    def hear(self, x16, grammar=None):
        args = [json.dumps(grammar)] if grammar else []
        r = self.vosk.KaldiRecognizer(self.model, 16000, *args)
        r.SetWords(True)
        quiet = np.zeros(4800, np.int16).tobytes()
        got = []
        for part in (quiet, (np.clip(x16, -1, 1) * 32767).astype(np.int16).tobytes(), quiet * 2):
            if r.AcceptWaveform(part):
                got += json.loads(r.Result()).get("result", [])
        got += json.loads(r.FinalResult()).get("result", [])
        return [(w["word"], w["start"] - 0.3) for w in got if w["word"] != "[unk]"]

    def sounds(self, words):
        key = " ".join(words)
        if key not in self.known:
            p = self.tok.phonemize(key, "en-us") if key else ""
            for a, b in ((r"[ˈˌː\s.,?!ʔ]", ""), ("[ɐəʌᵻɚ]", "ə"), ("ɾ", "t"), ("[ɑɔɒ]", "ɑ"), ("ɜ", "ə"), ("[iɪ]", "i"), ("[uʊ]", "u")):
                p = re.sub(a, b, p)
            self.known[key] = p
        return self.known[key]

    def wrong(self, text, heard):
        """Phần chữ nghe sai, 0 là đúng hết. So theo âm nên aunt và ant là một."""
        want, bad = [w for w, _, _ in words_of(text)], 0
        for op, a, b, c, d in difflib.SequenceMatcher(None, want, heard, autojunk=False).get_opcodes():
            if op == "equal" or want[a:b] and all(w in NAMES for w in want[a:b]):
                continue
            x, y = self.sounds(want[a:b]), self.sounds(heard[c:d])
            # Khối có lẫn tên riêng thì phần tên không tính
            free = sum(len(self.sounds([w])) for w in want[a:b] if w in NAMES)
            if (gap := edits(x, y) - free) > 0.34 * max(1, len(x)):
                bad += gap
        return bad / max(1, len(self.sounds(want)))

    def judge(self, x16, text, clear):
        heard = [w for w, _ in self.hear(x16)]
        score = min(self.wrong(t, heard) for t in {text, clear})
        if score and len(words_of(text)) <= 2:
            # Một từ đứng một mình thì máy hay đoán ra từ khác cùng âm: cho chọn trong các từ của khóa
            picked = [w for w, _ in self.hear(x16, self.words + ["[unk]"])]
            if picked == [w for w, _, _ in words_of(text)]:
                return " ".join(heard), 0.0 if score < 0.6 else 0.05
        return " ".join(heard), round(score, 3)

    def times(self, x16, text):
        """[vị trí, độ dài, mili giây, ...] cho từng từ. Từ máy không biết thì chia theo độ dài chữ."""
        words = words_of(text)
        if len(words) < 2:
            return [0, len(text), 0]
        got = self.hear(x16, [" ".join(w for w, _, _ in words), *sorted({w for w, _, _ in words}), "[unk]"])
        at = {0: 0.0}
        for i, j, n in difflib.SequenceMatcher(None, [w for w, _, _ in words], [w for w, _ in got], autojunk=False).get_matching_blocks():
            for k in range(n):
                at[i + k] = max(0.0, got[j + k][1])
        env = np.flatnonzero(np.abs(x16) > 0.02)
        end = (env[-1] if len(env) else len(x16)) / 16000
        marks = sorted(at.items()) + [(len(words), end)]
        out = []
        for (a, ta), (b, tb) in zip(marks, marks[1:]):
            span = sum(w[2] + 1 for w in words[a:b])
            done = 0
            for _, start, length in words[a:b]:
                out += [start, length, int(1000 * (ta + (tb - ta) * done / span))]
                done += length + 1
        for i in range(5, len(out), 3):
            out[i] = max(out[i], out[i - 3])
        return out


# ---------- Dựng ----------

def spellings(text, clear, voice, speed):
    """Các cách thử lần lượt khi máy nghe không ra: chữ đưa vào, giọng, tốc độ, mức giãn sau khi đọc."""
    bare = text if text[-1] in ".?!" else text + "."
    for way in _ways(text, bare, voice, speed):
        yield (*way, 1.0)
    if speed < SPEED:
        # Đọc thật chậm hay lẫn hơi thở ở đầu từ: đọc tốc độ thường rồi giãn ra thì sạch hơn
        for rate in (speed / SPEED, min(1.0, speed / SPEED * 1.15)):
            for say in dict.fromkeys((bare, text, bare[0].upper() + bare[1:])):
                yield say, voice, SPEED, round(rate, 3)


def _ways(text, bare, voice, speed):
    yield bare, voice, speed
    yield text, voice, speed
    yield bare, voice, round(speed * 0.92, 3)
    yield bare[0].upper() + bare[1:], voice, round(speed * 1.08, 3)
    if len(text.split()) == 1:
        yield f"{text}!", voice, speed
    yield bare, SPARE_VOICE if voice == COURSE_VOICE else ("af_heart" if voice[0] == "a" else "bf_emma"), speed


_ears = _voice = None


def synth(say, voice, speed, stretch=1.0):
    global _voice
    if _voice is None:
        import onnxruntime as rt
        from kokoro_onnx import Kokoro
        o = rt.SessionOptions()
        o.intra_op_num_threads = 3
        _voice = Kokoro.from_session(rt.InferenceSession(str(HOME / "kokoro/kokoro-v1.0.onnx"), o, providers=["CPUExecutionProvider"]), str(HOME / "kokoro/voices-v1.0.bin"))
    x = tidy(_voice.create(say, voice=voice, speed=speed, lang="en-gb" if voice[0] == "b" else "en-us")[0])
    if stretch == 1.0:
        return x
    slow = ffmpeg("-f", "f32le", "-ar", RATE, "-ac", "1", "-i", "-", "-af", f"atempo={stretch}", "-f", "f32le", "-", data=x.astype(np.float32).tobytes())
    return tidy(np.frombuffer(slow, np.float32).copy())


def down(x):
    """Nén như trong app rồi mới đưa cho máy nghe, để chấm đúng thứ người học nghe."""
    packed = ffmpeg("-f", "f32le", "-ar", RATE, "-ac", "1", "-i", "-", "-c:a", "aac", "-b:a", BITRATE, "-f", "adts", "-", data=x.astype(np.float32).tobytes())
    return np.frombuffer(ffmpeg("-f", "aac", "-i", "-", "-f", "f32le", "-ac", "1", "-ar", 16000, "-", data=packed), np.float32)


def make(job):
    """Dựng một bản đọc, trả về công thức đã chọn."""
    global _ears
    name, (text, voice, speed, clear), old = job
    wav = WAVS / f"{name}.wav"
    if old:
        if not wav.exists():
            save_wav(wav, synth(old["say"], old["voice"], old["speed"], old.get("stretch", 1.0)))
        return name, old
    _ears = _ears or Ears()
    best = None
    for say, v, s, slow in dict.fromkeys(spellings(text, clear, voice, speed)):
        x = synth(say, v, s, slow)
        heard, wrong = _ears.judge(down(x), text, clear)
        if best is None or wrong < best[1]["wrong"]:
            best = x, {"text": text, "say": say, "voice": v, "speed": s, "stretch": slow, "heard": heard, "wrong": wrong}
        if wrong == 0:
            break
    save_wav(wav, best[0])
    return name, best[1]


def inspect(job):
    """Kiểm tệp cuối cùng trong app và lấy mốc từng từ từ chính nó."""
    global _ears
    _ears = _ears or Ears()
    name, text, clear = job
    path = OUT / f"{name}.aac"
    if not path.exists() or path.stat().st_size < 400:
        return name, None, ["thiếu hoặc rỗng"], "", 1.0
    x = decode(path, 24000)
    x16 = decode(path, 16000)
    heard, wrong = _ears.judge(x16, text, clear)
    faults = []
    edge = RATE // 50
    # Bộ nén thêm chừng 40 ms lặng ở đầu
    if np.abs(x[-edge:]).max() > 0.06:
        faults.append("cụt cuối")
    if np.abs(x[:edge]).max() > 0.06:
        faults.append("cụt đầu")
    if (np.abs(x) >= 0.999).sum() > 3:
        faults.append("vỡ")
    if not -22 < active_db(x, RATE) < -16:
        faults.append(f"độ to {active_db(x, RATE):.1f} dB")
    if not 0.25 < len(x) / RATE < 12:
        faults.append(f"dài {len(x) / RATE:.1f} giây")
    return name, _ears.times(x16, text), faults, heard, wrong


def verify_model():
    for name, want in MODEL.items():
        h = hashlib.sha256()
        with open(HOME / "kokoro" / name, "rb") as f:
            while chunk := f.read(1 << 20):
                h.update(chunk)
        if h.hexdigest() != want:
            sys.exit(f"{name} không đúng SHA-256, không dùng.")


def main():
    args = argparse.ArgumentParser()
    args.add_argument("--check", action="store_true")
    args.add_argument("--retry", action="store_true")
    args.add_argument("--jobs", type=int, default=3)
    args = args.parse_args()
    plan = wanted()
    jobs = {name_of(k, *t[:3]): t for takes in plan.values() for k, t in takes.items()}
    takes = json.loads(TAKES.read_text(encoding="utf-8")) if TAKES.exists() else {}
    if args.retry:
        # Dựng lại theo cách khác những tệp mà bản nén cuối cùng máy vẫn nghe lệch
        for n in [n for n, t in takes.items() if t.get("final", 0) > 0]:
            del takes[n]
            (OUT / f"{n}.aac").unlink(missing_ok=True)
            (WAVS / f"{n}.wav").unlink(missing_ok=True)
    if not args.check:
        verify_model()
        OUT.mkdir(parents=True, exist_ok=True)
        todo = [(n, t, takes.get(n)) for n, t in jobs.items() if n not in takes or not (OUT / f"{n}.aac").exists() and not (WAVS / f"{n}.wav").exists()]
        print(f"{len(jobs)} bản đọc, cần dựng {len(todo)}", flush=True)
        with ProcessPoolExecutor(args.jobs) as pool:
            for i, (name, recipe) in enumerate(pool.map(make, todo, chunksize=4), 1):
                takes[name] = recipe
                if i % 100 == 0:
                    print(f"  {i}/{len(todo)}", flush=True)
                    TAKES.write_text(json.dumps(takes, ensure_ascii=False, indent=0, sort_keys=True), encoding="utf-8", newline="\n")
        takes = {n: takes[n] | {"rate": takes[n].get("rate")} for n in sorted(jobs)}
        for old in OUT.glob("*.aac"):
            if old.stem not in jobs:
                old.unlink()
        for n in jobs:
            if takes[n]["rate"] != BITRATE or not (OUT / f"{n}.aac").exists():
                for cut in (0, 1.5, 3):  # nén có thể đẩy đỉnh sóng vượt trần: vỡ thì hạ nhẹ rồi nén lại
                    ffmpeg("-i", WAVS / f"{n}.wav", "-map_metadata", "-1", "-af", f"volume=-{cut}dB", "-c:a", "aac", "-b:a", BITRATE, "-fflags", "+bitexact", "-flags:a", "+bitexact", OUT / f"{n}.aac")
                    if (np.abs(decode(OUT / f"{n}.aac", RATE)) >= 0.999).sum() <= 3:
                        break
                takes[n]["rate"] = BITRATE
        TAKES.write_text(json.dumps(takes, ensure_ascii=False, indent=0, sort_keys=True), encoding="utf-8", newline="\n")

    with ProcessPoolExecutor(args.jobs + 2) as pool:
        seen = {n: rest for n, *rest in pool.map(inspect, [(n, t[0], t[3]) for n, t in jobs.items()], chunksize=8)}
    if not args.check:
        for n, s in seen.items():
            takes[n]["final"] = s[3]
        TAKES.write_text(json.dumps(takes, ensure_ascii=False, indent=0, sort_keys=True), encoding="utf-8", newline="\n")
        index = {text: {k: [name_of(k, *t[:3]), *seen[name_of(k, *t[:3])][0]] for k, t in sorted(kinds.items())} for text, kinds in sorted(plan.items())}
        (OUT / "index.json").write_text(json.dumps(index, ensure_ascii=False, separators=(",", ":")), encoding="utf-8", newline="\n")
        import page
        page.write(jobs, takes, seen)

    broken = {n: s[1] for n, s in seen.items() if s[1]}
    unsure = {n: s for n, s in seen.items() if s[3] > 0}
    extra = sorted(p.name for p in OUT.glob("*.aac") if p.stem not in jobs)
    size = sum(p.stat().st_size for p in OUT.iterdir())
    for n, why in broken.items():
        print("LỖI", n, "; ".join(why))
    for n, s in sorted(unsure.items(), key=lambda u: -u[1][3])[:40]:
        print(f"NGHE LỆCH {s[3]:.2f} {jobs[n][0]!r} ({n.rsplit('-', 2)[1]}) -> {s[2]!r}")
    print(f"{len(jobs)} bản đọc, {size / 1e6:.2f} MB; {len(broken)} tệp hỏng, {len(unsure)} tệp Vosk nghe lệch, {len(extra)} tệp thừa")
    ok = not broken and not extra and size <= LIMIT_BYTES
    print("ĐẠT" if ok else "CHƯA ĐẠT")
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
