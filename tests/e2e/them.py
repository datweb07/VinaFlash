"""Những ca trước đây chưa ai thử, làm được trên app Windows với API ở máy. Kết quả vào docs/mcp/MA_TRAN.csv.

    python them.py [mã …]      cùng điều kiện với muoi.py
"""
import vf
from muoi import _so
from muoi import *

vf.ROWS = ROOT / "docs" / "mcp" / "MA_TRAN.csv"
vf.crashes = lambda: [] if ui("ls") != ["KHONG CHAY"] else ["đã tắt"]


def anh(code):
    from PIL import Image
    raw = Path(os.environ["TEMP"]) / "vf-win.png"
    ui("shot", str(raw))
    img = Image.open(raw).convert("RGB")
    img.thumbnail((720, 720))
    (ROOT / "docs/mcp/anh").mkdir(exist_ok=True)
    img.save(ROOT / "docs/mcp/anh" / f"{code}.jpg", quality=72)
    return f"anh/{code}.jpg"


vf.shot = anh


def huong_dan():
    da_hoc()
    bam("nut_HuongDan", 1.5)
    return seen("Hướng dẫn", "Giao tiếp hằng ngày")


def loi_sai():
    """Sai một câu trong bài thì câu đó phải nằm trong mục Lỗi sai cần sửa (L35)."""
    da_hoc()
    uid = dang_ky()
    ve_hoc()
    bam_ten("Bài 2: Gia đình thân yêu, bài đang học")
    if "nut_BatDau" in ids():
        bam("nut_BatDau", 1)
    dau = answers()["Bài 2: Gia đình thân yêu"][0]
    p = dau["payload"]
    assert dau["type"] in ("MultipleChoice", "ListenChoose"), dau["type"]
    press(next(o for i, o in enumerate(p["options"]) if i != p["correctIndex"]))
    press("Kiểm tra") if "Kiểm tra" in words() else None
    seen("Tiếp tục"), press("Tiếp tục")
    con_lai("Bài 2: Gia đình thân yêu", 2)
    end = time.time() + 25
    while not (n := _so_loi(uid)):
        assert time.time() < end, "Sổ lỗi trên máy chủ vẫn trống"
        time.sleep(1)
    ve_trang_hoc()
    bam("tab_Practice", 2)
    bam("nut_LoiSaiCanSua", 3)
    return f"Máy chủ ghi {n} lỗi. Trang ôn: " + " ¦ ".join(words()[-14:])[:200]


def con_lai(ten, tu):
    bai = answers()[ten]
    for i in range(tu, len(bai) + 1):
        seen(f"{i} / {len(bai)}")
        tra_loi(bai[i - 1])
    if "Làm lại" in words():
        tra_loi(bai[0])


def _so_loi(uid):
    return int(sql(f"""select count(*) from user_mistakes where "UserId"='{uid}'""")[0][0])


def giay_phep():
    da_hoc()
    bam("nut_Profile", 1.2), bam("nut_Settings", 1.2), bam("nut_GiayPhepNguonMo", 1.5)
    seen("Fluent Emoji", "Noto Emoji")
    ui("cuon", "100")
    time.sleep(0.6)
    return seen("Kokoro-82M") + ", Fluent Emoji, Noto Emoji"


def phao():
    da_hoc()
    bam("tab_Practice", 1.5), bam("nut_XemTatCa", 1.2), bam("nut_Phao", 1.2)
    co("nut_DocTo")
    bam("nut_DocTo", 1)
    return seen("Đọc to")


def so_lam_duoc():
    da_hoc()
    bam("tab_Practice", 1.5), bam("nut_XemTatCa", 1.2), bam("nut_SoLamDuoc", 1.5)
    return seen("Đã học", "Chào hỏi theo buổi")


def tu_da_biet():
    da_hoc()
    bam("tab_Practice", 1.5), bam("nut_TuBanDaBiet", 1.5)
    co("nut_BietHetTrangNay")
    bam("nut_BietHetTrangNay", 1)
    return " ¦ ".join(words()[4:14])


def mo_20_lan():
    da_hoc()
    lau = []
    for i in range(20):
        t = time.time()
        tat()
        start()
        assert "nut_RoadCell" in ids(), f"Lần {i + 1} không vào được trang Học"
        lau.append(time.time() - t)
    return f"20 lần đều vào trang Học, chậm nhất {max(lau):.1f} giây kể cả lúc tắt và 1,5 giây chờ"


