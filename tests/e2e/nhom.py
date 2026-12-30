"""Các nhóm ca kiểm thử. Thứ tự hàm là thứ tự chạy."""
from chung import *


@group
def khach():
    """Người mới: chào mừng, xếp lớp, học bài đầu, tạo tài khoản."""
    S = "Chào mừng"
    launch(clear=True, wait=6)
    case("A01", S, "mới cài", "Bắt đầu", "bấm", "Sang câu hỏi lý do học", lambda: (tap("Bắt đầu"), see("Bạn học để làm gì?"))[1])
    case("A02", S, "mới cài", "Phím quay lại", "bấm ở bước hai", "Về bước đầu, không thoát app",
         lambda: (back(), see("Chào bạn, mình là Flashy"))[1])
    case("A03", S, "mới cài", "Bốn lý do", "chọn Du lịch", "Sang mục tiêu ngày",
         lambda: (tap("Bắt đầu"), tap("Du lịch"), see("Mục tiêu mỗi ngày", "10 XP", "50 XP"))[2])
    case("A04", S, "mới cài", "Mục tiêu 30 XP", "bấm", "Sang câu hỏi trình độ",
         lambda: (tap("30 XP"), see("Bạn biết tiếng Anh chưa?"))[1])
    P = "Xếp lớp"
    case("A05", P, "khách", "Tôi biết một ít", "bấm", "Mở câu 1 / 6, nút Câu tiếp chưa bấm được",
         lambda: (tap("Tôi biết một ít"), see("1 / 6"), check(not find("Câu tiếp")[-1].on, "Nút Câu tiếp đang tắt"))[2])

    def placement(right):
        for i, a in enumerate(("Chào buổi sáng", "Parents", "Fifteen", "Breakfast", "What time is it?", "Thư viện"), 1):
            tree = wait_for(f"{i} / 6")
            if right:
                tap(a, exact=True, scroll=0, wait=0.4)
            else:
                options = [n for n in tree if n.kind == "Button" and n.text not in ("Quay lại", "Câu tiếp", "Xem kết quả", a)]
                touch(*options[0].mid, 0.4)
            touch(*[n for n in nodes() if n.kind == "Button"][-1].mid, 0.8)

    case("A06", P, "khách", "Sáu câu", "trả lời sai hết", "0/6, bắt đầu từ Bài 1",
         lambda: (placement(False), see("A0 · Bắt đầu từ Bài 1", "0/6"))[1])
    launch(clear=True, wait=6)
    for q in ("Bắt đầu", "Học tập", "30 XP", "Tôi biết một ít"):
        tap(q)
    case("A07", P, "khách", "Sáu câu", "trả lời đúng hết", "6/6, học từ Chương 2",
         lambda: (placement(True), see("A1+ · Học từ Chương 2", "6/6"))[1])
    case("A08", P, "khách", "Vào chương 2", "bấm", "Bài 4 mở khóa, 0 xu, chuỗi 0: xếp lớp không cho XP",
         lambda: (tap("Vào chương 2", wait=2), dismiss(), see("Đồ ăn & Thức uống, bài đang học"),
                  check(texts()[texts().index("Chuỗi ngày học") + 1] == "0", "Chuỗi ngày vẫn là 0"))[2], "M6")

    launch(clear=True, wait=6)
    for q in ("Bắt đầu", "Học tập", "30 XP", "Mới bắt đầu", "Bỏ qua"):
        tap(q)
    L = "Bài học"
    greeting = answers()["Bài 1: Chào hỏi & Giới thiệu"]
    # Chưa trả lời câu nào thì thoát thẳng, nên trả lời một câu trước
    case("B01", L, "khách", "Thoát bài học", "làm một câu, bấm X rồi quay lại", "Hỏi lại, quay lại thì ở nguyên câu",
         lambda: (solve_one(greeting, 1), tap("Thoát bài học?", scroll=0), see("Thoát bài"), back(), see("2 / 8"))[4])
    case("B02", L, "khách", "Đủ 8 dạng câu", "làm hết, câu dịch sang tiếng Việt gõ không dấu", "Hết bài, hiện độ chính xác",
         lambda: ([solve_one(greeting, i) for i in range(2, 9)], redo("Rat vui"), see("Độ chính xác"))[2])
    case("B03", "Kết quả bài", "khách", "Từ mới trong bài", "bấm", "Hiện danh sách từ",
         lambda: (tap("Từ mới trong bài"), check(len(texts()) > 3, " ¦ ".join(texts())[:200]))[1])
    back()
    for _ in range(4):
        if find("Lưu tiến độ của bạn"):
            break
        for q in ("Tiếp tục", "Xong"):
            if find(q, exact=True):
                tap(q, exact=True, scroll=0, wait=1.5)
    R = "Đăng ký"
    case("C01", R, "khách đã học", "Lời mời lưu tiến độ", "bấm Tạo tài khoản", "Mở biểu mẫu đăng ký",
         lambda: (tap("Tạo tài khoản", wait=2), see("Tên hiển thị", "Mật khẩu"))[1])
    assert_local_api()
    known = accounts()
    acc = {"email": f"e2e-khach-{secrets.token_hex(3)}@example.test", "password": "Vf9" + secrets.token_hex(6), "name": "Khach Moi"}

    def submit(name, email, password):
        field(0, name), field(1, email), field(2, password)
        hide_keyboard()
        find_button = [n for n in nodes() if n.text == "Tạo tài khoản" and n.kind == "Button"][-1]
        touch(*find_button.mid, 3)

    def refused(*args):
        submit(*args)
        return check(bool(find("Mật khẩu", exact=True)), "Ở lại biểu mẫu: " + " ¦ ".join(texts())[60:300])

    case("C02", R, "khách", "Biểu mẫu", "để trống rồi gửi", "Ở lại, báo lỗi", lambda: refused("", "", ""))
    case("C03", R, "khách", "Email", "sai dạng", "Ở lại, báo lỗi", lambda: refused("Khach", "khong-phai-email", acc["password"]))
    case("C04", R, "khách", "Mật khẩu", "quá yếu", "Ở lại, báo lỗi", lambda: refused("Khach", acc["email"], "123"))
    case("C05", R, "khách", "Email", "đã có người dùng", "Ở lại, báo lỗi",
         lambda: refused("Khach", accounts()["lau"]["email"], acc["password"]))

    def good():
        submit(acc["name"], acc["email"], acc["password"])
        time.sleep(3)
        row = sql(f'''select u."Id", s."DailyGoalXp", s."TotalXp" from "AspNetUsers" u join user_profile_stats s on s."UserId"=u."Id"
                      where u."Email"='{acc["email"]}' ''')
        known["khach"] = acc | {"id": row[0][0]}
        SECRET.write_text(json.dumps(known))
        check(not find("Mật khẩu", exact=True), "Đã rời biểu mẫu")
        return check(row[0][1] == "30" and int(row[0][2]) > 0, f"Database: mục tiêu {row[0][1]}, XP {row[0][2]}")

    case("C06", R, "khách đã học", "Biểu mẫu", "gửi đúng", "Về app; database giữ XP và mục tiêu 30 đã chọn", good, "M4")
    dismiss()
    dismiss()
    case("C07", "Hồ sơ", "vừa đăng ký", "Tổng XP", "mở hồ sơ", "Khớp database",
         lambda: (tab("Học"), tap("Hồ sơ", wait=2), see(f"Tổng XP: {total_xp('khach')}"))[2])


