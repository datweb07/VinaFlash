"""Khuôn mặt biểu cảm (OLED hoặc cửa sổ máy tính) và cổ xoay theo mặt người.

Xem thử mọi biểu cảm, không cần camera hay khoá API: python bieu_cam.py
"""
import math
import sys
import time
from functools import lru_cache

from PIL import Image, ImageDraw

import config

NGU, CHO, NGHE, NGHI, NOI = "ngu", "cho", "nghe", "nghi", "noi"

# mã -> tên hiện cho người xem. Bộ não chọn một mã cho mỗi câu trả lời.
BIEU_CAM = {
    "vui_ve": "vui vẻ", "phan_khich": "phấn khích", "yeu_thuong": "yêu thương",
    "nhay_mat": "nháy mắt", "cuoi_tit_mat": "cười tít mắt", "ngai_ngung": "ngại ngùng",
    "tu_hao": "tự hào", "ca_hat": "ca hát", "buon_ba": "buồn bã", "khoc": "khóc",
    "so_hai": "sợ hãi", "kinh_ngac": "kinh ngạc", "tuc_gian": "tức giận", "gian_du": "giận dữ",
    "chong_mat": "chóng mặt", "chan_nan": "chán nản", "dang_ngu": "đang ngủ",
    "suy_nghi": "suy nghĩ", "an_uong": "ăn uống", "sap_het_pin": "sắp hết pin",
}
CO_HINH_BEN_NGOAI = {"ca_hat", "kinh_ngac", "gian_du", "dang_ngu", "suy_nghi", "an_uong"}

MAU = {"sang": "#62EEF5", "mo": "#2C9DB5", "ma": "#1C6478", "nen": "#0F2434", "le": "#58B4F2",
       "ngoai": "#1D4560", "banh": "#E9B07A", "pin": "#F0705A"}
DEN_TRANG = {"sang": 255, "mo": 0, "ma": 0, "nen": 0, "le": 255, "ngoai": 255, "banh": 255, "pin": 255}
TRAI, PHAI, Y_MAT, Y_MIENG = 38, 90, 26, 50
RONG, CAO = 640, 480  # cửa sổ trên máy tính


class But:
    """Bút vẽ trên khung 128x64, tự phóng to và đổi màu theo loại màn hình."""

    def __init__(self, anh, ti_le, goc, mau, noi):
        self.b, self.s, self.goc, self.mau, self.noi = ImageDraw.Draw(anh), ti_le, goc, mau, noi
        self.oled = mau is DEN_TRANG

    def _d(self, x, y):
        return (x + self.goc[0]) * self.s, (y + self.goc[1]) * self.s

    def elip(self, x, y, rx, ry, mau="sang", vien=None, day=0):
        self.b.ellipse((*self._d(x - rx, y - ry), *self._d(x + rx, y + ry)),
                       fill=self.mau[mau] if mau else None,
                       outline=self.mau[vien] if vien else None, width=round(day * self.s))

    def hinh(self, diem, mau="sang"):
        self.b.polygon([self._d(*d) for d in diem], fill=self.mau[mau])

    def net(self, diem, day=3, mau="sang"):
        diem = [self._d(*d) for d in diem]
        r = day * self.s / 2
        self.b.line(diem, fill=self.mau[mau], width=round(2 * r), joint="curve")
        for x, y in (diem[0], diem[-1]):  # hai đầu nét tròn
            self.b.ellipse((x - r, y - r, x + r, y + r), fill=self.mau[mau])

    def cung(self, x, y, rx, ry, tu, den, day=3, mau="sang"):
        goc = [math.radians(tu + (den - tu) * i / 20) for i in range(21)]
        self.net([(x + rx * math.cos(g), y + ry * math.sin(g)) for g in goc], day, mau)


# --- Từng bộ phận ---
def mat_cong(b, x, y=Y_MAT):  # mắt cười ^
    b.cung(x, y + 5, 12, 12, 200, 340, 4)


def mat_nham(b, x, y=Y_MAT):  # mắt nhắm
    b.cung(x, y - 4, 12, 10, 25, 155, 3.5)


def mat_tron(b, x, y=Y_MAT, rx=10, ry=13):
    b.elip(x, y, rx, ry)
    b.elip(x + 4, y - 5, 2.5, 3.5, "nen")


