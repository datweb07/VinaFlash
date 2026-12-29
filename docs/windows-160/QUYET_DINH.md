# Quyết định trong đợt 1.6.0

| Chỗ chưa rõ | Đã chọn | Lý do |
|---|---|---|
| `git status` đầu buổi | Nhánh `main`, commit `f2f359c`, cây sạch | Không có phần nào đang sửa dở |
| Bản VinaFlash đang cài | Máy không có bản nào (Appx, EXE, thư mục dữ liệu đều không) | Đã kiểm bằng `Get-AppxPackage`, danh sách gỡ cài, tiến trình |
| Name, Publisher của Store | Lấy từ hai gói 1.4.0 và 1.4.1 bạn đã dựng trong `dist/store` | `gh` chưa cài, máy không có bản Store. Hai gói trùng nhau từng chữ nên không phải đoán |
| `SENTRY_DSN` | Để trống | Không đọc được Variables. Gói 1.4.1 cũng để trống và mã coi đây là biến tùy chọn |
| MSIX thử | Đăng ký thư mục gói (chế độ nhà phát triển đang bật sẵn), không cài chứng thư | Không cần quyền quản trị, không thêm chứng thư vào máy |
| Windows Sandbox | Không có, không bật | Đúng yêu cầu. Mục "máy sạch" ghi chưa thử |
| Nội dung trải hết màn hình rộng | Gom về 760 như bản macOS | Ở 1920 px nút dài 1.870 px. Dùng lại cơ chế có sẵn, không thiết kế mới |
| Cỡ cửa sổ nhỏ nhất | 420×440 | macOS dùng 420×640 nhưng laptop 1366×768 phóng 150% chỉ cao 512 |
| Bước xin nhắc học trên Windows | Bỏ qua | Máy không tự nhắc được; xin phép rồi không nhắc là nói dối người dùng |
| Nút micro, bài luyện nói trên Windows | Ẩn nút, bỏ câu luyện nói khỏi bài | Phần nghe giọng nói trên Windows chưa được viết, và chưa thử micro thật lần nào. Nút chết tệ hơn không có. **Sửa ngày 29/12:** câu cũ ghi "Windows không có bộ nhận giọng app dùng được" là sai, đúng ra là chưa viết; 1.7.0 đã viết |
| Trang từ điển trống khi máy chủ chưa có mục nào | Dùng 10.000 từ có sẵn trong app | Dữ liệu đã nằm trong máy, không cần sửa máy chủ |
| Biểu tượng | Bản riêng cho Windows, nền trong suốt | Android và Apple cần lề và nền trắng, Windows thì không |
| Dựng gói từ đâu | Bản chép sạch của mã ở `D:\vf160\goi`, không có tệp phát triển | Thư mục làm việc có `.csproj.user` và cấu hình riêng của bạn, không được lọt vào gói |
| Android | Chỉ biên dịch, 0 lỗi | Đợt này chỉ Windows |

## Dòng nào trong bảng "đã biết" chưa đúng

- **`0xC00000FD`**: không phải gọi lặp trong app. Xem lỗi 1 trong [LOI.md](LOI.md).
- Các dòng còn lại đúng như ghi.
- Giữ công tắc "Luyện nói bằng micro" trên Windows: máy chủ dùng nó để khỏi giao nhiệm vụ luyện nói, bỏ đi thì người dùng Windows mất cách từ chối.

- **28/12, 22 giờ:** bạn nhắn cho phép tải về và chỉnh sửa thoải mái, không hỏi lại. Lệnh không commit, không push và không đụng máy chủ thật vẫn giữ. Bạn đi ngủ nên việc cần quyền quản trị (bộ kiểm của Microsoft, chứng thư thử) ghi "chưa chạy" kèm lệnh.
