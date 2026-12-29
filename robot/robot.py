"""Chương trình chính. Chạy: python robot.py   (phím n: gõ tên để robot nhớ mặt; b: xem đủ 20 mặt; m: phát hoặc dừng nhạc; q hoặc Ctrl+C: tắt)

Luồng chính: camera, nhận mặt, vẽ mắt, xoay đầu.
Luồng phụ:   nghe, suy nghĩ, nói.
"""
import queue
import random
import re
import threading
import time
import unicodedata
from contextlib import ExitStack
from datetime import datetime

import config
from bieu_cam import BIEU_CAM, CHO, NGHE, NGHI, NGU, NOI
from phat_nhac import Nhac, hieu_lenh, nghe_luc_co_nhac

TU_CHOI = re.compile(r"^(không|thôi|khỏi|đừng)\b", re.IGNORECASE)
QUEN_TOI = re.compile(
    r"(quên|xoá|xóa)\s+(khuôn\s+)?mặt\s+(tôi|mình|anh|chị|em|con|cháu|bố|mẹ|ba|má|ông|bà)(\s+đi)?\s*$",
    re.IGNORECASE,
)
MO_DAU = re.compile(
    r"^(?:(?:dạ|ừ|ờ|à|vâng|chào|xin chào|hello|hi|em|bông|bạn|robot)\s+)*"
    r"(?:(?:tôi|mình|tớ|em|anh|chị|con|cháu|bố|mẹ|ba|má|ông|bà|cô|chú|bác)\s+)?"
    r"(?:tên\s+là|tên|là|cứ\s+gọi\s+là|gọi\s+là)\s+",
    re.IGNORECASE,
)

XUNG = r"(?:tôi|mình|tao|tớ|anh|chị|em|con|cháu|bố|mẹ|ba|má|ông|bà|cô|chú|bác)"
# "nhớ khuôn mặt và tên tôi nha", "nhớ mặt tôi chưa"; không bắt "nhớ mặt trăng", "nhớ mặt con mèo".
NHO_MAT = re.compile(
    r"\b(?:nhớ|lưu|ghi)\s+(?:lại\s+|lấy\s+|được\s+|cái\s+|tên\s+và\s+)*(?:khuôn\s+mặt|gương\s+mặt|mặt)"
    rf"(?:\s+(?:của\s+)?{XUNG})?"
    rf"(?=\s*$|\s+(?:và|với|tên|là|đi|nha|nhé|nhá|ạ|luôn|giùm|giúp|chưa|không|hả|à|này|nè|lại|vào|{XUNG}\s+tên)\b)",
    re.IGNORECASE,
)
DUNG_NHO = re.compile(r"\b(?:đừng|khỏi|không\s+cần|không\s+được|không\s+muốn)\b.*\b(?:nhớ|lưu|ghi)\b", re.IGNORECASE)
TU_GIOI_THIEU = re.compile(
    rf"^(?:(?:dạ|ừ|ờ|à|vâng|chào|xin chào|bông|ơi)\s+)*{XUNG}\s+tên\s+(?:là\s+)?(?=\S)", re.IGNORECASE)
TEN_TRONG_CAU = re.compile(rf"\b(?:{XUNG}\s+tên|tên(?:\s+{XUNG})?\s+là)\s+(?:là\s+)?(\S.*)$", re.IGNORECASE)

XEM_HET_MAT = re.compile(
    r"\b(làm|hiện|hiển thị|cho|xem|biểu diễn|đổi)\b.*\b(tất cả|toàn bộ|hết|mọi|các|đủ|20|hai mươi)\b.*"
    r"(biểu cảm|cảm xúc|nét mặt|gương mặt|khuôn mặt)",
    re.IGNORECASE,
)
MOI_MAT = 2.5  # giây cho mỗi mặt khi biểu diễn
# Lúc rảnh không hiện ba mặt này, kẻo người ta tưởng robot ngủ, bận hay hết pin thật.
MAT_KHI_RANH = [ma for ma in BIEU_CAM if ma not in ("dang_ngu", "suy_nghi", "sap_het_pin")]

CAU_HOI = re.compile(r"\b(gì|ai|sao|nào|đâu|hả)\b", re.IGNORECASE)
# "tên (em) là Nam" ở bất kỳ đâu trong câu, vì máy hay nghe sai mấy chữ đầu ("dạ" thành "gà").
SAU_CHU_TEN = re.compile(
    r"^.*\b(?:tên(?:\s+(?:của\s+)?(?:tôi|mình|tớ|em|anh|chị|con|cháu))?(?:\s+là)?|gọi\s+là)\s+(?=\S)",
    re.IGNORECASE,
)