def mat_mo(b, x, y=Y_MAT):  # mắt lim dim, mí trên phẳng
    b.elip(x, y, 11, 11)
    b.hinh([(x - 14, y - 13), (x + 14, y - 13), (x + 14, y - 1), (x - 14, y - 1)], "nen")
    b.net([(x - 13, y - 1), (x + 13, y - 1)], 3)


def mat_vong(b, x, y=Y_MAT, r=13, con_nguoi=3.5):  # mắt trợn tròn
    b.elip(x, y, r, r)
    b.elip(x, y, r * 0.55, r * 0.55, "nen")
    b.elip(x, y, con_nguoi, con_nguoi)


def mat_gian(b, x, huong, y=Y_MAT + 2):  # huong: 1 mắt trái, -1 mắt phải
    b.elip(x, y, 13, 12)
    b.hinh([(x - 18 * huong, y - 9), (x + 18 * huong, y + 5), (x + 18 * huong, y - 18),
            (x - 18 * huong, y - 18)], "nen")
    b.net([(x - 7 * huong, y - 13), (x + 13 * huong, y - 5)], 3)


def ma_hong(b, gach=False):
    for x in (TRAI - 12, PHAI + 12):
        if not b.oled:
            b.elip(x, 40, 8, 4.5, "ma")
        if gach or b.oled:
            for i in (-4, 0, 4):
                b.net([(x + i - 1.5, 42), (x + i + 1.5, 38)], 1.5)


def giot(b, x, y, r=3.0):
    b.hinh([(x, y - 2.4 * r), (x + 0.87 * r, y - 0.5 * r), (x - 0.87 * r, y - 0.5 * r)], "le")
    b.elip(x, y, r, r, "le")


def luon_song(b, x, y, rong, t, day=3):
    b.net([(x + i, y + 2 * math.sin(i * 0.75 + t * 6)) for i in range(-rong, rong + 1)], day)


def mieng(b, t, ve, x=64):
    """Đang nói thì miệng mấp máy, còn lại vẽ miệng riêng của biểu cảm."""
    if b.noi:
        mo = 1.5 + 5 * abs(math.sin(t * 9)) * (0.6 + 0.4 * math.sin(t * 5.3))
        b.elip(x, Y_MIENG + 1, 8, mo + 1, "mo", "sang", 2)
    else:
        ve()


def cuoi(b, rx=8, ry=6, x=64, y=Y_MIENG - 3):
    b.cung(x, y, rx, ry, 20, 160, 3)


def cuoi_to(b, rx=11, ry=12, y=Y_MIENG - 5):
    goc = [math.radians(i * 9) for i in range(21)]
    diem = [(64 + rx * math.cos(g), y + ry * math.sin(g)) for g in goc]
    b.hinh(diem, "mo")
    b.net(diem + diem[:1], 2)


def meu(b, rx=8, ry=6):
    b.cung(64, Y_MIENG + 5, rx, ry, 205, 335, 3)


def sao(b, x, y, r):
    b.hinh([(x + (r if i % 2 == 0 else r * 0.3) * math.sin(i * math.pi / 4) * (0.8 if i % 4 else 1),
             y - (r if i % 2 == 0 else r * 0.3) * math.cos(i * math.pi / 4)) for i in range(8)])


def tim(b, x, y, r):
    goc = [i * math.pi / 20 for i in range(40)]
    b.hinh([(x + r * math.sin(g) ** 3,
             y - r * (13 * math.cos(g) - 5 * math.cos(2 * g) - 2 * math.cos(3 * g) - math.cos(4 * g)) / 16)
            for g in goc])


# --- Từng biểu cảm: (bút, thời gian) ---
def ve_vui_ve(b, t):
    for x in (TRAI, PHAI):
        mat_cong(b, x)
    ma_hong(b)
    mieng(b, t, lambda: cuoi_to(b, 7, 9))


def ve_phan_khich(b, t):
    for x in (TRAI, PHAI):
        sao(b, x, Y_MAT, 15 + 2 * math.sin(t * 8))
    for i, (x, y) in enumerate(((18, 38), (110, 12), (110, 40))):
        sao(b, x, y, 4 + 2 * math.sin(t * 6 + i * 2))
    mieng(b, t, lambda: cuoi_to(b))


def ve_yeu_thuong(b, t):
    for x in (TRAI, PHAI):
        tim(b, x, Y_MAT, 14 + 2 * max(0.0, math.sin(t * 6)))
    mieng(b, t, lambda: cuoi(b))


