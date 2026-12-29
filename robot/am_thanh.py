"""Tai và miệng: thu âm -> chữ (Google), chữ -> giọng nói (trên máy, dự phòng Edge và Google)."""
import asyncio
import io
import queue
import time
import wave
import urllib.parse
import urllib.request
from collections import deque

import numpy as np

import config

KHOI = 0.03  # mỗi khối âm thanh dài 30 ms


def do_to(khoi):
    return float(np.sqrt(np.mean(khoi.astype(np.float32) ** 2)))


def tinh_nguong(muc):
    """Ngưỡng tiếng nói từ các mức âm thanh gần đây.

    Lấy những lúc yên nhất và chặn trên, để có người đang nói thì robot không bị điếc.
    """
    return min(1500.0, max(float(config.DO_NHAY_MIC), float(np.percentile(muc, 10)) * 3))


def cat_cau_noi(cac_khoi, nguong, im_lang=0.9, toi_da=15.0, cho=6.0):
    """Đọc từng khối âm thanh, trả về đúng một câu nói (hoặc None nếu không ai nói).

    cho: số giây chờ người ta bắt đầu nói; im_lang: im chừng này giây là hết câu.
    """
    truoc = deque(maxlen=int(0.4 / KHOI))  # giữ 0,4 giây trước để không mất chữ đầu
    cau, dang_noi, im, to_lien_tiep, dinh = [], False, 0, 0, 0.0
    for i, khoi in enumerate(cac_khoi):
        muc = do_to(khoi)
        dinh = max(dinh, muc) if dang_noi else 0.0
        # Người nói to thì tiếng ồn nhỏ phía sau không được tính là còn đang nói.
        to = muc > max(nguong, dinh * 0.12)
        if not dang_noi:
            truoc.append(khoi)
            to_lien_tiep = to_lien_tiep + 1 if to else 0
            if to_lien_tiep >= 3:  # 90 ms liên tục mới tính là tiếng nói
                dang_noi, cau = True, list(truoc)
            elif i * KHOI > cho and not to_lien_tiep:  # vừa có tiếng thì chờ xem có phải câu nói
                return None
            continue
        cau.append(khoi)
        im = 0 if to else im + 1
        if im * KHOI >= im_lang or len(cau) * KHOI >= toi_da:
            break
    return np.concatenate(cau) if dang_noi else None


class Tai:
    KHOI_DONG = 0.7  # đo trên máy: micro im khoảng 0,5 giây sau khi mở

    def __init__(self):
        import sounddevice as sd
        import speech_recognition as sr

        self.sd, self.sr = sd, sr
        self.nhan_dang = sr.Recognizer()
        self.tan_so = int(sd.query_devices(config.MICRO, "input")["default_samplerate"])
        self.muc = deque(maxlen=int(20 / KHOI))  # mức âm thanh 20 giây nghe gần nhất
        self.luong, self.dang_thu, self.hang = None, False, queue.Queue()

    def mo(self):
        """Mở micro và giữ mở. Micro vừa mở chỉ cho ra im lặng khoảng nửa giây, nên nếu mỗi lượt
        nghe lại mở một lần thì luôn mất mấy chữ đầu của người nói."""
        if self.luong:
            return
        self.luong = self.sd.InputStream(
            samplerate=self.tan_so, channels=1, dtype="int16", device=config.MICRO,
            blocksize=int(self.tan_so * KHOI), callback=self._nhan)
        self.luong.start()
        time.sleep(self.KHOI_DONG)

    def _nhan(self, du_lieu, *_):
        if self.dang_thu:  # lúc robot nói hoặc nghĩ thì bỏ hết, không giữ lại
            self.hang.put(du_lieu[:, 0].copy())

    def dong(self):
        """Tắt hẳn micro (khi không có ai, hoặc khi micro bị lỗi để lần sau mở lại)."""
        luong, self.luong, self.dang_thu = self.luong, None, False
        if luong:
            luong.close()

    def _khoi(self, dung=None):
        """Phát ra các khối âm thanh từ micro cho tới khi nơi gọi ngừng đọc."""
        self.mo()
        self.hang = queue.Queue()
        self.dang_thu = True
        try:
            while not (dung and dung()):
                khoi = self.hang.get(timeout=5)
                self.muc.append(do_to(khoi))
                yield khoi
        except queue.Empty:
            self.dong()
            raise RuntimeError("micro không gửi tiếng, kiểm tra lại dây hoặc kết nối") from None
        finally:
            self.dang_thu = False

    def do_tieng_on(self):
        """Nghe 1 giây lúc khởi động để biết phòng ồn cỡ nào."""
        khoi = self._khoi()
        for _ in khoi:
            if len(self.muc) * KHOI >= 1:
                break
        khoi.close()

    def nghe(self, dung=None, cho=6.0):
        """Trả về câu vừa nghe, hoặc "" nếu không nghe được gì."""
        khoi = self._khoi(dung)
        try:
            # Tính lại mỗi lượt: phòng yên thì nhạy lên, bật quạt thì tự bớt nhạy.
            nguong = tinh_nguong(self.muc) if self.muc else config.DO_NHAY_MIC
            am = cat_cau_noi(khoi, nguong, cho=cho)
        finally:
            khoi.close()
        if am is None:
            return ""
        try:
            return self.nhan_dang.recognize_google(
                self.sr.AudioData(am.tobytes(), self.tan_so, 2), language="vi-VN"
            )
        except self.sr.UnknownValueError:
            return ""
        except self.sr.RequestError as e:
            print("Lỗi nhận dạng giọng nói:", e)
            return ""