def tach_ten(cau):
    """'dạ mình tên là Nam ạ' -> 'Nam'. Trả về None nếu từ chối hoặc không giống tên."""
    cau = re.sub(r"[.,!?]", " ", cau).strip()
    if not cau or TU_CHOI.match(cau) or CAU_HOI.search(cau):
        return None
    cau = MO_DAU.sub("", SAU_CHU_TEN.sub("", cau))
    cau = re.sub(r"\s+(ạ|nha|nhé|nhá|đó|đấy|á|nè)$", "", cau, flags=re.IGNORECASE)
    tu = cau.split()
    if not 1 <= len(tu) <= 4:
        return None
    return " ".join(t[0].upper() + t[1:] for t in tu)


def muon_nho_mat(cau):
    """Trả về (có nhờ nhớ khuôn mặt không, tên nói kèm trong câu hoặc None)."""
    cau = re.sub(r"[.,!?]", " ", cau).strip()
    if DUNG_NHO.search(cau):
        return False, None
    if NHO_MAT.search(cau):
        co_ten = TEN_TRONG_CAU.search(cau)
        return True, tach_ten(co_ten[1]) if co_ten else None
    ten = tach_ten(TU_GIOI_THIEU.sub("", cau)) if TU_GIOI_THIEU.match(cau) else None
    return bool(ten), ten


def loi_chao(ten, gio):
    buoi = ("buổi sáng" if 4 <= gio < 11 else "buổi trưa" if gio < 13 and gio >= 11
            else "buổi chiều" if 13 <= gio < 18 else "buổi tối")
    return f"A, {ten} đây rồi! Em chào {ten}, {buoi} vui vẻ nha!"


class BanPhim:
    """Nhận phím từ cửa sổ của robot và cả từ cửa sổ dòng lệnh, chữ hoa hay chữ thường đều được."""
    GIU = 0.6  # giữ phím thì Windows gửi liên tục; cách nhau dưới chừng này giây chỉ tính một lần

    def __init__(self, dong_lenh=None):
        if dong_lenh is None:
            try:
                import msvcrt as dong_lenh  # chỉ Windows có
            except ImportError:
                pass
        self.dong_lenh, self.lan_cuoi = dong_lenh, {}

    def doc(self, ma=-1, dang_go_chu=False):
        """ma: kết quả của cv2.waitKey. dang_go_chu: đang gõ tên thì để yên dòng lệnh cho input()."""
        phim = [chr(ma & 0xFF)] if ma != -1 else []
        while self.dong_lenh and not dang_go_chu and self.dong_lenh.kbhit():
            chu = self.dong_lenh.getwch()
            if chu in "\x00\xe0":  # phím mũi tên, F1...: bỏ luôn mã đi sau
                self.dong_lenh.getwch()
            else:
                phim.append(chu)
        ra, now = [], time.monotonic()
        for p in map(str.lower, phim):
            if p in ("n", "m", "b", "q"):
                if now - self.lan_cuoi.get(p, -1e9) > self.GIU:
                    ra.append(p)
                self.lan_cuoi[p] = now
        return ra


