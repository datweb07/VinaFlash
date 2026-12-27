# Báo cáo nâng cấp web và trang quản trị

## 1. Kết luận

Làm xong toàn bộ bản yêu cầu, kể cả mục 10. Chưa commit, chưa push, chưa triển khai. Không tệp nào của app bị đổi.

- **Trang công khai**: trang giới thiệu mới, trang tải theo từng hệ máy, tiếng Việt và tiếng Anh. Địa chỉ `/about` cũ tự chuyển về `/`.
- **Trang quản trị**: chuyển sang `/admin`, khung hai phần kéo được, viết lại toàn bộ chữ, có tiếng Anh. Địa chỉ cũ tự chuyển.
- **Trang mới**: Phiên bản, Tính năng, AI Gia sư, Cài đặt.
- **Thêm ở mục 10**: khung "Cần bạn xử lý", dải tin trên web, chốt tuần giải đấu bằng tay, tìm người theo email thay cho dán mã, lọc và tải nhật ký.

## 2. Năm trang đổi nhiều nhất

| | Trước | Sau |
|---|---|---|
| Giới thiệu | ![](truoc/gioithieu-1366-sang.jpg) | ![](sau/gioithieu-1366-sang.jpg) |
| Tải về | ![](truoc/taive-1366-sang.jpg) | ![](sau/taive-1366-sang.jpg) |
| Tổng quan | ![](truoc/tongquan-1366-sang.jpg) | ![](sau/tongquan-1366-sang.jpg) |
| Khóa học | ![](truoc/khoahoc-1366-sang.jpg) | ![](sau/khoahoc-1366-sang.jpg) |
| Nạp tiền | ![](truoc/naptien-1366-sang.jpg) | ![](sau/naptien-1366-sang.jpg) |

Trang mới: [Phiên bản](sau/phienban-1366-sang.jpg), [Tính năng](sau/tinhnang-1366-sang.jpg), [AI Gia sư](sau/ai-1366-sang.jpg), [Cài đặt](sau/caidat-1366-sang.jpg). Mọi ảnh dùng dữ liệu thử.

## 3. Chức năng mới có tác dụng khi nào

| Chức năng | Với app 1.4.1 |
|---|---|
| Chọn bản nào được báo, cho hệ máy nào, hẹn giờ, giữ lại, thu hồi | Ngay |
| Có gì mới, hệ điều hành hỗ trợ, link cửa hàng | Ngay, trên trang tải |
| 17 công tắc tính năng, chọn người được dùng, hẹn giờ, tắt khẩn cấp | Ngay |
| Công tắc chấm phát âm trên mây | Chưa, app chưa gọi chức năng này |
| Bắt buộc cập nhật, phiên bản thấp nhất, mức nhắc | Chờ bản app sau |
| Công tắc theo hệ máy hoặc phiên bản, đếm người theo phiên bản | Chờ bản app sau, máy chủ cũng cần làm thêm |

Từng công tắc: [TINH_NANG.md](TINH_NANG.md). Việc cho app: [CHO_BAN_APP_SAU.md](CHO_BAN_APP_SAU.md).

## 4. Số đo

| | Trước | Sau |
|---|---|---|
| Test máy chủ | 720 | 781, đạt hết |
| Test lời và hàm của web | 0 | 17, đạt hết, đã thêm vào CI |
| Bài kiểm trên trình duyệt | 5 | 18, đạt hết |

Lighthouse trên điện thoại giả lập, bản build thật ở máy:

| Trang | Tốc độ | Dễ dùng | Chuẩn web | SEO |
|---|---|---|---|---|
| `/` | 91 | 100 | 100 | 100 |
| `/download` | 92 | 100 | 100 | 100 |
| `/en` | 97 | 100 | 100 | 100 |
| `/en/download` | 95 | 100 | 100 | 100 |

Đã mở 35 trang ở 1920, 1366, 768, 390 px, nền sáng, nền tối, hai ngôn ngữ, thêm phóng 200%: không tràn ngang, không cắt chữ, không lỗi JavaScript. Typecheck, build web, `npm audit` và build Windows Debug đều đạt.

## 5. Chưa kiểm

- **Chưa bấm thử trên app 1.4.1 thật.** Phần "app hiện gì khi tắt" lấy từ việc đọc mã.
- **Chưa chạy trên Vercel, Render và database thật.** Mọi thứ chạy ở máy với dữ liệu thử.
- Chỉ thử bằng Edge. Chưa thử Safari, Firefox, iPhone thật.
- Hộp chống bot ở form đăng nhập, góp ý và xóa tài khoản chưa thử với khóa thật.
- Test trên PostgreSQL đạt, nhưng sau đó tôi còn sửa hai dòng ghi nhật ký và chỉ chạy lại trên SQLite. CI sẽ chạy lại cả hai.
- Đã sửa `tests/e2e/web.py` nhưng chưa chạy chính tệp đó. Các bài mà nó gọi thì đã chạy.

## 6. Việc của bạn

1. Xem lại thay đổi, rồi commit và push. Bản này có **một migration** thêm ba bảng, không đổi bảng cũ.
2. Chờ workflow **Deploy API** xanh. Trong lúc chờ, web mới vẫn mở và tải app được, còn trang Phiên bản và Tính năng ghi "Máy chủ đang cập nhật".
3. Mở trang **Phiên bản**, xem danh sách lấy từ GitHub có đúng không. Trước khi bạn mở trang này, app nhận câu trả lời y như cũ.
4. Đọc lại bản tiếng Anh của ba trang Quyền riêng tư, Điều khoản, Hoàn tiền. Đây là bản dịch, chưa có người rành luật xem.
5. Phiên bản → **Cửa hàng**: điền tình trạng Microsoft Store. Chọn "đang mở" và có link thì trang tải mới hiện nút.
6. UptimeRobot đang theo dõi `/about` thì đổi thành `/`.

## 7. Nếu bản mới có lỗi

- **Web lỗi**: Vercel → Deployments → chọn bản trước → Promote to Production. Các địa chỉ API mà web cũ dùng vẫn còn nguyên.
- **Máy chủ lỗi**: Render → bản triển khai trước → Rollback. Để nguyên ba bảng mới, bản cũ không đụng tới chúng.
- **Chú ý khi quay lại máy chủ cũ**: nó không biết các công tắc mới, nên chức năng bạn đang tạm dừng (bán hàng, đăng ký mới...) sẽ mở lại. Muốn dừng nhận tiền thì đặt `Payment__Enabled` = `false` trên Render.
