"""Phát nhạc từ thư mục nhac/, và nghe lệnh của người nói trong lúc nhạc đang phát."""
import random
import re
import threading
import time
import unicodedata
from collections import deque
from contextlib import contextmanager

import numpy as np

import config
from am_thanh import KHOI, do_to, tinh_nguong

DUOI = {".mp3", ".ogg", ".wav", ".flac"}
NANG_NHAT = 30 * 2**20  # cả bài được giải nén vào bộ nhớ, nên bỏ qua file quá dài

DUNG = re.compile(r"\b(?:dừng|tắt|ngừng|ngưng|thôi|im|stop|đừng\s+(?:phát|mở|bật|chơi|hát))\b", re.IGNORECASE)
NHAC = re.compile(r"\b(?:nhạc|bài\s+hát)\b", re.IGNORECASE)
BAI_KHAC = re.compile(r"\b(?:bài|bản)\s+(?:khác|tiếp|kế|sau|mới)\b|\b(?:chuyển|đổi|qua)\s+(?:bài|nhạc)\b", re.IGNORECASE)
PHAT = re.compile(
    r"\b(?:(?:phát|mở|bật|chơi)|(?:muốn|cho)\b.*\bnghe)\b.*?"
    r"\b(nhạc|bài(?!\s+(?:tập|học|toán|báo|văn|thơ|kiểm|giảng|viết)\b)(?:\s+hát)?)\b(.*)$", re.IGNORECASE)
CUOI_CAU = re.compile(
    r"\s+(?:đi|nha|nhé|nhá|ạ|nào|với|luôn|lên|giùm|giúp|em|bông|(?:được|có)?\s*không|cho\s+\S+(?:\s+nghe)?)$",
    re.IGNORECASE)


def hieu_lenh(cau, dang_phat):
    """Trả về ("dung", ""), ("bai_khac", ""), ("phat", tên bài hoặc "") hoặc None."""
    cau = re.sub(r"[.,!?]", " ", cau).strip()
    if DUNG.search(cau) and (NHAC.search(cau) or dang_phat and len(cau.split()) <= 6):
        return "dung", ""
    if dang_phat and BAI_KHAC.search(cau):
        return "bai_khac", ""
    co = PHAT.search(cau)
    if not co:
        return None
    ten, cu = " " + co[2].strip(), None
    while ten != cu:
        cu, ten = ten, CUOI_CAU.sub("", ten)
    return "phat", ten.strip()


def bo_dau(chu):
    chu = unicodedata.normalize("NFD", chu.lower().replace("đ", "d"))
    return re.findall(r"[a-z0-9]+", "".join(c for c in chu if not unicodedata.combining(c)))


class Nhac:
    """Bài hát chạy trên kênh riêng, nên giọng nói của robot không đụng tới."""

    def __init__(self, thu_muc=None):
        self.thu_muc = thu_muc or config.THU_MUC_NHAC
        self.dang_phat, self.kenh, self.luong = False, None, None
        self.cho_phat, self.hong, self.tam_ngung = [], set(), 0
        self.khoa = threading.RLock()

    def danh_sach(self):
        self.thu_muc.mkdir(exist_ok=True)
        return sorted(f for f in self.thu_muc.rglob("*")
                      if f.suffix.lower() in DUOI and f.is_file() and f not in self.hong)

    def tim(self, ten):
        """Bài có tên giống nhất; máy hay nghe sai vài chữ nên chỉ cần khớp 60%."""
        tu = set(bo_dau(ten))
        diem = [(len(tu & set(bo_dau(str(f.relative_to(self.thu_muc).with_suffix(""))))), f)
                for f in self.danh_sach()]
        cao = max((d for d, _ in diem), default=0)
        if not tu or cao / len(tu) < 0.6:
            return None
        return random.choice([f for d, f in diem if d == cao])

    def phat(self, bai=None):
        """Phát một bài rồi tới các bài khác, xáo trộn. Trả về bài đầu tiên, None nếu chưa có bài nào."""
        ds = self.danh_sach()
        if not ds:
            return None
        random.shuffle(ds)
        if bai:
            ds.remove(bai)
            ds.insert(0, bai)
        with self.khoa:
            if self.kenh:
                self.kenh.stop()
            self.cho_phat, self.dang_phat = ds, True
            if not self.luong:
                self.luong = threading.Thread(target=self._chay, daemon=True)
                self.luong.start()
        return ds[0]

    def bai_khac(self):
        return self.phat(self.cho_phat[0] if self.cho_phat else None)

    def dung(self):
        with self.khoa:
            self.dang_phat = False
            if self.kenh:
                self.kenh.stop()

    @contextmanager
    def nhuong_loi(self):
        """Tạm ngưng nhạc trong lúc robot nói hoặc nghe người ta nói."""
        with self.khoa:
            self.tam_ngung += 1
            if self.kenh:
                self.kenh.pause()
        try:
            yield
        finally:
            with self.khoa:
                self.tam_ngung -= 1
                if self.kenh and not self.tam_ngung:
                    self.kenh.unpause()

    def _chay(self):
        while True:
            try:
                self._mot_nhip()
            except Exception as e:  # ví dụ rút loa giữa chừng
                print("Lỗi phát nhạc:", type(e).__name__, e)
                self.dung()
            time.sleep(0.1)

    def _mot_nhip(self):
        with self.khoa:
            if not self.dang_phat or self.tam_ngung or (self.kenh and self.kenh.get_busy()):
                return
            self.cho_phat = self.cho_phat or random.sample(ds := self.danh_sach(), len(ds))
            if not self.cho_phat:
                self.dang_phat = False
                return
            lan = self.cho_phat
            bai = lan[0]
        tieng = self._mo(bai)  # mất khoảng một giây, không giữ khoá để lệnh dừng còn chen vào được
        with self.khoa:
            if self.cho_phat is not lan:  # vừa có lệnh phát bài khác
                return
            lan.pop(0)
            if tieng and self.dang_phat:
                print("Đang phát:", bai.stem)
                self.kenh.set_volume(config.AM_LUONG_NHAC)
                self.kenh.play(tieng)
                if self.tam_ngung:
                    self.kenh.pause()

    def _mo(self, bai):
        import pygame

        if not self.kenh:
            if not pygame.mixer.get_init():
                pygame.mixer.init()
            pygame.mixer.set_reserved(1)
            self.kenh = pygame.mixer.Channel(0)
        try:
            if bai.stat().st_size > NANG_NHAT:
                raise ValueError("file nặng quá 30 MB")
            return pygame.mixer.Sound(str(bai))
        except Exception as e:
            print(f"Bỏ qua {bai.name}: {e}")
            self.hong.add(bai)
            return None