def chen_tieng_viet():
    da_hoc()
    dang_ky()
    ve_hoc()
    vao_bong()
    urllib.request.urlopen("http://localhost:8099/dat?kieu=nhanh&noi=Of+course+I+can+help+you").read()
    go("o_BongMoiViet", "Can you giúp me with this cái hộp?")
    bam("nut_Gui", 1)
    return seen("Of course I can help you", "Can you help me with this box?", seconds=20)


def co_ban():
    """Tài khoản mới có sẵn một người bạn học chung bảng xếp hạng."""
    da_hoc()
    uid = dang_ky()
    ve_hoc()
    ban = sql(f"""select "Id" from "AspNetUsers" where "Id"<>'{uid}' and "Email" like 'm10-%' order by random() limit 1""")[0][0]
    a, b = sorted([uid, ban])
    sql(f"""insert into friendships("Id","UserAId","UserBId","RequesterId","Status","AcceptedAtUtc","CreatedAt","UpdatedAt","IsDeleted") values (gen_random_uuid(),'{a}','{b}','{uid}',1,now(),now(),now(),false)""")
    return uid, ban


def ho_so_ban():
    uid, ban = co_ban()
    che = 'update user_profile_customizations set "Visibility"={} where "UserId"=' + f"'{ban}'"
    sql(che.format(0))
    bam("nut_Profile", 1.5), bam("nut_AddFriend", 2), bam("nut_TabSocial", 2)
    bam("nut_HoSo", 2)
    seen("Chưa xem được hồ sơ")  # Riêng tư thì bạn bè cũng không xem được
    sql(che.format(1))
    bam_ten("Thử lại")
    that = xp(ban)
    seen(str(that))
    ui("cuon", "100")
    co("nut_ChanNguoiDung")
    return f"XP trên hồ sơ và trong database đều là {that}, có nút Chặn người dùng. Để Riêng tư thì bạn cũng không xem được"


def xoa_tai_khoan():
    da_hoc()
    uid = dang_ky()
    ve_hoc()
    bam("nut_Profile", 1.2), bam("nut_Settings", 1.2), bam("nut_PrivacyRow", 2)
    ui("cuon", "100")
    time.sleep(0.6)
    assert ui("set", "o_NhapChinhXacXoaTaiKhoan", "XOA TAI KHOAN")[-1] == "set"
    bam("nut_YeuCauXoaTaiKhoan", 2)
    co("nut_HuyYeuCauXoaTaiKhoan")
    hen = sql(f"""select * from user_privacy_compliances where "UserId"='{uid}'""")
    assert hen, "Máy chủ không ghi yêu cầu xóa"
    bam("nut_HuyYeuCauXoaTaiKhoan", 2)
    co("nut_YeuCauXoaTaiKhoan")
    return "Yêu cầu xóa được ghi, hẹn 14 ngày, hủy lại được. Chưa thử tới lúc hết 14 ngày"


def qua_tai_khoan_moi():
    """Tài khoản dưới 24 giờ không được tặng quà, để không ai lập hàng loạt tài khoản mà gom xu."""
    uid, ban = co_ban()
    sql(f"""update "wallets" set "Coins"=500 where "UserId"='{uid}'""")
    sql(f"""update user_profile_customizations set "Visibility"=1 where "UserId"='{ban}'""")
    bam("nut_Profile", 1.5), bam("nut_AddFriend", 2), bam("nut_TabSocial", 2), bam("nut_HoSo", 2)
    bam("nut_SocialGifts", 2), bam("nut_GuiQua", 1.5)
    chu = words()
    chon = next((w for w in chu if "Muoi Kich Ban" in w), None) or next((w for w in chu if w.startswith("Chọn") or w.startswith("Người nhận")), None)
    if "nut_GuiQuaNay" not in ids():
        press(chon, 1.5)
    bam("nut_GuiQuaNay", 1.5)
    press("Gửi quà", 2)
    end = time.time() + 10
    while not (ly := [w for w in words() if "24" in w or "Chưa gửi được" in w]):
        assert time.time() < end, f"Không thấy lời từ chối: {words()[-15:]}"
        time.sleep(0.5)
    assert not sql(f"""select 1 from friend_gifts where "SenderUserId"='{uid}'""") and xu(uid) == 500, "Quà vẫn được gửi"
    return "Bị từ chối, xu giữ nguyên 500. App nói: " + " ¦ ".join(ly)


