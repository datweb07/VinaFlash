# Tiến độ nâng cấp web và trang quản trị

Phiên sau đọc tệp này trước, rồi `QUYET_DINH.md`.

**Lúc bắt đầu:** nhánh `main`, commit `a52184a`, `git status` sạch. `dotnet test`: 720 đạt, 0 lỗi. Typecheck và build web đạt.

| Bước | Tình trạng |
|---|---|
| 1. Soi mã, chụp ảnh trước (`truoc/`, 100 ảnh) | Xong |
| 2. Đường dẫn, i18n, khung hai phần | Xong |
| 3. Chuyển trang quản trị | Xong |
| 4. Phiên bản | Xong |
| 5. Tính năng | Xong |
| 6. Trang công khai | Xong |
| 7. Mục 10 | Xong |
| 8. Kiểm tra | Xong |
| 9. Báo cáo | Xong |

## Chạy lại ở máy

Không dùng `.env` ở gốc repo và `web/admin/.env`: hai tệp đó trỏ vào hệ thống thật. Đặt biến ngay lúc chạy:

- Database: container `postgres:16-alpine` riêng, cổng 55432 (xem mục 4 của `docs/CHAY_O_MAY.md`).
- API: `ConnectionStrings__DefaultConnection`, `Jwt__SecretKey`, `Database__AutoMigrate=true`, `ASPNETCORE_URLS=http://localhost:8080`.
- Web: `VINAFLASH_API_URL=http://localhost:8080` trước lệnh `npm run dev`, `build`, `start`.

## Kiểm thử

- Máy chủ: `dotnet test`.
- Lời và hàm của web: `npm test` trong `web/admin` (đã thêm vào CI).
- Trình duyệt: `web/admin/e2e`, cần Playwright cài ở thư mục khác, xem `tests/e2e/README.md`.