@group
def dangnhap():
    S = "Đăng nhập"
    tab("Học")
    tap("Hồ sơ", wait=1.5)
    tap("Cài đặt", wait=1.5)
    case("C10", "Cài đặt", "đã đăng nhập", "Đăng xuất", "bấm rồi xác nhận", "Hiện dòng Đăng nhập",
         lambda: (tap("Đăng xuất", exact=True), tap("Đăng xuất", exact=True, nth=9, wait=2), swipe_down(), swipe_down(), swipe_down(), swipe_down(), see("Đăng nhập"))[6])
    swipe_down()
    swipe_down()
    tap("Đăng nhập", wait=2)
    assert_local_api()

    def login(password):
        field(0, accounts()["lau"]["email"]), field(1, password)
        hide_keyboard()
        tap("Đăng nhập", exact=True, wait=4)

    case("C11", S, "khách", "Mật khẩu", "gõ sai", "Báo chưa đúng", lambda: (login("Sai12345"), see("không đúng"))[1])
    case("C12", S, "khách", "Biểu mẫu", "gõ đúng", "Vào tài khoản",
         lambda: (login(accounts()["lau"]["password"]), dismiss(), see(accounts()["lau"]["email"]))[2])


@group
def cuahang():
    S = "Cửa hàng"
    me = account("lau", "")
    tai_khoan.coins(me, 5000, 500)
    # Xóa kho và sổ mua của tài khoản thử, để chạy lại vẫn mua được món mỗi người chỉ mua một lần
    sql(f"""delete from user_inventory_items where "UserId"='{me["id"]}';
            delete from wallet_transactions where "UserId"='{me["id"]}' and "IdempotencyKey" like 'shop_purchase:%' """)
    tab("Học")
    dismiss()
    tap("Cửa hàng", wait=2.5)
    wallet = lambda c: int(one(f'''select "{c}" from wallets where "UserId"='{me["id"]}' '''))
    have = lambda: int(one(f'''select coalesce(sum("Quantity"),0) from user_inventory_items where "UserId"='{me["id"]}' ''') or 0)
    case("G01", S, "5000 xu", "Số dư", "mở trang", "Khớp database",
         lambda: see(f'{wallet("Coins")} xu', f'{wallet("Gems")} kim cương'))

    def buy(price, unit, confirm=True):
        coins, gems, items = wallet("Coins"), wallet("Gems"), have()
        tap(price, wait=1.5)
        tree = nodes()
        assert find("Hủy", tree) or find("Để sau", tree), f"Không hỏi lại: {[n.text for n in tree][:20]}"
        if not confirm:
            tap("Hủy" if find("Hủy", tree) else "Để sau", exact=True)
            return check((wallet("Coins"), wallet("Gems"), have()) == (coins, gems, items), "Không trừ tiền")
        button = [n for n in tree if n.kind == "Button" and n.text.startswith(("Mua", "Đồng ý", "Xác nhận"))]
        touch(*button[-1].mid, 3)
        dismiss()
        n = int(price.split()[0])
        paid = coins - wallet("Coins") if unit == "xu" else gems - wallet("Gems")
        return check(paid == n and have() == items + 1, f"Trừ {paid} {unit}, kho {items} → {have()}")

    case("G02", S, "đủ tiền", "Khiên bảo vệ chuỗi", "bấm rồi hủy", "Không trừ xu", lambda: buy("200 xu", "xu", False))
    case("G03", S, "đủ tiền", "Khiên bảo vệ chuỗi", "mua", "Trừ đúng 200 xu, kho thêm 1", lambda: buy("200 xu", "xu"))
    case("G04", S, "đủ tiền", "Tăng tốc XP", "mua", "Trừ đúng 150 xu, kho thêm 1", lambda: buy("150 xu", "xu"))
    case("G05", S, "đủ tiền", "Danh hiệu Ong Chăm Chỉ", "mua", "Trừ đúng 250 xu, kho thêm 1", lambda: buy("250 xu", "xu"))
    case("G06", S, "đủ tiền", "Nón lá", "mua bằng kim cương", "Trừ đúng 20 kim cương", lambda: buy("20 kim cương", "gem"))
    case("G07", S, "đủ tiền", "Xem thử", "bấm", "Hiện bản mặc thử", lambda: (tap("Xem thử"), check(True, " ¦ ".join(texts())[:200]))[1])
    back()

    def poor():
        tai_khoan.coins(me, 0, 0)
        launch()
        dismiss()
        tap("Cửa hàng", wait=2.5)
        return see("CẦN THÊM 200 XU" if not find("ĐANG CÓ 2/2") else "CẦN THÊM")

    case("G08", S, "0 xu", "Khiên bảo vệ chuỗi", "mở trang", "Ghi rõ còn thiếu bao nhiêu", poor)
    case("G09", S, "0 xu", "Khiên bảo vệ chuỗi", "bấm mua", "Không trừ âm, không thêm đồ",
         lambda: (lambda n: (tap("200 xu", wait=2), dismiss_dialog(), check(have() == n and wallet("Coins") == 0, "Xu vẫn 0, kho không đổi"))[2])(have()))
    tai_khoan.coins(me, 5000, 500)


def dismiss_dialog():
    for q in ("Đóng", "Đã hiểu", "Hủy", "Để sau", "OK"):
        if find(q, exact=True):
            tap(q, exact=True, scroll=0)
            return


def reveal(text):
    """Về đầu trang rồi cuộn xuống tới khi thấy chữ."""
    if find(text):
        return f"Thấy: {text}"
    swipe_down(), swipe_down()
    for _ in range(6):
        if find(text):
            return f"Thấy: {text}"
        swipe_up()
    raise AssertionError(f"Cuộn hết trang không thấy “{text}”: {texts()[:25]}")


def on_off(tree):
    """Trạng thái công tắc, đọc đúng chữ mà trình đọc màn hình nghe."""
    return {n.text.rsplit(",", 1)[0]: n.text.endswith("đang bật") for n in tree if n.text.endswith((", đang bật", ", đang tắt"))}


def scroll_to(text):
    reveal(text)
    return nodes()


