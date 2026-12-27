# Báo cáo: VinaFlash trên macOS, iOS, Linux

Ngày 27/12/2026. **Chưa nền tảng mới nào phát hành được.** Đã dựng được cả hai trên GitHub. Bản Mac chạy hết một bài học trên máy ảo; bản iOS sập giữa bài ở lần chạy đầu, sửa xong thì chạy hết. Cả hai **chưa thử trên máy thật**.

## 1. Kết luận

| Nền tảng | Tình trạng |
|---|---|
| Android | APK Release bản thử chạy trên điện thoại thật (Android 14), học trọn một bài. Chưa thử cài đè lên 1.3.0 và chưa thử phần cần máy chủ |
| Windows | Dựng được, đã chạy thử trọn một bài học và phím tắt mới |
| macOS | **Chưa phát hành được.** Dựng được, học hết một bài trên máy ảo, đã xem ảnh. Chưa thử máy thật |
| iOS, iPadOS | **Chưa phát hành được.** Bản Release dựng được; bản thử học hết một bài trên bốn loại máy ảo, đã xem ảnh. Chưa thử máy thật |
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
| Các workflow và script đóng gói | `platform-check.yml` và script đóng gói đã chạy. Phần Apple trong `release-clients.yml` **chưa chạy lần nào** |

## 2. Ảnh

Ảnh nằm trong Artifacts của lần chạy. Đã xem 73 tấm ngày 27/12/2026 và sửa lỗi hiển thị; **chưa chụp lại sau khi sửa**. Workflow **Thử macOS và iOS** tự chụp 11 màn trên iPhone và iPad, 7 màn trên Mac, và quay phim trọn một bài học trên iPhone, iPad.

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

1. Commit bản sửa và đẩy lên nhánh `da-nen-tang`. Nhánh này chỉ kích hoạt workflow thử, không triển khai, không phát hành.
2. Mở tab **Actions → Thử macOS và iOS**. Còn đỏ thì chép lại nhật ký: từ bản này nhật ký tự in chỗ app sập.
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
