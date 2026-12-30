"""Điều khiển VinaFlash Dev trên máy Android, không bao giờ đọc hay chạm app khác.

Mỗi thao tác hỏi máy ngay trước và ngay sau. Thao tác chạm, vuốt, gõ còn được máy tự kiểm lần nữa trong cùng một lệnh shell,
nên app khác chen lên giữa lúc tìm chữ và lúc chạm thì lệnh chạm không chạy.
"""
import io
import os
import re
import time
import sys
from pathlib import Path

APP = "com.vinaflash.mobile.dev"
os.environ["VF_APP"] = APP
os.environ.setdefault("VF_API", "http://localhost:8080")
if os.environ.get("ANDROID_HOME"):
    os.environ.setdefault("ADB", str(Path(os.environ["ANDROID_HOME"]) / "platform-tools" / ("adb.exe" if os.name == "nt" else "adb")))
sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tests" / "e2e"))
import vf  # noqa: E402

ASK = "dumpsys window displays | grep -E 'mCurrentFocus|mFocusedApp'; dumpsys activity activities | grep -E 'ResumedActivity'"
REFUSED = "VF_TU_CHOI"
SECRETS = re.compile(r"(?i)(bearer\s+|password\S*\s*[=:]\s*|token\S*\s*[=:]\s*)\S+|eyJ[\w-]+\.[\w-]+\.[\w-]+|[\w.+-]+@[\w-]+\.[\w.]+")


class Refused(Exception):
    pass


def choose_device():
    """Chỉ một máy được nối, hoặc máy ghi trong VF_SERIAL."""
    rows = [l.split() for l in vf.adb("devices").splitlines()[1:] if l.strip()]
    ready = [r[0] for r in rows if len(r) > 1 and r[1] == "device"]
    want = os.environ.get("VF_SERIAL")
    if want and want not in ready:
        raise Refused("Không thấy máy ghi trong VF_SERIAL.")
    if not want and len(ready) != 1:
        raise Refused(f"Cần đúng một máy Android đang nối, hiện có {len(ready)}. Đặt VF_SERIAL để chọn.")
    os.environ["ANDROID_SERIAL"] = want or ready[0]


def on_top():
    """Đọc mới từ máy mỗi lần gọi. Mọi cửa sổ đang nhận chạm và mọi màn hình đang mở đều phải là VinaFlash Dev."""
    lines = [l.strip() for l in vf.sh(ASK).splitlines() if l.strip() and not l.strip().endswith("=null")]
    focus = [l for l in lines if "mCurrentFocus" in l]
    return bool(focus) and all(re.search(rf"[ /]{re.escape(APP)}/", l) for l in lines)


def must_be_on_top(when):
    if not on_top():
        raise Refused(f"VinaFlash Dev không ở trên cùng {when}. Không đọc, không chạm gì thêm. Mở lại app rồi thử tiếp.")


def guarded(action):
    """Hỏi trước, làm, hỏi sau. Kết quả chỉ được trả ra khi cả hai lần đều đạt."""
    choose_device()
    must_be_on_top("trước thao tác")
    result = action()
    must_be_on_top("sau thao tác")
    return result


def shell_if_on_top(command):
    out = vf.sh(f"f=$(dumpsys window displays | grep mCurrentFocus); case \"$f\" in *' {APP}/'*) {command};; *) echo {REFUSED};; esac")
    if REFUSED in out:
        raise Refused("App khác vừa chen lên, đã bỏ thao tác.")


def read_nodes():
    def dump():
        try:
            return vf.nodes(ids=True)
        finally:
            vf.sh("rm -f /sdcard/vf.xml")
    tree = guarded(dump)
    if any(n.pkg != APP for n in tree):
        raise Refused("Trên màn hình có thành phần của app khác.")
    return tree


def see():
    return [f"{n.text!r}{f' #{n.id}' if n.id else ''} {n.kind} {n.box}{'' if n.on else ' TẮT'}{' ✓' if n.checked else ''}" for n in read_nodes()]


def tap(target, nth=0):
    """`#mã` tìm theo mã định danh, còn lại tìm theo chữ."""
    tree = read_nodes()
    hits = [n for n in tree if n.id == target[1:]] if target.startswith("#") else vf.find(target, tree)
    if len(hits) <= nth:
        raise LookupError(f"Không thấy “{target}”. Đang có: {[n.text or '#' + n.id for n in tree][:30]}")
    hits.sort(key=lambda n: n.kind != "Button")
    x, y = hits[nth].mid

    def touch():
        shell_if_on_top(f"input tap {x} {y}")
        time.sleep(0.8)
    guarded(touch)
    return f"Đã chạm “{hits[nth].text or target}”."


def type_text(text):
    if not text.isascii() or not text.isprintable():
        raise ValueError("adb chỉ gõ được chữ không dấu, một dòng.")
    safe = text.replace("'", "'\\''").replace(" ", "%s")
    guarded(lambda: shell_if_on_top(f"input text '{safe}'"))
    return f"Đã gõ {len(text)} ký tự."


def swipe(direction):
    """Chỉ vuốt trong khoảng giữa màn hình: vuốt sát mép là cử chỉ về màn hình chính hoặc kéo bảng thông báo."""
    def move():
        w, h = (int(v) for v in re.findall(r"(\d+)x(\d+)", vf.sh("wm size"))[-1])
        x, y, dx, dy = w // 2, h // 2, w // 4, h // 5
        a = {"len": (x, y + dy, x, y - dy), "xuong": (x, y - dy, x, y + dy), "trai": (x + dx, y, x - dx, y), "phai": (x - dx, y, x + dx, y)}[direction]
        shell_if_on_top("input swipe %d %d %d %d 350" % a)
        time.sleep(0.6)
    guarded(move)
    return f"Đã vuốt {direction}."


def back():
    def press():
        shell_if_on_top("input keyevent 4")
        time.sleep(0.8)
    guarded(press)
    return "Đã quay lại."


def open_app():
    choose_device()
    vf.sh(f"monkey -p {APP} -c android.intent.category.LAUNCHER 1")
    for _ in range(20):
        time.sleep(0.5)
        if on_top():
            return "VinaFlash Dev đang ở trên cùng."
    raise Refused("Không mở được VinaFlash Dev, hoặc máy đang khóa.")


def screenshot(name, folder):
    """Ảnh chỉ nằm trong bộ nhớ cho tới khi lần hỏi sau đạt, nên ảnh của app khác không bao giờ chạm tới đĩa."""
    if not re.fullmatch(r"[\w-]{1,60}", name):
        raise ValueError("Tên ảnh chỉ gồm chữ, số, gạch nối.")
    raw = guarded(lambda: vf.adb("exec-out", "screencap", "-p", raw=True))
    from PIL import Image
    img = Image.open(io.BytesIO(raw)).convert("RGB")
    img.thumbnail((1100, 1100))
    folder.mkdir(parents=True, exist_ok=True)
    path = folder / f"{name}.jpg"
    img.save(path, quality=80)
    return path


def app_log(lines=80):
    choose_device()
    pid = vf.sh(f"pidof {APP}").strip()
    if not pid.isdigit():
        return "App không chạy."
    lines = max(1, min(int(lines), 400))
    # -t của logcat đếm theo bản ghi, một lỗi .NET cả chục dòng vẫn là một bản ghi
    log = SECRETS.sub("[đã che]", vf.sh(f"logcat -d --pid={pid} -t {lines}")).splitlines()[-lines:]
    return "\n".join(line[:300] for line in log)