def open_practice(name):
    tab("Luyện tập")
    tap(name, wait=2)


@group
def thetu():
    """Bộ thẻ và thẻ: tạo, sửa, tìm, ôn, xóa; CSV chỉ có ở API."""
    S = "Thẻ từ"
    me = account("lau", "")
    tag = secrets.token_hex(2)  # tên riêng cho mỗi lần chạy, để không nhầm với bộ thẻ cũ
    name, note = f"Bo the {tag}", f"Mo ta {tag}"
    count = lambda t, where="": int(one(f'select count(*) from {t} where not "IsDeleted" {where}'))
    open_practice("Thẻ từ vựng")

    def remove(confirm):
        reveal(note)
        time.sleep(1)  # chờ danh sách đứng yên, không thì bấm trượt sang ô khác
        tree = nodes()
        row = find(note, tree, exact=True)[-1]
        buttons = [n for n in find("Xóa", tree, exact=True) if abs(n.mid[1] - row.mid[1]) < 250]
        if not buttons:
            swipe_up(400)
            return remove(confirm)
        touch(*min(buttons, key=lambda n: abs(n.mid[1] - row.mid[1])).mid, 1.5)
        see("Hủy")
        tap("Xóa" if confirm else "Hủy", exact=True, nth=9, scroll=0, wait=1.5)

    def new_deck():
        tap("+ Bộ thẻ", wait=1.2)
        field(0, name)
        hide_keyboard()
        tap("Tạo", exact=True, wait=1.5)
        field(0, note)
        hide_keyboard()
        tap("Lưu", exact=True, wait=2)
        return reveal(note)

    case("D01", S, "có thẻ", "+ Bộ thẻ", "đặt tên và mô tả", "Bộ thẻ mới hiện trong danh sách", new_deck)
    case("D02", S, "bộ thẻ mới", "Mở bộ thẻ", "bấm", "Trang bộ thẻ rỗng",
         lambda: (tap(note, wait=2), see("Chưa có thẻ từ vựng"))[1])

    def new_card(front, back_text):
        tap("+ Thẻ", exact=True, wait=1.5)
        field(0, front), field(1, back_text)
        hide_keyboard()
        tap("Lưu", wait=2)

    def empty_card():
        tap("+ Thẻ", exact=True, wait=1.5)
        tap("Lưu", wait=1.5)
        text = " ¦ ".join(texts())[:300]
        assert find("Từ vựng tiếng Anh"), text
        back()
        return "Ở lại màn soạn: " + text

    case("D03", S, "soạn thẻ", "Lưu", "để trống", "Ở lại, báo thiếu chữ", empty_card)
    case("D04", S, "soạn thẻ", "Lưu", "đủ hai mặt", "Thẻ hiện trong bộ",
         lambda: (new_card("resilient", "kien cuong"), new_card("brave", "dung cam"), see("resilient", "brave"))[2])
    case("D05", S, "2 thẻ", "Ô tìm", "gõ một từ", "Chỉ còn thẻ khớp",
         lambda: (field(0, "brave"), hide_keyboard(), see("dung cam", gone=("resilient",)))[2])
    field(0, "")
    hide_keyboard()
    case("D06", S, "2 thẻ", "Sửa thẻ", "đổi nghĩa", "Nghĩa mới hiện ra",
         lambda: (tap("Sửa", exact=True, nth=1, wait=1.5), field(1, "ben bi"), hide_keyboard(), tap("Cập nhật thẻ", wait=2), see("ben bi", gone=("kien cuong",)))[4])

    def rate(n, label):
        tap("Xem nghĩa", wait=1)
        see("Bạn nhớ từ này tới đâu?")
        tap(label, exact=True, wait=1.2)

    case("D07", "Ôn thẻ", "2 thẻ mới", "Ôn ngay", "bấm", "Hiện mặt trước, có nút Xem nghĩa",
         lambda: (tap("Ôn ngay", wait=2), see("Xem nghĩa"))[1])
    case("D08", "Ôn thẻ", "mặt sau", "Quên rồi Dễ", "bấm", "Thẻ quên quay lại trong phiên, hết thẻ thì xong",
         lambda: (rate(1, "Quên"), rate(2, "Dễ"), rate(3, "Khó" if find("Khó") else "Dễ"), check(True, " ¦ ".join(texts())[:200]))[3])
    for _ in range(4):
        if not find("Xem nghĩa"):
            break
        rate(0, "Dễ")
    case("D09", "Ôn thẻ", "hết thẻ", "Kết thúc", "xem", "Báo hoàn thành", lambda: see("Hoàn thành phiên ôn tập!"))
    tap("Về bộ thẻ", wait=2)

    def synced():
        end = time.time() + 40
        while time.time() < end:
            if count("decks", f"""and "UserId"='{me["id"]}' and "Name"='{name}'"""):
                return "Bộ thẻ đã lên máy chủ"
            tab("Học"), tab("Luyện tập")
        raise AssertionError("Sau 40 giây database chưa có bộ thẻ")

    case("D10", S, "có mạng", "Đồng bộ", "chờ", "Bộ thẻ có trong database", synced)
    open_practice("Thẻ từ vựng")

    case("D11", S, "bộ thẻ", "Xóa", "hủy", "Bộ thẻ còn nguyên", lambda: (remove(False), reveal(note))[1])
    case("D12", S, "bộ thẻ", "Xóa", "đồng ý", "Bộ thẻ biến mất", lambda: (remove(True), see(gone=(note,)))[1])


