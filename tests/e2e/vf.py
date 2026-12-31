"""Bộ điều khiển máy ảo cho kiểm thử đầu cuối: chỉ cần Python 3, adb và API Docker ở máy.

Biến môi trường: ADB (đường dẫn adb), VF_APP (gói bản thử), VF_API (mặc định http://localhost:8080).
Chỉ chạy với gói bản thử và API trên máy; không bao giờ trỏ vào máy chủ thật.
"""
import csv, json, os, re, secrets, subprocess, sys, time, urllib.error, urllib.request
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "docs" / "kiem-thu"
ADB = os.environ.get("ADB", r"D:\Sdk\platform-tools\adb.exe" if os.name == "nt" else "adb")
APP = os.environ.get("VF_APP", "com.vinaflash.e2e")
API = os.environ.get("VF_API", "http://localhost:8080")
DB = os.environ.get("VF_DB", "vinaflash-db")  # container database thử
SECRET = Path(os.environ.get("TEMP", "/tmp")) / "vinaflash-e2e.json"  # mật khẩu thử, không nằm trong repo
assert APP != "com.vinaflash.mobile", "Không chạy trên bản đang dùng"
assert re.match(r"http://(localhost|127\.0\.0\.1)(:\d+)?$", API), "Chỉ chạy với API trên máy"
sys.stdout.reconfigure(encoding="utf-8")


def adb(*args, raw=False, timeout=60):
    out = subprocess.run([ADB, *args], stdin=subprocess.DEVNULL, capture_output=True, timeout=timeout).stdout
    return out if raw else out.decode("utf-8", "replace")


def sh(cmd):
    return adb("shell", cmd)


class Node:
    def __init__(self, n):
        self.text = (n.get("text") or n.get("content-desc") or n.get("hint") or "").replace("\n", " ").strip()
        self.kind = n.get("class", "").split(".")[-1]
        self.box = [int(x) for x in re.findall(r"-?\d+", n.get("bounds", "0 0 0 0"))]
        self.on = n.get("enabled") == "true"
        self.checked = n.get("checked") == "true"
        self.pkg = n.get("package", "")
        self.id = n.get("resource-id", "").split("/")[-1]  # AutomationId của MAUI
        self.clickable = n.get("clickable") == "true"

    @property
    def mid(self):
        a, b, c, d = self.box
        return (a + c) // 2, (b + d) // 2

    def __repr__(self):
        return f"{self.text!r}{self.box}{self.kind}{'' if self.on else ' TẮT'}{' ✓' if self.checked else ''}"


INPUTS = ("EditText", "AutoCompleteTextView")  # ô tìm của MAUI là loại thứ hai


def nodes(ids=False):
    """`ids=True`: lấy cả thành phần không có chữ nhưng có mã định danh."""
    for _ in range(3):
        xml = adb("exec-out", "sh", "-c", "rm -f /sdcard/vf.xml; timeout -s KILL 25 uiautomator dump /sdcard/vf.xml >/dev/null 2>&1; cat /sdcard/vf.xml")
        try:
            tree = [Node(n) for n in ET.fromstring(xml[xml.index("<?xml"):]).iter("node")]
        except (ValueError, ET.ParseError):
            continue
        return [n for n in tree if (n.text or ids and n.id or n.kind in (*INPUTS, "Switch")) and n.box[3] > n.box[1] and n.box[2] > n.box[0]]
    return []


def texts():
    return [n.text for n in nodes()]


def find(q, tree=None, exact=False, kind=None):
    """Khớp nguyên văn trước, rồi mới tới khớp một phần."""
    tree = nodes() if tree is None else tree
    tree = [n for n in tree if kind is None or n.kind == kind]
    low = q.lower()
    hit = [n for n in tree if n.text.lower() == low]
    return hit or ([] if exact else [n for n in tree if low in n.text.lower()])


def touch(x, y, wait=0.6):
    sh(f"input tap {x} {y}")
    time.sleep(wait)


def tap(q, nth=0, wait=1.0, scroll=6, exact=False):
    """Bấm vào chữ trên màn hình, tự cuộn xuống tìm nếu chưa thấy."""
    for i in range(scroll + 1):
        hit = [n for n in find(q, exact=exact) if n.mid[1] < 2320]
        # Trang và nút có khi trùng tên (Đăng nhập): bấm nút, không bấm tiêu đề
        if nth == 0: hit.sort(key=lambda n: n.kind != "Button")
        if hit:
            touch(*hit[min(nth, len(hit) - 1)].mid, wait)
            return True
        if i < scroll:
            swipe_up()
    raise AssertionError(f"Không thấy “{q}”. Đang có: {texts()[:25]}")


def swipe_up(far=900):
    sh(f"input swipe 540 1700 540 {1700 - far} 350")
    time.sleep(0.5)


def swipe_down(far=1200):
    sh(f"input swipe 540 700 540 {700 + far} 350")
    time.sleep(0.6)


def back(wait=0.8):
    sh("input keyevent 4")
    time.sleep(wait)


def field(index, value):
    box = [n for n in nodes() if n.kind in INPUTS][index]
    touch(*box.mid, 0.5)
    sh("input keyevent 123")
    if box.text:
        sh("input keyevent " + " ".join(["67"] * min(60, len(box.text) + 2)))
    if value:
        sh("input text '" + value.replace("'", "'\\''").replace(" ", "%s") + "'")
    time.sleep(0.4)


def hide_keyboard():
    if "mInputShown=true" in sh("dumpsys input_method"):
        back(0.5)


def wait_for(q, seconds=12):
    end = time.time() + seconds
    while time.time() < end:
        tree = nodes()
        if find(q, tree):
            return tree
        time.sleep(0.3)
    raise AssertionError(f"Chờ {seconds}s không thấy “{q}”. Đang có: {texts()[:25]}")


