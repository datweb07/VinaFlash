# Báo cáo: VinaFlash trên macOS, iOS, Linux

Ngày 27/12/2026. **Chưa nền tảng mới nào phát hành được.** Mã đã viết xong và biên dịch được, nhưng chưa chạy lần nào trên máy Mac, iPhone hay máy ảo. Muốn chạy phải đẩy code lên GitHub, việc này bạn đã dặn không làm.

## 1. Kết luận

| Nền tảng | Tình trạng |
|---|---|
| Android | Vẫn biên dịch được. Không dựng APK, chưa cài thử lại |
| Windows | Dựng được, đã chạy thử trọn một bài học và phím tắt mới |
| macOS | **Chưa phát hành được.** Mã xong, chưa dựng thật |
| iOS, iPadOS | **Chưa phát hành được.** Mã xong, chưa dựng thật |
| Linux | **Dừng.** Thư viện cần dùng còn là bản thử, xem [LINUX.md](LINUX.md) |

Đã kiểm trên máy này:

| Kiểm | Kết quả |
|---|---|
| Toàn bộ test | 720 đạt, 0 lỗi (trước đợt này 690) |
| Android, biên dịch mã | Đạt |
| Windows, dựng bản Debug | Đạt |
| iOS và macOS, kiểm kiểu mã C# với gói giả | Đạt. Không thay được một lần dựng thật |
| Trang web, kiểm kiểu | Đạt |
| Windows: phím 2, Enter, Enter, Esc bằng phím thật | Chọn đáp án, kiểm tra, sang câu, hỏi trước khi thoát |
| Windows: học hết một bài 8 câu bằng kịch bản | Tới cuối bài, không lỗi |
| Trang tải với dữ liệu giả, giả làm Mac, iPhone, Linux | Đúng nút đứng đầu; Linux báo chưa có bản |
| Các workflow và script đóng gói | Đúng cú pháp. **Chưa chạy lần nào** |

## 2. Ảnh

Chưa có ảnh macOS và iOS. Workflow **Thử macOS và iOS** sẽ tự chụp 11 màn trên iPhone và iPad, 7 màn trên Mac, và quay phim trọn một bài học trên iPhone, iPad.

## 3. Khác gì so với Android

Bảng đầy đủ: [MA_TRAN_TINH_NANG.md](MA_TRAN_TINH_NANG.md). Tóm tắt theo thiết kế:

- **Mac**: có phím tắt, thanh thực đơn, nội dung gom giữa. Không rung, không tiện ích, không thông báo đẩy. Nạp tiền bằng QR lớn.
- **iPhone, iPad**: vuốt cạnh để quay lại. Không tiện ích, không thông báo đẩy. iPad không rung.
- **Cả hai**: nhắc học hẹn trước 14 ngày. Quá 14 ngày không mở app thì hết nhắc.
- **Windows có thay đổi nhỏ**: thêm phím tắt trong bài, ẩn công tắc Rung và mục tiện ích vốn bấm vào không có gì.

## 4. Chưa kiểm trên máy thật

Tất cả mọi thứ trên macOS và iOS. Chạy trên máy ảo cũng **không** phải là đã thử trên iPhone hay Mac thật. Phải nhờ người có máy thử:

**Mac**
- [ ] Cài từ `.dmg`, mở theo hướng dẫn Open Anyway
- [ ] Đăng nhập, thoát, mở lại vẫn còn đăng nhập; cài đè bản mới vẫn còn
- [ ] Micro: xin quyền đúng một lần, nhận ra câu nói; hỏi lại hay không sau khi cập nhật
- [ ] Đóng cửa sổ, mở lại, nhớ vị trí; thanh thực đơn hiện tiếng Việt
- [ ] Phím tắt, VoiceOver, máy chip Intel

**iPhone, iPad**
- [ ] Cài bằng AltStore hoặc Sideloadly, làm mới sau 7 ngày vẫn còn dữ liệu
- [ ] Rung, nút im lặng, giọng đọc, đang nghe nhạc thì nhạc có bị ngắt không
- [ ] Vuốt cạnh giữa bài học có hỏi trước không
- [ ] Bàn phím không che ô trả lời, không tự sửa chữ tiếng Anh
- [ ] Nhắc học đúng giờ khi app đã đóng
- [ ] Nút mở ứng dụng ngân hàng
- [ ] Xoay iPad, chữ lớn, 20 phút dùng liên tục

**Android**: cài đè lên bản cũ và đi qua các màn chính, vì có sửa mã dùng chung.

## 5. Việc của bạn, đúng thứ tự

1. Xem thay đổi, rồi tự tạo nhánh `da-nen-tang`, commit và đẩy lên. Nhánh này chỉ kích hoạt workflow thử, không triển khai, không phát hành.
2. Mở tab **Actions → Thử macOS và iOS**. Lần đầu rất có thể đỏ, vì đây là lần dựng thật đầu tiên. Gửi lại dòng lỗi để sửa tiếp.
3. Khi xanh: tải ảnh ở mục Artifacts, xem từng ảnh.
4. Nhờ người có Mac và iPhone thử danh sách ở mục 4, dùng tệp trong Artifacts.
5. Gộp vào `main`. Triển khai máy chủ và trang web **trước** khi ra app.
6. Tăng `ApplicationDisplayVersion`, gắn thẻ như [hướng dẫn phát hành](../HUONG_DAN_PHAT_HANH.md).

**Chưa muốn đưa bản Mac, iPhone tới người dùng thì đừng gắn thẻ mới khi các phần này đã vào `main`**: workflow phát hành sẽ tự kèm hai tệp đó nếu dựng được.

### Những thứ cần tải mà tôi đã dừng lại

| Để làm gì | Cần tải | Tải ở đâu |
|---|---|---|
| Dựng macOS, iOS | `SkiaSharp.NativeAssets.iOS`, `SkiaSharp.NativeAssets.MacCatalyst` 3.119.1, `SQLitePCLRaw.provider.sqlite3`, `System.Runtime.InteropServices.NFloat.Internal` | GitHub Actions tự tải khi chạy. Máy bạn không cần |
| Thử Linux | `Avalonia.Controls.Maui.Desktop`, `.Essentials`, `.SkiaSharp.Views`, và Ubuntu cho WSL | Máy này. Chỉ tải khi muốn thử lại Linux |

## 6. Nếu có 99 USD

Mac mở được ngay không cần Open Anyway; iPhone có TestFlight và App Store. Từng bước ở [APP_STORE.md](APP_STORE.md): tạo khóa, điền 8 secret, workflow tự nhận. Thông báo đẩy trên iOS phải viết thêm.

## 7. Quyết định tự chọn

Đầy đủ ở [QUYET_DINH.md](QUYET_DINH.md). Bốn điều nên xem lại:

- Khóa đăng nhập trên Mac có tệp dự phòng mã hóa, chìa nằm cùng máy. An toàn hơn để trần, kém Keychain.
- Bản Mac không bật App Sandbox.
- Xcode bị ghim ở 26.6. Lên 27 phải sửa mã trước.
- Đã sửa ô "pre-release" vốn không có tác dụng trong workflow phát hành.