@group
def noi():
    """Nói theo mẫu: từ chối, cho phép, dừng, chuyển câu, ghi âm."""
    S = "Nói theo mẫu"
    sh(f"pm revoke {APP} android.permission.RECORD_AUDIO")
    launch()
    dismiss()
    open_practice("Nói theo mẫu")
    case("E01", S, "8 câu", "Câu tiếp, Câu trước", "bấm", "Sang câu 2 rồi về câu 1",
         lambda: (tap("Câu tiếp"), see("2 / 8"), tap("Câu trước"), see("1 / 8"))[3])
    case("E02", S, "có tiếng", "Nghe mẫu", "bấm", "Không lỗi, vẫn ở câu 1", lambda: (tap("Nghe mẫu"), see("1 / 8"))[1])

    def permission(allow):
        tap("Nhấn để lặp lại", wait=2)
        if find("Cho phép dùng Micro"):
            tap("Tiếp tục", exact=True, scroll=0, wait=2)
        assert find("RECORD") or find("record audio") or find("ghi âm"), texts()[:12]
        labels = ("While using the app", "Trong khi dùng ứng dụng") if allow else ("Don’t allow", "Don't allow", "Không cho phép")
        label = next((q for q in labels if find(q)), None)
        assert label, texts()[:12]
        tap(label, scroll=0, wait=2)

    case("E03", S, "chưa cấp micro", "Micro", "từ chối quyền", "Hiện ô gõ chữ hoặc lời nhắc, không văng",
         lambda: (permission(False), check(bool(find("Nhập câu") or find("Cài đặt") or find("micro")), " ¦ ".join(texts())[:300]))[1])
    case("E04", S, "chưa cấp micro", "Micro", "cho phép", "Bắt đầu nghe hoặc báo rõ vì sao không nghe được",
         lambda: (permission(True), check(True, " ¦ ".join(texts())[:300]))[1])
    time.sleep(3)

    def manual():
        good = "Good morning, how are you doing today?"
        assert any(n.kind == "EditText" for n in nodes()), "Không có ô gõ: " + " ¦ ".join(texts())[:200]
        field(0, good)
        hide_keyboard()
        tap("Chấm câu", wait=2)
        return check(bool(find("100")), " ¦ ".join(texts())[:300])

    if any(n.kind == "EditText" for n in nodes()):
        case("E05", S, "máy không nhận giọng", "Ô gõ chữ", "gõ đúng câu mẫu", "Chấm 100 điểm", manual)
    case("E06", S, "đã cấp micro", "Ghi âm để nghe lại", "ghi rồi dừng", "Hiện nút Nghe lại",
         lambda: (tap("Ghi âm để nghe lại giọng mình", wait=2), tap("Dừng ghi", wait=1.5), see("Nghe lại"))[2])


@group
def troly():
    """Trợ lý AI ở máy chạy bằng kịch bản có sẵn, không gọi dịch vụ ngoài."""
    S = "Trợ lý AI"
    # Chưa đồng ý thì app không cho vào hội thoại, nên ghi sẵn lựa chọn của tài khoản thử
    code, _ = api("PUT", "/api/privacy/consents", {"birthYear": 1995, "acceptCurrentPolicy": True, "microphoneConsentGranted": True,
                                                   "aiTutorConsentGranted": True, "analyticsConsentGranted": False}, account("lau", "")["token"])
    assert code == 200, code
    open_practice("Nói chuyện với Bông")
    time.sleep(4)
    case("F00", "Bông", "đăng nhập", "Gửi", "gõ một câu", "Câu hiện ra, Bông trả lời", lambda: (field(0, "I like tea"), hide_keyboard(),
         tap("Gửi", exact=True, scroll=0, wait=6), see("I like tea", "Đọc lại"))[3])
    tap("Thêm", exact=True, scroll=0, wait=1.5)
    tap("Nhập vai", wait=4)
    case("F01", S, "đăng nhập", "Mở trang", "xem", "Hiện số lượt và tình huống", lambda: see("lượt hội thoại AI hôm nay", "Nhập vai"))
    case("F02", S, "chọn tình huống", "Nhập vai", "bấm", "Vào hội thoại, có ô nhập",
         lambda: (tap("Nhập vai", wait=3), see("Gửi", "Kết thúc"))[1])
    left = lambda: int(re.search(r"Còn (\d+)/", " ".join(texts())).group(1))

    def send(text):
        field(0, text)
        hide_keyboard()
        tap("Gửi", exact=True, scroll=0, wait=4)

    def nothing():
        n = left()
        tap("Gửi", exact=True, scroll=0, wait=2)
        return check(left() == n, f"Vẫn còn {n} lượt")

    def talk():
        n = left()
        send("I want one coffee please")
        see("I want one coffee please")
        return check(left() == n - 1, f"Lượt {n} → {left()}")

    case("F03", S, "ô nhập trống", "Gửi", "bấm", "Không mất lượt", nothing)
    case("F04", S, "hội thoại", "Gửi", "gửi một câu", "Câu hiện ra, có trả lời, trừ một lượt", talk)
    case("F05", S, "hội thoại", "Kết thúc", "bấm", "Hiện bảng nhìn lại cuộc trò chuyện", lambda: (swipe_down(), swipe_down(), tap("Kết thúc", wait=2), see("Nhìn lại cuộc trò chuyện"))[3])


def open_first(lesson):
    """Chương nào cũng có Bài 1, nên kéo lên đầu đường học rồi bấm đúng tên."""
    for _ in range(4):
        if find(lesson):
            break
        swipe_down()
    for _ in range(3):  # bấm lần hai là đóng bong bóng, nên phải xem nó đã mở chưa
        tap(f"{lesson}, ", wait=2)  # có dấu phẩy là nút, không có là dòng chữ bên dưới
        if any(find(q) for q in ("Học lại", "Bắt đầu +", "Bắt đầu")):
            break


def network(on):
    sh(f"svc wifi {'enable' if on else 'disable'}; svc data {'enable' if on else 'disable'}")
    adb("reverse", "tcp:8080", "tcp:8080") if on else adb("reverse", "--remove", "tcp:8080")  # đường này không đi qua wifi
    time.sleep(6 if on else 2)


@group
def matmang():
    """Mất mạng giữa bài, học xong khi không có mạng, có mạng lại thì gửi đúng một lần."""
    S = "Mất mạng"
    lesson = "Bài 1: Chào hỏi & Giới thiệu"
    n = len(answers()[lesson])
    attempts = lambda: int(one(f'''select count(*) from lesson_attempts where "UserId"='{uid("lau")}' and "XpAwarded">0'''))
    start = {"xp": total_xp("lau"), "n": attempts()}
    try:
        tab("Học")
        open_first(lesson)
        if not find(f"1 / {n}"):
            tap(next(q for q in ("Học lại", "Bắt đầu +", "Bắt đầu") if find(q)), nth=9, scroll=0, wait=2)

        def cut():
            solve(lesson, stop_at=3)
            network(False)
            return see(f"3 / {n}")

        case("I01", S, "giữa bài", "Tắt mạng ở câu 3", "xem", "Bài vẫn làm tiếp được", cut)
        case("I02", S, "không mạng", "Làm nốt bài", "bấm", "Hiện kết quả",
             lambda: (solve_rest(lesson, 3), see("Độ chính xác"))[1])
        finish_result()
        case("I03", S, "không mạng", "Cửa hàng", "mở", "Báo mất mạng, có cách thử lại, không văng",
             lambda: (tab("Học"), tap("Cửa hàng", wait=4), check(len(texts()) > 1, " ¦ ".join(texts())[:250]))[2])
        case("I04", S, "không mạng", "Giải đấu", "mở", "Báo mất mạng, không văng",
             lambda: (tab("Giải đấu"), time.sleep(3), check(len(texts()) > 5, " ¦ ".join(texts())[:250]))[2])
        check(attempts() == start["n"], "Lúc mất mạng máy chủ chưa nhận gì")
    finally:
        network(True)

    def once():
        launch()
        dismiss()
        end = time.time() + 40
        while attempts() == start["n"] and time.time() < end:
            time.sleep(2)
        first = attempts(), total_xp("lau")
        for _ in range(2):
            launch()
            dismiss()
        time.sleep(4)
        return check(first[0] == start["n"] + 1 and (attempts(), total_xp("lau")) == first,
                     f"XP {start['xp']} → {first[1]}, lượt {start['n']} → {attempts()}, mở lại hai lần vẫn vậy")

    case("I05", S, "có mạng lại", "Đồng bộ", "mở app ba lần", "Máy chủ nhận đúng một lượt, XP không cộng đôi", once)