def cat_cau_tren_nen_nhac(cac_khoi, nguong, he_so, khi_co_nguoi_noi, cho=6.0, im_lang=0.9, toi_da=8.0):
    """Như cat_cau_noi, nhưng chỉ tính là có người nói khi to hẳn hơn nhạc.

    Lúc đó gọi khi_co_nguoi_noi() để ngưng nhạc, rồi nghe nốt câu trong yên lặng.
    """
    truoc, nen = deque(maxlen=int(0.6 / KHOI)), deque(maxlen=int(2 / KHOI))
    gan_day = deque(maxlen=6)  # lấy trung bình 180 ms để một tiếng trống không bị tưởng là tiếng người
    cau, to_lien_tiep, im, dinh = None, 0, 0, 0.0
    for i, khoi in enumerate(cac_khoi):
        muc = do_to(khoi)
        if cau is None:
            truoc.append(khoi)
            gan_day.append(muc)
            tb = float(np.sqrt(np.mean(np.square(gan_day))))
            du = len(nen) * KHOI >= 0.5  # chưa biết nhạc to cỡ nào thì chưa kết luận
            to = du and tb > max(nguong, he_so * float(np.percentile(nen, 90)))
            to_lien_tiep = to_lien_tiep + 1 if to else 0
            if not to:
                nen.append(tb)
            if to_lien_tiep >= 4:
                khi_co_nguoi_noi()
                cau = list(truoc)
            elif i * KHOI > cho and not to_lien_tiep:
                return None
            continue
        cau.append(khoi)
        dinh = max(dinh, muc)
        im = 0 if muc > max(nguong, dinh * 0.06) else im + 1
        if im * KHOI >= im_lang or len(cau) * KHOI >= toi_da:
            break
    return None if cau is None else np.concatenate(cau)


def nghe_luc_co_nhac(tai, he_so, khi_co_nguoi_noi, dung=None):
    """Trả về None nếu không ai nói, "" nếu có tiếng to mà không ra chữ, còn lại là câu nghe được."""
    # Đo riêng trong lúc có nhạc, để hết nhạc robot không tưởng phòng đang ồn rồi nghe kém đi.
    muc_phong, tai.muc = tai.muc, deque(maxlen=tai.muc.maxlen)
    khoi = tai._khoi(dung)
    try:
        nguong = tinh_nguong(muc_phong) if muc_phong else config.DO_NHAY_MIC
        am = cat_cau_tren_nen_nhac(khoi, nguong, he_so, khi_co_nguoi_noi)
    finally:
        khoi.close()
        tai.muc = muc_phong
    if am is None:
        return None
    try:
        return tai.nhan_dang.recognize_google(
            tai.sr.AudioData(am.tobytes(), tai.tan_so, 2), language="vi-VN")
    except tai.sr.UnknownValueError:
        return ""
    except tai.sr.RequestError as e:
        print("Lỗi nhận dạng giọng nói:", e)
        return ""
