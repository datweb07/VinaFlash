"""Trí nhớ lâu dài: chuyện trong nhà được dạy và cuộc trò chuyện gần nhất, còn nguyên sau khi tắt mở.

Chỉ lưu chữ trên máy này, không lưu ảnh hay tiếng nói.
"""
import json
import os
from datetime import datetime

import config


class TriNho:
    def __init__(self, duong_dan=config.FILE_TRI_NHO):
        self.duong_dan = duong_dan
        self.dieu = []      # [{"so": 1, "noi_dung": "...", "ai_day": "Nam", "ngay": "2026-12-29"}]
        self.lich_su = []   # tin nhắn gần nhất, đúng dạng gửi cho Claude
        self.so_ke = 1      # số không bao giờ dùng lại, để không xoá nhầm điều mới
        if duong_dan.exists():
            try:
                self._doc(json.loads(duong_dan.read_text(encoding="utf-8")))
            except (ValueError, KeyError, TypeError, AttributeError) as e:
                # Giữ file hỏng lại để còn cứu được, rồi bắt đầu sổ mới.
                hong = duong_dan.with_name(f"{duong_dan.stem}.hong-{datetime.now():%Y%m%d-%H%M%S}.json")
                os.replace(duong_dan, hong)
                self.dieu, self.lich_su, self.so_ke = [], [], 1
                print(f"File trí nhớ bị hỏng ({e}), đã cất sang {hong.name}.")

    def _doc(self, d):
        self.dieu = [{"so": int(x["so"]), "noi_dung": str(x["noi_dung"]),
                      "ai_day": x.get("ai_day"), "ngay": str(x["ngay"])} for x in d["dieu"]]
        self.lich_su = [{"role": m["role"], "content": str(m["content"])} for m in d["lich_su"]]
        self.so_ke = max([int(d["so_ke"])] + [x["so"] + 1 for x in self.dieu])

    def _luu(self):
        tam = self.duong_dan.with_suffix(".tmp")
        d = {"so_ke": self.so_ke, "dieu": self.dieu, "lich_su": self.lich_su}
        tam.write_text(json.dumps(d, ensure_ascii=False, indent=1), encoding="utf-8")
        os.replace(tam, self.duong_dan)  # mất điện giữa chừng cũng không hỏng sổ

    def cap_nhat(self, ghi_nho, quen, ai_day, hoi, dap):
        """Áp dụng một lượt trò chuyện rồi lưu. Trả về số điều không nhớ thêm được vì đã đầy."""
        co = {x["so"] for x in self.dieu}
        quen = co & set(quen)
        self.dieu = [x for x in self.dieu if x["so"] not in quen]
        thua = 0
        for noi_dung in ghi_nho:
            noi_dung = " ".join(noi_dung.split())
            if not noi_dung or any(x["noi_dung"].lower() == noi_dung.lower() for x in self.dieu):
                continue
            if len(self.dieu) >= config.SO_DIEU_NHO:
                thua += 1
                continue
            self.dieu.append({"so": self.so_ke, "noi_dung": noi_dung, "ai_day": ai_day,
                              "ngay": f"{datetime.now():%Y-%m-%d}"})
            self.so_ke += 1
        if quen and not ghi_nho:
            # Bảo quên thì quên thật: điều đó có thể còn nằm trong cuộc trò chuyện cũ.
            self.lich_su = []
        else:
            self.lich_su += [{"role": "user", "content": hoi}, {"role": "assistant", "content": dap}]
            self.lich_su = self.lich_su[-config.SO_TIN_NHO:]
        self._luu()
        return thua

    def thanh_chu(self):
        """Danh sách điều đã nhớ, để đưa cho Claude đọc."""
        if not self.dieu:
            return "Em chưa được dạy điều gì."
        return "\n".join(f"{x['so']}. {x['noi_dung']} ({x['ai_day'] or 'người chưa quen'} dạy ngày {x['ngay']})"
                         for x in self.dieu)