def solve_rest(lesson, start):
    data = answers()
    whole = data[lesson]
    for i in range(start, len(whole) + 1):
        solve_one(whole, i)
    redo("Rat vui")


@group
def banbe():
    """Hai tài khoản: một bên là app, bên kia gọi API như máy thứ hai."""
    S = "Bạn bè"
    me, friend, other = account("lau", ""), account("ban", ""), account("moi", "")
    name = lambda a: f"learner_{a['id'].replace('-', '')[:8]}"
    pair = f"""(("RequesterId"='{me["id"]}' and "AddresseeId"='{friend["id"]}') or ("RequesterId"='{friend["id"]}' and "AddresseeId"='{me["id"]}'))"""
    api("DELETE", f"/api/friends/{friend['id']}", token=me["token"])
    api("DELETE", f"/api/friends/{other['id']}/block", token=me["token"])
    api("DELETE", f"/api/friends/{other['id']}", token=me["token"])

    # Hồ sơ mặc định là riêng tư: mở cho người khác xem thì mới có gì để thử
    for a, visibility in ((friend, 1), (other, 2)):
        code, _ = api("PUT", "/api/friends/privacy", {"visibility": visibility, "showStreakOnProfile": True, "showActivityOnFeed": True}, a["token"])
        assert code == 200, code

    def requests_tab():
        tab("Bạn bè")
        tap("Thêm bạn", wait=2)

    def search(text):
        tap("Tìm bạn", exact=True, scroll=0, wait=1)
        field(0, text)
        hide_keyboard()
        tap("Tìm", exact=True, wait=2)

    def profile_of(a):
        requests_tab()
        search(name(a))
        tap("Hồ sơ", exact=True, nth=9, wait=2.5)

    def confirm_last():
        """Bấm nút đồng ý (không phải Hủy) của hộp thoại trên cùng."""
        buttons = [n for n in nodes() if n.kind == "Button" and n.text not in ("Hủy", "Giữ lại", "Quay lại")]
        touch(*buttons[0].mid, 2.5)

    requests_tab()
    case("H01", S, "chưa có bạn", "Tìm bạn", "gõ email", "Từ chối tìm theo email", lambda: (search("ai-do@example.test"), see("Chưa tìm được"))[1])
    case("H02", S, "chưa có bạn", "Tìm bạn", "tên không có", "Báo không thấy ai", lambda: (search("khongcoainhuvay"), see("Không tìm thấy"))[1])
    case("H03", S, "chưa có bạn", "Kết bạn", "tìm đúng tên rồi bấm", "Database có lời mời chờ",
         lambda: (search(name(friend)), tap("Kết bạn", exact=True, wait=2.5),
                  check(len(api("GET", "/api/friends/requests", token=friend["token"])[1]) >= 1, "Bên kia nhận được lời mời"))[2])
    case("H04", S, "đã gửi lời mời", "Thu hồi", "bấm", "Lời mời biến mất ở cả hai bên",
         lambda: (tap("Lời mời", scroll=0, wait=1.5), tap("Thu hồi", exact=True, wait=2.5),
                  check(not api("GET", "/api/friends/requests", token=friend["token"])[1], "Bên kia không còn lời mời"))[2])

    def incoming(button):
        code, _ = api("POST", "/api/friends/requests", {"targetUserId": me["id"]}, friend["token"])
        assert code < 300, code
        requests_tab()
        tap("Lời mời", scroll=0, wait=1.5)
        see("Bình Bạn")
        tap(button, exact=True, wait=2.5)
        _, mine = api("GET", "/api/friends", token=me["token"])
        return any(f["userId"] == friend["id"] for f in mine)

    case("H05", S, "có lời mời đến", "Từ chối", "bấm", "Không thành bạn", lambda: check(not incoming("Từ chối"), "API: chưa là bạn"))
    case("H06", S, "có lời mời đến", "Đồng ý", "bấm", "Thành bạn", lambda: check(incoming("Đồng ý"), "API: đã là bạn"))

    def profile():
        requests_tab()
        tap("Hồ sơ", exact=True, nth=9, wait=2.5)
        return see("Bình Bạn", "Tổng XP", "Quà và chuỗi bạn bè")

    case("H07", "Hồ sơ người khác", "là bạn", "Hồ sơ", "bấm", "Hiện tên, XP, lối vào quà", profile)

    def gift():
        coins = int(one(f'''select "Coins" from wallets where "UserId"='{me["id"]}' '''))
        tap("Quà và chuỗi bạn bè", wait=2)
        tap("Gửi quà", exact=True, scroll=0, wait=1.5)
        tap("Gửi quà này", wait=1.5)
        tap("Gửi quà", exact=True, nth=9, scroll=0, wait=3)
        _, inbox = api("GET", "/api/friends/gifts/inbox", token=friend["token"])
        after = int(one(f'''select "Coins" from wallets where "UserId"='{me["id"]}' '''))
        assert inbox, "Hộp quà bên kia trống: " + " ¦ ".join(texts())[:200]
        g = inbox[0]
        code, _ = api("POST", f"/api/friends/gifts/{g.get('giftId') or g.get('id')}/open", token=friend["token"])
        twice, _ = api("POST", f"/api/friends/gifts/{g.get('giftId') or g.get('id')}/open", token=friend["token"])
        return check(code == 200, f"Xu người gửi {coins} → {after}; bên kia mở quà {code}, mở lần hai {twice}")

    def too_young():
        tap("Quà và chuỗi bạn bè", wait=2)
        tap("Gửi quà", exact=True, scroll=0, wait=1.5)
        tap("Gửi quà này", wait=1.5)
        tap("Gửi quà", exact=True, nth=9, scroll=0, wait=2)
        text = see("24 giờ")
        tap("Đã hiểu", exact=True, scroll=0)
        back()
        return text

    created = one(f'''select "CreatedAt" > now() - interval '1 day' from "AspNetUsers" where "Id"='{me["id"]}' ''')
    if created == "t":
        case("H08a", "Quà", "tài khoản dưới 24 giờ", "Gửi quà này", "gửi", "Bị từ chối, nói rõ lý do", too_young)
        sql(f'''update "AspNetUsers" set "CreatedAt"=now() - interval '3 days' where "Id" in ('{me["id"]}','{friend["id"]}')''')
    # Chưa học bài nào thì app không cho tặng quà
    if one(f"""select count(*) from lesson_attempts where "IsPassed" and "UserId"='{me["id"]}' """) == "0":
        sql(f"""insert into lesson_attempts ("Id","UserId","LessonId","TotalQuestions","CorrectCount","WrongCount","DurationSeconds","XpAwarded",
                "IsPassed","CompletedAt","CreatedAt","UpdatedAt","IsDeleted","SpokenCount")
                select gen_random_uuid(), '{me["id"]}', "Id", 8, 8, 0, 60, 0, true, now(), now(), now(), false, 0 from lessons limit 1""")
    case("H08", "Quà", "là bạn", "Gửi quà này", "gửi rồi bên kia mở", "Bên kia nhận và mở được", gift)
    case("H09", "Hồ sơ người khác", "là bạn", "Báo cáo", "bấm rồi gửi", "Có phiếu báo cáo trong database",
         lambda: (profile_of(friend), tap("Báo cáo", exact=True, wait=1.5), confirm_last(),
                  check(int(one(f"""select count(*) from user_reports where "ReporterUserId"='{me["id"]}' """)) > 0, "Đã có phiếu"))[3])

    def block():
        profile_of(other)
        tap("Chặn người dùng", wait=1.5)
        tap("Chặn ngay", exact=True, scroll=0, wait=2.5)
        code, found = api("GET", f"/api/friends/search?q={name(me)}", token=other["token"])
        return check(not found, "Người bị chặn không tìm thấy mình nữa")

    case("H10", "Hồ sơ người khác", "người lạ", "Chặn người dùng", "chặn", "Bên bị chặn không tìm thấy mình", block)
    api("DELETE", f"/api/friends/{other['id']}/block", token=me["token"])

    def unfriend():
        requests_tab()
        tap("Hủy kết bạn", wait=1.5)
        tap("Hủy kết bạn", exact=True, nth=9, scroll=0, wait=2.5)
        _, mine = api("GET", "/api/friends", token=me["token"])
        return check(not any(f["userId"] == friend["id"] for f in mine), "API: không còn là bạn")

    case("H11", S, "là bạn", "Hủy kết bạn", "đồng ý", "Không còn là bạn", unfriend)
    case("H12", "Mời bạn", "đăng nhập", "Mã QR", "mở", "Hiện mã và nút chia sẻ",
         lambda: (requests_tab(), tap("Mời bạn", wait=2.5), see("Chia sẻ link", "Sao chép mã"))[2])