def doi_qua_su_kien():
    da_hoc()
    uid = dang_ky()
    ve_hoc()
    end = time.time() + 15
    while not sql(f"""select 1 from user_event_progresses where "UserId"='{uid}'"""):
        assert time.time() < end, "Chưa có tiến độ sự kiện"
        time.sleep(0.5)
    sql(f"""update user_event_progresses set "CurrentCurrencyBalance"=100 where "UserId"='{uid}'""")
    bam("nut_EventBadge", 3)
    ui("cuon", "100")
    time.sleep(1)
    truoc = xu(uid)
    bam("nut_Doi", 1.5)
    seen("Để sau")
    ui("tap", "Đổi", "cuoi")  # nút trong hộp hỏi lại, nằm sau các nút cùng tên trên trang
    end = time.time() + 10
    while (con := _so(f"""select "CurrentCurrencyBalance" from user_event_progresses where "UserId"='{uid}'""")) == 100:
        assert time.time() < end, f"Chưa trừ: {words()[-15:]}"
        time.sleep(0.5)
    return f"Bông Tuyết 100 → {con}, xu {truoc} → {xu(uid)}"


def khien_giu_chuoi():
    """Khiên vừa cứu chuỗi hôm qua: mở trang Chuỗi ngày phải thấy lời báo và hoạt ảnh, đúng một lần."""
    da_hoc()
    uid = dang_ky()
    ve_hoc()
    sql(f"""insert into streak_freeze_usages("Id","UserId","DateLocal","CreatedAt","UpdatedAt","IsDeleted") values (gen_random_uuid(),'{uid}',(now() at time zone 'Asia/Ho_Chi_Minh')::date-1,now(),now(),false)""")
    bam("nut_streak", 0.9)
    loi = next(w for w in [seen("Khiên")] if w)
    anh("khien")
    ve_hoc()
    bam("nut_streak", 2)
    assert not any("Khiên đã" in w for w in words()), "Báo lại lần hai"
    return loi + ". Mở lại không báo nữa"


def mua_ao():
    """Mua nón lá bằng kim cương thử trong database ở máy, rồi thấy nó trong tủ đồ."""
    da_hoc()
    uid = dang_ky()
    sql(f"""update "wallets" set "Gems"=100 where "UserId"='{uid}'""")
    ve_hoc()
    bam("nut_shop", 2)
    ui("cuon", "75")
    time.sleep(0.8)
    seen("Nón Lá VinaFlash")
    press("20 kim cương", 1.5)
    chu = words()
    nut = next((n for n in ("Mua ngay", "Mua", "Đồng ý", "Xác nhận") if n in chu), None)
    assert nut, f"Không thấy nút xác nhận: {chu[-12:]}"
    press(nut, 2)
    end = time.time() + 10
    while (con := _so(f"""select "Gems" from "wallets" where "UserId"='{uid}'""")) == 100:
        assert time.time() < end, f"Chưa trừ tiền: {words()[-12:]}"
        time.sleep(0.5)
    mon = sql(f"""select i.* from user_inventory_items i join shop_items s on s."Code"='avatar_conical_hat' where i."UserId"='{uid}'""")
    assert con == 80 and mon, f"Còn {con} kim cương, tủ đồ {mon}"
    return "Kim cương 100 → 80, nón lá có trong tủ đồ. Phần mặc lên nhân vật chưa bấm"


def cai_moi_8_lan():
    for i in range(8):
        qua_chao_mung()
        tat(), start()
        co("nut_RoadCell")
        for nut in ("nut_Profile", "nut_Settings"):
            bam(nut, 1)
        for _ in range(2):
            bam("nut_Back", 0.8)
        co("nut_RoadCell")
        tat(), start()
        ve_trang_hoc()
        co("nut_RoadCell")
    return "8 lần cài mới: đi vào Cài đặt rồi quay lại đều về đường học, mở lại không chào nữa"


