"""Mười kịch bản chính trên bản Release Windows, bấm bằng mã định danh (AutomationId) chứ không bằng tọa độ.

    set VF_DB=... & set VF_API_BOX=...      (tên container database và API thử, mặc định vinaflash-db / vinaflash-api)
    python muoi.py [số lần] [tên kịch bản …]

Cần: bản dựng như đầu tệp windows.py; API ở máy có Payment__* và Sepay__WebhookSecret giả, AiTutor__BaseUrl trỏ vào gemini_gia.py.
Khóa webhook giả lấy từ chính container API trên máy. Không có gì chạm máy chủ thật.
"""
import contextlib, hashlib, hmac, random, sqlite3, uuid
from windows import *

BOX = os.environ.get("VF_API_BOX", "vinaflash-api")
KQ = ROOT / "docs" / "mcp" / "MUOI_KICH_BAN.csv"


def ids():
    return [l.split("|")[1] for l in ui("ids") if l.count("|") >= 2]


def bam(code, wait=0.6, seconds=12):
    """Bấm nút có mã này; trang mới nằm đè trang cũ nên lấy cái sau cùng."""
    end = time.time() + seconds
    while True:
        out = ui("tap", code, "cuoi")
        if out and out[-1].endswith("True"):
            return time.sleep(wait)
        if time.time() > end:
            raise AssertionError(f"Không bấm được {code}. Đang có: {[i for i in ids() if i][-25:]}")
        time.sleep(0.4)


def co(code, seconds=12):
    end = time.time() + seconds
    while code not in ids():
        assert time.time() < end, f"Không thấy {code}. Đang có: {[i for i in ids() if i][-25:]}"
        time.sleep(0.3)


def go(code, text):
    co(code)
    out = ui("set", code, text)
    assert out and out[-1] == "set", f"Không gõ được vào {code}: {out}"


def qua_chao_mung():
    start(clear=True)
    for q in ("Bắt đầu", "Học tập", "30 XP", "Mới bắt đầu", "Bỏ qua"):
        press(q, 1.0)
    seen("1 / 8")


def ve_trang_hoc():
    for _ in range(10):
        have = ids()
        if "nut_RoadCell" in have:
            return later()
        for q in ("Tiếp tục", "Xong", "Để sau", "Nhận", "Mở rương", "Tuyệt vời", "Đã hiểu", "Tắt"):
            if q in words():
                press(q, 1.0)
                break
        else:
            time.sleep(0.6)
    raise AssertionError(f"Không về được trang Học: {words()[5:25]}")


def bai_mot():
    lesson("Bài 1: Chào hỏi & Giới thiệu")
    return seen("Độ chính xác")


def dang_ky():
    """Tài khoản mới qua giao diện, chỉ gõ mật khẩu sau khi chắc app đang gọi API trên máy."""
    bam("nut_Profile", 1.5)
    bam("nut_SignUp" if "nut_SignUp" in ids() else "nut_TaoTaiKhoan", 1.5)
    assert_local_api()
    ten = f"m10-{int(time.time())}{random.randint(10, 99)}"
    go("o_DisplayName", "Muoi Kich Ban")
    go("o_Email", f"{ten}@example.test")
    go("o_PasswordHint", "Vf9" + ten)
    bam("nut_SignUp", 3)
    end = time.time() + 15
    while not (row := sql(f"""select "Id" from "AspNetUsers" where "Email"='{ten}@example.test'""")):
        assert time.time() < end, f"Chưa có tài khoản trong database: {words()[-15:]}"
        time.sleep(0.5)
    later()
    return row[0][0]


LUU = Path(os.environ["TEMP"]) / ("vinaflash-da-hoc" + ("" if KHO == "relcheck" else "-" + KHO))


def tat():
    subprocess.run(["powershell", "-NoProfile", "-Command", f"Get-Process VinaFlash.Mobile -EA SilentlyContinue | ? {{ $_.Path -like '*{KHO}*' }} | Stop-Process -Force"])
    time.sleep(0.7)


def da_hoc():
    """Khách vừa học xong Bài 1. Lần đầu làm thật rồi cất dữ liệu app, các lần sau chép lại cho nhanh."""
    if not LUU.exists():
        qua_chao_mung(), bai_mot(), ve_trang_hoc()
        time.sleep(1), tat()
        shutil.copytree(DATA, LUU)
    else:
        tat()
        for _ in range(20):  # app vừa tắt còn giữ tệp thêm một lúc
            shutil.rmtree(DATA, ignore_errors=True)
            if not DATA.exists():
                break
            time.sleep(0.3)
        shutil.copytree(LUU, DATA)
        _ma_luot_hoc_moi()
    start()
    ve_trang_hoc()