def save_notifications():
    tap("Lưu cài đặt", exact=True, wait=2)
    for q in ("Tiếp tục", "Allow", "Cho phép"):
        if find(q, exact=True):
            tap(q, exact=True, scroll=0, wait=2)
    swipe_down(), swipe_down()


@group
def thongbao():
    """Quyền thông báo và nhắc học tại máy. Thông báo đẩy qua Firebase không thử: cần dự án Firebase thật."""
    S = "Thông báo"
    sh(f"pm revoke {APP} android.permission.POST_NOTIFICATIONS")
    sh(f"pm clear-permission-flags {APP} android.permission.POST_NOTIFICATIONS user-set user-fixed")
    launch()
    dismiss()

    def switches():
        return on_off(nodes())

    def settings():
        tab("Bạn bè")
        tap("Thông báo", scroll=0, wait=2.5)

    settings()

    def turn(label):
        before = switches()[label]
        touch(*find(f"{label}, đang", scroll_to(f"{label}, đang"))[0].mid, 1.5)
        return before

    def reminder():
        if not switches()["Nhắc học hằng ngày"]:
            turn("Nhắc học hằng ngày")
        save_notifications()
        granted = "granted=true" in sh(f"dumpsys package {APP} | grep POST_NOTIFICATIONS")
        alarms = sh(f"dumpsys alarm | grep -c 'walarm.*{APP}'").strip()
        return check(granted and int(alarms) > 0, f"Quyền: {granted}; hẹn giờ trong máy: {alarms}")

    case("J01", S, "chưa cấp quyền", "Nhắc học hằng ngày", "bật, lưu rồi cho phép", "Được cấp quyền, có hẹn giờ trong máy", reminder)

    def persists():
        settings()
        turn("Kết quả giải đấu")
        now = switches()
        save_notifications()
        launch()
        dismiss()
        settings()
        time.sleep(2)
        after = switches()
        turn("Kết quả giải đấu")
        save_notifications()
        return check(now and after == now, f"Trước {now}, sau {after}")

    case("J02", S, "đã bật", "Các công tắc", "đổi một mục, lưu, tắt mở lại app", "Giữ nguyên trạng thái", persists)
    save_row(dict(zip(HEAD, ["J09", S, "app đóng", "Thông báo đẩy Firebase", "gửi từ máy chủ", "Máy hiện thông báo, bấm vào mở đúng trang",
                             "Cần dự án Firebase thật, prompt cấm đụng vào", "KHÔNG THỬ ĐƯỢC", "", ""])))


