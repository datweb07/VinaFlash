# Quyết định tự chọn

Những chỗ đề bài để ngỏ và lý do chọn. Muốn đổi thì xem cột cuối.

| Việc | Đã chọn | Vì sao | Đổi ở đâu |
|---|---|---|---|
| Số kim cương mỗi gói | 19.000 đ: 100, 49.000 đ: 280, 99.000 đ: 600 | Món rẻ nhất 20 đến 25 kim cương; gói lớn lợi hơn khoảng 13% | Trang quản trị, mục Nạp tiền |
| Hoàn tiền | 7 ngày, khi chưa dùng số kim cương vừa nạp | Ngắn gọn, dễ kiểm | Trang `/refund` và chữ trong app |
| Tiền tới sau khi đơn hết giờ hoặc bị hủy | Vẫn cộng | Người dùng đã trả tiền thật | `PaymentService` |
| Chuyển thiếu | Giữ đơn, chuyển thêm cho đủ với cùng nội dung là cộng | Không phải hoàn tay | `PaymentService` |
| Chuyển thừa | Cộng đúng gói, phần thừa hiện ở trang quản trị | Không tự đoán ý người mua | Trang quản trị |
| Bài bỏ qua nhờ kiểm tra đầu vào | Ghi "Đã bỏ qua", vẫn mở, không tính là đã học | Dấu hoàn thành phải là thật | `placement_skips` |
| Báo lỗi Sentry | Tự gửi bằng đoạn mã nhỏ, không dùng SDK | App nhẹ hơn, biết chắc dữ liệu nào rời máy | `ErrorReporter` |
| Turnstile | Chỉ ở các form trên web | App không có trình duyệt để giải, thêm vào sẽ chặn app cũ | `TurnstileHumanCheck` |
| Form góp ý trên web | Chỉ mở khi có cả Turnstile và email | Không để hộp thư mở cho bot | `/feedback` |
| Mô hình AI mặc định | `gemini-3.6-flash` | Bản cũ 2.0 Flash đã ngừng từ 01/06/2026 | `AiTutor__Model` |
| Số phiên bản | Chỉ một chỗ: `ApplicationDisplayVersion` trong csproj, hiện là 1.2.0 | Thẻ Git lệch số thì workflow dừng | csproj |
| Trang chủ web | Người chưa đăng nhập vào `/` thì sang `/about` | Cửa hàng cần một trang giới thiệu công khai | `middleware.ts` |
| Bản thử trên điện thoại | Tên gói `com.vinaflash.mobile.dev`, liên kết `vinaflashdev://` | Cài song song, không tranh liên kết với bản thật | `-p:VfDev=true` |
| Công cụ phòng thử trên Android | Nhận kịch bản và cỡ chữ qua lệnh mở app, chỉ trong bản `VfLab` | Thử chữ 130% mà không đổi cài đặt máy | `MainActivity.ApplyLab` |
| Lề hệ thống | Đặt sẵn khi trang gắn vào cửa sổ, MAUI tính lại ra cùng số | MAUI đặt trễ một lượt vẽ, máy yếu thấy trang nhảy | `EarlyInsets` |
| Loại chip của APK | `-p:VfAndroid=arm64` hoặc `universal` | Truyền `RuntimeIdentifiers` ở dòng lệnh làm hỏng các dự án thư viện | csproj |
| Samsung Galaxy Store | Bỏ qua | Không nhận app phân phối ở Việt Nam từ 30/09/2026 | |
| Tài liệu giữ thêm ngoài năm tài liệu chính | `PRODUCTION_PLAN.md`, `GD3_BANG_KIEM.md`, `INTERVIEW_AND_CV_GUIDE.md`, `ASSET_LICENSES.md` và các thư mục nhật ký | Có nội dung riêng, không trùng | `docs/` |
| Sao lưu database định kỳ | Không làm, theo yêu cầu của bạn | Dùng thẳng Neon | |
| Bot tự nâng cấp thư viện (Dependabot) | Không dùng, theo yêu cầu của bạn | Mở quá nhiều PR và lượt chạy | `.github/dependabot.yml` đã xóa |
| Quét mã CodeQL | Không dùng, theo yêu cầu của bạn | Bớt lượt chạy trên GitHub | `.github/workflows/codeql.yml` đã xóa |