def _ma_luot_hoc_moi():
    """Máy chủ không nhận một lượt học đã thuộc về tài khoản khác, nên mỗi lần chép phải là một lượt mới."""
    db = sqlite3.connect(next(DATA.rglob("vinaflash.db3")))
    with db:
        for (ma,) in db.execute('select "Id" from "LessonAttempts"').fetchall():
            db.execute('update "LessonAttempts" set "Id"=? where "Id"=?', (str(uuid.uuid4()), ma))
    db.close()


# ---------- Mười kịch bản ----------
def chao_mung():
    qua_chao_mung()
    return "Vào thẳng Bài 1"


def bai_hoc():
    qua_chao_mung()
    return bai_mot()


def on_the():
    da_hoc()
    bam("tab_Practice", 1)
    bam("nut_PracticeDecks", 1)
    bam("nut_OnTapNgay", 1)
    for i in range(3):
        bam("nut_LatTheXemNghia", 0.8)
        bam("nut_Good" if i else "nut_Again", 0.8)
    bam("nut_Back", 1), bam("nut_Back", 1)
    bam("nut_PracticeStats", 1.5)
    return seen("7 ngày gần đây", "Huy hiệu tiếp theo")


def mat_mang():
    """Ngắt API khi đang học, học xong vẫn được, có mạng lại thì XP lên máy chủ."""
    da_hoc()
    uid = dang_ky()
    truoc = xp(uid)
    ve_hoc()
    subprocess.run(["docker", "stop", "-t", "1", BOX], capture_output=True)
    try:
        bam_ten("Bài 2: Gia đình thân yêu, bài đang học")
        if "nut_BatDau" in ids():
            bam("nut_BatDau", 1)
        lesson("Bài 2: Gia đình thân yêu")
        seen("Độ chính xác")
    finally:
        subprocess.run(["docker", "start", BOX], capture_output=True)
        cho_api()
    ve_trang_hoc()
    start()  # mở lại app là lúc chắc chắn đồng bộ
    end = time.time() + 40
    while xp(uid) <= truoc:
        assert time.time() < end, f"XP vẫn {truoc} sau khi có mạng lại"
        time.sleep(1)
    return f"XP trên máy chủ từ {truoc} lên {xp(uid)}"


def dang_ky_moi():
    da_hoc()
    uid = dang_ky()
    end = time.time() + 20
    while xp(uid) == 0:
        assert time.time() < end, "Tiến độ lúc làm khách chưa theo sang tài khoản"
        time.sleep(0.7)
    return f"Có tài khoản, mang theo {xp(uid)} XP của lúc làm khách"


def cua_hang():
    da_hoc()
    uid = dang_ky()
    sql(f"""update "wallets" set "Coins"=1000 where "UserId"='{uid}'""")
    ve_hoc()
    bam("nut_shop", 2)
    truoc = xu(uid)
    press("200 xu", 1)
    press("Mua ngay", 2)
    end = time.time() + 10
    while xu(uid) != truoc - 200:
        assert time.time() < end, f"Xu {truoc} → {xu(uid)}"
        time.sleep(0.5)
    return f"Xu {truoc} → {xu(uid)}, có Khiên bảo vệ chuỗi"


def nap_tien():
    """Tạo đơn, "ngân hàng" giả báo tiền vào bằng webhook có chữ ký, app tự sang trang thành công."""
    da_hoc()
    uid = dang_ky()
    ve_hoc()
    bam("nut_shop", 2), bam("nut_NapKimCuong", 2)
    truoc = ngoc(uid)
    press("19.000 đ", 3)
    end = time.time() + 12
    while not (don := sql(f"""select "Code" from "payment_orders" where "UserId"='{uid}'""")):
        assert time.time() < end, f"Chưa có đơn: {words()[-20:]}"
        time.sleep(0.5)
    tien_vao(don[0][0], 19000)
    seen("Kim cương đã vào ví", seconds=25)
    assert ngoc(uid) == truoc + 100, f"Kim cương {truoc} → {ngoc(uid)}"
    picture("nap-xong")
    return f"Kim cương {truoc} → {ngoc(uid)}"


def vao_bong():
    bam("tab_Practice", 1.5)
    bam("nut_NoiChuyenVoiBong", 2)
    if "o_BongNamSinh" in ids():
        go("o_BongNamSinh", "1998")
        bam("nut_BongXacNhan", 2)
    if "nut_DongYAiNut" in ids():
        bam("nut_DongYAiNut", 2)


def bong():
    da_hoc()
    dang_ky()
    ve_hoc()
    vao_bong()
    urllib.request.urlopen("http://localhost:8099/dat?kieu=nhanh&noi=I+like+your+small+cat").read()
    go("o_BongMoiViet", "Hello Bong, I have cat")
    bam("nut_Gui", 1)
    return seen("Hello Bong, I have cat", "I like your small cat", seconds=20)