def chia_doan(cau, dai=180):
    """Google chỉ đọc tối đa 200 ký tự mỗi lần, nên cắt câu dài ở khoảng trắng."""
    doan = []
    for tu in cau.split():
        if doan and len(doan[-1]) + 1 + len(tu) <= dai:
            doan[-1] += " " + tu
        else:
            doan.append(tu[:dai])
    return doan


def giong_google(cau):
    mp3 = b""
    for doan in chia_doan(cau):
        hoi = urllib.parse.urlencode({"ie": "UTF-8", "client": "tw-ob", "tl": "vi", "q": doan})
        yeu_cau = urllib.request.Request(
            "https://translate.google.com/translate_tts?" + hoi,
            headers={"User-Agent": "Mozilla/5.0"},
        )
        with urllib.request.urlopen(yeu_cau, timeout=8) as r:
            mp3 += r.read()
    return mp3


def giong_edge(cau):
    import edge_tts

    async def tao():
        tieng = edge_tts.Communicate(
            cau, config.GIONG_NOI, rate=config.TOC_DO, pitch=config.CAO_DO
        )
        return b"".join([k["data"] async for k in tieng.stream() if k["type"] == "audio"])

    async def co_han():
        return await asyncio.wait_for(tao(), 6)

    return asyncio.run(co_han())


class GiongMay:
    """Giọng Piper tiếng Việt chạy ngay trên máy, không cần mạng."""

    def __init__(self):
        from piper_tts import PiperVoice, SynthesisConfig

        model = config.THU_MUC / "models" / config.FILE_GIONG
        if not model.exists():
            raise FileNotFoundError("chưa có file giọng, hãy chạy: python tai_model.py")
        self.giong = PiperVoice.load(model)
        # Phát nhanh hơn thì giọng cao lên; kéo dài âm ra đúng chừng đó để tốc độ nói không đổi.
        goc = self.giong.config.length_scale or 1.0
        self.cach_doc = SynthesisConfig(
            length_scale=goc * config.CAO_DO_MAY / config.TOC_DO_MAY, sentence_silence=0.35,
            volume=config.AM_LUONG_MAY)

    def doc(self, cau):
        ra = io.BytesIO()
        with wave.open(ra, "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(int(self.giong.config.sample_rate * config.CAO_DO_MAY))
            self.giong.synthesize_wav(cau, w, syn_config=self.cach_doc, set_wav_format=False)
            if not w.tell():
                raise ValueError("không tạo được tiếng")
            w.writeframes(bytes(2 * int(w.getframerate() * 0.4)))  # khoảng lặng để loa không nuốt chữ cuối
        return ra.getvalue()


class Mieng:
    NGHI_EDGE = 10 * 60  # Edge hỏng thì dùng Google chừng này giây rồi mới thử lại

    def __init__(self):
        import pygame

        self.pygame = pygame
        self.edge_lai_luc = 0.0
        self.giong_may = None
        if config.GIONG_MAY:
            try:
                self.giong_may = GiongMay()
            except Exception as e:
                print("Chưa dùng được giọng trên máy, tạm dùng giọng mạng:", e)
        pygame.mixer.init()

    def tao_tieng(self, cau):
        """Trả về (dữ liệu, loại). Giọng trên máy trước, hỏng mới tới Edge rồi Google."""
        if self.giong_may:
            try:
                return self.giong_may.doc(cau), "wav"
            except Exception as e:
                print("Giọng trên máy bị lỗi, tạm dùng giọng mạng:", type(e).__name__, e)
        if time.monotonic() >= self.edge_lai_luc:
            try:
                return giong_edge(cau), "mp3"
            except Exception as e:
                print("Giọng Edge đang hỏng, tạm dùng giọng Google:", type(e).__name__)
                self.edge_lai_luc = time.monotonic() + self.NGHI_EDGE
        return giong_google(cau), "mp3"

    def noi(self, cau):
        try:
            tieng, loai = self.tao_tieng(cau)
        except Exception as e:  # mất mạng: robot im lặng chứ không được tắt
            print("Lỗi tạo giọng nói:", e)
            return
        nhac = self.pygame.mixer.music
        nhac.load(io.BytesIO(tieng), loai)
        nhac.play()
        while nhac.get_busy():
            time.sleep(0.05)
        time.sleep(0.2)  # chờ tiếng vang tắt hẳn để robot không nghe chính mình