def ve_nhay_mat(b, t):
    mat_tron(b, TRAI)
    if t % 3 < 2.4:
        b.net([(PHAI + 11, Y_MAT - 6), (PHAI - 10, Y_MAT + 1), (PHAI + 11, Y_MAT + 5)], 3.5)
    else:
        mat_tron(b, PHAI)
    mieng(b, t, lambda: cuoi(b))


def ve_cuoi_tit_mat(b, t):
    y = Y_MAT + 1.5 * math.sin(t * 14)
    for x, h in ((TRAI, 1), (PHAI, -1)):
        b.net([(x - 10 * h, y - 8), (x + 9 * h, y), (x - 10 * h, y + 8)], 4)
    mieng(b, t, lambda: cuoi_to(b, 13, 13))


def ve_ngai_ngung(b, t):
    for x, h in ((TRAI, 1), (PHAI, -1)):
        mat_cong(b, x, Y_MAT + 2)
        b.net([(x - 9 * h, 13), (x + 4 * h, 8)], 2.5)
    ma_hong(b, gach=True)
    mieng(b, t, lambda: cuoi(b, 6, 5))


def ve_tu_hao(b, t):
    for x in (TRAI, PHAI):
        mat_mo(b, x)
        b.elip(x + 3, Y_MAT + 4, 2.5, 3, "nen")
    b.net([(TRAI - 8, 14), (TRAI + 8, 17)], 2.5)
    b.cung(PHAI, 17 - 1.5 * abs(math.sin(t * 2)), 10, 6, 210, 330, 2.5)
    mieng(b, t, lambda: b.net([(56, 51), (62, 53), (68, 51), (73, 46)], 3))


def ve_ca_hat(b, t):
    for x in (TRAI, PHAI):
        mat_cong(b, x)
    cuoi_to(b, 7, 7 + 5 * abs(math.sin(t * 5)))


def ve_buon_ba(b, t):
    for x, h in ((TRAI, 1), (PHAI, -1)):
        b.elip(x, Y_MAT + 2, 10, 11)
        b.hinh([(x - 14 * h, 28), (x + 14 * h, 14), (x + 14 * h, 8), (x - 14 * h, 8)], "nen")
        b.net([(x - 11 * h, 17), (x + 7 * h, 8)], 3)
        giot(b, x - 9 * h, 42 + 14 * (t * 0.7 % 1))
    mieng(b, t, lambda: meu(b))


def ve_khoc(b, t):
    for x, h in ((TRAI, 1), (PHAI, -1)):
        mat_nham(b, x, Y_MAT - 4)
        rong = 5 + math.sin(t * 10)
        b.hinh([(x - rong, 27), (x + rong, 27), (x + rong + 2, 62), (x - rong - 2, 62)], "le")
        for i in range(2):  # sọc nước chảy xuống
            y = 30 + 26 * ((t * 1.5 + i / 2) % 1)
            b.net([(x - 2 + 4 * i, y), (x - 2 + 4 * i, y + 5)], 1.5, "nen" if b.oled else "sang")
        giot(b, x - 15 * h, 38 + 12 * (t * 1.3 % 1), 2)
    mieng(b, t, lambda: luon_song(b, 64, Y_MIENG + 1, 9, t))


def ve_so_hai(b, t):
    run = 0.8 * math.sin(t * 40)
    for x, h in ((TRAI, 1), (PHAI, -1)):
        mat_vong(b, x + run, Y_MAT, 12, 2)
        b.cung(x + run, Y_MAT, 17, 17, *((150, 200) if h > 0 else (-20, 30)), 1.5)
    giot(b, 111, 12 + 5 * (t * 0.8 % 1))
    mieng(b, t, lambda: b.hinh([(54, 55), (57, 46), (64, 44), (71, 46), (74, 55), (69, 53), (64, 56),
                                (59, 53)]))


def ve_kinh_ngac(b, t):
    for x in (TRAI, PHAI):
        mat_vong(b, x, Y_MAT + 2, 13 + math.sin(t * 10), 4)
        b.cung(x, 13, 9, 7, 220, 320, 2.5)
    mieng(b, t, lambda: b.elip(64, Y_MIENG + 2, 6, 9, "mo", "sang", 2))


def ve_tuc_gian(b, t):
    mat_gian(b, TRAI, 1)
    mat_gian(b, PHAI, -1)
    mieng(b, t, lambda: b.hinh([(53, 57), (57, 49), (64, 46), (71, 49), (75, 57), (64, 54)]))


