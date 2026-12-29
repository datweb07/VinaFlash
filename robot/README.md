# Robot Bông: trò chuyện, nhận mặt người nhà, nhận biết đồ vật

![20 biểu cảm của robot](mat_robot.png)

## Robot làm được gì

- Thấy người quen thì chào theo tên và theo buổi. Vắng 10 phút rồi quay lại thì chào tiếp.
- Thấy người lạ thì xin tên, xác nhận lại, rồi tự lưu. Ai nói "không" thì không bị lưu.
- Muốn robot nhớ mặt ngay: nhìn vào camera và nói "nhớ mặt tôi" hoặc "tôi tên Khiêm". Nếu robot nghe sai tên,
  nhấn phím `n` (trong cửa sổ khuôn mặt hoặc cửa sổ dòng lệnh đều được), rồi gõ tên trong cửa sổ dòng lệnh và nhấn Enter.
  File `nguoi_nha.json` chỉ xuất hiện sau khi robot lưu được người đầu tiên.
- Giơ đồ vật trước camera và hỏi "cái gì đây?" để robot nhìn và trả lời.
- Dạy là nhớ: giơ món đồ lên nói "đây là bình hoa của bà", hoặc kể "chìa khoá để ở ngăn tủ bếp".
  Robot nhớ cả sau khi tắt mở. Nói "quên chuyện chìa khoá đi" để xoá, hoặc nói lại cho đúng để sửa.
- Nói "quên mặt tôi" để xoá khuôn mặt của mình.
- Phát nhạc: bỏ file nhạc (.mp3, .ogg, .wav, .flac, mỗi file dưới 30 MB) vào thư mục `nhac`, rồi nói "phát nhạc",
  "mở bài Lạc Trôi" (theo tên file), "bài khác" hoặc "dừng nhạc". Micro cũng nghe thấy nhạc nên lúc nhạc đang phát
  phải nói to và gần máy, câu dài như "Bông ơi tắt nhạc đi" dễ nghe ra hơn. Nhạc ngưng mà robot chưa hiểu thì nói lại
  một lần nữa. Chắc ăn nhất là nhấn phím `m` để phát hoặc dừng.
- Chỉ nghe khi có người đứng trước camera.
- Có 20 biểu cảm, tự đổi theo câu đang nói. Bảo "làm mặt giận đi" thì robot làm mặt đó.
  Muốn xem đủ 20 mặt: nhấn phím `b`, hoặc nói "cho xem tất cả biểu cảm".
  Lúc chờ mà chưa ai nói gì, robot tự đổi nét mặt; chỉnh hoặc tắt bằng `DOI_MAT_KHI_RANH` trong `config.py`.
  Trên laptop chạy bằng pin, còn từ 15% trở xuống thì lúc rảnh hiện mặt sắp hết pin.

## Linh kiện

Giá xem ngày 29/12/2026. Dòng ghi "ước lượng" là chưa tra được giá tại cửa hàng.

