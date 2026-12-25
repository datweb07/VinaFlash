# Trước khi phát hành (mục 13)

Trạng thái ngày 24/12/2026. "Máy ảo" là Android x86_64 1080x2400, không thay được máy thật tầm trung.

| Mục | Trạng thái | Căn cứ / cách kiểm |
|---|---|---|
| Người mới bắt đầu được bài 1 trong 60 giây | Chưa kiểm | Đưa máy cho một người chưa dùng, bấm giờ |
| Không còn từ kỹ thuật, emoji, nút không hoạt động | Một phần | Từ cấm và emoji có test. Nút: chưa bấm thử hết mọi màn |
| Mở app dưới 3 giây, cuộn mượt | Đạt trên máy ảo | Release, mở lạnh 2,3-2,6 giây (lần đầu sau cài 5,1 giây). Cuộn lộ trình: 9% khung hình trễ, 90% dưới 34 ms. Cần đo lại trên máy thật |
| Màn 360dp, sáng và tối, chữ 130%, TalkBack | Một phần | Đã xem Học, Hồ sơ, Cài đặt ở 360dp, nền tối, chữ 130%. **Chưa thử TalkBack** và các màn khác |
| Máy chủ ngủ: không trắng màn, không lỗi khó hiểu | Một phần | Có test học ngoại tuyến. Cần bật chế độ máy bay và mở từng màn |
| Hai thiết bị không làm sai chuỗi, ví, XP | Test tự động | Test gửi trùng và tương tranh. Chưa thử hai máy thật |
| Cập nhật từ bản cũ không mất dữ liệu | Đạt trên máy ảo | Cài đè bản Release lên bản đang dùng, chuỗi, xu, đá quý còn nguyên |
| Dưới 16 tuổi bị khóa phần xã hội và AI | Test tự động | Chưa thử bằng tay trên các màn mới |
| Đã thử khôi phục bản sao lưu | Bỏ theo quyết định ngày 24/12/2026 | Dự án không làm sao lưu |
| Chính sách riêng tư, xóa tài khoản, kênh góp ý | Cần cấu hình | Trang `/privacy`, `/delete-account`, `/feedback`; đặt `CONTACT_EMAIL` trên Vercel và `Web__PublicUrl` trên Render |
| Số test không giảm, CI xanh | Test đạt, CI chưa chạy | Chạy CI sau khi commit |

## Duyệt 48 bài mới

Khóa **Tiếng Anh nền tảng** được nạp ở trạng thái "Chờ duyệt" khi chạy `migrate`; người học chưa thấy. Câu chữ do máy soạn, cần người đọc lại.

1. Trang quản trị → Nội dung: đọc từng bài, sửa câu sai, thêm cách dịch được chấp nhận.
2. Trang quản trị → Quy trình duyệt: duyệt từng bài.
3. Chỉ khi **đủ 48 bài**: xuất bản 8 chương, rồi xuất bản khóa.

App hiện khóa có thứ tự nhỏ nhất, nên ngay khi khóa mới được xuất bản, màn Học chuyển sang khóa này và khóa mẫu cũ không còn hiện.
Kết quả đã học của khóa cũ vẫn còn trong dữ liệu, nhưng tiến độ trên lộ trình bắt đầu lại từ bài 1. Muốn quay lại: hủy xuất bản khóa mới.

## Build APK trên máy (N10)

`dotnet publish` bản Release cần chỉ rõ kiến trúc, nếu không sẽ lỗi `NU1102` trên máy phát triển:

```powershell
dotnet publish src/VinaFlash.Mobile/VinaFlash.Mobile.csproj -p:MobileTargetFramework=net10.0-android -f net10.0-android -c Release -r android-arm64 -p:AndroidPackageFormat=apk -p:AndroidSdkDirectory=D:\Sdk
```

## Chạy API bằng Docker ở máy

API từ chối khóa JWT mặc định, nên phải đặt `JWT_SECRET_KEY` (từ 32 ký tự) trong `.env` hoặc biến môi trường trước khi chạy `docker compose up`.

Kết quả kiểm thử gần nhất: `docs/kiem-thu/BAO_CAO.md`.
