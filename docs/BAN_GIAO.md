# Bàn giao: hệ thống chạy thế nào và trông coi ra sao

## 1. Các phần

```mermaid
flowchart LR
    App["App Android, Windows"] -->|HTTPS| API["API ASP.NET Core (Render)"]
    Web["Trang quản trị và trang công khai (Vercel)"] --> API
    API --> PG["PostgreSQL (Neon)"]
    API --> Media["Ảnh, âm thanh (Cloudinary hoặc R2)"]
    SePay -->|webhook có chữ ký| API
    GH["GitHub Actions"] -->|migrate, triển khai, việc định kỳ| API
```

App học được khi mất mạng: dữ liệu ghi vào SQLite trên máy, có mạng thì gửi lên. Máy chủ luôn chấm lại, nên app không tự cộng được xu, kim cương hay XP.

| Thư mục | Nội dung |
|---|---|
| `src/VinaFlash.Domain`, `Application` | Luật nghiệp vụ, dùng chung giữa app và máy chủ |
| `src/VinaFlash.Infrastructure.Server`, `Api` | Database, dịch vụ ngoài, REST API |
| `src/VinaFlash.Infrastructure.Local`, `Mobile` | SQLite, đồng bộ, giao diện MAUI |
| `web/admin` | Next.js: quản trị, trang tải, chính sách |
| `design`, `tools` | Màu sắc, hoạt họa, âm thanh sinh từ mã |

## 2. Đẩy code lên thì chuyện gì xảy ra

1. **VinaFlash CI** chạy test trên SQLite và PostgreSQL, chạy migration hai lần, build web.
2. CI xanh trên `main`: **Deploy API** cập nhật database rồi mới gọi Render triển khai. Migration lỗi thì dừng, bản cũ vẫn chạy.
3. Vercel tự triển khai web.
4. App chỉ ra bản mới khi bạn gắn thẻ, xem [HUONG_DAN_PHAT_HANH.md](HUONG_DAN_PHAT_HANH.md).

API từ chối khởi động nếu database còn migration chưa chạy hoặc thiếu biến bắt buộc. Lý do nằm trong nhật ký Render.

**Thiết lập Render lần đầu:** New Web Service → Docker → `src/VinaFlash.Api/Dockerfile`; Health Check Path là `/health`; tắt Auto-Deploy; chép Deploy Hook sang GitHub. **Vercel:** Root Directory là `web/admin`. Biến: [BIEN_MOI_TRUONG.md](BIEN_MOI_TRUONG.md).

⚠ Đừng để Render, UptimeRobot hay bất cứ gì gọi đều đặn vào `/health/ready`. Đường dẫn đó chạm database, giữ Neon thức và đốt hết hạn mức miễn phí. Chỉ dùng `/health`.

## 3. Việc định kỳ

`scheduled-jobs.yml` gọi API theo giờ Việt Nam:

| Việc | Lịch | Nội dung |
|---|---|---|
| `league-settle` | 07:20 thứ Hai | Chốt giải đấu tuần |
| `daily-maintenance` | 02:10 | Xóa tài khoản đến hạn, dọn dữ liệu cũ |
| `reminders` | 12:00 và 19:00 | Gửi nhắc học, chiến dịch đã hẹn |
| `payment-reconcile` | 07:30, 13:30, 21:30 | Tìm tiền bị lỡ, đóng đơn quá hạn, gửi lại biên nhận |

Kết quả ở trang quản trị → **Tình trạng**. GitHub tắt lịch của repo công khai sau 60 ngày không có hoạt động: vào tab Actions bật lại.

## 4. Theo dõi

**UptimeRobot** ([miễn phí](https://uptimerobot.com/pricing/), 50 mục, 5 phút một lần): New monitor → HTTP(s) → `https://<api>/health`, thêm một mục cho `https://<web>/`. Gọi 5 phút một lần cũng giữ Render không ngủ, app mở nhanh hơn; gói miễn phí của Render có 750 giờ mỗi tháng, đủ cho một dịch vụ.

**Mỗi tuần, 10 phút:** Tổng quan (mục Cần bạn xử lý), Tình trạng (có lỗi đỏ không), Sentry.

**Bật một lần trên GitHub:** Settings → **Advanced Security** → Secret scanning, Push protection.

## 5. Khôi phục database

App dùng thẳng database Neon, không có bản chép riêng ở nơi khác. Lỡ xóa hay sửa nhầm dữ liệu thì vào Neon → project → **Backup & Restore**, chọn thời điểm trước lúc lỗi. Gói miễn phí chỉ quay lại được [6 giờ](https://neon.com/pricing), nên làm ngay khi phát hiện.

## 6. Sửa nội dung bài học

- Sửa vài câu: trang quản trị → **Khóa học**. Nút lưu tự kiểm lỗi (thiếu đáp án, trùng lựa chọn, đáp án lộ).
- Sửa trong tệp gốc `Persistence/Seed/*.json`: tăng `DatabaseInitializer.SeedVersion`, nếu không database cũ không nhận.
- 48 bài của khóa **Tiếng Anh nền tảng** nằm ở trạng thái chờ duyệt. App tới bản 2.0.0 chỉ hiện khóa 15 bài có sẵn trong gói; xuất bản khóa 48 bài **chưa** làm màn Học chuyển sang nó, phải sửa app trước.

## 7. Công tắc tắt mở

Trang quản trị → **Tính năng**: tắt mở từng chức năng, cho một nhóm người dùng trước, hoặc hẹn giờ. Có hiệu lực trong một phút, không cần triển khai lại. Mặc định tắt: AI Gia sư, chấm phát âm trên mây, thông báo đẩy. Từng chức năng tắt thì app hiện gì: [web-admin/TINH_NANG.md](web-admin/TINH_NANG.md).

Số lượt và chi phí AI mỗi ngày, xu thưởng, thanh báo trên web: **Cài đặt**. Nạp tiền còn cần biến `Payment__Enabled` trên Render: biến này tắt thì công tắc trên trang không mở được.

Bản mới của app: trang **Phiên bản** tự lấy từ GitHub, bạn chọn báo cho người dùng hoặc giữ lại.

## 8. Khi có sự cố

| Hiện tượng | Xem trước |
|---|---|
| App báo không kết nối | `https://<api>/health`. Lần đầu sau khi ngủ có thể chờ một phút |
| API không khởi động | Nhật ký Render, tìm dòng "Không thể khởi động VinaFlash API" |
| Không vào được trang quản trị | Hai khóa Turnstile có cùng widget không. Gấp quá thì xóa `Turnstile__SecretKey` rồi triển khai lại |
| Tiền vào mà chưa cộng | [HUONG_DAN_THANH_TOAN.md](HUONG_DAN_THANH_TOAN.md), mục 6 |
| Không gửi được thư | Trang quản trị → Tình trạng → Thử kết nối ở dòng Brevo; hạn mức ngày trong Brevo |
| Nghi lộ khóa | [BIEN_MOI_TRUONG.md](BIEN_MOI_TRUONG.md), mục Đổi khóa bị lộ |

## 9. Thông báo trên điện thoại

Nhắc học do điện thoại tự hẹn, không cần máy chủ. Trên OPPO, Xiaomi, Vivo mà không thấy nhắc: bật **Tự khởi chạy** và bỏ giới hạn pin cho VinaFlash. Thông báo từ máy chủ cần `Fcm__ServiceAccountJson` và `google-services.json`.

Giấy phép hình, âm thanh, phông, thư viện: [ASSET_LICENSES.md](ASSET_LICENSES.md).