| Món | Giá (đồng) | Nguồn |
|---|---:|---|
| Combo Raspberry Pi 5 bản 2GB: board, nguồn 27W, thẻ nhớ 64GB, vỏ, quạt | 3.289.000 | [Hshop](https://hshop.vn/combo-raspberry-pi-5-ram-4-8gb-basic-kit) |
| Webcam Logitech C270, có sẵn micro | 399.000 | [Hacom](https://hacom.vn/webcam-1) |
| Loa SoundMax A130 | 210.000 | [Meta](https://meta.vn/loa-vi-tinh-mini-soundmax-a130-p60318) |
| USB sound card (Pi 5 không có lỗ cắm loa 3.5 mm) | 60.000 | ước lượng |
| Màn OLED 1.3 inch I2C, làm đôi mắt | 88.000 | [Hshop](https://hshop.vn/search?q=oled+1.3) |
| Servo SG90, xoay đầu | 42.000 | [Hshop](https://hshop.vn/search?q=servo+sg90) |
| Dây cắm cái-cái và đực-cái | 30.000 | ước lượng |
| Vỏ in 3D hoặc hộp tự làm | 150.000 | ước lượng |
| **Tổng** | **khoảng 4.270.000** | chưa gồm phí giao hàng |

Khi mua màn OLED, hỏi shop có đúng chip **SH1106** không, vì trang bán không ghi.

## Bước 1: chạy thử trên máy tính Windows (chưa cần mua Pi)

Máy cần có webcam, micro, loa và Python 3.12. Mở terminal trong thư mục này:

```powershell
py -3.12 -m venv .venv
.venv\Scripts\python -m pip install -r requirements.txt
.venv\Scripts\python tai_model.py
```

Lấy khoá API miễn phí của Google:

1. Mở <https://aistudio.google.com/api-keys>, đăng nhập Google và bấm tạo khoá.
   Đừng bấm "Set up billing": dự án đã bật thanh toán thì bị tính tiền.
2. Mở file `khoa_api.txt` trong thư mục này, dán khoá vào dòng trống cuối cùng rồi bấm Ctrl+S.

Thử khoá rồi chạy robot:

```powershell
.venv\Scripts\python gemini.py
.venv\Scripts\python robot.py
```

Khoá mới có thể cần khoảng một phút mới dùng được. Nếu báo lỗi 403 có chữ `VERIFICATION_REQUIRED`,
mở đường link trong thông báo lỗi và quét mã QR bằng điện thoại để xác minh.
Không gửi khoá hay file `khoa_api.txt` cho ai. Khi chia sẻ thư mục robot, nhớ bỏ file này ra.

Muốn dùng Claude (trả phí): đổi `MODEL` trong `config.py`, tạo khoá tại <https://platform.claude.com>
và đặt vào biến môi trường `ANTHROPIC_API_KEY` (file `khoa_api.txt` chỉ dành cho Gemini).

Chỉ muốn xem 20 khuôn mặt (không cần khoá API, camera hay micro) thì chạy:

```powershell
.venv\Scripts\python bieu_cam.py
```

Bấm phím bất kỳ để sang mặt kế tiếp, `q` để thoát. Màn OLED 128x64 hiện bản đen trắng của các mặt này.

## Bước 2: đấu dây vào Raspberry Pi 5

Rút nguồn trước khi cắm. Số chân là số vật lý trên hàng 40 chân.

| Từ | Đến chân Pi |
|---|---|
| OLED VCC | 1 (3.3V) |
| OLED GND | 6 (GND) |
| OLED SDA | 3 (GPIO2) |
| OLED SCL | 5 (GPIO3) |
| Servo dây đỏ | 2 (5V) |
| Servo dây nâu | 14 (GND) |
| Servo dây cam | 12 (GPIO18) |

Webcam và USB sound card cắm vào cổng USB. Loa cắm vào USB sound card, dây nguồn của loa cắm vào một cổng USB khác.

## Bước 3: cài trên Pi (Raspberry Pi OS 64-bit)

```bash
sudo apt update
sudo apt install -y python3-venv python3-gpiozero python3-lgpio libportaudio2 flac libgl1
sudo raspi-config nonint do_i2c 0
python3 -m venv --system-site-packages .venv
.venv/bin/pip install -r requirements.txt
.venv/bin/python tai_model.py
nano khoa_api.txt   # dán khoá Gemini vào rồi lưu
.venv/bin/python robot.py
```

Trong `config.py`, đổi `DUNG_OLED = True` và `DUNG_SERVO = True`.
Chọn USB sound card làm loa mặc định bằng biểu tượng loa trên màn hình Pi.

## Chi phí hằng tháng

Mặc định robot dùng Gemini Helium (`gemini-helium`) gói miễn phí nên bộ não không tốn tiền. Google giới hạn số câu mỗi phút và mỗi ngày,
không công bố con số; xem hạn mức của bạn tại <https://aistudio.google.com/rate-limit>. Khi model chính hết lượt, quá tải hoặc chậm quá 10 giây,
robot tự hỏi lần lượt các model dự phòng (`MODEL_DU_PHONG`), hết cả thì robot báo và phải chờ.

Nếu chuyển sang Claude, ước lượng cho 50 câu mỗi ngày, tỉ giá khoảng 26.000 đồng/USD:

| Model trong `config.py` | Mỗi tháng |
|---|---:|
| `claude-opus-5-6` (thông minh hơn) | khoảng 500.000 đồng |
| `claude-haiku-5-5` (rẻ) | khoảng 15.000 đồng |

Mỗi câu hỏi đều gửi kèm những điều robot đã nhớ. Cứ 10 điều thì Opus tốn thêm tối đa khoảng 70.000 đồng
mỗi tháng (Haiku khoảng 2.000 đồng). Robot nhớ tối đa 100 điều, chỉnh ở `SO_DIEU_NHO`.

Giọng đọc chạy ngay trên máy (Piper, giọng `vais1000`), miễn phí và không cần mạng. Nhận dạng giọng nói
(Google) và giọng đọc dự phòng (Microsoft Edge, Google) dùng cổng miễn phí không chính thức.
Chúng hợp để chơi ở nhà, nhưng có thể bị giới hạn hoặc ngừng bất cứ lúc nào.

## Dữ liệu đi đâu

- Khuôn mặt: xử lý trên máy, chỉ lưu dãy số trong `nguoi_nha.json`, không lưu ảnh.
- Giọng nói: gửi tới Google để chuyển thành chữ.
- Điều được dạy và 20 tin nhắn gần nhất: lưu dạng chữ trong `tri_nho.json` trên máy, ai mở được máy là đọc
  được. Chúng được gửi tới Google (hoặc Anthropic nếu dùng Claude) kèm mỗi câu hỏi. Muốn xoá sạch thì tắt robot rồi xoá file này.
- "Quên mặt tôi" chỉ xoá khuôn mặt, không xoá những điều đã dạy.
- Câu hỏi, tên người nói và ảnh (chỉ khi câu nói cần nhìn): gửi tới Google.
  Ở gói miễn phí, Google dùng nội dung này để cải thiện sản phẩm và người của Google có thể đọc. Google dặn không gửi
  thông tin riêng tư hay nhạy cảm, và chỉ cho người từ 18 tuổi dùng, không cho ứng dụng mà người dưới 18 tuổi
  có thể dùng ([điều khoản](https://aistudio.google.com/docs/terms)).
  Nếu dùng Claude thì gửi tới Anthropic; model Opus 5.6 yêu cầu lưu dữ liệu 30 ngày.
- Câu trả lời: đọc ngay trên máy. Chỉ khi giọng trên máy bị lỗi, hoặc bạn đặt `GIONG_MAY = False`,
  câu trả lời mới gửi tới Microsoft hay Google để tạo giọng.

Nhận mặt bằng camera thường có thể bị đánh lừa bằng ảnh chụp. Đừng dùng robot này để mở cửa.

## Hay gặp

| Hiện tượng | Cách sửa trong `config.py` |
|---|---|
| Không mở được camera | `CAMERA = 1` |
| Nhận nhầm người này thành người kia | tăng `NGUONG_GIONG` lên 0.45 |
| Người quen mà cứ bị hỏi tên | giảm `NGUONG_GIONG` xuống 0.36 |
| Muốn giọng trẻ hơn hoặc trầm hơn | chỉnh `CAO_DO_MAY` (1.2 là giọng bé gái, 1.0 là giọng gốc, trên 1.3 thì khó nghe rõ chữ) |
| Muốn nói nhẹ hơn, hoặc to và nhanh hơn | chỉnh `AM_LUONG_MAY` và `TOC_DO_MAY` |
| Nhạc to quá, robot không nghe được lệnh dừng | giảm `AM_LUONG_NHAC` |
| Muốn quay lại giọng Microsoft | `GIONG_MAY = False` |
| Đầu quay ngược hướng | `SERVO_NGUOC = True` |
| Quên nhìn khi được hỏi về đồ vật | `LUON_GUI_ANH = True` (gửi nhiều ảnh hơn, mau hết lượt hơn) |

Bộ giọng `vais1000` dùng dữ liệu VAIS-1000, giấy phép [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

Kiểm tra phần logic: `python -m unittest`
