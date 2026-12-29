"""Tìm mặt, nhận ra người quen, và quyết định khi nào cần chào hoặc hỏi tên.

Chạy hoàn toàn trên máy. Chỉ lưu dãy 128 số đặc trưng, không lưu ảnh.
"""
import json
import os
import threading
import time

import cv2
import numpy as np

import config

MAU_TOI_DA = 10  # số mẫu mặt lưu cho mỗi người


def chuan_hoa(v):
    v = np.asarray(v, dtype=np.float32).flatten()
    return v / (np.linalg.norm(v) + 1e-9)


class SoNguoiNha:
    """Cuốn sổ ghi nhớ khuôn mặt, lưu trong một file JSON."""

    def __init__(self, duong_dan=config.FILE_KHUON_MAT):
        self.duong_dan = duong_dan
        self.khoa = threading.Lock()
        self.nguoi = {}
        if duong_dan.exists():
            du_lieu = json.loads(duong_dan.read_text(encoding="utf-8"))
            self.nguoi = {t: [chuan_hoa(v) for v in ds] for t, ds in du_lieu.items()}

    def _luu(self):
        tam = self.duong_dan.with_suffix(".tmp")
        du_lieu = {t: [v.tolist() for v in ds] for t, ds in self.nguoi.items()}
        tam.write_text(json.dumps(du_lieu, ensure_ascii=False), encoding="utf-8")
        os.replace(tam, self.duong_dan)  # mất điện giữa chừng cũng không hỏng sổ

    def nhan_ra(self, dac_trung):
        """Trả về tên người giống nhất, hoặc None nếu là người lạ."""
        v = chuan_hoa(dac_trung)
        with self.khoa:
            diem = {t: max(float(v @ m) for m in ds) for t, ds in self.nguoi.items()}
        if not diem:
            return None
        ten = max(diem, key=diem.get)
        return ten if diem[ten] >= config.NGUONG_GIONG else None

    def them(self, ten, cac_mau):
        with self.khoa:
            # Trùng tên thì giữ lại, thêm số để không trộn hai người vào một.
            goc, i = ten, 2
            while ten in self.nguoi:
                ten, i = f"{goc} {i}", i + 1
            self.nguoi[ten] = [chuan_hoa(v) for v in cac_mau][-MAU_TOI_DA:]
            try:
                self._luu()
            except OSError:  # chưa ghi được ra file thì đừng coi như đã nhớ
                del self.nguoi[ten]
                raise
        return ten

    def quen(self, ten):
        with self.khoa:
            if self.nguoi.pop(ten, None) is not None:
                self._luu()


class BoTimMat:
    def __init__(self):
        thu_muc = config.THU_MUC / "models"
        yunet = thu_muc / "face_detection_yunet_2023mar.onnx"
        sface = thu_muc / "face_recognition_sface_2021dec.onnx"
        if not (yunet.exists() and sface.exists()):
            raise SystemExit("Chưa có model nhận mặt. Hãy chạy: python tai_model.py")
        self.tim = cv2.FaceDetectorYN.create(str(yunet), "", (320, 320), 0.85)
        self.nhan = cv2.FaceRecognizerSF.create(str(sface), "")

    def mat_lon_nhat(self, anh):
        """Trả về (khung [x, y, rộng, cao], đặc trưng) của mặt gần nhất, hoặc None."""
        cao, rong = anh.shape[:2]
        self.tim.setInputSize((rong, cao))
        _, ds = self.tim.detect(anh)
        if ds is None:
            return None
        mat = max(ds, key=lambda m: m[2] * m[3])
        if mat[2] < config.MAT_NHO_NHAT:
            return None
        dac_trung = self.nhan.feature(self.nhan.alignCrop(anh, mat)).copy()
        return mat[:4], dac_trung


class TheoDoi:
    """Gom kết quả nhiều khung hình rồi mới kết luận, để một khung mờ không gây nhầm."""

    def __init__(self, so, dong_ho=time.monotonic):
        self.so = so
        self.dong_ho = dong_ho
        self.lan_cuoi_thay = {}   # tên -> thời điểm
        self.hoan_hoi_den = 0.0   # không hỏi tên người lạ trước thời điểm này
        self.dang_co = None       # tên người đang đứng trước robot
        self.thay_mat_luc = -1e9
        self._ung_vien, self._dem, self._mau = None, 0, []

    def co_nguoi(self, trong_giay=15):
        return self.dong_ho() - self.thay_mat_luc < trong_giay

    def cap_nhat(self, dac_trung):
        """Trả về ("chao", tên), ("la", các mẫu) hoặc None."""
        now = self.dong_ho()
        if dac_trung is None:
            self._dem, self._mau = 0, []
            if now - self.thay_mat_luc > 3:
                self.dang_co = None
            return None

        self.thay_mat_luc = now
        ten = self.so.nhan_ra(dac_trung)
        v = chuan_hoa(dac_trung)
        # Người lạ thứ hai chen vào giữa chừng thì phải đếm lại từ đầu.
        doi_nguoi = ten != self._ung_vien or (
            ten is None and self._mau and float(v @ self._mau[-1]) < config.NGUONG_GIONG
        )
        if doi_nguoi:
            self._ung_vien, self._dem, self._mau = ten, 0, []
        self._dem += 1
        self._mau = (self._mau + [v])[-MAU_TOI_DA:]
        if self._dem < config.SO_KHUNG_XAC_NHAN:
            return None

        self.dang_co = ten
        if ten is None:
            if self._dem < 2 * config.SO_KHUNG_XAC_NHAN or now < self.hoan_hoi_den:
                return None
            # Người quen quay nghiêng mặt dễ bị tưởng là người lạ.
            if now - max(self.lan_cuoi_thay.values(), default=-1e9) < config.VUA_THAY_NGUOI_QUEN:
                return None
            self.hoan_hoi_den = now + config.HOI_LAI_SAU
            return "la", list(self._mau)

        truoc = self.lan_cuoi_thay.get(ten)
        self.lan_cuoi_thay[ten] = now
        if truoc is None or now - truoc > config.CHAO_LAI_SAU:
            return "chao", ten
        return None

    def mau_nguoi_la(self):
        """Các mẫu của người lạ đang đứng trước camera, hoặc None nếu chưa nhìn đủ rõ."""
        mau = list(self._mau)
        return mau if self._ung_vien is None and len(mau) >= config.SO_KHUNG_XAC_NHAN else None

    def da_lam_quen(self, ten):
        """Vừa hỏi tên xong thì coi như đã chào, và sẵn sàng gặp người lạ tiếp theo."""
        self.lan_cuoi_thay[ten] = self.dong_ho()
        self.dang_co = ten
        self.hoan_hoi_den = 0.0

    def da_quen(self):
        """Sau khi xoá một người: đừng hỏi tên lại ngay."""
        self.dang_co = None
        self.hoan_hoi_den = self.dong_ho() + config.HOI_LAI_SAU
