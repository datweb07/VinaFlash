"""Kiểm tra phần logic, không cần camera, micro hay mạng. Chạy: python -m unittest"""
import io
import json
import sys
import tempfile
import types
import unicodedata
import unittest
import unittest.mock
import urllib.error
import wave
from pathlib import Path

import numpy as np

try:
    import anthropic  # noqa: F401
except ImportError:  # cho phép kiểm tra khi chưa cài thư viện
    gia = types.ModuleType("anthropic")
    for t in ("AuthenticationError", "RateLimitError", "APIConnectionError", "APIStatusError"):
        setattr(gia, t, type(t, (Exception,), {}))
    sys.modules["anthropic"] = gia

import config
import am_thanh
import gemini
from am_thanh import KHOI, GiongMay, Mieng, cat_cau_noi, chia_doan, tinh_nguong
from bieu_cam import BIEU_CAM, CHO, NGHE, NGHI, NGU, NOI, VE, chon_bieu_cam, ve_cua_so, ve_mat
from khuon_mat import SoNguoiNha, TheoDoi
from nao import Nao, can_nhin, mat_dau
from tri_nho import TriNho
import phat_nhac
import robot
from robot import MAT_KHI_RANH, QUEN_TOI, XEM_HET_MAT, Robot, loi_chao, muon_nho_mat, tach_ten

rng = np.random.default_rng(0)


def nguoi_moi():
    return rng.normal(size=128)


def nhieu(v):
    return v + rng.normal(scale=0.3, size=128)


class Gia:
    """Tai, miệng và bộ não giả."""

    def __init__(self, cau):
        self.cau, self.da_noi, self.hoi = list(cau), [], []
        self.cam_xuc = "tu_hao"

    def mo(self):
        pass

    def dong(self):
        pass

    def nghe(self, dung=None, cho=6.0):
        return self.cau.pop(0) if self.cau else ""

    def noi(self, cau):
        self.da_noi.append(cau)

    def tra_loi(self, ten, cau, jpeg):
        self.hoi.append((ten, cau, jpeg))
        return "ok"