def ve_gian_du(b, t):
    rung = math.sin(t * 45)
    mat_gian(b, TRAI + 3 + rung, 1, Y_MAT + 4)
    mat_gian(b, PHAI - 3 + rung, -1, Y_MAT + 4)
    b.net([(64 + rung, 14), (64 + rung, 20)], 2)
    mieng(b, t, lambda: meu(b, 11, 9))


def ve_chong_mat(b, t):
    for x, h in ((TRAI, 1), (PHAI, -1)):
        b.net([(x + (i * 0.27) * math.cos(h * i * 0.3 + t * 5), Y_MAT + (i * 0.27) * math.sin(h * i * 0.3 + t * 5))
               for i in range(54)], 2.2)
    mieng(b, t, lambda: luon_song(b, 64, Y_MIENG + 3, 12, t))


def ve_chan_nan(b, t):
    lech = 4 * math.sin(t * 0.8)
    for x in (TRAI, PHAI):
        mat_mo(b, x)
        b.elip(x + lech, Y_MAT + 4, 2.5, 3, "nen")
    mieng(b, t, lambda: b.net([(57, 51), (71, 51)], 3))


def ve_dang_ngu(b, t):
    for x in (TRAI, PHAI):
        mat_nham(b, x)
    mieng(b, t, lambda: b.elip(64, Y_MIENG, 4, 1.8 + math.sin(t * 1.5)))


def ve_suy_nghi(b, t):
    mat_mo(b, TRAI)
    lech = 3 * math.sin(t * 1.5)
    b.elip(PHAI, Y_MAT, 10, 13)
    b.elip(PHAI + lech, Y_MAT - 7, 3, 3.5, "nen")
    b.elip(TRAI + lech, Y_MAT + 3, 2.5, 2.5, "nen")
    b.cung(PHAI, 11, 10, 7, 215, 325, 2.5)
    mieng(b, t, lambda: b.net([(57, 53), (64, 50), (71, 49)], 3))


def ve_an_uong(b, t):
    for x in (TRAI, PHAI):  # má phồng che nửa dưới mắt
        b.elip(x, Y_MAT + 2, 11, 13)
        b.elip(x, Y_MAT + 18, 15, 11, "nen")
    nhai = 2 * abs(math.sin(t * 7))
    b.net([(55, 46), (57, 50 + nhai), (64, 51 + nhai), (71, 50 + nhai), (73, 46)], 3)
    b.net([(52, 47), (57, 44)], 2.5)
    b.net([(71, 44), (76, 47)], 2.5)
    for i, (x, y) in enumerate(((49, 55), (80, 52), (84, 57))):
        b.elip(x, y + 1.5 * math.sin(t * 7 + i), 1.5, 1.5, "banh")


def ve_sap_het_pin(b, t):
    for x, h in ((TRAI, 1), (PHAI, -1)):
        y = Y_MAT + 4
        diem = [(x - 12 * h, y), (x + 11 * h, y - 5)]
        b.net(diem + [(x + 10 * h, y + 3), (x + 3 * h, y + 8), (x - 6 * h, y + 7)] + diem[:1], 2.5)
        b.elip(x + 2 * h, y + 1, 3, 3.5)
    mieng(b, t, lambda: meu(b, 6, 5))
    khung = [(56, 3), (72, 3), (72, 11), (56, 11), (56, 3)]
    b.net(khung, 1.5)
    b.net([(74.5, 6), (74.5, 8)], 1.5)
    if t % 1 < 0.6:
        b.net([(59, 6), (59, 8)], 2.5, "pin")


def ve_cho(b, t, cao=14):
    for x in (TRAI, PHAI):
        if t % 4 < 0.15:
            b.net([(x - 11, Y_MAT), (x + 11, Y_MAT)], 3.5)
        else:
            mat_tron(b, x, Y_MAT, 11, cao)
    mieng(b, t, lambda: cuoi(b))


def ve_nghe(b, t):
    ve_cho(b, t, 18)


VE = {ma: globals()["ve_" + ma] for ma in (*BIEU_CAM, CHO, NGHE)}