class Robot:
    def __init__(self, tai, mieng, nao, so, theo_doi, chup, nhac=None):
        self.tai, self.mieng, self.nao = tai, mieng, nao
        self.so, self.theo_doi, self.chup = so, theo_doi, chup
        self.nhac = nhac or Nhac()
        self.do_to_giong = 1.5  # lúc có nhạc, tiếng phải to hơn nhạc chừng này lần mới tính là có người nói
        self.su_kien = queue.Queue()
        self.dang_go_ten = False  # đã bấm n mà chưa làm xong
        self.cho_go_chu = False  # đang chờ gõ tên trong cửa sổ dòng lệnh
        self.trang_thai = NGU
        self.cam_xuc, self.nguoi_luc = "vui_ve", 0.0
        self.bieu_dien_tu = None  # lúc bắt đầu biểu diễn 20 mặt
        self.tui_mat, self.mat_ranh, self.doi_mat_luc = [], None, 0.0
        self.tat = threading.Event()
        self.da_bao = None

    def bao(self, chu):
        """In tình trạng nghe, chỉ khi có thay đổi để không in lặp mỗi 6 giây."""
        if chu != self.da_bao:
            print(chu)
            self.da_bao = chu

    def noi(self, cau, cam_xuc="vui_ve"):
        print(f"{config.TEN_ROBOT}: {cau}")
        self.da_bao = None
        self.cam_xuc = cam_xuc
        self.bieu_dien_tu = None
        self.trang_thai = NOI
        with self.nhac.nhuong_loi():
            self.mieng.noi(cau)
        self.nguoi_luc = time.monotonic() + config.GIU_CAM_XUC
        self.trang_thai = CHO

    def cam_xuc_dang_hien(self):
        """Nói xong vẫn giữ nét mặt thêm vài giây rồi mới trở lại bình thường."""
        if self.trang_thai == NOI or time.monotonic() < self.nguoi_luc:
            return self.cam_xuc
        return None

    def bieu_dien(self):
        """Lần lượt hiện đủ 20 mặt; robot nói câu mới thì dừng."""
        self.bieu_dien_tu = time.monotonic()

    def mat_bieu_dien(self):
        tu = self.bieu_dien_tu
        if tu is None:
            return None
        thu = int((time.monotonic() - tu) / MOI_MAT)
        if thu < len(BIEU_CAM):
            return list(BIEU_CAM)[thu]
        self.bieu_dien_tu = None
        return None

    def mat_khi_ranh(self):
        """Có người mà chưa ai nói gì: lâu lâu đổi một nét mặt, hết lượt mới lặp lại."""
        if self.nhac.dang_phat:
            return "ca_hat"
        now = time.monotonic()
        if (not config.DOI_MAT_KHI_RANH or self.trang_thai not in (CHO, NGHE)
                or self.cam_xuc_dang_hien()):
            self.mat_ranh, self.doi_mat_luc = None, now + config.DOI_MAT_KHI_RANH
        elif now >= self.doi_mat_luc:
            if self.mat_ranh:  # trở lại mặt đang nghe một lúc
                self.mat_ranh, self.doi_mat_luc = None, now + config.DOI_MAT_KHI_RANH
            else:
                self.tui_mat = self.tui_mat or random.sample(MAT_KHI_RANH, len(MAT_KHI_RANH))
                self.mat_ranh, self.doi_mat_luc = self.tui_mat.pop(), now + config.GIU_CAM_XUC
        return self.mat_ranh

    def nghe(self, ngat_khi_co_viec=False, cho=6.0):
        self.trang_thai = NGHE
        self.tai.mo()  # micro sẵn sàng rồi mới báo
        self.bao("Đang nghe...")
        dung = (lambda: self.tat.is_set() or
                (ngat_khi_co_viec and not self.su_kien.empty()))
        cau = self.tai.nghe(dung, cho=cho)
        self.trang_thai = CHO
        if cau:
            print("Nghe được:", cau)
        return cau

    def nghe_khi_co_nhac(self):
        """Micro cũng nghe thấy nhạc, nên chỉ để ý khi có tiếng to hẳn hơn nhạc, rồi ngưng nhạc để nghe cho rõ."""
        self.trang_thai = NGHE
        self.tai.mo()
        self.bao('Đang phát nhạc. Nói to "dừng nhạc", hoặc bấm phím m để dừng.')
        with ExitStack() as cuoi:  # nhạc chỉ phát lại sau khi đã làm xong điều người ta nói
            cau = nghe_luc_co_nhac(
                self.tai, self.do_to_giong, lambda: cuoi.enter_context(self.nhac.nhuong_loi()),
                lambda: self.tat.is_set() or not self.su_kien.empty() or not self.nhac.dang_phat)
            self.trang_thai = CHO
            if cau is None:
                return
            if cau:
                print("Nghe được:", cau)
            goi_ten = re.sub(rf"\b({config.TEN_ROBOT}|ơi|à|này|nè|robot)\b", "", cau, flags=re.IGNORECASE)
            if cau and not goi_ten.strip():  # chỉ gọi "Bông ơi"
                self.noi("Dạ, em nghe nè!")
                cau = self.nghe()
            elif not hieu_lenh(cau, True) and len(cau.split()) < 3:
                # Mấy chữ đầu hay bị nhạc lấn. Nhạc đang ngưng nên người ta chỉ cần nói lại một lần.
                cau = self.nghe(cho=2.5)
            if cau and (hieu_lenh(cau, True) or len(cau.split()) >= 3):
                self.do_to_giong = 1.5
                self.tra_loi_cau(cau)
            else:  # tiếng trống hay lời bài hát: lần sau khó tính hơn một chút
                self.do_to_giong = min(2.5, self.do_to_giong * 1.2)

    def lam_theo_lenh_nhac(self, lenh, ten):
        if lenh == "dung":
            dang = self.nhac.dang_phat
            self.nhac.dung()
            self.noi("Dạ, em tắt nhạc rồi ạ." if dang else "Dạ, em có đang phát nhạc đâu ạ.")
            return
        bai = self.nhac.tim(ten) if lenh == "phat" and ten else None
        if not self.nhac.danh_sach():
            print("Chưa có bài hát nào. Bỏ file .mp3, .ogg, .wav hoặc .flac vào", self.nhac.thu_muc)
            self.noi("Em phát nhạc được, mà thư mục nhạc đang trống. Mình bỏ vài bài hát vào giúp em nha.",
                     "ngai_ngung")
            return
        self.do_to_giong = 1.5
        with self.nhac.nhuong_loi():
            bai = self.nhac.bai_khac() if lenh == "bai_khac" else self.nhac.phat(bai)
            khong_thay = "Em không tìm thấy bài đó. " if ten and not self.nhac.tim(ten) else ""
            self.noi(f"{khong_thay}Em phát bài {bai.stem} nha!", "ca_hat")

    def phim_nhac(self):
        """Phím m: đang phát thì dừng, chưa phát thì phát."""
        if self.nhac.dang_phat:
            self.nhac.dung()
        elif not self.nhac.phat() and self.su_kien.empty():
            self.su_kien.put(("het_nhac", None))  # để robot nói ra, không thì tưởng phím hỏng

    def bam(self, phim):
        """Làm theo phím vừa bấm, và in ra ngay để biết là phím đã ăn."""
        if phim == "q":
            print("Đã nhận phím q: tắt robot.")
            self.tat.set()
        elif phim == "n":
            print("Đã nhận phím n: nhớ khuôn mặt. Robot đang nói hay nghĩ dở thì chờ em xong câu nha.")
            self.xin_go_ten()
        elif phim == "m":
            print("Đã nhận phím m:", "dừng nhạc." if self.nhac.dang_phat else "phát nhạc.")
            self.phim_nhac()
        elif phim == "b":
            print("Đã nhận phím b: xem đủ 20 biểu cảm.")
            self.bieu_dien()

    def lay_mau(self, cho=6.0):
        """Chờ camera nhìn rõ người đang đứng trước robot. Trả về các mẫu, hoặc None."""
        het = time.monotonic() + cho
        while not self.tat.is_set():
            mau = self.theo_doi.mau_nguoi_la()
            if mau or time.monotonic() >= het:
                return mau
            time.sleep(0.1)

    def nho_mat(self, ten=None, go_phim=False):
        """Người ta nhờ nhớ khuôn mặt, bằng lời hoặc bằng phím n."""
        quen = self.theo_doi.dang_co
        if quen:
            self.noi(f"Em nhớ khuôn mặt của {quen} rồi mà! Nếu sai tên thì mình nói quên mặt tôi, "
                     "rồi cho em làm quen lại nha.", "tu_hao")
            return
        mau = self.lay_mau()
        if not mau:
            self.noi("Em chưa nhìn rõ mặt mình. Mình lại gần, nhìn thẳng vào camera rồi thử lại nha.",
                     "chong_mat")
        elif go_phim:
            self.go_ten(mau)
        else:
            self.lam_quen(mau, ten, tu_nho=True)

    def xin_go_ten(self):
        """Phím n. Bấm nhiều lần, hoặc giữ phím, thì chỉ tính một lần cho tới khi làm xong."""
        if not self.dang_go_ten:
            self.dang_go_ten = True
            self.su_kien.put(("go_ten", None))

    def go_ten(self, cac_mau):
        self.noi("Mình gõ tên vào cửa sổ dòng lệnh rồi nhấn Enter giúp em nha.")
        self.cho_go_chu = True
        print(">>> Gõ tên rồi nhấn Enter (để trống là thôi):", flush=True)
        try:
            ten = input()
        except (EOFError, OSError):
            ten = ""
        finally:
            self.cho_go_chu = False
        ten = " ".join(unicodedata.normalize("NFC", ten).split())[:40]
        if ten:
            self.luu_mat(ten[0].upper() + ten[1:], cac_mau)
        else:
            self.noi("Dạ, vậy em chưa lưu gì hết nha.")

    def luu_mat(self, ten, cac_mau):
        try:
            ten = self.so.them(ten, cac_mau)
        except OSError as e:
            print("Không lưu được khuôn mặt:", e)
            self.noi("Em chưa ghi được khuôn mặt vào sổ. Nhờ mọi người xem lại ổ đĩa giúp em.", "so_hai")
            return
        self.theo_doi.da_lam_quen(ten)
        print(f"Đã lưu khuôn mặt của {ten} vào {self.so.duong_dan}")
        self.noi(f"Em nhớ rồi! Rất vui được gặp {ten}.", "phan_khich")

    def lam_quen(self, cac_mau, ten=None, tu_nho=False):
        if not ten:
            self.noi("Dạ, em nhớ liền! Mình tên là gì ạ?" if tu_nho else
                     f"Xin chào! Em là {config.TEN_ROBOT}. Em chưa biết mình. Cho em xin tên để em "
                     "nhớ mặt nha? Nếu không muốn thì cứ nói không.", "ngai_ngung")
            ten = self.hoi_ten()
            if not ten:
                return
        self.noi(f"Em lưu khuôn mặt của mình với tên {ten}, đúng không ạ?")
        dap = self.nghe()
        if not dap:
            self.noi(f"Em chưa nghe rõ. Tên {ten} có đúng không ạ?")
            dap = self.nghe()
        if not dap or re.search(r"không|sai|chưa|nhầm", dap, re.IGNORECASE):
            # "đúng không sai" hiếm gặp; thà hỏi lại sau còn hơn nhớ sai tên.
            self.noi("Vậy em chưa lưu nha. Khi nào muốn, mình nói nhớ mặt tôi, hoặc bấm phím n để gõ tên.")
            return
        self.luu_mat(ten, cac_mau)

    def hoi_ten(self):
        ten = None
        for lan in range(2):
            cau = self.nghe()
            if TU_CHOI.match(cau):
                self.noi("Dạ không sao, em không lưu gì hết. Mình vẫn nói chuyện được nha!")
                return None
            ten = tach_ten(cau)
            if ten:
                break
            if lan == 0:
                if CAU_HOI.search(cau):
                    self.noi(f"Em tên là {config.TEN_ROBOT} ạ. Còn mình tên là gì?", "nhay_mat")
                else:
                    self.noi("Em nghe chưa rõ, mình nói lại tên giúp em nha?", "chong_mat")
        if not ten:
            self.noi("Em chưa nghe ra tên nên chưa lưu gì. Mình bấm phím n để gõ tên cho em cũng được nha.")
        return ten

    def mot_luot(self):
        """Một vòng: xử lý người mới tới, nếu không thì nghe và trả lời."""
        try:
            loai, du_lieu = self.su_kien.get_nowait()
        except queue.Empty:
            pass
        else:
            if loai == "chao":
                self.noi(loi_chao(du_lieu, datetime.now().hour), "yeu_thuong")
            elif loai == "het_nhac":
                self.lam_theo_lenh_nhac("phat", "")
            elif loai == "go_ten":
                try:
                    self.nho_mat(go_phim=True)
                finally:
                    self.dang_go_ten = False
            elif not self.so.nhan_ra(du_lieu[-1]):  # có thể vừa được lưu trong lúc chờ
                self.lam_quen(du_lieu)
            return

        if not self.theo_doi.co_nguoi():
            self.trang_thai = NGU  # không có ai thì không nghe lén
            self.tai.dong()
            self.bao("Camera chưa thấy ai nên em tạm ngừng nghe.")
            time.sleep(0.2)
            return
        if self.nhac.dang_phat:
            self.nghe_khi_co_nhac()
            return
        cau = self.nghe(ngat_khi_co_viec=True)
        if cau:
            self.tra_loi_cau(cau)

    def tra_loi_cau(self, cau):
        lenh = hieu_lenh(cau, self.nhac.dang_phat)
        if lenh:
            self.lam_theo_lenh_nhac(*lenh)
            return
        ten = self.theo_doi.dang_co
        if QUEN_TOI.search(cau):
            if ten:
                self.so.quen(ten)
                self.theo_doi.da_quen()
                self.noi(f"Dạ, em đã xoá khuôn mặt của {ten} rồi.", "buon_ba")
            else:
                self.noi("Em chưa lưu khuôn mặt của mình đâu ạ.")
            return
        nho, ten_moi = muon_nho_mat(cau)
        if nho and not (ten and ten_moi):  # người quen nhắc lại tên thì cứ trò chuyện bình thường
            self.nho_mat(ten_moi)
            return
        if XEM_HET_MAT.search(cau):
            self.noi(f"Dạ, em làm đủ {len(BIEU_CAM)} khuôn mặt cho mình xem nha!", "phan_khich")
            self.bieu_dien()
            return
        self.trang_thai = NGHI
        from nao import can_nhin
        dap = self.nao.tra_loi(ten, cau, self.chup() if can_nhin(cau) else None)
        self.noi(dap, self.nao.cam_xuc)

    def vong_lap(self):
        while not self.tat.is_set():
            try:
                self.mot_luot()
            except Exception as e:  # một lượt hỏng không được làm robot chết
                print("Lỗi:", type(e).__name__, e)
                time.sleep(1)