def shot(name, scale=0.33):
    path = OUT / "anh" / f"{name}.jpg"
    path.parent.mkdir(parents=True, exist_ok=True)
    png = adb("exec-out", "screencap", "-p", raw=True)
    try:
        import io
        from PIL import Image
        img = Image.open(io.BytesIO(png)).convert("RGB")
        img.resize((int(img.width * scale), int(img.height * scale))).save(path, quality=72)
    except ImportError:
        path = path.with_suffix(".png")
        path.write_bytes(png)
    return f"anh/{path.name}"


def launch(clear=False, wait=4):
    sh(f"am force-stop {APP}")
    if clear:
        sh(f"pm clear {APP}")
    sh(f"monkey -p {APP} 1")
    time.sleep(wait)


def foreground():
    return APP in sh("dumpsys window displays | grep mCurrentFocus")


def crashes():
    log = adb("logcat", "-d", "-b", "crash")
    return [l for l in log.splitlines() if APP in l]


# ---------- API và database Docker ----------
def api(method, path, body=None, token=None, raw=False):
    req = urllib.request.Request(API + path, method=method, data=None if body is None else json.dumps(body).encode())
    req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", f"Bearer {token}")
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            data = r.read()
            return r.status, (data if raw else json.loads(data) if data else None)
    except urllib.error.HTTPError as e:
        data = e.read()
        try:
            return e.code, json.loads(data)
        except ValueError:
            return e.code, data


def sql(query):
    r = subprocess.run(["docker", "exec", "-i", DB, "sh", "-c", 'psql -U "${POSTGRES_USER:-postgres}" -d "${POSTGRES_DB:-vinaflash}" -v ON_ERROR_STOP=1 -At -F "|"'],
                       input=query.encode(), capture_output=True)
    if r.returncode:
        raise RuntimeError(r.stderr.decode("utf-8", "replace"))
    return [l.split("|") for l in r.stdout.decode().splitlines() if l]


def accounts():
    return json.loads(SECRET.read_text()) if SECRET.exists() else {}


def account(key, name):
    """Tạo (một lần) tài khoản thử trên API ở máy; trả về email, mật khẩu, id, token."""
    known = accounts()
    if key in known:
        code, auth = api("POST", "/api/auth/login", {"email": known[key]["email"], "password": known[key]["password"]})
        if code == 200:
            return known[key] | {"token": auth["accessToken"]}
    acc = {"email": f"e2e-{key}-{secrets.token_hex(3)}@example.test", "password": "Vf9" + secrets.token_hex(6), "name": name}
    code, auth = api("POST", "/api/auth/register", {"email": acc["email"], "password": acc["password"], "displayName": name})
    assert code == 201, (code, auth)
    acc["id"] = auth["user"]["id"]
    known[key] = acc
    SECRET.write_text(json.dumps(known))
    return acc | {"token": auth["accessToken"]}


# ---------- Ma trận ----------
ROWS = OUT / "MA_TRAN.csv"
HEAD = ["mã", "màn hình", "trạng thái", "thành phần", "thao tác", "kỳ vọng", "thực tế", "kết quả", "ảnh", "mã lỗi"]


def save_row(row):
    rows = {}
    if ROWS.exists():
        with ROWS.open(encoding="utf-8-sig", newline="") as f:
            rows = {r["mã"]: r for r in csv.DictReader(f)}
    rows[row["mã"]] = row
    with ROWS.open("w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, HEAD)
        w.writeheader()
        w.writerows(rows[k] for k in sorted(rows))


def case(code, screen, state, part, action, expect, run, bug=""):
    """Kỳ vọng được ghi trước, `run` ném AssertionError nếu không đúng và trả về mô tả thực tế."""
    before = len(crashes())
    try:
        actual, result = run() or "Đúng như kỳ vọng", "ĐẠT"
        assert len(crashes()) <= before, "App văng"
    except Exception as e:  # ghi lại rồi chạy tiếp ca sau
        actual, result = f"{type(e).__name__}: {e}"[:400], "LỖI"
    image = shot(code)
    save_row(dict(zip(HEAD, [code, screen, state, part, action, expect, str(actual), result, image, bug])))
    print(f"{result:4} {code} {part}: {action}" + ("" if result == "ĐẠT" else f"\n     → {actual}"), flush=True)
    return result == "ĐẠT"


def see(*wanted, gone=()):
    """Chờ tới khi mọi chữ đã có và chữ trong `gone` đã biến mất."""
    end = time.time() + 12
    while True:
        tree = nodes()
        missing = [w for w in wanted if not find(w, tree)]
        left = [g for g in gone if find(g, tree)]
        if not missing and not left:
            return "Thấy: " + ", ".join(wanted) if wanted else "Đã biến mất: " + ", ".join(gone)
        if time.time() > end:
            raise AssertionError(f"Thiếu {missing}, còn thừa {left}. Đang có: {[n.text for n in tree][:25]}")
        time.sleep(0.4)


if __name__ == "__main__":  # python vf.py ls | tap=Chữ | shot=tên | back | up | down | field=0,chữ
    for arg in sys.argv[1:]:
        k, _, v = arg.partition("=")
        if k == "ls": print(*nodes(), sep="\n")
        elif k == "t": print(" ¦ ".join(texts()))
        elif k == "tap": tap(v)
        elif k == "xy": touch(*map(int, v.split(",")))
        elif k == "shot": print(shot(v))
        elif k == "back": back()
        elif k == "up": swipe_up()
        elif k == "down": swipe_down()
        elif k == "wait": time.sleep(float(v))
        elif k == "field": field(int(v.split(",")[0]), v.split(",", 1)[1])
