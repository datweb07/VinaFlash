# Báo cáo 1.8.0

**Android: phát hành được.** Đúng APK sẽ giao đã chạy trên điện thoại với máy chủ thật, không văng lần nào. Điểm yếu còn lại nằm ở máy chủ: gói miễn phí của Render tự ngủ, người đầu tiên sau lúc vắng chờ gần một phút.
**Bông: dùng được trên Android và Windows** với máy chủ ở laptop. Trên máy chủ thật, bản A trả lời và sửa lỗi đúng, có tiếng sau khoảng 2 giây khi máy chủ đang thức.
**API và web đã triển khai ngày 30/12/2026.** AI Gia sư đã bật trong trang quản trị.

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
- Các số trên đi thẳng từ máy tới laptop.

### Qua máy chủ thật, bản A, 30/12/2026

Mốc cuối là lúc Android bắt đầu phát giọng đọc, lấy từ nhật ký âm thanh của máy.

| Cấu hình | Cách | Từng lượt, giây |
|---|---|---|
| Helium đứng đầu, chờ 4 giây | Gõ | 5,8; 1,9; 6,3 |
| Helium đứng đầu, chờ 4 giây | Nói | 3,9; 6,1; 1,5; 2,8; 6,0 |
| **3.1 Flash Lite đứng đầu, chờ 2 giây (đang dùng)** | Nói | 1,7; 2,0; 1,7 |
| Như trên, câu đầu ngay sau khi triển khai lại | Gõ | 17,0 |
| Như trên, sau 20 phút để yên | Gõ | 53,6 |

Cấu hình đang dùng mới đo ba lượt lúc máy chủ thức, nên coi là dấu hiệu tốt chứ chưa phải số chắc. Lượt 17 giây có lẽ do máy chủ vừa khởi động, chưa chứng minh.

Vì sao trước đó chậm: giữa 4,9 giây, mong muốn dưới 2,5. Trang quản trị ghi 9 lượt nhưng Google bị gọi 13 lần: Helium 4, 3.5 Flash Lite 4, 3.1 Flash Lite 5. Bốn lần gọi hỏng khớp với bốn lượt khoảng 6 giây: máy chủ chờ một mô hình tối đa 4 giây rồi mới chuyển. Chữ đầu của các lần gọi được: Helium 2,4 giây, 3.5 Flash Lite 0,7, 3.1 Flash Lite 0,9.

## 2. Hạn mức

Cả app có 1.020 lượt mỗi ngày: 20 Helium, 500 mỗi Flash Lite. Đủ cho 68 người dùng hết 15 lượt, hoặc khoảng 200 người nói 5 lượt. Tối đa 35 lượt mỗi phút, khoảng 10 người nói cùng lúc. Lượt mới có lúc 15 giờ, mùa hè là 14 giờ. Hết lượt thì Bông đi ngủ và ghi giờ dậy.

Đợt này đã dùng: Helium 5 trên 12, 3.5 Flash Lite 37 trên 40, 3.1 Flash Lite 8 trên 40.

## 3. Android đã thử gì

249 ca: 167 đạt, 13 đã sửa và thử lại, 65 chưa thử, 4 không áp dụng. Từng ca ở [MA_TRAN.csv](MA_TRAN.csv).

| Nhóm | Chạy trên | Kết quả |
|---|---|---|
| Chào mừng, học bài, 8 dạng câu, ôn thẻ, mất mạng, đồng bộ, bạn bè, giao diện | Bản B, máy ảo | Đạt. Một bài trọn 8 dạng câu làm lại trên điện thoại: đạt |
| Bông: gõ, nói, rảnh tay, trí nhớ, lỗi, hết lượt | Bản B, điện thoại | Đạt, 8 lỗi đã sửa. Nghe đúng 25 trên 30 câu, phát từ loa laptop |
| Nạp và gói học | Bản B, điện thoại, webhook giả | Đạt. Ngân hàng thật chưa thử |
| Cập nhật trong app, nâng cấp từ 1.5.0 và 1.7.0 | Bản B, máy ảo | Đạt, giữ nguyên dữ liệu |
| Luyện nói theo mẫu | Bản B, điện thoại | 6 trên 8 câu qua loa laptop |
| Tài khoản, quyền riêng tư | Bản B, điện thoại | Xuất dữ liệu, đăng xuất hết: đạt. Đặt mật khẩu, xóa tài khoản, hồ sơ công khai: chưa thử |
| **Ca cốt lõi trên bản A** | Điện thoại, máy chủ thật | Mở app, học bài, luyện nói, ôn thẻ, mất mạng rồi đồng bộ, trang nạp, Bông: đạt |
| Windows | Bản thử, laptop | Gõ, nói 6 trên 6 câu, Nói theo mẫu, 7 màn khác: đạt |

Phần sửa cuối cùng (hoạt ảnh nền, ô email, khung tiêu điểm) đã chạy trên điện thoại ở bản B, nhưng **chưa chạy lại trọn mười ca cốt lõi sau đó**. Bạn đã bảo dừng ở điểm này.

