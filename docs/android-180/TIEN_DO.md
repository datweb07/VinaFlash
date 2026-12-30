# Tiến độ 1.8.0

Lúc bắt đầu (29/12/2026, 23:38): nhánh `main`, HEAD `b463ea8`, cây làm việc sạch, **943 test đạt** (30 giây).
Điện thoại: OPPO CPH2407, Android 14. **Không có `com.vinaflash.mobile` trên máy**, khác với đề bài.

| Bước | Tình trạng |
|---|---|
| 1. Đọc mã, số ban đầu | Xong |
| 2. Máy chủ | Xong: mô hình và dự phòng, trả lời theo dòng, tuổi, đồng ý, trí nhớ, trang quản trị, Google giả (`tests/e2e/gemini_gia.py`). 999 test |
| 3. App | Xong trên Android và Windows |
| 4. Độ trễ | Xong, bảng trong [BAO_CAO.md](BAO_CAO.md) |
| 5. Thử trên điện thoại | Bản B: 57 ca trên điện thoại, 110 ca trên máy ảo. Bản A: đã chạy với máy chủ thật ngày 30/12/2026 |
| 6. Windows | Kiểm nhanh xong: gõ, nói 6/6, Nói theo mẫu, 7 màn |
| 7. Đóng gói | Hai APK trong `dist\android\`, đã soi. Chưa phát hành |

Test tự động: 1.015 đạt, 1 hỏng do danh sách cũ, đã sửa và chạy lại nhóm đó 31/31.
Đã dùng Gemini thật: Helium 5/12, 3.5 Flash Lite 37/40, 3.1 Flash Lite 8/40.
Mở lạnh app trên điện thoại khoảng 90 lần, vượt mức 60 dự tính.
