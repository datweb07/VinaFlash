# Báo cáo 1.8.0

**Android: đã dựng xong hai APK, nhưng chưa nên phát hành ngay.** Đúng tệp sẽ giao (bản A, nối máy chủ thật) chưa chạy lần nào trên điện thoại. Cài thử theo [SAU_TRIEN_KHAI.md](SAU_TRIEN_KHAI.md) khoảng 15 phút rồi hãy phát hành.
**Bông: dùng được trên Android và Windows** với máy chủ ở laptop, cả Gemini thật lẫn giả. Chưa thử với máy chủ thật.
**Phải triển khai trước: API và database, rồi web, app sau cùng.** API cũ không có phần của Bông.

Bộ kiểm thử tự động: 1.015 đạt trong lần chạy cuối, 1 ca hỏng vì danh sách trong test đã cũ. Sửa danh sách rồi chạy lại nhóm đó: 31 trên 31 đạt.

## 1. Độ trễ

Mili giây từ lúc bấm Gửi. Giữa / gần chậm nhất (p95).

| Máy, mô hình | Số lượt | Chữ hiện ra | Tiếng đầu tiên |
|---|---|---|---|
| Android, gõ, Gemini 3.5 Flash Lite thật | 6 | 910 / 1.106 | 1.118 / 1.191 |
| Android, nói, Gemini 3.5 Flash Lite thật | 6 | 1.328 / 1.383 | 1.439 / 1.493 |
| Android, gõ, Google giả | 10 | 710 / 922 | 826 / 876 |
| Android, nói, Google giả | 12 | 916 / 955 | 903 / 1.324 |
| Windows, gõ, Google giả | | | 491 / 574 |
| Windows, nói, Google giả | | | 561 / 668 |
| Helium trước, rồi chuyển mô hình | | | 2.149 tới 2.639; lúc Google chập chờn 5.200 tới 6.600 |

- **Chậm nhất là chờ chữ đầu tiên từ Google.** Bông đổi nét mặt sau 2 tới 34 ms nên không có cảm giác treo.
- Lượt đầu tiên sau khi mở app chậm hơn: 1.835 ms ở lượt đo thật.
- Mở micro: Android 268 tới 363 ms. Windows 571 tới 752 ms; lần kiểm cuối là 1.064 tới 1.221 ms khi Bông đang nói dở.
- Số đo đi thẳng từ máy tới laptop. **Qua Render sẽ chậm hơn, chưa đo.**

## 2. Hạn mức

Cả app có 1.020 lượt mỗi ngày: 20 Helium, 500 mỗi Flash Lite. Đủ cho 68 người dùng hết 15 lượt, hoặc khoảng 200 người nói 5 lượt. Tối đa 35 lượt mỗi phút, khoảng 10 người nói cùng lúc. Lượt mới có lúc 15 giờ, mùa hè là 14 giờ. Hết lượt thì Bông đi ngủ và ghi giờ dậy.

Đợt này đã dùng: Helium 5 trên 12, 3.5 Flash Lite 37 trên 40, 3.1 Flash Lite 8 trên 40.

## 3. Android đã thử gì

249 ca: 160 đạt, 12 đã sửa và thử lại, 74 chưa thử, 3 không áp dụng. Từng ca ở [MA_TRAN.csv](MA_TRAN.csv).

| Nhóm | Chạy trên | Kết quả |
|---|---|---|
| Chào mừng, học bài, 8 dạng câu, ôn thẻ, mất mạng, đồng bộ, bạn bè, giao diện | Bản B, máy ảo | Đạt. Một bài trọn 8 dạng câu làm lại trên điện thoại: đạt |
| Bông: gõ, nói, rảnh tay, trí nhớ, lỗi, hết lượt | Bản B, điện thoại | Đạt, 8 lỗi đã sửa. Nghe đúng 25 trên 30 câu, phát từ loa laptop |
| Nạp và gói học | Bản B, điện thoại, webhook giả | Đạt. Ngân hàng thật chưa thử |
| Cập nhật trong app, nâng cấp từ 1.5.0 và 1.7.0 | Bản B, máy ảo | Đạt, giữ nguyên dữ liệu |
| Luyện nói theo mẫu | Bản B, điện thoại | 6 trên 8 câu qua loa laptop |
| Tài khoản, quyền riêng tư | Bản B, điện thoại | Xuất dữ liệu, đăng xuất hết: đạt. Đặt mật khẩu, xóa tài khoản, hồ sơ công khai: chưa thử |
| **Mười ca cốt lõi trên bản A** | | **Chưa thử** |
| Windows | Bản thử, laptop | Gõ, nói 6 trên 6 câu, Nói theo mẫu, 7 màn khác: đạt |

