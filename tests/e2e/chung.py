"""Hàm dùng chung cho các nhóm ca: đăng nhập, chuyển tab, làm bài."""
import tai_khoan
import unicodedata
from vf import *

GROUPS = {}


def group(f):
    GROUPS[f.__name__] = f
    return f


def one(query):
    rows = sql(query)
    return rows[0][0] if rows else None


def uid(key):
    return accounts()[key]["id"]


def total_xp(key):
    return int(one(f'''select "TotalXp" from user_profile_stats where "UserId"='{uid(key)}' '''))


def check(ok, message):
    assert ok, message
    return message


def tab(name):
    if not find("Tab Học"):  # lời mời nhắc học có thể hiện trễ
        dismiss()
    for _ in range(10):  # vừa mở app thì thanh tab hiện trễ, bấm Quay lại sớm là thoát app
        if find("Tab Học") or find("Quay lại"):
            break
        time.sleep(1)
    for _ in range(5):
        if find(f"Tab {name}"):
            return tap(f"Tab {name}", scroll=0)
        back(wait=2)
    launch()
    tap(f"Tab {name}", scroll=0)


def dismiss():
    """Đóng hộp thoại sự kiện, lời mời nhắc học, màn thưởng nếu đang phủ lên."""
    for _ in range(6):
        tree = nodes()
        for q in ("Để sau", "Tuyệt vời", "Nhận", "Tiếp tục"):
            if find(q, tree, exact=True) and not find("Tab Học", tree):
                tap(q, scroll=0, exact=True)
                break
        else:
            return


def sign_in(key):
    """Đăng nhập bằng giao diện. Chỉ gõ mật khẩu sau khi thấy app gọi API trên máy."""
    launch(clear=True, wait=6)
    for q in ("Bắt đầu", "Học tập", "20 XP", "Mới bắt đầu", "Bỏ qua"):
        tap(q)
    wait_for("1 / 8")
    tap("Thoát bài học?")
    dismiss_exit()
    tap("Hồ sơ", wait=1.5)
    tap("Tạo tài khoản", wait=2)
    assert_local_api()
    tap("Đã có tài khoản?")
    acc = accounts()[key]
    field(0, acc["email"])
    field(1, acc["password"])
    hide_keyboard()
    tap("Đăng nhập", exact=True, wait=5)
    dismiss()


def dismiss_exit():
    for q in ("Thoát", "Rời bài", "Thoát bài"):
        if find(q, exact=True):
            return tap(q, exact=True, scroll=0, wait=1.5)


def assert_local_api():
    for _ in range(8):  # nhật ký của Docker có lúc tới chậm vài giây
        log = subprocess.run(["docker", "logs", "--since", "25s", os.environ.get("VF_API_BOX", "vinaflash-api")], capture_output=True)
        if b"/api/auth/features" in log.stdout + log.stderr:
            return
        time.sleep(1)
    raise AssertionError("App không trỏ vào API trên máy: dừng, không gõ mật khẩu")


# ---------- Dùng chung khi làm bài ----------
SEED = {}


def plain(text):
    """adb chỉ gõ được chữ không dấu."""
    text = unicodedata.normalize("NFD", text.replace("đ", "d").replace("Đ", "D"))
    return "".join(c for c in text if unicodedata.category(c) != "Mn")


def answers():
    """Đáp án lấy từ khóa đóng kèm app, để làm bài đúng hoặc sai có chủ đích."""
    if not SEED:
        path = next(p for p in ROOT.glob("src/**/sample-course-vi.json") if not {"bin", "obj"} & set(p.parts))
        for unit in json.loads(path.read_text(encoding="utf-8-sig"))["units"]:
            for lesson in unit["lessons"]:
                SEED[lesson["title"]] = lesson["exercises"]
    return SEED


def solve(lesson, right=True, stop_at=None):
    """Làm bài tới hết, hoặc dừng trước câu `stop_at`."""
    for i in range(1, stop_at or len(answers()[lesson]) + 1):
        solve_one(answers()[lesson], i, right)


def solve_one(exercises, i, right=True):
    wait_for(f"{i} / {len(exercises)}")
    p, kind = exercises[i - 1]["payload"], exercises[i - 1]["type"]
    if kind in ("MultipleChoice", "ListenChoose"):
        good = p["options"][p["correctIndex"]]
        tap(good if right else next(o for o in p["options"] if o != good), exact=True, scroll=1, wait=0.4)
    elif kind == "WordOrder":
        for w in p["correctTokens"] if right else p["correctTokens"][::-1]:
            touch(*max((n for n in nodes() if n.text == w), key=lambda n: n.box[1]).mid, 0.6)
    elif kind == "MatchPairs":
        for pair in p["pairs"]:
            tap(pair["left"], exact=True, scroll=0, wait=0.3)
            tap(pair["right"], exact=True, scroll=0, wait=0.5)
    else:
        good = (p.get("acceptedAnswers") or [p.get("ttsText") or p.get("text") or ""])[0]
        options = p.get("choices")
        if options:
            tap(good if right else next(o for o in options if o != good), exact=True, scroll=1, wait=0.4)
        else:
            field(0, plain(good) if right else "zzz")
            hide_keyboard()
    if find("Kiểm tra", exact=True):
        tap("Kiểm tra", exact=True, scroll=0, wait=0.8)
    wait_for("Tiếp tục")
    tap("Tiếp tục", exact=True, scroll=0, wait=0.6)


def redo(text):
    """Câu sai được hỏi lại cuối bài, mỗi câu nhiều nhất hai lần. Máy ảo không gõ được chữ có dấu nên câu dịch vẫn sai."""
    for _ in range(2):
        if not find("Làm lại", exact=True):
            return
        field(0, text)
        hide_keyboard()
        tap("Kiểm tra", exact=True, scroll=0, wait=0.8)
        wait_for("Tiếp tục")
        tap("Tiếp tục", exact=True, scroll=0, wait=0.8)


def finish_result():
    for _ in range(8):
        tree = nodes()
        if find("Tab Học", tree):
            return
        for q in ("Tiếp tục", "Xong", "Để sau", "Nhận", "Mở rương", "Tuyệt vời"):
            if find(q, tree, exact=True):
                tap(q, exact=True, scroll=0, wait=1.2)
                break
        else:
            touch(540, 1200, 1)
