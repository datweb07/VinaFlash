"""Dựng video giới thiệu 25 giây, bản dọc và bản ngang, từ ảnh app thật, hình và tiếng của chính app.
Chép luôn sang web/admin/public/video, kèm ảnh bìa, cho trang chủ web.

    python tools/video/build.py <thư mục có cài @playwright/test>      ra dist/video/*.mp4

Từng khung hình được tính theo thời gian nên lần nào dựng cũng ra như nhau. Cần ffmpeg và trình duyệt Edge.
"""
import json, shutil, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "dist" / "video"
WEB = ROOT / "web/admin/public/video"
SFX = ROOT / "src/VinaFlash.Mobile/Resources/Raw/sfx"
FPS, SECONDS, PARTS = 30, 25, 3
# giây → tiếng của app
SOUNDS = [(0.3, "sheet_open"), (1.2, "tap_soft"), (4.0, "card_flip"), (5.0, "correct"), (9.0, "card_flip_b"), (10.0, "correct_3"),
          (13.5, "card_flip_c"), (14.5, "correct_5"), (18.0, "streak_ignite"), (22.0, "lesson_done")]


def frames(pw, folder, shape, part):
    subprocess.run(["node", str(HERE / "frames.mjs"), str(Path(pw).resolve()), str(folder), shape, str(part), str(PARTS), str(FPS * SECONDS), str(FPS)], check=True)


def loudness(path):
    done = subprocess.run(["ffmpeg", "-hide_banner", "-i", str(path), "-af", "loudnorm=print_format=json", "-f", "null", "-"], capture_output=True, text=True).stderr
    return json.loads(done[done.rindex("{"):done.rindex("}") + 1])["input_i"]


def build(pw, shape):
    with tempfile.TemporaryDirectory() as tmp:
        with ThreadPoolExecutor(PARTS) as pool:
            list(pool.map(lambda i: frames(pw, tmp, shape, i), range(PARTS)))
        files = [a for _, name in SOUNDS for a in ("-i", str(SFX / f"{name}.ogg"))]
        late = "".join(f"[{i + 1}:a]adelay={int(at * 1000)}:all=1[s{i}];" for i, (at, _) in enumerate(SOUNDS))
        mix = "".join(f"[s{i}]" for i in range(len(SOUNDS))) + f"amix={len(SOUNDS)}:normalize=0,apad,atrim=0:{SECONDS},alimiter=limit=0.9[a];[0:v]scale=in_range=pc:out_range=tv,format=yuv420p[v]"
        target = OUT / f"vinaflash-{shape}.mp4"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", str(FPS), "-i", f"{tmp}/%04d.jpg", *files, "-filter_complex", late + mix, "-map", "[v]", "-map", "[a]",
                        "-c:v", "libx264", "-preset", "slow", "-crf", "21", "-c:a", "aac", "-b:a", "128k", "-t", str(SECONDS), "-movflags", "+faststart", str(target)], check=True)
        WEB.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(target, WEB / f"{shape}.mp4")
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-ss", "2.6", "-i", str(target), "-frames:v", "1", "-vf", f"scale={720 if shape == 'doc' else 1280}:-2",
                        "-c:v", "libwebp", "-quality", "82", str(WEB / f"{shape}.webp")], check=True)
        size = target.stat().st_size / 1e6
        print(f"{target.name} {size:.2f} MB, độ to {loudness(target)} LUFS", "ĐẠT" if size < 5 else "QUÁ NẶNG")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for shape in sys.argv[2:] or ("doc", "ngang"):
        build(sys.argv[1], shape)