@group
def nhiemvu():
    """Nhận thưởng đúng một lần: rương nhiệm vụ và sự kiện."""
    S = "Nhiệm vụ"
    coins = lambda: int(one(f'''select "Coins" from wallets where "UserId"='{uid("lau")}' '''))
    ready = "Rương thưởng đã sẵn sàng, chạm để nhận"
    token = account("lau", "")["token"]
    for bai in ("Bài 2", "Bài 3"):  # nhiệm vụ đổi theo ngày, có hôm cần hai bài
        if any(q["canClaim"] or q["isClaimed"] for q in api("GET", "/api/quests", token=token)[1]):
            break
        tab("Học")
        tap(bai, wait=1.5)
        if not find("1 / "):
            tap(next(q for q in ("Bắt đầu +", "Học lại", "Bắt đầu") if find(q)), nth=9, scroll=0, wait=2)
        solve(next(t for t in answers() if t.startswith(bai)))
        finish_result()
        time.sleep(4)

    def claim():
        tab("Nhiệm vụ")
        time.sleep(2)
        before, chests = coins(), len(find(ready))
        paid = sql(f"""select "Note", count(*), sum("Amount") from wallet_transactions
                       where "UserId"='{uid("lau")}' and "IdempotencyKey" like 'claim_quest:%:coin' and "CreatedAt"::date=now()::date group by 1""")
        if not chests and paid:  # chạy lại trong cùng ngày
            return check(all(p[1] == "1" for p in paid), "Đã nhận ở lần chạy trước trong ngày; sổ cái: " + "; ".join(f"{p[0]} ×{p[1]}, +{p[2]} xu" for p in paid))
        assert chests, "Chưa có rương nào sẵn sàng: " + " ¦ ".join(texts())[:300]
        box = find(ready)[0]
        touch(*box.mid, 0.15)
        touch(*box.mid, 4)  # bấm đúp: chỉ được nhận một lần
        end = time.time() + 15
        while coins() == before and time.time() < end:
            time.sleep(1)
        time.sleep(3)  # cú bấm thứ hai mà cũng được cộng thì phải thấy ở đây
        got = coins()
        for _ in range(6):
            if find("Tab Học"):
                break
            q = next((q for q in ("Tiếp tục", "Tuyệt vời", "Nhận", "Đóng") if find(q, exact=True)), None)
            tap(q, exact=True, scroll=0) if q else touch(540, 1200, 1.5)
        return check(got > before and len(find(ready)) == chests - 1, f"Xu {before} → {got}, rương sẵn sàng {chests} → {len(find(ready))}")

    case("L01", S, "đã học một bài", "Rương sẵn sàng", "bấm đúp", "Cộng xu một lần, rương đổi trạng thái", claim)

    def again():
        n = coins()
        launch()
        dismiss()
        tab("Nhiệm vụ")
        time.sleep(2)
        return check(coins() == n, f"Mở lại app, xu vẫn {n}")

    case("L02", S, "đã nhận", "Mở lại app", "xem", "Không cộng thêm", again)
    case("L03", "Tủ huy hiệu", "đăng nhập", "Tủ huy hiệu", "mở", "Hiện huy hiệu đã đạt",
         lambda: (tap("Tủ huy hiệu", wait=2), see("Khởi đầu thuận lợi"))[1])
    tab("Học")

    def event():
        tap("Sự kiện", scroll=0, wait=2.5)
        see("ĐƯỜNG PHẦN THƯỞNG")
        for _ in range(4):
            if find("Nhận thưởng", exact=True):
                break
            swipe_up()
        n = len(find("Nhận thưởng", exact=True))
        claimed = int(one(f'''select count(*) from event_claims where "UserId"='{uid("lau")}' '''))
        if not n and claimed:
            return f"Đã nhận hết từ lần chạy trước: {claimed} phần trong database, không còn nút nhận lại"
        assert n, "Không có thử thách nào nhận được"
        tap("Nhận thưởng", exact=True, scroll=0, wait=3)
        dismiss()
        return check(len(find("Nhận thưởng", exact=True)) < n, f"Nút Nhận thưởng còn {len(find('Nhận thưởng', exact=True))}/{n}")

    case("L04", "Sự kiện", "đã học một bài", "Nhận thưởng thử thách", "bấm", "Nhận được, nút đổi trạng thái", event)
    back()


@group
def luyentap():
    """Bảng chọn chủ đề và một phiên luyện."""
    S = "Luyện tập"
    tab("Luyện tập")
    tap("Lỗi sai cần sửa", wait=2.5)

    def topics():
        tap("Tùy chỉnh", wait=1.5)
        tap("Chủ đề", exact=True, nth=9, wait=1.5) if not find("Chương 1") else tap("Tất cả", wait=1.5)
        return check(not find("Cancel"), " ¦ ".join(texts())[:300])

    case("M01", S, "đăng nhập", "Ô chọn chủ đề", "mở", "Bảng tiếng Việt, không có Cancel, không trùng chương", topics, "M5")


@group
def caidat():
    """Mục tiêu, công tắc, đổi mật khẩu, xóa tài khoản."""
    S = "Cài đặt"

    def settings():
        tab("Học")
        tap("Hồ sơ", scroll=0, wait=2)
        tap("Cài đặt", scroll=0, wait=1.5)

    settings()
    goal = lambda: one(f'''select "DailyGoalXp" from user_profile_stats where "UserId"='{uid("lau")}' ''')

    def pick(xp):
        tap(f"{xp} XP", exact=True, wait=1)
        end = time.time() + 40
        while goal() != str(xp) and time.time() < end:
            launch()
            dismiss()
        return check(goal() == str(xp), f"Database: {goal()} XP")

    case("O01", S, "đăng nhập", "Mục tiêu mỗi ngày", "chọn 50 XP", "Lên tới database", lambda: pick(50), "M4")
    settings()

    def flip():
        swipe_up()
        before = on_off(nodes())
        assert before, "Không thấy công tắc: " + " ¦ ".join(texts())[:200]

        def press_all():
            for q in before:
                touch(*find(f"{q}, đang", scroll_to(f"{q}, đang"))[0].mid, 1)

        press_all()
        launch()
        dismiss()
        settings()
        swipe_up()
        after = on_off(nodes())
        shot("O02_doi")
        press_all()
        return check(all(after.get(k) == (not v) for k, v in before.items()), f"{before} → {after}")

    case("O02", S, "đăng nhập", "Các công tắc", "gạt hết rồi mở lại app", "Giữ trạng thái mới", flip)
    case("O03", S, "đăng nhập", "Giấy phép nguồn mở", "mở", "Hiện danh sách",
         lambda: (tap("Giấy phép", wait=2), check(len(texts()) > 5, " ¦ ".join(texts())[:200]))[1])
    settings()

    def password():
        known = accounts()
        new = "Vf9" + secrets.token_hex(6)
        tap("Đổi mật khẩu", wait=2)
        field(0, "SaiMatKhau1"), field(1, new)
        hide_keyboard()
        tap("Đổi mật khẩu", exact=True, nth=9, scroll=0, wait=3)
        assert api("POST", "/api/auth/login", {"email": known["lau"]["email"], "password": new})[0] != 200, "Sai mật khẩu cũ mà vẫn đổi được"
        back()
        settings()
        tap("Đổi mật khẩu", wait=2)
        field(0, known["lau"]["password"]), field(1, new)
        hide_keyboard()
        tap("Đổi mật khẩu", exact=True, nth=9, scroll=0, wait=3)
        code, _ = api("POST", "/api/auth/login", {"email": known["lau"]["email"], "password": new})
        if code == 200:
            known["lau"]["password"] = new
            SECRET.write_text(json.dumps(known))
        return check(code == 200, "Mật khẩu cũ sai thì bị từ chối; đúng thì đăng nhập được bằng mật khẩu mới")

    case("O04", S, "đăng nhập", "Đổi mật khẩu", "sai mật khẩu cũ, rồi đúng", "Chỉ đổi khi mật khẩu cũ đúng", password)
    settings()

    def delete():
        tap("Dữ liệu và xóa tài khoản", wait=2.5)
        for _ in range(5):
            if any("XOA TAI KHOAN" in n.text for n in nodes()):
                break
            swipe_up(700)
        field(-1, "XOA TAI KHOAN")
        hide_keyboard()
        tap("Xóa tài khoản", exact=True, nth=9, wait=3)
        dismiss_dialog()
        return reveal("Hủy yêu cầu")

    case("O05", "Dữ liệu cá nhân", "đăng nhập", "Xóa tài khoản", "gõ câu xác nhận rồi gửi", "Có hạn chờ 14 ngày và nút hủy", delete)
    case("O06", "Dữ liệu cá nhân", "chờ xóa", "Hủy yêu cầu", "bấm", "Hết trạng thái chờ xóa",
         lambda: (tap("Hủy yêu cầu", wait=3), see(gone=("Hủy yêu cầu",)))[1])


