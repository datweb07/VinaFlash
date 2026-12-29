"""Mọi thứ cần chỉnh nằm ở đây."""
import sys
from pathlib import Path

for _luong in (sys.stdout, sys.stderr):  # để Windows in được tiếng Việt
    if hasattr(_luong, "reconfigure"):
        _luong.reconfigure(encoding="utf-8", errors="replace")

THU_MUC = Path(__file__).parent

# --- Tính cách ---
TEN_ROBOT = "Bông"
GIONG_MAY = True                  # True: giọng đọc chạy ngay trên máy; False: giọng mạng Microsoft
FILE_GIONG = "vi_VN-vais1000-medium.onnx"
CAO_DO_MAY = 1.2                  # giọng bé gái; 1.0 = giọng cô gái gốc, trên 1.3 thì khó nghe rõ chữ
TOC_DO_MAY = 0.88                 # giọng trên máy: thấp hơn = nói chậm, nhẹ nhàng hơn
AM_LUONG_MAY = 0.6                # giọng trên máy: 1.0 = to nhất, thấp hơn = nói khẽ hơn
# Ba dòng dưới chỉ dành cho giọng mạng.
GIONG_NOI = "vi-VN-HoaiMyNeural"  # giọng nam: vi-VN-NamMinhNeural
CAO_DO = "+25Hz"                  # nâng cao độ cho giọng dễ thương
TOC_DO = "+5%"

# --- Bộ não ---
# Gemini: dùng được khoá miễn phí GEMINI_API_KEY. Claude (trả phí, khoá ANTHROPIC_API_KEY):
# "claude-haiku-5-5" (rẻ) hoặc "claude-opus-5-6" (thông minh hơn).
MODEL = "gemini-helium"
FILE_KHOA = THU_MUC / "khoa_api.txt"        # dán khoá Gemini vào file này
# Chỉ cho Gemini: hỏi thay, theo thứ tự này, khi model chính hết lượt hoặc quá tải.
CHO_MODEL = 10                    # chờ mỗi model chừng này giây rồi hỏi model kế; model cuối được chờ 30
NGHI_MODEL = 120                  # model vừa hỏng thì chừng này giây sau mới hỏi lại
MODEL_DU_PHONG = ["gemini-3.5-flash-lite", "gemini-3.1-flash-lite"]
SO_TIN_NHO = 20                   # số tin nhắn gần nhất được nhớ, kể cả sau khi tắt mở
SO_DIEU_NHO = 100                 # số điều được dạy nhớ tối đa; càng nhiều thì mỗi câu hỏi càng tốn
FILE_TRI_NHO = THU_MUC / "tri_nho.json"
LUON_GUI_ANH = False              # True: câu nào cũng gửi kèm ảnh camera

DOI_MAT_KHI_RANH = 8              # chờ mà không ai nói thì chừng này giây lại đổi một nét mặt; 0 = tắt
GIU_CAM_XUC = 3                   # nói xong còn giữ nét mặt chừng này giây

# --- Nhạc ---
THU_MUC_NHAC = THU_MUC / "nhac"   # bỏ file .mp3, .ogg, .wav, .flac vào đây
AM_LUONG_NHAC = 0.35              # 1.0 = to nhất; càng to thì robot càng khó nghe lệnh dừng

# --- Phần cứng ---
CAMERA = 0                        # số thứ tự webcam
DO_NHAY_MIC = 100                 # tiếng to hơn mức này thì robot nghe; thấp hơn = nhạy hơn, cao hơn = bớt nghe nhầm tiếng ồn
MICRO = None                      # None = micro mặc định, hoặc số thứ tự thiết bị
DUNG_OLED = False                 # True trên Pi có màn OLED SH1106 (I2C 0x3C)
DUNG_SERVO = False                # True trên Pi có servo SG90 xoay đầu
CHAN_SERVO = 18                   # GPIO18 = chân vật lý số 12
SERVO_NGUOC = False               # True nếu đầu quay ngược hướng mặt người
CUA_SO = not DUNG_OLED            # mở cửa sổ xem thử trên máy tính

# --- Nhận mặt ---
FILE_KHUON_MAT = THU_MUC / "nguoi_nha.json"
NGUONG_GIONG = 0.40               # OpenCV khuyên 0.363; cao hơn = ít nhận nhầm hơn
SO_KHUNG_XAC_NHAN = 5             # số lần liên tiếp phải khớp mới tin
MAT_NHO_NHAT = 80                 # bỏ qua mặt nhỏ hơn (điểm ảnh) vì đứng quá xa
CHAO_LAI_SAU = 10 * 60            # vắng mặt chừng này giây thì chào lại
VUA_THAY_NGUOI_QUEN = 20          # vừa thấy người quen thì chưa hỏi tên (họ có thể chỉ quay mặt)
HOI_LAI_SAU = 5 * 60              # người lạ từ chối thì chừng này giây mới hỏi lại
