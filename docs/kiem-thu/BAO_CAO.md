# Báo cáo khép lại (25/12/2026)

Phạm vi: thay hình SVG (không làm lại thanh điều hướng), sửa K1–K8, thử toàn bộ các luồng chính rồi sửa M1–M13.
Từng ca, kết quả và ảnh ở `MA_TRAN.csv`; nguyên nhân từng lỗi ở `LOI.md`.

## Kiểm tra tự động

| Việc | Kết quả |
|---|---|
| `dotnet test` | 513/513 đạt (trước đó 469) |
| Android Release arm64, Windows Release x64 | Build xong, 0 lỗi |
| `web/admin`: `typecheck`, `build` | Đạt |
| Web quản trị bằng Playwright (Edge) | 5/5 đạt |

## Đã bấm thử

Android 16 (API 36), 1080×2400, bản **Release** x64; Windows 11, bản Release; web quản trị trên Edge. Tất cả trỏ vào API và database Docker ở máy.

| Nền tảng | Đạt | Lỗi | Không thử được |
|---|---|---|---|
| Android | 95 | 0 | 1 |
| Windows | 8 | 0 | 0 |
| Web quản trị | 5 | 0 | 0 |

Kịch bản kiểm tra nhật ký sau mỗi ca Android: không ca nào có lần sập.

## Giới hạn của lần thử

- **Thông báo đẩy qua Firebase**: chưa thử được. Thông báo nhắc học hẹn giờ trong máy thì đã thử thật (J03, J04).
- Bài đúng 100% trên Android chỉ ra 88%, vì `adb` không gõ được chữ có dấu; ca đúng hết đã đạt trên Windows (W02).
- Shadowing: máy ảo không có giọng nói thật, nên chưa kiểm chất lượng nhận giọng.
- Công tắc có tên và trạng thái cho trình đọc màn hình là đọc từ cây trợ năng, chưa nghe bằng TalkBack.
- Nhập, xuất CSV của bộ thẻ: chỉ gọi API, chưa bấm trên giao diện, nên không có trong ma trận.
- Cỡ chữ lớn, màn hình nhỏ, giao diện tối: chụp ba tab Học, Luyện tập, Nhiệm vụ, không chụp mọi màn hình.
- Hai ca của phần tặng quà cần tài khoản trên 24 giờ: ngày tạo của hai tài khoản thử được lùi trong database ở máy.
- J03, J04 (nhắc học nổ thật) chạy trên bản Release ngay trước khi thêm `ReloadGate` vào `VfDataPage`; các ca Android khác chạy trên bản cuối.
