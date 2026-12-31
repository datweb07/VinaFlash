# Quyết định

| Chỗ chưa rõ | Chọn | Vì sao |
|---|---|---|
| `gh` chưa cài trên máy | Không cài, không đọc được `SENTRY_DSN` | Cài xong vẫn phải bạn đăng nhập. Lệnh dựng lại nằm ở đầu báo cáo |
| Container Docker có sẵn của bạn | Không đụng, dựng bộ riêng `vf200-*` ở cổng 8180 | Giữ nguyên dữ liệu của bạn |
| Bản VinaFlash đang cài | Máy không có bản nào (Appx và EXE đều không) | Đã hỏi Windows, chỉ đọc |
| Tìm bạn theo tên hiển thị | Chỉ hồ sơ không để Riêng tư | Người chọn Riêng tư thì chỉ ai biết đúng tên người dùng mới tìm được |
| Lý do khóa tài khoản | Người học thấy loại vi phạm, không thấy ghi chú của quản trị viên | Ghi chú có thể nhắc tới người báo cáo |
| Tệp tải thẳng lên R2 | Không kiểm byte đầu | Tệp không đi qua API. Chỉ quản trị viên có quyền này |
| Xóa dữ liệu ở máy sau khi xóa tài khoản | Chỉ máy đã gửi yêu cầu xóa mới biết để dọn | Yêu cầu gửi từ web hoặc máy khác thì máy này không được báo. Đăng xuất hoặc gỡ app là sạch |
| Hoạt họa nghỉ sau 20 giây | Chỉ trên Windows | Điện thoại tự tắt màn hình, và prompt cấm đổi cách chạy ở đó |
| Lời Bông nói trong cuộc gọi | Báo cáo ở phần xem lại lời cũ | Đang nói mà hiện nút thì che chữ và dễ bấm nhầm |
| Ẩn trang bị che khỏi trình đọc màn hình | Dùng `PageHandler` riêng, không thay `Shell` | Lớp con của `Shell` làm app văng lúc mở (thiếu phương thức nội bộ của MAUI) |
| Thử Sentry | Bản thử chỉ gửi tới `localhost` | `ErrorReporter` nhận `http` riêng cho địa chỉ trong máy, địa chỉ ngoài vẫn bắt buộc `https` |
| "Chạm" thành "bấm" | Đổi lúc đọc chữ, chỉ ở Windows | Không phải giữ hai bộ chữ, điện thoại không đổi |
- **30/12, 23:20. Khóa 48 bài.** App chỉ hiện 15 bài có sẵn; khóa 48 bài chưa xuất bản và app chưa có đường chuyển sang. Đổi khóa là thay lộ trình của mọi người đang học, nên không tự làm. Đã học thử đủ 48 bài trong app bằng lệnh phòng thử, trên máy chủ thử.
- **30/12, 23:20. Đăng ký nhiều tài khoản thử.** Máy chủ chặn quá 10 lần đăng ký trong 10 phút ở một địa chỉ. Không nới luật; đặt một cửa mạng trên máy để mỗi lần thử là một địa chỉ khác.
- **30/12, 23:25. Bộ kiểm của Microsoft cần quyền quản trị** nên không tự chạy được lúc bạn vắng. Soi tay mọi mục mà lần trước nó báo, và ghi lệnh cho bạn.
- **Hết giờ 90 giây giữ nguyên.** Máy chủ thật có thể ngủ và cần gần một phút để dậy. Rút ngắn thì lần mở đầu tiên trong ngày sẽ báo lỗi oan. Sau 6 giây trang chờ có câu giải thích, và rời trang được ngay.
- **31/12, 09:10. Bỏ câu "đổi tai nghe thì tiếng tự chuyển theo"** khỏi "Có gì mới" trong app và chữ cửa hàng. Phần này đã làm và đã thử bằng tín hiệu giả, chưa thử với tai nghe thật. Bạn thử được rồi thì thêm lại vào chữ cửa hàng, không cần dựng lại gói.
- **31/12, 09:00. Không cài bộ cài EXE thật lên máy.** Nó dùng chung thư mục dữ liệu với app thật. Đã dựng nó để soi nội dung, còn đường cập nhật 1.9.0 lên 2.0.0 thử bằng hai bộ cài định danh thử, cùng kịch bản `VinaFlash.iss`.
- **31/12, 08:30. Phần sửa M34, M35, M36 chỉ chạy trên Windows**, vì prompt cấm đổi cách chạy ở điện thoại và máy Mac.
- **31/12, 10:40. Bạn duyệt kết quả thử và quyết định nộp, không đặt `SENTRY_DSN`.** Các ca chưa thử giữ nguyên là `CHƯA THỬ` trong ma trận. Lỗi của bản Store xem ở Partner Center → Health.