# --- Hình bên ngoài đầu: nốt nhạc, zzz, dấu hỏi... Gốc (0, 0) là góc trên bên phải ---
def ve_ben_ngoai(b, ma, t):
    nhun = math.sin(t * 4)
    m = "ngoai"
    if ma == "ca_hat":
        for x, y in ((-5, 4 + nhun), (5, 12 - nhun))[:1 if b.oled else 2]:
            b.elip(x - 2, y + 4, 2.8, 2.2, m)
            b.net([(x, y + 4), (x, y - 5), (x + 4, y - 2)], 1.6, m)
    elif ma == "kinh_ngac":
        for x in (-3, 4):
            b.net([(x + 1, -5 + nhun), (x, 4 + nhun)], 2.6, m)
            b.elip(x - 0.5, 9 + nhun, 1.6, 1.6, m)
    elif ma == "dang_ngu":
        for i, (x, y, r) in enumerate(((-6, 11, 2), (-1, 4, 2.8), (6, -4, 3.6))):
            if t * 1.2 % 4 > i:
                b.net([(x - r, y - r), (x + r, y - r), (x - r, y + r), (x + r, y + r)], 1.5, m)
    elif ma == "suy_nghi":
        b.net([(-4, -2 + nhun), (-2, -5 + nhun), (2, -5 + nhun), (4, -2 + nhun), (0, 2 + nhun),
               (0, 4 + nhun)], 2.2, m)
        b.elip(0, 8.5 + nhun, 1.5, 1.5, m)
    elif ma == "an_uong":
        b.hinh([(-5, 3), (5, 3), (3, 10), (-3, 10)], "banh")
        b.elip(0, 1 + nhun / 2, 6, 4, "banh", m, 1)
    elif ma == "gian_du":
        lon = 1 + 0.25 * nhun
        for x in (0, -b.rong_dau):
            for dx, dy, r in ((-3, 1, 3), (3, 1, 3), (0, -2, 3.5)):
                b.elip(x + dx * lon, dy * lon, r * lon, r * lon, "nen" if b.oled else m)
            for dx, dy, r in ((-3, 1, 1.9), (3, 1, 1.9), (0, -2, 2.4)):
                b.elip(x + dx * lon, dy * lon, r * lon, r * lon, m if b.oled else "trang")


# --- Hai loại màn hình ---
def ve_mat(ma, t, nhin=0.0, noi=False):
    """Khuôn mặt đen trắng 128x64 cho OLED. nhin: -1 (trái) đến 1 (phải)."""
    ti_le = 4
    anh = Image.new("L", (128 * ti_le, 64 * ti_le))
    # Có hình ở góc thì mắt chỉ liếc nhẹ, kẻo đè lên nhau.
    dx = nhin * (2 if ma in CO_HINH_BEN_NGOAI else 8)
    but = But(anh, ti_le, (dx, 0), DEN_TRANG, noi)
    VE[ma](but, t)
    but.goc, but.rong_dau = (117, 9), 106
    ve_ben_ngoai(but, ma, t)
    return anh.resize((128, 64), Image.Resampling.BOX).point(lambda v: 255 * (v > 110)).convert("1")


@lru_cache(maxsize=1)
def _dau_robot():
    """Cái đầu trắng không có mặt; chỉ vẽ một lần, gấp đôi cỡ cửa sổ cho nét mịn."""
    anh = Image.new("RGB", (RONG * 2, CAO * 2), "#E8F3F9")
    b = ImageDraw.Draw(anh)

    def bau(rx, ry, mau, x=RONG, y=CAO, mu=2.7):
        goc = [math.radians(i * 2) for i in range(180)]
        b.polygon([(x + rx * math.copysign(abs(math.cos(g)) ** (2 / mu), math.cos(g)),
                    y + ry * math.copysign(abs(math.sin(g)) ** (2 / mu), math.sin(g))) for g in goc], fill=mau)

    b.ellipse((RONG - 370, CAO + 330, RONG + 370, CAO + 430), fill="#C3DCE8")
    for h in (-1, 1):  # tai
        bau(62, 142, "#1D4560", RONG + h * 462)
        bau(50, 130, "#5DBAD3", RONG + h * 462)
    bau(472, 372, "#1D4560")
    bau(460, 360, "#C9DCE6")
    bau(450, 344, "#F7FBFD", y=CAO - 12)
    b.rounded_rectangle((RONG - 150, CAO - 366, RONG + 150, CAO - 314), 26, fill="#5DBAD3",
                        outline="#1D4560", width=10)
    bau(384, 270, "#1D4560")
    bau(374, 260, MAU["nen"])
    b.arc((RONG - 325, CAO - 215, RONG - 85, CAO + 25), 195, 255, fill="#4A6072", width=22)
    return anh