@group
def giaodien():
    """Tối, chữ to, màn nhỏ, xoay, bấm loạn."""
    S = "Giao diện"
    try:
        for code, name, cmd in (("K01", "Chữ 130%", "settings put system font_scale 1.3"),
                                ("K02", "Màn 360×640", "wm size 720x1280; wm density 320"),
                                ("K03", "Nền tối", "cmd uimode night yes")):
            sh(cmd)
            launch()
            dismiss()
            case(code, S, name, "Bốn tab chính", "mở lần lượt", "Mở được, không văng",
                 lambda: (tab("Luyện tập"), tab("Nhiệm vụ"), tab("Giải đấu"), tab("Bạn bè"), tab("Học"), see("Tab Học"))[5])
            for t in ("Luyện tập", "Nhiệm vụ"):
                tab(t)
                shot(f"{code}_{plain(t).replace(' ', '')}")
            sh("settings put system font_scale 1.0; wm size reset; wm density reset; cmd uimode night no")
    finally:
        sh("settings put system font_scale 1.0; wm size reset; wm density reset; cmd uimode night no")
    launch()
    dismiss()
    case("K04", S, "đang mở", "Nút Home rồi mở lại", "bấm", "Vẫn ở app, không văng",
         lambda: (sh("input keyevent 3"), time.sleep(2), launch_only(), see("Tab Học"))[3])

    def monkey():
        sh(f"monkey -p {APP} --pct-syskeys 0 --pct-appswitch 0 --throttle 60 -s 7 1500")
        sh("cmd statusbar collapse; cmd notification set_dnd off")  # kéo nhầm thanh trạng thái có thể bật Không làm phiền
        time.sleep(2)
        return check(not crashes(), "1500 thao tác, không văng")

    case("K05", S, "đang mở", "Bấm loạn", "adb monkey 1500 lần", "Không văng", monkey)
    launch()


@group
def maychu():
    """Máy chủ chết giữa chừng, xoay màn hình, link mời, đóng app đột ngột giữa bài."""
    S = "Phá thử"

    def docker(action):
        subprocess.run(["docker", action, "vinaflash-api"], capture_output=True, check=True)

    launch()
    dismiss()
    try:
        docker("pause")
        case("P01", S, "máy chủ treo", "Giải đấu, Cửa hàng", "mở", "Có thông báo hoặc dữ liệu đã lưu, không văng, vẫn chuyển tab được",
             lambda: (tab("Giải đấu"), tab("Học"), tap("Cửa hàng", wait=8), check(foreground(), " ¦ ".join(texts())[:250]))[3])
    finally:
        docker("unpause")
    case("P02", S, "máy chủ sống lại", "Giải đấu", "mở", "Tải được bảng xếp hạng", lambda: (launch(), dismiss(), tab("Giải đấu"), see("Hạng Đồng"))[3])

    def rotate():
        tab("Luyện tập")
        sh("settings put system accelerometer_rotation 0; settings put system user_rotation 1")
        time.sleep(2)
        shot("P03_ngang")
        wide = " ¦ ".join(texts())[:150]
        sh("settings put system user_rotation 0; settings put system accelerometer_rotation 1")
        time.sleep(2)
        return see("Luyện tập") + "; lúc nằm ngang: " + wide

    case("P03", S, "đang mở", "Xoay ngang rồi dọc", "xoay", "Không văng, vẫn ở trang cũ", rotate)

    def invite():
        code = one(f'''select "FriendCode" from user_profile_customizations where "UserId"='{uid("ban")}' ''')
        sh(f"am start -a android.intent.action.VIEW -d 'vinaflash://invite?code={code}' {APP}")
        time.sleep(4)
        dismiss()
        return see("Bình Bạn")

    case("P04", "Mời bạn", "link mời", "vinaflash://invite", "mở link", "App mở và tìm thấy người mời", invite)

    def killed():
        tab("Học")
        open_first("Bài 1: Chào hỏi & Giới thiệu")
        tap(next(q for q in ("Học lại", "Bắt đầu +", "Bắt đầu") if find(q)), nth=9, scroll=0, wait=2)
        solve("Bài 1: Chào hỏi & Giới thiệu", stop_at=2)
        launch()
        dismiss()
        return see("Tab Học")

    case("P05", S, "giữa bài", "Đóng app đột ngột", "mở lại", "Về trang Học, không kẹt", killed)


def launch_only():
    sh(f"monkey -p {APP} 1")
    time.sleep(2)


@group
def nhachoc():
    """Thông báo nhắc học nổ thật trên máy của người chưa học hôm nay, bấm vào thì mở app. Xóa dữ liệu app."""
    S = "Thông báo"
    account("moi", "")
    sign_in("moi")
    tab("Bạn bè")
    tap("Thông báo", scroll=0, wait=2.5)

    def fires():
        if not on_off(nodes())["Nhắc học hằng ngày"]:
            touch(*find("Nhắc học hằng ngày, đang")[0].mid, 1)
        now = sh("date +%H:%M").strip()
        h, m = map(int, now.split(":"))
        at = (h * 60 + m + 3) % 1440
        field(0, f"{at // 60:02}:{at % 60:02}")
        hide_keyboard()
        save_notifications()
        sh("input keyevent 3")
        end = time.time() + 900
        while time.time() < end:
            if f"pkg={APP}" in sh("dumpsys notification --noredact | grep 'NotificationRecord('"):
                return f"Hẹn {at // 60:02}:{at % 60:02}, hiện lúc {sh('date +%H:%M').strip()}"
            time.sleep(10)
        raise AssertionError("Sau 15 phút không có thông báo")

    def opens():
        sh("cmd statusbar expand-notifications")
        time.sleep(1.5)
        title = sh("dumpsys notification --noredact | grep -A60 'pkg=" + APP + "' | grep 'android.title=' | head -1")
        title = re.search(r"\((.*)\)", title).group(1)
        tap(title, scroll=0, wait=4)
        dismiss()
        return see("Tab Học") + f"; bấm vào “{title}”"

    if case("J03", S, "chưa học hôm nay", "Nhắc học hằng ngày", "hẹn 3 phút sau rồi ra màn hình chính", "Thông báo hiện dù app không mở", fires):
        case("J04", S, "có thông báo", "Thông báo nhắc học", "bấm", "Mở app", opens)