class KiemTra(unittest.TestCase):
    def setUp(self):
        tam = tempfile.TemporaryDirectory()
        self.addCleanup(tam.cleanup)
        self.file = Path(tam.name) / "so.json"
        self.file_nho = Path(tam.name) / "nho.json"
        self.so = SoNguoiNha(self.file)
        self.gio = 1000.0
        cu = config.MODEL
        self.addCleanup(setattr, config, "MODEL", cu)
        config.MODEL = "claude-opus-5-6"
        self.td = TheoDoi(self.so, lambda: self.gio)

    def dung_truoc_cam(self, v, so_lan=12):
        kq = []
        for _ in range(so_lan):
            self.gio += 0.2
            r = self.td.cap_nhat(None if v is None else nhieu(v))
            if r:
                kq.append(r)
        return kq

    def robot(self, *cau):
        g = Gia(cau)
        return Robot(g, g, g, self.so, self.td, lambda: b"jpg"), g

    def test_tu_dong_them_roi_chao(self):
        nam = nguoi_moi()
        kq = self.dung_truoc_cam(nam)
        self.assertEqual([k[0] for k in kq], ["la"])
        r, g = self.robot("dạ mình tên là Nam ạ", "đúng rồi")
        r.lam_quen(kq[0][1])
        self.assertEqual(list(self.so.nguoi), ["Nam"])
        self.assertEqual(self.dung_truoc_cam(nam), [])      # vừa làm quen, chưa chào lại
        self.gio += config.CHAO_LAI_SAU + 1
        self.assertEqual(self.dung_truoc_cam(nam), [("chao", "Nam")])
        self.assertIsNone(self.so.nhan_ra(nguoi_moi()))     # người khác vẫn là người lạ
        self.assertEqual(SoNguoiNha(self.file).nhan_ra(nhieu(nam)), "Nam")  # tắt mở lại

    def test_tu_choi_thi_khong_luu(self):
        for cau in (["không"], ["thôi khỏi"], ["Nam", "không phải"], ["Nam", ""], ["", ""]):
            r, _ = self.robot(*cau)
            r.lam_quen([nguoi_moi()])
        self.assertEqual(self.so.nguoi, {})

    def test_nguoi_la_khong_bi_hoi_lien_tuc(self):
        la = nguoi_moi()
        self.assertEqual(len(self.dung_truoc_cam(la, 100)), 1)

    def test_hai_nguoi_la_khong_tron_mau(self):
        a, b = nguoi_moi(), nguoi_moi()
        self.dung_truoc_cam(a, 6)
        (loai, mau), = self.dung_truoc_cam(b, 12)
        self.assertTrue(all(float(m @ (b / np.linalg.norm(b))) > 0.8 for m in mau))

    def test_nguoi_la_thu_hai_duoc_hoi_sau_nguoi_dau(self):
        a, b = nguoi_moi(), nguoi_moi()
        (_, mau), = self.dung_truoc_cam(a)
        r, _ = self.robot("Lan", "ừ")
        r.lam_quen(mau)
        self.assertEqual(self.dung_truoc_cam(b), [])  # vừa thấy Lan: chờ đã
        self.gio += config.VUA_THAY_NGUOI_QUEN
        self.assertEqual([k[0] for k in self.dung_truoc_cam(b)], ["la"])

    def test_nho_nho_mat_bang_loi(self):
        for cau, dung in {
            "Nhớ khuôn mặt của tôi": (True, None), "Nhớ khuôn mặt và tên tôi nha": (True, None),
            "Nhớ khuôn mặt chưa": (True, None), "nhớ mặt tôi đi, tôi tên Khiêm": (True, "Khiêm"),
            "nhớ mặt mình tên là Lan nha": (True, "Lan"), "Tôi tên Khiêm": (True, "Khiêm"),
            "Tôi tên gì": (False, None), "đừng nhớ mặt tôi": (False, None),
            "nhớ mặt trăng không": (False, None), "nhớ mặt con mèo nha": (False, None),
            "bạn tôi tên Lan": (False, None), "quên mặt tôi đi": (False, None),
        }.items():
            self.assertEqual(muon_nho_mat(cau), dung, cau)
        # Đúng chuyện đã xảy ra: lần hỏi tên đầu bị lỡ, sau đó người ta tự nhờ nhớ mặt.
        for cac_cau in (["Nhớ khuôn mặt của tôi", "Tôi tên Khiêm", "", "đúng rồi"], ["Tôi tên Khiêm", "ừ"]):
            self.so.nguoi.clear()
            self.file.unlink(missing_ok=True)
            self.td = TheoDoi(self.so, lambda: self.gio)
            khiem = nguoi_moi()
            self.dung_truoc_cam(khiem)
            r, g = self.robot(*cac_cau)
            r.mot_luot()
            self.assertEqual(g.hoi, [])  # không giao cho bộ não hứa suông
            self.assertEqual(SoNguoiNha(self.file).nhan_ra(nhieu(khiem)), "Khiêm")
            r.su_kien.put(("la", [khiem]))  # lời hỏi tên còn sót lại thì bỏ qua
            r.mot_luot()
            self.assertEqual(list(self.so.nguoi), ["Khiêm"])

    def test_nho_mat_bang_ban_phim(self):
        khiem = nguoi_moi()
        self.dung_truoc_cam(khiem)
        r, g = self.robot()
        for go, co in (("  ", []), ("khie\u0302m", ["Khiêm"]), ("Lan", ["Khiêm"])):
            def go_phim():  # lỡ bấm n thêm trong lúc đang gõ tên
                r.xin_go_ten()
                return go

            for _ in range(5):
                r.xin_go_ten()
            with unittest.mock.patch("builtins.input", go_phim):
                r.mot_luot()
            self.assertTrue(r.su_kien.empty())  # bấm nhiều lần vẫn chỉ làm một lần
            self.assertEqual(list(self.so.nguoi), co)

    def test_ban_phim(self):
        cho = []
        dong_lenh = types.SimpleNamespace(kbhit=lambda: bool(cho), getwch=lambda: cho.pop(0))
        b = robot.BanPhim(dong_lenh)
        self.assertEqual(b.doc(-1), [])
        self.assertEqual(b.doc(ord("N")), ["n"])  # Caps Lock
        self.assertEqual(b.doc(ord("n")), [])  # giữ phím chỉ tính một lần
        cho[:] = ["\xe0", "M", "B", "x", "q"]  # mũi tên phải có mã "M", không phải phím m
        self.assertEqual(b.doc(-1), ["b", "q"])
        cho[:] = ["m"]
        self.assertEqual(b.doc(-1, dang_go_chu=True), [])
        self.assertEqual(cho, ["m"])  # chữ trong tên phải còn nguyên cho input()

        self.dung_truoc_cam(nguoi_moi(), 6)
        r, g = self.robot()
        r.nhac = robot.Nhac(self.file.parent / "nhac_trong")
        r.bam("m")
        r.mot_luot()
        self.assertIn("thư mục nhạc đang trống", g.da_noi[-1])
        r.bam("b")
        self.assertIsNotNone(r.mat_bieu_dien())
        r.bam("n")
        self.assertEqual(r.su_kien.get_nowait()[0], "go_ten")
        r.bam("q")
        self.assertTrue(r.tat.is_set())

    def test_nho_mat_khong_thay_ro_hoac_khong_ghi_duoc(self):
        r, g = self.robot()
        self.assertIsNone(r.lay_mau(cho=0))
        self.dung_truoc_cam(nguoi_moi())
        self.so.duong_dan = self.file.parent / "khong_co" / "so.json"
        r.luu_mat("Nam", r.lay_mau())
        self.assertEqual(self.so.nguoi, {})
        self.assertIn("chưa ghi được", g.da_noi[-1])

    def test_trung_ten(self):
        self.so.them("Nam", [nguoi_moi()])
        self.assertEqual(self.so.them("Nam", [nguoi_moi()]), "Nam 2")

    def test_quen_mat(self):
        nam = nguoi_moi()
        self.so.them("Nam", [nam])
        self.dung_truoc_cam(nam)
        r, _ = self.robot("quên mặt tôi đi")
        r.mot_luot()
        self.assertEqual(self.so.nguoi, {})
        self.assertEqual(self.dung_truoc_cam(nam), [])
        self.assertTrue(QUEN_TOI.search("xóa khuôn mặt mình"))
        for cau in ("tôi quên chìa khoá rồi", "đừng quên em", "quên mẹ đi"):
            self.assertFalse(QUEN_TOI.search(cau))

    def test_gui_anh_khi_hoi_do_vat(self):
        self.dung_truoc_cam(nguoi_moi(), 6)
        r, g = self.robot("cái gì đây", "kể chuyện cười đi")
        r.mot_luot()
        r.mot_luot()
        self.assertEqual([h[2] for h in g.hoi], [b"jpg", None])
        self.assertTrue(can_nhin("Nhìn xem đây là quả gì"))

    def test_khong_co_ai_thi_khong_nghe(self):
        r, g = self.robot("bí mật")
        r.mot_luot()
        self.assertEqual(g.cau, ["bí mật"])
        self.assertEqual(r.trang_thai, NGU)

    def test_hieu_lenh_nhac(self):
        for cau, ra in {
            "phát nhạc được không": ("phat", ""), "Bông ơi mở nhạc đi": ("phat", ""), "bật nhạc lên nha": ("phat", ""),
            "cho em nghe nhạc với": ("phat", ""), "mở bài hát Lạc Trôi cho mẹ nghe đi": ("phat", "Lạc Trôi"),
            "mở bài tập ra": None, "em có thích nhạc không": None, "đừng mở nhạc nữa": ("dung", ""),
            "tắt nhạc đi": ("dung", ""), "dừng lại": None, "bài khác đi": None,
        }.items():
            self.assertEqual(phat_nhac.hieu_lenh(cau, False), ra, cau)
        self.assertEqual(phat_nhac.hieu_lenh("dừng lại", True), ("dung", ""))
        self.assertEqual(phat_nhac.hieu_lenh("bài khác đi", True), ("bai_khac", ""))

    def test_phat_roi_dung_nhac(self):
        thu_muc = self.file.parent / "nhac"
        nhac = phat_nhac.Nhac(thu_muc)
        nhac.luong = object()  # không mở loa khi kiểm tra
        self.dung_truoc_cam(nguoi_moi(), 6)
        r, g = self.robot("phát nhạc", "mở bài lạc trôi", "mở bài con mèo")
        r.nhac = nhac
        r.mot_luot()
        self.assertIn("trống", g.da_noi[-1])
        self.assertFalse(nhac.dang_phat)
        for ten in ("Lạc Trôi - Sơn Tùng.mp3", "Bống Bống Bang Bang.mp3", "anh.jpg"):
            (thu_muc / ten).write_bytes(b"x")
        r.mot_luot()
        self.assertTrue(nhac.dang_phat)
        self.assertEqual(nhac.cho_phat[0].stem, "Lạc Trôi - Sơn Tùng")
        self.assertEqual(len(nhac.cho_phat), 2)
        nhac.dung()
        r.mot_luot()
        self.assertIn("không tìm thấy", g.da_noi[-1])
        for nghe_ra, con_phat in ((None, True), ("", True), ("la la", True), ("dừng nhạc", False)):
            nhac.dang_phat = True
            def nghe(tai, he_so, ngung, dung):
                if nghe_ra is not None:
                    ngung()
                    self.assertEqual(nhac.tam_ngung, 1)
                return nghe_ra

            with unittest.mock.patch.object(robot, "nghe_luc_co_nhac", nghe):
                r.mot_luot()
            self.assertEqual((nhac.dang_phat, nhac.tam_ngung), (con_phat, 0), nghe_ra)
        self.assertEqual(g.hoi, [])

    def test_nghe_tren_nen_nhac(self):
        n = int(16000 * KHOI)
        nhac = [np.full(n, 1000 + 300 * (i % 3), np.int16) for i in range(100)]
        noi, im = [np.full(n, 4000, np.int16)] * 30, [np.zeros(n, np.int16)] * 60
        ngung = []
        cat = lambda k: phat_nhac.cat_cau_tren_nen_nhac(iter(k), 300, 1.5, lambda: ngung.append(1), cho=2.5)
        self.assertIsNone(cat(nhac))
        self.assertIsNone(cat(nhac[:40] + noi[:1] + nhac[:60]))  # một tiếng trống
        self.assertEqual(ngung, [])
        self.assertGreaterEqual((cat(nhac[:40] + noi + im) == 4000).sum(), 30 * n)  # không mất chữ đầu
        self.assertEqual(ngung, [1])

    def test_tach_ten(self):
        for cau, ten in {
            "Nam": "Nam", "tôi là Nam": "Nam", "em tên là lan anh ạ": "Lan Anh",
            "bà ngoại": "Bà ngoại", "mẹ": "Mẹ", "bố tên Hùng": "Hùng",
            "gà Mình tên là Nam": "Nam", "tên em là Lan": "Lan", "tên của mình là Hà": "Hà",
            "cứ gọi là chú Ba nha": "Chú Ba", "không": None, "": None, "Mày tên gì": None, "bạn là ai": None,
            "hôm nay trời đẹp quá đi thôi": None,
        }.items():
            got = tach_ten(cau)
            self.assertEqual(got and got.lower(), ten and ten.lower(), cau)

    def test_loi_chao(self):
        for gio, buoi in {5: "sáng", 11: "trưa", 15: "chiều", 20: "tối", 1: "tối"}.items():
            self.assertIn("buổi " + buoi, loi_chao("Nam", gio))

    def test_noi_luc_khoi_dong_khong_lam_diec(self):
        self.assertEqual(tinh_nguong([30] * 33), config.DO_NHAY_MIC)  # phòng yên
        self.assertEqual(tinh_nguong([200] * 33), 600)  # phòng hơi ồn
        self.assertEqual(tinh_nguong([30] * 10 + [4000] * 23), config.DO_NHAY_MIC)  # nói xen lẫn im lặng
        self.assertEqual(tinh_nguong([4000] * 33), 1500)  # nói suốt lúc đo

    def test_micro_mo_mot_lan_va_khong_giu_tieng_khi_khong_nghe(self):
        lan_mo = []

        class Luong:
            def __init__(self, callback, **_):
                lan_mo.append(self)
                self.goi, self.da_dong = callback, False

            def start(self):
                pass

            def close(self):
                self.da_dong = True

        class Sd:
            InputStream = Luong

        t = am_thanh.Tai.__new__(am_thanh.Tai)
        t.muc = []
        t.KHOI_DONG, t.sd, t.tan_so, t.luong, t.dang_thu = 0, Sd, 16000, None, False
        t.mo()
        gui = lambda so: lan_mo[-1].goi(np.full((480, 1), so, np.int16), 480, None, None)
        for so in (1, 2):
            gui(99)  # tiếng lúc không nghe thì phải bị bỏ
            k = t._khoi(lambda: False)
            t_doc = []
            that_get = am_thanh.queue.Queue.get

            def get(hang, *a, **kw):
                gui(so)
                return that_get(hang, *a, **kw)

            am_thanh.queue.Queue.get = get
            try:
                t_doc.append(int(next(k)[0]))
            finally:
                am_thanh.queue.Queue.get = that_get
            k.close()
            self.assertEqual(t_doc, [so])
        self.assertEqual(len(lan_mo), 1)
        t.dong()
        self.assertTrue(lan_mo[0].da_dong)
        t.mo()
        self.assertEqual(len(lan_mo), 2)

    def test_cat_cau_noi(self):
        n = int(16000 * KHOI)
        im, to = np.zeros(n, np.int16), np.full(n, 3000, np.int16)
        cau = cat_cau_noi(iter([im] * 30 + [to] * 40 + [im] * 200), 500)
        self.assertAlmostEqual(len(cau) / 16000, 0.4 + 40 * KHOI + 0.9, delta=0.2)
        nho = np.full(n, 150, np.int16)
        self.assertIsNotNone(cat_cau_noi(iter([im] * 30 + [nho] * 40 + [im] * 200), config.DO_NHAY_MIC))
        # nói to xong, còn tiếng ồn nhỏ trên ngưỡng: vẫn phải biết là hết câu
        cau = cat_cau_noi(iter([im] * 30 + [to] * 40 + [nho] * 400), config.DO_NHAY_MIC)
        self.assertLess(len(cau) / 16000, 3)
        self.assertIsNone(cat_cau_noi(iter([im] * 1000), 500))
        self.assertIsNone(cat_cau_noi(iter([im, to, im] * 300), 500))  # tiếng lách cách

    def test_giong_du_phong(self):
        goi = []

        def hong(cau):
            goi.append("edge")
            raise OSError

        cu = am_thanh.giong_edge, am_thanh.giong_google
        self.addCleanup(lambda: (setattr(am_thanh, "giong_edge", cu[0]),
                                 setattr(am_thanh, "giong_google", cu[1])))
        am_thanh.giong_edge, am_thanh.giong_google = hong, lambda c: b"google"
        m = Mieng.__new__(Mieng)
        m.edge_lai_luc, m.giong_may = 0.0, None
        self.assertEqual([m.tao_tieng("a"), m.tao_tieng("b")], [(b"google", "mp3")] * 2)
        self.assertEqual(goi, ["edge"])  # hỏng một lần thì lần sau không chờ Edge nữa
        dai = "xin chào " * 60
        self.assertTrue(all(len(d) <= 180 for d in chia_doan(dai)))
        self.assertEqual(" ".join(chia_doan(dai)), dai.strip())

    def test_giong_may_truoc_giong_mang(self):
        cu = am_thanh.giong_edge
        self.addCleanup(lambda: setattr(am_thanh, "giong_edge", cu))
        am_thanh.giong_edge = lambda c: b"edge"
        m = Mieng.__new__(Mieng)
        m.edge_lai_luc = 0.0
        m.giong_may = types.SimpleNamespace(doc=lambda c: b"may")
        self.assertEqual(m.tao_tieng("a"), (b"may", "wav"))

        def hong(cau):
            raise RuntimeError

        m.giong_may = types.SimpleNamespace(doc=hong)
        self.assertEqual(m.tao_tieng("a"), (b"edge", "mp3"))

    @unittest.skipUnless((config.THU_MUC / "models" / config.FILE_GIONG).exists(), "chưa tải giọng")
    def test_giong_may_that(self):
        with wave.open(io.BytesIO(GiongMay().doc("Xin chào, em là Bông!"))) as w:
            self.assertTrue(0.7 < w.getnframes() / w.getframerate() < 5)
            am = np.frombuffer(w.readframes(w.getnframes()), np.int16)
        self.assertGreater(int(np.abs(am).max()), 3000)
        self.assertFalse(am[-5000:].any())  # cuối câu có khoảng lặng

    def nao(self, *dap, ly_do="end_turn"):
        """Nao với Claude giả: mỗi phần tử là (nói, ghi nhớ, quên); hết thì lặp lại cái cuối."""
        dap, yeu_cau = list(dap), []

        def create(**kw):
            yeu_cau.append(kw)
            noi, nho, quen = dap.pop(0) if len(dap) > 1 else dap[0]
            return types.SimpleNamespace(stop_reason=ly_do, content=[
                types.SimpleNamespace(type="thinking"),
                types.SimpleNamespace(type="text", text=json.dumps(
                    {"noi": noi, "ghi_nho": nho, "quen": quen}))])

        client = types.SimpleNamespace(beta=types.SimpleNamespace(
            messages=types.SimpleNamespace(create=create)))
        return Nao(client, TriNho(self.file_nho)), yeu_cau

    def test_day_la_nho_sau_khi_tat_mo(self):
        nao, _ = self.nao(("Em nhớ rồi!", ["Bình hoa xanh là của bà."], []))
        nao.tra_loi("Nam", "đây là bình của bà", b"x")
        nao, yeu_cau = self.nao(("Của bà ạ.", [], []))  # tắt mở lại
        nao.tra_loi("Lan", "bình này của ai")
        gui = yeu_cau[0]
        self.assertIn("1. Bình hoa xanh là của bà. (Nam dạy", gui["system"][1]["text"])
        self.assertIn("đây là bình của bà", gui["messages"][0]["content"])
        self.assertEqual(gui["messages"][1]["content"], "Em nhớ rồi!")

    def test_quen_va_sua(self):
        nao, _ = self.nao(("Dạ", ["Chìa khoá ở tủ.", "Mèo tên Mun."], []),
                          ("Dạ", ["Chìa khoá ở bàn."], [1]),
                          ("Dạ", [], [2, 99]), ("Dạ", ["Mới."], []))
        nho = nao.tri_nho
        nao.tra_loi("Nam", "a")
        nao.tra_loi("Nam", "b")
        self.assertEqual([(x["so"], x["noi_dung"]) for x in nho.dieu],
                         [(2, "Mèo tên Mun."), (3, "Chìa khoá ở bàn.")])
        self.assertEqual(len(nho.lich_su), 4)  # sửa thì vẫn nhớ cuộc trò chuyện
        nao.tra_loi("Nam", "quên con mèo đi")
        self.assertEqual(nho.lich_su, [])
        self.assertNotIn("Mun", self.file_nho.read_text(encoding="utf-8"))
        nao.tra_loi("Nam", "c")
        self.assertEqual(TriNho(self.file_nho).dieu[-1]["so"], 4)  # không dùng lại số cũ

    def test_tri_nho_day_hoac_khong_luu_duoc(self):
        nho = TriNho(self.file_nho)
        cu = config.SO_DIEU_NHO
        self.addCleanup(setattr, config, "SO_DIEU_NHO", cu)
        config.SO_DIEU_NHO = 2
        self.assertEqual(nho.cap_nhat(["a", "A", "b", "c"], [], None, "h", "d"), 1)
        nao, _ = self.nao(("Em nhớ rồi", ["d"], []))
        self.assertIn("đầy", nao.tra_loi("Nam", "x"))
        config.SO_DIEU_NHO = 100
        nao.tri_nho.duong_dan = self.file_nho.parent / "khong_co" / "x.json"
        self.assertIn("chưa ghi được", nao.tra_loi("Nam", "x"))

    def test_file_tri_nho_hong(self):
        for hong in ("{hỏng", "[]", '{"dieu": [{}], "lich_su": [], "so_ke": 1}'):
            self.file_nho.write_text(hong, encoding="utf-8")
            self.assertEqual(TriNho(self.file_nho).dieu, [])
            self.assertFalse(self.file_nho.exists())
        self.assertTrue(list(self.file_nho.parent.glob("*.hong-*")))

    def test_tra_loi_do_dang_thi_khong_nho(self):
        for ly_do in ("max_tokens", "schema_enforcement_failed", "refusal"):
            nao, _ = self.nao(("Dạ", ["sai"], []), ly_do=ly_do)
            nao.tra_loi("Nam", "x")
            self.assertEqual((nao.tri_nho.dieu, nao.tri_nho.lich_su), ([], []))

    def test_nao_chi_nho_chu(self):
        nao, yeu_cau = self.nao(("Quả táo ạ.", [], []))
        self.assertEqual(nao.tra_loi("Nam", "quả gì đây", b"x"), "Quả táo ạ.")
        for _ in range(30):
            nao.tra_loi(None, "chào em")
        self.assertEqual(yeu_cau[0]["messages"][0]["content"][0]["type"], "image")
        self.assertTrue(all(isinstance(m["content"], str) for m in yeu_cau[1]["messages"][:-1]))
        self.assertEqual(len(nao.tri_nho.lich_su), config.SO_TIN_NHO)
        self.assertEqual(nao.tri_nho.lich_su[0]["role"], "user")

    def test_ve_mat(self):
        self.assertEqual(len(BIEU_CAM), 20)
        for noi in (False, True):
            for ve, co in ((ve_mat, (128, 64)), (ve_cua_so, (640, 480))):
                hinh = [ve(ma, 1.0, nhin, noi) for ma in VE for nhin in (-1, 0, 1)]
                self.assertEqual({h.size for h in hinh}, {co})
                self.assertEqual(len({h.tobytes() for h in hinh}), len(hinh))  # không mặt nào trùng nhau

    def test_chon_bieu_cam(self):
        for vao, ra in {(NGU,): "dang_ngu", (NGHI, "khoc"): "suy_nghi", (NOI, "khoc"): "khoc",
                        (NOI,): "vui_ve", (NGHE, "khoc"): "khoc", (NGHE,): NGHE, (CHO,): CHO,
                        (NGU, "khoc"): "dang_ngu", (NGU, None, True): "sap_het_pin",
                        (NOI, "khoc", True): "khoc"}.items():
            self.assertEqual(chon_bieu_cam(*vao), ra, vao)

    def test_cam_xuc_di_theo_cau_noi(self):
        self.dung_truoc_cam(nguoi_moi(), 6)
        r, g = self.robot("kể chuyện đi")
        thay = []
        g.noi = lambda cau: thay.append(chon_bieu_cam(r.trang_thai, r.cam_xuc_dang_hien()))
        r.mot_luot()
        self.assertEqual(thay, ["tu_hao"])
        self.assertEqual(r.cam_xuc_dang_hien(), "tu_hao")  # nói xong còn giữ nét mặt
        r.nguoi_luc = 0.0
        self.assertIsNone(r.cam_xuc_dang_hien())

    def test_bieu_dien_du_20_mat(self):
        self.dung_truoc_cam(nguoi_moi(), 6)
        cu = robot.time
        self.addCleanup(setattr, robot, "time", cu)
        gio = [1000.0]
        robot.time = types.SimpleNamespace(monotonic=lambda: gio[0], sleep=cu.sleep)
        r, g = self.robot("cho xem tất cả các biểu cảm đi")
        r.mot_luot()
        self.assertEqual(g.hoi, [])  # không tốn lượt hỏi bộ não
        thay = []
        while (ma := r.mat_bieu_dien()) and len(thay) < 1000:
            thay.append(ma)
            gio[0] += 0.5
        self.assertEqual(list(dict.fromkeys(thay)), list(BIEU_CAM))
        r.bieu_dien()
        r.noi("có người tới")
        self.assertIsNone(r.mat_bieu_dien())
        for cau in ("quên khuôn mặt mình đi", "làm mặt giận đi", "cho mình hỏi", "mặt trời mọc hướng nào"):
            self.assertFalse(XEM_HET_MAT.search(cau), cau)

        r.nguoi_luc, r.trang_thai, thay = 0.0, NGHE, []
        for _ in range(17 * (config.DOI_MAT_KHI_RANH + config.GIU_CAM_XUC) * 2 + 40):
            gio[0] += 0.5
            thay.append(r.mat_khi_ranh())
        self.assertEqual(set(thay), {None, *MAT_KHI_RANH})
        r.trang_thai = NGU
        self.assertIsNone(r.mat_khi_ranh())

    def test_nao_chon_cam_xuc(self):
        nao, yeu_cau = self.nao(("Dạ", [], []))
        nao.tra_loi("Nam", "x")
        self.assertEqual(nao.cam_xuc, "vui_ve")  # thiếu cảm xúc thì vẫn trả lời bình thường
        self.assertIn("sap_het_pin (sắp hết pin)", yeu_cau[0]["system"][0]["text"])
        for cam_xuc, ra in (("khoc", "khoc"), ("la_hoac", "vui_ve")):
            chu = json.dumps({"noi": "Dạ", "cam_xuc": cam_xuc, "ghi_nho": [], "quen": []})
            nao.client.beta.messages.create = lambda **kw: types.SimpleNamespace(
                stop_reason="end_turn", content=[types.SimpleNamespace(type="text", text=chu)])
            nao.tra_loi("Nam", "x")
            self.assertEqual(nao.cam_xuc, ra)
        nao, _ = self.nao(("Dạ", [], []), ly_do="max_tokens")
        nao.tra_loi("Nam", "x")
        self.assertEqual(nao.cam_xuc, "chong_mat")

    def gemini(self, *tra_ve):
        """Nao với Gemini giả: mỗi phần tử là câu trả lời, mã lỗi HTTP hoặc một lỗi mạng."""
        config.MODEL = "gemini-helium"
        self.addCleanup(setattr, config, "MODEL_DU_PHONG", config.MODEL_DU_PHONG)
        config.MODEL_DU_PHONG = ["gemini-3.5-flash-lite"]
        tra_ve, da_gui = list(tra_ve), []

        gemini.nghi_toi.clear()
        self.addCleanup(gemini.nghi_toi.clear)

        def gui(than, cho):
            da_gui.append(json.loads(json.dumps(than)))
            x = tra_ve.pop(0)
            if isinstance(x, Exception):
                raise x
            if isinstance(x, tuple):
                raise urllib.error.HTTPError("", x[0], "", {}, io.BytesIO(x[1].encode()))
            if isinstance(x, str):
                return {"status": x, "steps": []}
            return {"status": "completed", "steps": [{"type": "thought"}, {
                "type": "model_output", "content": [{"type": "text", "text": json.dumps(x)}]}]}

        for ten, moi in (("_gui", gui), ("khoa", lambda: "khoa-gia")):
            self.addCleanup(setattr, gemini, ten, getattr(gemini, ten))
            setattr(gemini, ten, moi)
        return Nao(tri_nho=TriNho(self.file_nho)), da_gui

    def test_gemini_nho_nhin_va_bieu_cam(self):
        nao, da_gui = self.gemini(
            {"noi": "Em nhớ rồi!", "cam_xuc": "tu_hao", "ghi_nho": ["Bình xanh là của bà."], "quen": []},
            {"noi": "Của bà ạ.", "cam_xuc": "vui_ve", "ghi_nho": [], "quen": []})
        self.assertEqual(nao.tra_loi("Nam", "đây là bình của bà", b"x"), "Em nhớ rồi!")
        self.assertEqual(nao.cam_xuc, "tu_hao")
        nao.tra_loi("Lan", "bình của ai")
        self.assertEqual([c["type"] for c in da_gui[0]["input"][-1]["content"]], ["image", "text"])
        self.assertIn("1. Bình xanh là của bà.", da_gui[1]["system_instruction"])
        self.assertEqual([b["type"] for b in da_gui[1]["input"]],
                         ["user_input", "model_output", "user_input"])
        self.assertNotIn('"image"', json.dumps(da_gui[1]))  # ảnh cũ không gửi lại
        self.assertFalse(da_gui[0]["store"])

    def test_mat_dau(self):
        for cau in ("Bo Khiem dung gian em nhe, em ngoan lam ma.", "Cam on bo!",
                    "Dạ vâng ạ! Em dang mo nhac cho bo nghe day."):
            self.assertTrue(mat_dau(cau), cau)
        for cau in ("Dạ, em chào bố Khiêm ạ!", "Dạ!", "Bocalex", "Happy birthday to you!",
                    "Em hát nha. La la la!", unicodedata.normalize("NFD", "Em chào bố ạ")):
            self.assertFalse(mat_dau(cau), cau)

    def test_gemini_mat_dau_thi_hoi_lai(self):
        def dap(noi, nho=()):
            return {"noi": noi, "cam_xuc": "vui_ve", "ghi_nho": list(nho), "quen": []}
        nao, da_gui = self.gemini(
            dap("Em nho roi bo oi.", ["Meo nha ten Mun."]), dap("Em nhớ rồi bố ơi.", ["Mèo nhà tên Mun."]),
            dap("Em van khong co dau."), (500, ""), (500, ""), dap("Dạ, em đây ạ."))
        self.assertEqual(nao.tra_loi("Khiêm", "mèo tên Mun"), "Em nhớ rồi bố ơi.")
        self.assertEqual([x["noi_dung"] for x in nao.tri_nho.dieu], ["Mèo nhà tên Mun."])
        self.assertEqual(len(da_gui), 2)
        self.assertEqual(nao.tra_loi("Khiêm", "sao mất dấu"), "Em van khong co dau.")  # hỏi lại hỏng
        self.assertEqual(nao.tra_loi("Khiêm", "alo"), "Dạ, em đây ạ.")
        cuoi = json.dumps(da_gui[-1]["input"], ensure_ascii=False)
        self.assertIn("Em nhớ rồi bố ơi.", cuoi)
        self.assertNotIn("Em van khong co dau.", cuoi)  # câu không dấu không gửi lại làm mẫu

    def test_gemini_loi(self):
        tot = {"noi": "Dạ", "cam_xuc": "vui_ve", "ghi_nho": [], "quen": []}
        nao, da_gui = self.gemini((429, ""), tot)
        self.assertEqual(nao.tra_loi("Nam", "x"), "Dạ")  # hết lượt thì hỏi model dự phòng
        self.assertEqual([g["model"] for g in da_gui], [config.MODEL, *config.MODEL_DU_PHONG])
        for loi, chu in (([(429, "")] * 2, "hết lượt"), ([(400, "API_KEY_INVALID")], "Khoá"),
                         ([(403, "")], "Khoá"), ([(400, "")], "lỗi"), ([OSError()], "mất mạng"),
                         (["incomplete"], "chưa trả lời được"), ([{"noi": "Dạ"}], "rối")):
            nao, _ = self.gemini(*loi)
            so_dieu = len(nao.tri_nho.lich_su)
            self.assertIn(chu, nao.tra_loi("Nam", "x"))
            self.assertEqual(len(nao.tri_nho.lich_su), so_dieu)
        gemini.khoa = lambda: ""
        self.assertIn("chưa có khoá", nao.tra_loi("Nam", "x"))

    def test_gemini_qua_tai_thi_doi_model(self):
        tot = {"noi": "Dạ", "cam_xuc": "vui_ve", "ghi_nho": [], "quen": []}
        for loi in (TimeoutError(), urllib.error.URLError(TimeoutError()), (503, "")):
            nao, da_gui = self.gemini(loi, tot, tot, tot)
            self.assertEqual(nao.tra_loi("Nam", "x"), "Dạ")
            nao.tra_loi("Nam", "x")  # model chính đang nghỉ nên hỏi thẳng model dự phòng
            gemini.nghi_toi[config.MODEL] = 0  # hết giờ nghỉ
            nao.tra_loi("Nam", "x")
            self.assertEqual([g["model"] for g in da_gui],
                             [config.MODEL, *config.MODEL_DU_PHONG * 2, config.MODEL])
        nao, _ = self.gemini(TimeoutError(), TimeoutError())
        self.assertIn("nghĩ hoài", nao.tra_loi("Nam", "x"))

    def test_khoa_trong_file(self):
        self.addCleanup(setattr, config, "FILE_KHOA", config.FILE_KHOA)
        mau = config.FILE_KHOA.read_text(encoding="utf-8").splitlines()[:3] if config.FILE_KHOA.exists() else []
        config.FILE_KHOA = self.file_nho.parent / "khoa.txt"
        gia = "AQ.Ab-" + "x_9" * 12
        with unittest.mock.patch.dict("os.environ", {"GEMINI_API_KEY": "tu-moi-truong"}):
            self.assertEqual(gemini.khoa(), "tu-moi-truong")  # chưa có file
            for them, ra in (("", "tu-moi-truong"), (gia, gia), (f' "{gia}" \n', gia)):
                config.FILE_KHOA.write_text("\n".join(mau + [them]), encoding="utf-8-sig")
                self.assertEqual(gemini.khoa(), ra)


if __name__ == "__main__":
    unittest.main()