def ve_cua_so(ma, t, nhin=0.0, noi=False):
    """Cả cái đầu robot có màu, cỡ RONG x CAO, cho cửa sổ trên máy tính."""
    anh = _dau_robot().copy()
    ti_le = 6.6
    giua = RONG / ti_le - 64, CAO / ti_le - 33
    but = But(anh, ti_le, (giua[0] + nhin * 4, giua[1]), MAU | {"trang": "#F7FBFD"}, noi)
    VE[ma](but, t)
    but.goc, but.rong_dau = ((RONG + 490) / ti_le, 16), 980 / ti_le
    ve_ben_ngoai(but, ma, t)
    return anh.reduce(2)


def chon_bieu_cam(trang_thai, cam_xuc=None, pin_yeu=False):
    """Robot đang làm gì -> mặt nào. cam_xuc: cảm xúc của câu vừa nói, None khi đã nguôi."""
    if trang_thai == NGHI:
        return "suy_nghi"
    if trang_thai == NOI or (cam_xuc and trang_thai != NGU):
        return cam_xuc or "vui_ve"
    if pin_yeu:
        return "sap_het_pin"
    return "dang_ngu" if trang_thai == NGU else trang_thai


def pin_yeu(nguong=15):
    """True khi máy chạy bằng pin và còn ít pin. Máy không có pin (như Pi cắm điện) thì False."""
    if sys.platform != "win32":
        return False
    import ctypes

    kq = (ctypes.c_ubyte * 12)()  # SYSTEM_POWER_STATUS: [0] cắm điện, [2] phần trăm (255 = không rõ)
    return bool(ctypes.windll.kernel32.GetSystemPowerStatus(kq)) and kq[0] == 0 and kq[2] <= nguong


class ManHinh:
    def __init__(self):
        self.oled = None
        self.pin_yeu, self.xem_pin_luc = False, -1e9
        if config.DUNG_OLED:
            from luma.core.interface.serial import i2c
            from luma.oled.device import sh1106

            self.oled = sh1106(i2c(port=1, address=0x3C))

    def hien(self, trang_thai, nhin, cam_xuc=None, bieu_dien=None):
        """Hiện lên OLED nếu có; trả về ảnh màu cho cửa sổ (None nếu không mở cửa sổ).

        bieu_dien: mặt đang được biểu diễn, hiện bất kể robot đang làm gì.
        """
        t = time.monotonic()
        if t - self.xem_pin_luc > 30:
            self.xem_pin_luc, self.pin_yeu = t, pin_yeu()
        ma = bieu_dien or chon_bieu_cam(trang_thai, cam_xuc, self.pin_yeu)
        noi = trang_thai == NOI
        if self.oled:
            self.oled.display(ve_mat(ma, t, nhin, noi))
        return ve_cua_so(ma, t, nhin, noi) if config.CUA_SO else None


class Co:
    """Servo xoay đầu nhẹ nhàng theo khuôn mặt."""

    def __init__(self):
        self.servo, self.goc, self.dung_luc = None, 0.0, 0.0
        if config.DUNG_SERVO:
            from gpiozero import AngularServo

            self.servo = AngularServo(
                config.CHAN_SERVO, min_angle=-90, max_angle=90,
                min_pulse_width=0.0005, max_pulse_width=0.0025,
            )

    def theo(self, lech):
        """lech: vị trí mặt so với giữa ảnh, -1 đến 1; None = không thấy mặt."""
        if lech is not None and abs(lech) > 0.2:
            buoc = 4 * lech * (-1 if config.SERVO_NGUOC else 1)
            self.goc = max(-60.0, min(60.0, self.goc - buoc))
            self.dung_luc = time.monotonic()
            if self.servo:
                self.servo.angle = self.goc
        elif self.servo and time.monotonic() - self.dung_luc > 0.5:
            self.servo.detach()  # đứng yên thì ngắt xung cho khỏi rung và kêu


def xem_thu():
    """Lần lượt chiếu mọi biểu cảm. Phím bất kỳ: sang mặt kế tiếp; q: thoát."""
    import cv2
    import numpy as np

    for ma, ten in BIEU_CAM.items():
        print(ten)
        dau = time.monotonic()
        while (t := time.monotonic() - dau) < 3:
            cv2.imshow("Bieu cam", np.asarray(ve_cua_so(ma, t))[:, :, ::-1])
            phim = cv2.waitKey(15) & 0xFF
            if phim == ord("q"):
                return
            if phim != 255:
                break


if __name__ == "__main__":
    xem_thu()
