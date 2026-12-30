# Dùng hằng ngày

## Khi nào mở MCP nào

| Việc | Mở | Lưu ý |
|---|---|---|
| Xem app chạy trên điện thoại thật | `vinaflash` | Chỉ chạm được bản thử `com.vinaflash.mobile.dev`. Xem lại ảnh chụp trước khi đưa vào repo |
| Web chậm, bố cục nhảy, muốn biết điểm | `chrome-devtools` | Đo trên bản `next build`, không đo `next dev`. Chỉ mở `localhost` |
| Một màn hình xấu mà chưa biết sửa sao | `stitch` | Tả bằng lời, xin ba kiểu. Không gửi mã, không gửi ảnh có tên người dùng. Lấy ý rồi dựng lại bằng thành phần của app |

Không cần MCP nào cho những việc sau, chỉ cần gọi lệnh:

| Việc | Lệnh |
|---|---|
| Thêm câu mới cần giọng đọc | `python -X utf8 tools/voice/build.py`, chỉ dựng câu còn thiếu |
| Thêm tranh cho từ | `python -X utf8 tools/pictures/build.py` |
| Kết xuất lại hình 3D | Blender với `tools/3d/build.py`, rồi `python tools/3d/pack.py`. Lệnh ở đầu tệp |
| Dựng lại video giới thiệu | `python tools/video/build.py D:/vf-mcp/pw` |
| Chạy 9 kịch bản trên app Windows | `python tests/e2e/muoi.py 3` |
| Chạy 18 ca web quản trị | `python tests/e2e/web.py D:/vf-mcp/pw` |

## Ba câu mẫu

1. *"Dùng chrome-devtools đo trang /download trên điện thoại chậm, so với số trong docs/mcp/BAO_CAO.md. Chậm hơn 10% thì tìm nguyên nhân và sửa."*
2. *"Trang Bạn bè nhìn trống quá. Dùng stitch phác ba bố cục, chỉ tả bằng lời. Chọn cái rõ nhất, dựng lại bằng thành phần có sẵn, chụp trước và sau ở nền sáng và tối."*
3. *"Mở app thử trên điện thoại bằng vinaflash, vào Bài 1, bấm loa ba lần rồi xem nhật ký có lỗi không."*