def phien_lau():
    """Mã đăng nhập sống 15 phút. Đóng app, chờ quá hạn, mở lại phải còn đăng nhập."""
    da_hoc()
    uid = dang_ky()
    ve_hoc()
    truoc = int(sql(f"""select count(*) from refresh_tokens where "UserId"='{uid}'""")[0][0])
    tat()
    time.sleep(16 * 60)
    start()
    bam("nut_Profile", 3)
    seen("Muoi Kich Ban")
    sau = int(sql(f"""select count(*) from refresh_tokens where "UserId"='{uid}'""")[0][0])
    assert sau - truoc == 1, f"Làm mới {sau - truoc} lần"
    return "Sau 16 phút vẫn đăng nhập, làm mới đúng một lần"


def ma_qr():
    import cv2
    da_hoc()
    dang_ky()
    ve_hoc()
    bam("nut_Profile", 1.5), bam("nut_AddFriend", 2)
    bam("nut_MoiBanMaQr", 2)
    raw = str(Path(os.environ["TEMP"]) / "vf-qr.png")
    ui("shot", raw)
    chu, _, _ = cv2.QRCodeDetector().detectAndDecode(cv2.imread(raw))
    assert chu, f"Không đọc được mã. Đang có: {[i for i in ids() if i]}"
    return f"Giải được mã: {chu}"


CA = {
    "U17": ("Hướng dẫn chương", "chương 1", "Nút sách", "chạm", "Trang hướng dẫn đúng chương", huong_dan),
    "U18": ("Quả sai", "có lỗi sai", "Ôn lỗi", "làm sai một câu rồi mở", "Hiện lại đúng câu từng sai", loi_sai),
    "U23": ("Giấy phép", "mọi lúc", "Danh sách", "mở từ Cài đặt", "Có đủ thư viện và hình", giay_phep),
    "U19": ("Nhân vật", "có kim cương", "Mua nón lá", "mua trong Cửa hàng", "Trừ đúng, có trong tủ đồ", mua_ao),
    "H08a": ("Quà", "tài khoản dưới 24 giờ", "Gửi quà này", "gửi", "Bị từ chối, nói rõ lý do", qua_tai_khoan_moi),
    "U26": ("Sự kiện theo mùa", "đang có", "Cửa hàng sự kiện", "đổi quà", "Trừ đúng vật phẩm", doi_qua_su_kien),
    "KH1": ("Chuỗi ngày", "khiên vừa được dùng", "Hoạt ảnh Khiên", "mở trang Chuỗi ngày", "Báo đúng một lần", khien_giu_chuoi),
    "U24": ("Hồ sơ công khai", "bạn bè", "Mở", "chạm một người bạn", "Đúng số liệu, có nút chặn", ho_so_ban),
    "U25": ("Mời bạn", "đã đăng nhập", "Mã QR", "mở từ Thêm bạn", "Mã quét được", ma_qr),
    "U28": ("Quyền riêng tư", "tài khoản thử", "Xóa tài khoản", "xác nhận rồi hủy", "Hẹn xóa, hủy được", xoa_tai_khoan),
    "X23": ("Chào mừng", "mới cài", "Màn chào chỉ hiện một lần", "cài mới 8 lần, xếp lớp rồi quay lại", "Về đường học, không chào lại", cai_moi_8_lan),
    "X22": ("Phiên đăng nhập", "Windows", "Mở lại app sau hơn 15 phút", "mở", "Vẫn đăng nhập, chỉ làm mới một lần", phien_lau),
    "X04": ("Phao", "khách", "Câu cứu nguy", "mở, bấm Đọc to", "Câu to, nút Đọc to", phao),
    "X05": ("Sổ làm được", "đã học Bài 1", "Danh sách", "mở", "Việc đã học được tính", so_lam_duoc),
    "X09": ("Từ bạn đã biết", "đã học Bài 1", "Danh sách từ", "chọn cả trang", "Sang trang tiếp, đếm đúng", tu_da_biet),
    "X20": ("App Windows", "bản thử", "Mở 20 lần liền", "mở", "Không văng", mo_20_lan),
    "X21": ("Bí thì chen tiếng Việt", "Windows", "Trò chuyện AI", "gõ câu lẫn tiếng Việt", "Câu trọn vẹn bằng tiếng Anh", chen_tieng_viet),
}

if __name__ == "__main__":
    for ma in sys.argv[1:] or CA:
        case(ma, *CA[ma])
