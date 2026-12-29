"""Gọi Gemini (Google) bằng khoá API miễn phí. Không cần cài thêm thư viện."""
import base64
import json
import os
import re
import time
import urllib.error
import urllib.request

import config

DIA_CHI = "https://generativelanguage.googleapis.com/v1beta/interactions"


nghi_toi = {}  # model đang quá tải hoặc hết lượt -> lúc được hỏi lại


class LoiNao(Exception):
    """Lỗi kèm câu để robot nói ra."""

    def __init__(self, cau, cam_xuc="buon_ba"):
        super().__init__(cau)
        self.cau, self.cam_xuc = cau, cam_xuc


def khoa():
    """Khoá dán trong khoa_api.txt; không có thì lấy biến môi trường GEMINI_API_KEY."""
    try:
        chu = config.FILE_KHOA.read_text(encoding="utf-8-sig", errors="replace")
    except OSError:
        chu = ""
    # Khoá là chuỗi dài liền nhau, nên dán dính vào dòng nào hay trong dấu nháy cũng tìm ra.
    tim = re.search(r"[A-Za-z0-9_.\-]{30,}", chu)
    return tim.group() if tim else os.environ.get("GEMINI_API_KEY", "").strip()


def _gui(than, cho):
    yeu_cau = urllib.request.Request(
        DIA_CHI, json.dumps(than).encode(), method="POST",
        headers={"Content-Type": "application/json", "Api-Revision": "2026-05-20",
                 "x-goog-api-key": khoa()})
    with urllib.request.urlopen(yeu_cau, timeout=cho) as r:
        return json.load(r)


def hoi(he_thong, khuon, lich_su, chu, jpeg=None):
    """Trả về chuỗi JSON theo khuôn. Hỏng thì ném LoiNao."""
    if not khoa():
        print("Chưa có khoá: dán khoá Gemini vào khoa_api.txt rồi lưu lại.")
        raise LoiNao("Em chưa có khoá API, nhờ mọi người đặt khoá giúp em.")
    noi_dung = [{"type": "text", "text": chu}]
    if jpeg:
        noi_dung.insert(0, {"type": "image", "mime_type": "image/jpeg",
                            "data": base64.standard_b64encode(jpeg).decode()})
    buoc = [{"type": "user_input" if m["role"] == "user" else "model_output",
             "content": [{"type": "text", "text": m["content"]}]} for m in lich_su]
    than = {
        "system_instruction": he_thong,
        "input": buoc + [{"type": "user_input", "content": noi_dung}],
        "response_format": {"type": "text", "mime_type": "application/json", "schema": khuon},
        "generation_config": {"thinking_level": "low", "max_output_tokens": 8000},
        "store": False,  # trí nhớ nằm trên máy này, không cần Google giữ cuộc trò chuyện
    }
    cac_model = [config.MODEL, *config.MODEL_DU_PHONG]
    luc_nay = time.monotonic()
    cac_model = [m for m in cac_model[:-1] if nghi_toi.get(m, 0) <= luc_nay] + cac_model[-1:]
    for i, model in enumerate(cac_model):
        con_model = i + 1 < len(cac_model)
        try:
            return _doc(_gui({"model": model, **than}, config.CHO_MODEL if con_model else 30))
        except urllib.error.HTTPError as e:
            chi_tiet = e.read().decode("utf-8", "replace")
            print(f"Lỗi Gemini ({model}):", e.code, chi_tiet[:600])
            if e.code in (429, 500, 503, 504) and con_model:
                nghi_toi[model] = time.monotonic() + config.NGHI_MODEL
                continue  # hết lượt hoặc quá tải: mỗi model có hạn mức riêng
            if e.code == 429:
                raise LoiNao("Em hết lượt nói chuyện miễn phí rồi, chờ một lúc rồi hỏi lại em nha.")
            if e.code in (401, 403) or "API_KEY" in chi_tiet:
                raise LoiNao("Khoá API của em chưa dùng được, nhờ mọi người kiểm tra lại giúp em.")
            raise LoiNao("Đầu em đang bị lỗi một chút, lát nữa hỏi lại em nha.")
        except OSError as e:  # mất mạng hoặc chờ quá lâu
            print(f"Lỗi mạng ({model}):", e)
            if isinstance(e, TimeoutError) or isinstance(getattr(e, "reason", None), TimeoutError):
                if con_model:
                    nghi_toi[model] = time.monotonic() + config.NGHI_MODEL
                    continue
                raise LoiNao("Em nghĩ hoài chưa ra, mình hỏi lại em nha.")
            raise LoiNao("Em bị mất mạng rồi, kiểm tra wifi giúp em với.")


def _doc(kq):
    chu = "".join(c.get("text", "") for b in kq.get("steps", []) if b.get("type") == "model_output"
                  for c in b.get("content", []) if c.get("type") == "text")
    if kq.get("status") == "completed" and chu:
        return chu
    print("Gemini không trả lời trọn vẹn:", kq.get("status"))
    raise LoiNao("Câu này em chưa trả lời được, mình hỏi cách khác giúp em nha.", "chong_mat")


def thu_khoa():
    """Thử khoá thật: hỏi một câu và nhờ nhìn một tấm hình có sẵn. Không đụng tới trí nhớ của robot."""
    import io
    import tempfile
    from pathlib import Path

    from PIL import Image

    from nao import Nao
    from tri_nho import TriNho

    if not khoa():
        raise SystemExit("Chưa có khoá: dán khoá Gemini vào khoa_api.txt, bấm Ctrl+S để lưu rồi chạy lại.")
    hinh = io.BytesIO()
    Image.open(config.THU_MUC / "mat_robot.png").convert("RGB").save(hinh, "JPEG")
    with tempfile.TemporaryDirectory() as tam:
        nao = Nao(tri_nho=TriNho(Path(tam) / "thu.json"))
        for cau, jpeg in (("Đây là lần đầu nói chuyện, chào em. Nhớ giúp là mèo nhà tên Mun nha.", None),
                          ("Nhìn xem trong hình có gì?", hinh.getvalue())):
            print("Hỏi:", cau)
            print("Đáp:", nao.tra_loi("Người thử", cau, jpeg), f"[mặt: {nao.cam_xuc}]")
        print("Điều đã nhớ:", [x["noi_dung"] for x in nao.tri_nho.dieu])


if __name__ == "__main__":
    import gemini  # để nao.py và file này dùng chung một LoiNao

    gemini.thu_khoa()