def main():
    import cv2
    import numpy as np

    from am_thanh import Mieng, Tai
    from bieu_cam import Co, ManHinh
    from khuon_mat import BoTimMat, SoNguoiNha, TheoDoi
    from nao import Nao

    bo_tim = BoTimMat()
    so = SoNguoiNha()
    theo_doi = TheoDoi(so)
    cam = cv2.VideoCapture(config.CAMERA)
    cam.set(cv2.CAP_PROP_FRAME_WIDTH, 640)
    cam.set(cv2.CAP_PROP_FRAME_HEIGHT, 480)
    if not cam.isOpened():
        raise SystemExit("Không mở được camera. Thử đổi CAMERA trong config.py thành 1.")

    khung = {"anh": None}

    def chup():
        anh = khung["anh"]
        if anh is None:
            return None
        ok, jpg = cv2.imencode(".jpg", anh, [cv2.IMWRITE_JPEG_QUALITY, 85])
        return jpg.tobytes() if ok else None

    tai, man_hinh, co = Tai(), ManHinh(), Co()
    print("Đang đo tiếng ồn trong phòng, giữ yên lặng 1 giây...")
    tai.do_tieng_on()
    robot = Robot(tai, Mieng(), Nao(), so, theo_doi, chup)
    threading.Thread(target=robot.vong_lap, daemon=True).start()
    print("Sẵn sàng! Người nhà đã biết:", ", ".join(so.nguoi) or "chưa có ai")
    print("Số điều đã nhớ:", len(robot.nao.tri_nho.dieu))
    if config.CUA_SO:
        print("Bấm phím ở đây hoặc trong cửa sổ khuôn mặt đều được: n để gõ tên cho robot nhớ mặt, "
              "b để xem đủ 20 biểu cảm, m để phát hoặc dừng nhạc, q để tắt.")

    ban_phim = BanPhim()

    def nhan_phim(cho=1):
        ma = cv2.waitKey(cho) if config.CUA_SO else -1
        for phim in ban_phim.doc(ma, robot.cho_go_chu):
            robot.bam(phim)

    nhin, lan_tim, loi_cam = 0.0, 0.0, 0
    try:
        while not robot.tat.is_set():
            ok, anh = cam.read()
            if not ok:
                loi_cam += 1
                if loi_cam > 50:
                    raise SystemExit("Mất tín hiệu camera, kiểm tra lại dây USB.")
                time.sleep(0.05)
                nhan_phim()  # camera chập chờn thì phím vẫn phải ăn
                continue
            loi_cam = 0
            khung["anh"] = anh
            if time.monotonic() - lan_tim > 0.2:  # tìm mặt 5 lần mỗi giây là đủ
                lan_tim = time.monotonic()
                mat = bo_tim.mat_lon_nhat(anh)
                lech = None
                if mat:
                    x, _, rong, _ = mat[0]
                    lech = float((x + rong / 2) / anh.shape[1] * 2 - 1)
                    nhin = -lech  # robot đối diện người nên mắt nhìn ngược chiều ảnh
                co.theo(lech)
                viec = theo_doi.cap_nhat(mat[1] if mat else None)
                if viec:
                    robot.su_kien.put(viec)
            ranh = robot.mat_khi_ranh()
            hinh = man_hinh.hien(robot.trang_thai, nhin,
                                 robot.cam_xuc_dang_hien() or (None if man_hinh.pin_yeu else ranh),
                                 robot.mat_bieu_dien())
            if config.CUA_SO:
                cv2.imshow(config.TEN_ROBOT, np.asarray(hinh)[:, :, ::-1])  # RGB -> BGR
                cv2.imshow("Camera", anh)
            nhan_phim()
    except KeyboardInterrupt:
        pass
    finally:
        robot.tat.set()
        cam.release()
        if config.CUA_SO:
            cv2.destroyAllWindows()


if __name__ == "__main__":
    main()
