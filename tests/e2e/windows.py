"""Luồng chính trên app Windows, dữ liệu tách riêng ở %LOCALAPPDATA%\\VinaFlashDev.

Build trước bằng (PowerShell, thư mục gốc repo):
    $env:API_BASE_URL='http://localhost:8080'
    dotnet build src/VinaFlash.Mobile -c Release -f net10.0-windows10.0.19041.0 -r win-x64 `
      -p:MobileTargetFramework=net10.0-windows10.0.19041.0 -p:VfDev=true -p:OutputPath=obj/relcheck/w/
"""
import shutil
import vf
from chung import *

EXE = ROOT / "src/VinaFlash.Mobile/obj/relcheck/w/VinaFlash.Mobile.exe"
DATA = Path(os.environ["LOCALAPPDATA"]) / "VinaFlashDev"
if EXE.exists():  # thiếu -p:VfDev=true thì app thử mở nhầm dữ liệu của bản đang dùng
    assert b"VinaFlashDev" in EXE.with_suffix(".dll").read_bytes(), "Đây không phải bản Dev: build lại với -p:VfDev=true"


def ui(*args):
    r = subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(Path(__file__).with_name("win.ps1")), *args],
                       capture_output=True)
    return r.stdout.decode("utf-8", "replace").splitlines()


def words():
    return [l.split("|")[1] for l in ui("ls") if "|" in l]


def press(name, wait=0.8):
    out = ui("tap", name)
    assert out and out[-1].endswith("True"), f"Không bấm được “{name}”. Đang có: {words()[:30]}"
    time.sleep(wait)


def seen(*wanted, seconds=12):
    end = time.time() + seconds
    while True:
        now = words()
        missing = [w for w in wanted if not any(w in t for t in now)]
        if not missing:
            return "Thấy: " + ", ".join(wanted)
        if time.time() > end:
            raise AssertionError(f"Thiếu {missing}. Đang có: {now[5:40]}")


def picture(code):
    from PIL import Image
    raw = Path(os.environ["TEMP"]) / "vf-win.png"
    ui("shot", str(raw))
    img = Image.open(raw).convert("RGB")
    img.thumbnail((720, 720))
    (OUT / "anh").mkdir(exist_ok=True)
    img.save(OUT / "anh" / f"{code}.jpg", quality=72)
    return f"anh/{code}.jpg"


vf.shot, vf.crashes = picture, lambda: [] if ui("ls") != ["KHONG CHAY"] else ["đã tắt"]


def start(clear=False):
    subprocess.run(["powershell", "-NoProfile", "-Command",
                    "Get-Process VinaFlash.Mobile -EA SilentlyContinue | ? { $_.Path -like '*relcheck*' } | Stop-Process -Force"])
    time.sleep(1)
    if clear and DATA.exists():
        shutil.rmtree(DATA)
    subprocess.Popen([str(EXE)], cwd=EXE.parent, creationflags=0x00000008)
    time.sleep(8)


def lesson(name):
    exercises = answers()[name]
    for i, ex in enumerate(exercises, 1):
        seen(f"{i} / {len(exercises)}")
        p, kind = ex["payload"], ex["type"]
        if kind in ("MultipleChoice", "ListenChoose"):
            press(p["options"][p["correctIndex"]])
        elif kind == "WordOrder":
            for w in p["correctTokens"]:
                press(w, 0.3)
        elif kind == "MatchPairs":
            for pair in p["pairs"]:
                press(pair["left"], 0.2), press(pair["right"], 0.4)
        elif p.get("choices"):
            press(p["acceptedAnswers"][0])
        else:
            ui("set", "0", (p.get("acceptedAnswers") or [p.get("ttsText")])[0])
        press("Kiểm tra") if "Kiểm tra" in words() else None
        seen("Tiếp tục")
        press("Tiếp tục")


if __name__ == "__main__":
    S = "App Windows"
    start(clear=True)
    case("W01", S, "mới cài", "Chào mừng", "bấm qua bốn bước", "Vào Bài 1",
         lambda: ([press(q, 1.2) for q in ("Bắt đầu", "Học tập", "30 XP", "Mới bắt đầu", "Bỏ qua")], seen("1 / 8"))[1])
    case("W02", S, "khách", "Đủ 8 dạng câu", "làm đúng hết", "Hiện kết quả",
         lambda: (lesson("Bài 1: Chào hỏi & Giới thiệu"), seen("Độ chính xác"))[1])
    case("W03", S, "đã học", "Mở lại app", "tắt rồi mở", "Vào thẳng trang Học, còn tiến độ",
         lambda: (start(), press("Để sau", 3), press("Để sau", 3), start(), seen("Chương 1", "bài đang học"))[4])
    for code, name in (("W04", "Luyện tập"), ("W05", "Nhiệm vụ"), ("W06", "Giải đấu"), ("W07", "Bạn bè")):
        case(code, S, "khách", f"Tab {name}", "bấm", "Mở được trang", lambda: (press(f"Tab {name}", 2), check(name in words(), " ¦ ".join(words()[5:30])))[1])

    def sign_in_here():
        press("Tab Bạn bè", 2)
        press("Đăng nhập", 3)
        assert_local_api()
        acc = accounts()["khach"]
        ui("set", "0", acc["email"]), ui("set", "1", acc["password"])
        press("Đăng nhập", 6)
        for _ in range(3):
            if "Để sau" in words():
                press("Để sau", 2)
        press("Hồ sơ", 3)
        return seen(acc["name"], f"Tổng XP: {total_xp('khach')}")

    case("W08", S, "khách", "Đăng nhập", "tài khoản đã học trên điện thoại", "Hồ sơ khớp XP trong database", sign_in_here)