41 lỗi đã ghi ở [LOI.md](LOI.md). Không còn lỗi Chặn hay Nặng đã biết trong app. Bông chậm trên máy chủ thật (L38) đã sửa bằng cấu hình. Còn lại: bộ nhớ tăng chậm khi dùng liên tục rất lâu (L33), câu sai trong bài học không vào Sổ lỗi sai (L35, có từ bản cũ).

**Tốc độ mở app không nhanh hơn 1.5.0**: 5,2 giây so với 5,09 giây. Vì vậy phần "Có gì mới" không nói app mở nhanh hơn.

## 4. Lỗi chỉ gặp ở bản Release

Không thấy lỗi nào chỉ có ở Release. Mọi lượt thử trên máy đều là Release ký khóa thật, nên cũng chưa so với Debug.

## 5. Chưa chứng minh được

- Cài bản A đè lên bản đang phát hành trên điện thoại thật. Bản B đã nâng cấp được từ 1.5.0 và 1.7.0 trên máy ảo, và chữ ký bản A trùng 1.7.0.
- Trang Gói học với tài khoản thật: mục này không hiện, có vẻ máy chủ chưa mở bán gói.
- Giọng người thật: mọi câu thử là giọng máy phát qua loa.
- Điện thoại khác ngoài OPPO CPH2407; pin và độ nóng; cuộc gọi đến; dữ liệu di động; máy đầy bộ nhớ.
- Ngân hàng thật, thông báo đẩy thật.

## 6. Tài khoản thật và điện thoại của bạn

- **Tài khoản thật**: bạn tự đăng nhập, tự khai năm sinh và tự đồng ý. Thử trên đó: một bài học (18 XP), 3 thẻ ôn, 14 lượt Bông. Không mua, không tạo đơn, không nhắn ai.
- **Bản thử VinaFlash vẫn còn trên điện thoại** vì máy đã rút cáp trước lúc dọn. Gỡ tay ở bước 1 bên dưới.
- Hai lần kịch bản đi quá phạm vi. Một lần nó vuốt trên màn hình chính và mở ô tìm kiếm của máy, không bấm gì trong đó. Một lần bảng chia sẻ của máy mở ra và bị chụp lại, có tên vài người trong danh bạ chat của bạn; tôi đóng bằng phím quay lại và xóa ảnh ngay.
- Nguyên nhân: từ sau lần app treo sáng nay, bước kiểm "app có ở trên cùng không" của tôi đọc nhầm dữ liệu cũ nên không chặn được. Đã sửa và thử lại.
- Trong lúc thử có lệnh giữ màn hình sáng, đã tắt.
- Trên laptop còn ba thư mục tôi tạo mà chưa xóa được vì bị kiểm tra an toàn chặn, khoảng 7,7 GB: `dist\android-thu`, `D:\vf-cu`, `src\VinaFlash.Mobile\obj\relcheck`. Git không theo dõi thư mục nào trong ba thư mục này. Xóa được hết.

## 7. Việc của bạn, theo thứ tự

Bước 2 tới 7 đã làm xong ngày 30/12/2026. Còn bước 1 (nếu chưa gỡ) và bước 8.

1. **Gỡ bản thử**: trên điện thoại, giữ biểu tượng VinaFlash bản thử (gói `com.vinaflash.mobile.dev`), chọn Gỡ cài đặt.
2. **Cắm lại điện thoại, cài** `dist\android\VinaFlash-android-arm64-1.8.0.apk`, mở app, học một bài với tư cách khách.
3. **Biến trên Render**: dashboard.render.com, service API, Environment. Xóa `AiTutor__Model` và `AiTutor__ThinkingLevel` nếu có. `AiTutor__Models` để trống là dùng mặc định. So hạn mức mặc định với trang hạn mức trong Google AI Studio.
4. **Commit và push `main`. Đây chính là bước triển khai API**: CI xanh thì "Deploy API" tự cập nhật database thật rồi triển khai. Chưa muốn triển khai thì đừng push vào `main`. Bước này thêm ba bảng `ai_model_days`, `ai_model_calls`, `ai_memories` và hai cột mới, không sửa bảng cũ. App 1.5.0 và 1.7.0 chạy được với API mới, đã thử ở máy.
5. **Triển khai web** trên Vercel, nếu nó chưa tự chạy sau khi push.
6. **Trang quản trị**, Tính năng: bật AI Gia sư nếu đang tắt.
7. **Làm** [SAU_TRIEN_KHAI.md](SAU_TRIEN_KHAI.md). Có lỗi thì dừng ở đây.
8. **Phát hành**: GitHub, Actions, "Release Installers", Run workflow, tích **Chỉ Android**. Đừng gắn thẻ `v1.8.0` bằng tay trước đó: gắn thẻ sẽ dựng cả Windows, macOS, iOS. Nội dung dán ở [mo-ta.md](../phat-hanh/v1.8.0/mo-ta.md).

APK dựng ở máy không gửi báo lỗi về Sentry vì máy này không có `SENTRY_DSN`. Bản do GitHub dựng thì có, nên phát hành bằng bước 8 tốt hơn là tải tay hai tệp này lên.