def cai_dat():
    da_hoc()
    bam("nut_Profile", 1.2), bam("nut_Settings", 1.2)
    dau = trang_thai("nut_ReduceMotion"), trang_thai("nut_GiongCuaMay")
    bam("nut_ReduceMotion", 0.6), bam("nut_GiongCuaMay", 0.6)
    sau = trang_thai("nut_ReduceMotion"), trang_thai("nut_GiongCuaMay")
    assert dau[0] != sau[0] and dau[1] != sau[1], f"{dau} → {sau}"
    start()
    bam("nut_Profile", 1.2), bam("nut_Settings", 1.2)
    giu = trang_thai("nut_ReduceMotion"), trang_thai("nut_GiongCuaMay")
    assert giu == sau, f"Mở lại app thì mất: {sau} → {giu}"
    return f"Giữ đúng sau khi mở lại: {giu}"


# ---------- Đồ dùng ----------
def bam_ten(name):
    press(name, 1.2)


def trang_thai(code):
    """Lời trình đọc màn hình nói về nút này, kể cả khi nút nằm ngoài khung nhìn."""
    return (ui("xem", code) or [None])[-1]


def ve_hoc():
    for _ in range(6):
        have = ids()
        if "tab_Learn" in have and "nut_Back" not in have:
            break
        bam("nut_Back", 1)
        later(1)
    bam("tab_Learn", 1)
    later()


def cho_api():
    for _ in range(60):
        try:
            if urllib.request.urlopen(API + "/health", timeout=2).status == 200:
                return
        except OSError:
            time.sleep(0.5)
    raise AssertionError("API trên máy không lên lại")


def _so(query):
    row = sql(query)
    return int(row[0][0] or 0) if row else 0


def xp(uid):
    return _so(f"""select "TotalXp" from user_profile_stats where "UserId"='{uid}'""")


def xu(uid):
    return _so(f"""select "Coins" from "wallets" where "UserId"='{uid}'""")


def ngoc(uid):
    return _so(f"""select "Gems" from "wallets" where "UserId"='{uid}'""")


def tien_vao(noi_dung, so_tien):
    env = dict(l.split("=", 1) for l in subprocess.run(["docker", "exec", BOX, "env"], capture_output=True, text=True).stdout.splitlines() if "=" in l)
    from datetime import datetime, timedelta, timezone
    luc = datetime.now(timezone(timedelta(hours=7))).strftime("%Y-%m-%d %H:%M:%S")
    so = random.randint(10**8, 10**9)
    than = json.dumps({"id": so, "gateway": "Thu", "transactionDate": luc, "accountNumber": env["Payment__AccountNumber"], "subAccount": "", "transferType": "in",
                       "transferAmount": so_tien, "code": noi_dung, "content": f"{noi_dung} thu", "referenceCode": f"THU{so}"}).encode()
    t = str(int(time.time()))
    ky = "sha256=" + hmac.new(env["Sepay__WebhookSecret"].encode(), t.encode() + b"." + than, hashlib.sha256).hexdigest()
    req = urllib.request.Request(API + "/api/payments/sepay/webhook", than, {"Content-Type": "application/json", "X-SePay-Timestamp": t, "X-SePay-Signature": ky})
    assert urllib.request.urlopen(req, timeout=15).status == 200


BAI = {f.__name__: f for f in (chao_mung, bai_hoc, on_the, mat_mang, dang_ky_moi, cua_hang, nap_tien, bong, cai_dat)}

if __name__ == "__main__":
    shutil.rmtree(LUU, ignore_errors=True)  # bản dựng mới thì dữ liệu cất phải mới
    lan = int(sys.argv[1]) if len(sys.argv) > 1 else 1
    chon = sys.argv[2:] or list(BAI)
    ket = {}
    if KQ.exists():
        with KQ.open(encoding="utf-8-sig", newline="") as f:
            ket = {r["kịch bản"]: r for r in csv.DictReader(f)}
    hong = 0
    for ten in chon:
        dat, noi, tong = 0, "", 0
        for luot in range(lan):
            t = time.time()
            try:
                noi = BAI[ten]()
                dat += 1
            except Exception as e:
                noi = f"{type(e).__name__}: {e}"[:500]
                with contextlib.suppress(Exception):
                    picture(f"muoi-{ten}")
            tong += time.time() - t
            print("ĐẠT " if dat > luot else "LỖI ", ten, f"{time.time() - t:.0f} giây", noi, flush=True)
            if dat <= luot:
                break  # phải đạt liên tiếp
        hong += dat < lan
        ket[ten] = {"kịch bản": ten, "đạt liên tiếp": f"{dat}/{lan}", "giây mỗi lần": f"{tong / max(1, dat):.0f}", "thực tế": noi, "kết quả": "ĐẠT" if dat == lan else "LỖI"}
        with KQ.open("w", encoding="utf-8-sig", newline="") as f:
            w = csv.DictWriter(f, ["kịch bản", "đạt liên tiếp", "giây mỗi lần", "thực tế", "kết quả"])
            w.writeheader(), w.writerows(ket.values())
    sys.exit(bool(hong))