Phần sửa cuối cùng (hoạt ảnh nền, ô email, khung tiêu điểm) đã chạy trên điện thoại ở bản B, nhưng **chưa chạy lại trọn mười ca cốt lõi sau đó**. Bạn đã bảo dừng ở điểm này.

37 lỗi đã ghi ở [LOI.md](LOI.md). Không còn lỗi Chặn hay Nặng đã biết. Còn lại: bộ nhớ tăng chậm khi dùng liên tục rất lâu (L33), câu sai trong bài học không vào Sổ lỗi sai (L35, có từ bản cũ).

**Tốc độ mở app không nhanh hơn 1.5.0**: 5,2 giây so với 5,09 giây. Vì vậy phần "Có gì mới" không nói app mở nhanh hơn.

## 4. Lỗi chỉ gặp ở bản Release

Không thấy lỗi nào chỉ có ở Release. Mọi lượt thử trên máy đều là Release ký khóa thật, nên cũng chưa so với Debug.

## 5. Chưa chứng minh được

- Bản A trên điện thoại, và Bông trên máy chủ thật.
- Giọng người thật: mọi câu thử là giọng máy phát qua loa.
- Điện thoại khác ngoài OPPO CPH2407; pin và độ nóng; cuộc gọi đến; dữ liệu di động; máy đầy bộ nhớ.
- Ngân hàng thật, thông báo đẩy thật.

## 6. Tài khoản thật và điện thoại của bạn

- **Tài khoản thật không đổi gì.** App thật không có trên điện thoại, tôi không đăng nhập và không tạo đơn nào.
- **Bản thử VinaFlash vẫn còn trên điện thoại** vì máy đã rút cáp trước lúc dọn. Gỡ tay ở bước 1 bên dưới.
- Hai lần kịch bản đi quá phạm vi. Một lần nó vuốt trên màn hình chính và mở ô tìm kiếm của máy, không bấm gì trong đó. Một lần bảng chia sẻ của máy mở ra và bị chụp lại, có tên vài người trong danh bạ chat của bạn; tôi đóng bằng phím quay lại và xóa ảnh ngay.
- Nguyên nhân: từ sau lần app treo sáng nay, bước kiểm "app có ở trên cùng không" của tôi đọc nhầm dữ liệu cũ nên không chặn được. Đã sửa và thử lại.
- Trong lúc thử có lệnh giữ màn hình sáng, đã tắt.
- Trên laptop còn ba thư mục tôi tạo mà chưa xóa được vì bị kiểm tra an toàn chặn, khoảng 7,7 GB: `dist\android-thu`, `D:\vf-cu`, `src\VinaFlash.Mobile\obj\relcheck`. Git không theo dõi thư mục nào trong ba thư mục này. Xóa được hết.

## 7. Việc của bạn, theo thứ tự

1. **Gỡ bản thử**: trên điện thoại, giữ biểu tượng VinaFlash bản thử (gói `com.vinaflash.mobile.dev`), chọn Gỡ cài đặt.
2. **Cắm lại điện thoại, cài** `dist\android\VinaFlash-android-arm64-1.8.0.apk`, mở app, học một bài với tư cách khách.
3. **Biến trên Render**: dashboard.render.com, service API, Environment. Xóa `AiTutor__Model` và `AiTutor__ThinkingLevel` nếu có. `AiTutor__Models` để trống là dùng mặc định. So hạn mức mặc định với trang hạn mức trong Google AI Studio.
4. **Commit và push `main`. Đây chính là bước triển khai API**: CI xanh thì "Deploy API" tự cập nhật database thật rồi triển khai. Chưa muốn triển khai thì đừng push vào `main`. Bước này thêm ba bảng `ai_model_days`, `ai_model_calls`, `ai_memories` và hai cột mới, không sửa bảng cũ. App 1.5.0 và 1.7.0 chạy được với API mới, đã thử ở máy.
5. **Triển khai web** trên Vercel, nếu nó chưa tự chạy sau khi push.
6. **Trang quản trị**, Tính năng: bật AI Gia sư nếu đang tắt.
7. **Làm** [SAU_TRIEN_KHAI.md](SAU_TRIEN_KHAI.md). Có lỗi thì dừng ở đây.
8. **Phát hành**: GitHub, Actions, "Release Installers", Run workflow, tích **Chỉ Android**. Đừng gắn thẻ `v1.8.0` bằng tay trước đó: gắn thẻ sẽ dựng cả Windows, macOS, iOS. Nội dung dán ở [mo-ta.md](../phat-hanh/v1.8.0/mo-ta.md).

APK dựng ở máy không gửi báo lỗi về Sentry vì máy này không có `SENTRY_DSN`. Bản do GitHub dựng thì có, nên phát hành bằng bước 8 tốt hơn là tải tay hai tệp này lên.
