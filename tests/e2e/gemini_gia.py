"""Google giả cho Bông: nói đúng khuôn trả lời theo dòng của Interactions API, để thử app mà không tốn lượt thật.

Chạy: python -X utf8 tests/e2e/gemini_gia.py [cổng]   (mặc định 8099)
API trỏ vào đây bằng AiTutor__BaseUrl=http://host.docker.internal:8099 và AiTutor__ApiKey là chuỗi bất kỳ.

Đổi cách cư xử: GET /dat?kieu=cham            mọi mô hình
                GET /dat?kieu=loi500&model=gemini-helium   một mô hình
                GET /dat?kieu=nhanh&noi=Câu+tiếng+Anh   Bông đáp đúng câu này
Các kiểu: nhanh, mat (404, mô hình đã bị khai tử), cham, cut_som, cut_giua, rong, het_phut, het_ngay, loi500, treo, dai, vua
GET /xem trả về các lượt đã gọi.
"""
import json
import random
import sys
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

kieu = {}
noi_san = {}
da_goi = []

TRA_LOI = [
    ("happy", "Hello, my friend! I am so glad to see you. What did you do today?", "Chào bạn của mình! Mình rất vui được gặp bạn. Hôm nay bạn đã làm gì?", ["I went to work.", "I stayed at home."], "glad = vui mừng"),
    ("excited", "Wow, that sounds fun! Do you do it every day?", "Ồ, nghe vui quá! Ngày nào bạn cũng làm vậy à?", ["Yes, every day.", "No, only on Sunday."], "every day = mỗi ngày"),
    ("eat", "Yum, I love talking about food! What is your favorite dish?", "Ngon quá, mình thích nói chuyện đồ ăn lắm! Món bạn thích nhất là gì?", ["I love pho.", "I like fried rice."], "dish = món ăn"),
    ("think", "Hmm, that is a good question. What do you think?", "Hừm, câu hỏi hay đấy. Bạn nghĩ sao?", ["I think it is good.", "I am not sure."], "think = nghĩ"),
    ("love", "You are very kind! Who is your best friend?", "Bạn thật tốt bụng! Bạn thân nhất của bạn là ai?", ["My best friend is Lan.", "My sister is my best friend."], "kind = tốt bụng"),
    ("sad", "Oh no, I am sorry to hear that. Do you want to talk about it?", "Ôi, mình rất tiếc khi nghe vậy. Bạn có muốn kể không?", ["Yes, please.", "No, thank you."], "sorry = lấy làm tiếc"),
]


def cau(he_thong, hoi):
    if "Flashy" in he_thong:
        return "Câu này cần động từ ở thì quá khứ vì có chữ yesterday. Ví dụ: I went to school yesterday, nghĩa là hôm qua tôi đã đi học."
    mat, noi, nghia, goi_y, tu = random.choice(TRA_LOI)
    noi = noi_san.get("cau") or noi
    dong = [f"FACE: {mat}", f"REPLY: {noi}", f"VI: {nghia}"]
    if "THIS TURN:" in he_thong:
        dong.append(f"FIX: {hoi} => Can you help me with this box? | Cả câu bằng tiếng Anh đây. | ")
    elif " have cat" in hoi:
        dong.append("FIX: I have cat => I have a cat | Danh từ đếm được cần có a. | a + danh từ số ít")
    dong += [f"HINT: {g}" for g in goi_y] + [f"WORD: {tu}"]
    if "KEEP:" in he_thong and "my cat" in hoi.lower():
        dong.append("KEEP: Nuôi một con mèo.")
    return "\n".join(dong)


class Google(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, *_):
        pass

    def _json(self, ma, vat):
        than = json.dumps(vat, ensure_ascii=False).encode()
        self.send_response(ma)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(than)))
        self.end_headers()
        self.wfile.write(than)

    def do_GET(self):
        url = urlparse(self.path)
        hoi = {k: v[0] for k, v in parse_qs(url.query).items()}
        if url.path == "/dat":
            if "model" not in hoi:
                kieu.clear()
            kieu[hoi.get("model", "*")] = hoi.get("kieu", "nhanh")
            noi_san["cau"] = hoi.get("noi")
            return self._json(200, kieu)
        if url.path == "/xem":
            return self._json(200, da_goi)
        return self._json(200, {"name": "gia"})

    def _than(self):
        """HttpClient của .NET gửi JSON theo từng khúc, không có Content-Length."""
        if self.headers.get("Transfer-Encoding", "").lower() != "chunked":
            return self.rfile.read(int(self.headers["Content-Length"]))
        khuc = b""
        while n := int(self.rfile.readline().split(b";")[0], 16):
            khuc += self.rfile.read(n)
            self.rfile.readline()
        self.rfile.readline()
        return khuc

    def do_POST(self):
        than = json.loads(self._than())
        model = than["model"]
        hoi = than["input"][-1]["content"][0]["text"]
        k = kieu.get(model, kieu.get("*", "nhanh"))
        da_goi.append({"luc": time.time(), "model": model, "kieu": k, "hoi": hoi})
        if k == "loi500":
            return self._json(503, {"error": {"code": 503, "status": "UNAVAILABLE"}})
        if k == "mat":
            return self._json(404, {"error": {"code": 404, "status": "NOT_FOUND", "message": f"models/{model} is not found"}})
        if k in ("het_phut", "het_ngay"):
            ten = "PerDay" if k == "het_ngay" else "PerMinute"
            return self._json(429, {"error": {"code": 429, "details": [{"violations": [{"quotaId": f"GenerateRequests{ten}PerProjectPerModel-FreeTier"}]}, {"retryDelay": "20s"}]}})
        self.send_response(200)
        self.send_header("Content-Type", "text/event-stream")
        self.send_header("Transfer-Encoding", "chunked")
        self.end_headers()

        def gui(vat):
            dong = f"event: x\ndata: {vat if isinstance(vat, str) else json.dumps(vat, ensure_ascii=False)}\n\n".encode()
            self.wfile.write(f"{len(dong):x}\r\n".encode() + dong + b"\r\n")
            self.wfile.flush()

        chu = cau(than["system_instruction"], hoi)
        if k == "dai":
            chu = chu.replace("REPLY: ", "REPLY: " + "This is a longer story about a small robot and a big blue sea. " * 6)
        try:
            gui({"event_type": "interaction.created", "interaction": {"status": "in_progress"}})
            if k == "treo":
                time.sleep(60)
            time.sleep({"nhanh": 0.35, "cham": 2.5, "vua": 1.0}.get(k, 0.35))
            manh = [chu[i:i + 14] for i in range(0, len(chu), 14)]
            if k == "cut_som":
                manh = manh[:1]
            elif k == "cut_giua":
                manh = [chu.split("REPLY:")[0] + "REPLY: Hello there, my friend! How are"]
            elif k == "rong":
                manh = []
            for m in manh:
                gui({"event_type": "step.delta", "index": 1, "delta": {"type": "text", "text": m}})
                time.sleep(0.12 if k in ("cham", "dai") else 0.02)
            if not k.startswith("cut"):
                gui({"event_type": "interaction.completed", "interaction": {"status": "completed", "usage": {"total_input_tokens": 700, "total_output_tokens": 120, "total_thought_tokens": 0}}})
                gui("[DONE]")
            self.wfile.write(b"0\r\n\r\n")
        except OSError:
            da_goi[-1]["bo_giua_chung"] = True
            self.close_connection = True


if __name__ == "__main__":
    ThreadingHTTPServer(("0.0.0.0", int(sys.argv[1]) if len(sys.argv) > 1 else 8099), Google).serve_forever()
