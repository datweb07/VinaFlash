# Tiến độ MCP

Lúc bắt đầu (30/12/2026): nhánh `main`, HEAD `3a9bb87`, cây làm việc sạch ([git-status-luc-dau.txt](git-status-luc-dau.txt)). Không commit gì.

| Mục | Tình trạng |
|---|---|
| 5 Cài và rào MCP | Xong. Từ 12 MCP còn 3 |
| 7 Giọng đọc | Xong. 1.040 tệp |
| 8 Tranh | Xong. 100 từ, 12 bìa truyện |
| 9 Mã định danh, kiểm thử, lỗi cũ | Xong L35. L40 sửa trong mã, chưa đo. L33 để nguyên |
| 10 Hình 3D | Xong. Web có hai hình, app chỉ có trang so sánh trong phòng thử |
| 11 Hoạt ảnh, bố cục, tiếng | Xong. 3 hoạt ảnh, 3 bố cục, 4 tiếng chờ chọn |
| 12 Web | Xong. Hai video ở `dist\video` |
| 13 Kiểm lại | Xong trên .NET, web, Windows. Điện thoại không thử, theo ý bạn |
| 14 Dọn và báo cáo | [BAO_CAO.md](BAO_CAO.md) |

## Còn lại

- Người dùng nghe 40 tệp trong `nghe-thu.html`, chọn ba điều ở mục 6 của báo cáo.
- L33 và L40 chỉ đo được trên điện thoại, nên chưa có số sau khi sửa.

## Lỗi của chính kịch bản, để lần sau khỏi mất công

- Máy chủ từ chối một lượt học đã thuộc tài khoản khác. Dữ liệu khách chép lại phải mang mã lượt học mới.
- Máy chủ giới hạn số tài khoản tạo liên tiếp. Chạy nhiều ca liền thì khởi động lại container API thử.
- Quên đặt `VF_API_BOX` thì kịch bản dừng trước khi gõ mật khẩu. Đó là cố ý.
