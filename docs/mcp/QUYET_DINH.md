# Quyết định

| Chỗ chưa rõ | Đã chọn | Vì sao |
|---|---|---|
| `.mcp.json` không được có đường dẫn máy | `tools/mcp/mo.py` tự tìm công cụ ở thư mục `vf-mcp` cạnh repo, đổi chỗ bằng `VF_MCP_HOME` | Repo công khai |
| Luật `deny` không đọc được nội dung lệnh | Thêm người gác `gac.py`, chạy trước mỗi lần gọi | Cần chặn theo mã máy, gói app, cửa sổ, địa chỉ web. Gặp lỗi thì từ chối |
| Trình duyệt kiểm thử | Playwright và Chrome DevTools chỉ mở `localhost` | Không lỡ tay tạo đơn hay tài khoản trên máy chủ thật |
| winapp-mcp gửi phím vào cửa sổ đang ở trên cùng | Chỉ cho khi cửa sổ đó là `VinaFlash.Mobile.exe` dựng trong repo. Cấm hẳn đọc bảng tạm, liệt kê cửa sổ, nối theo mã tiến trình | Gói do một người làm, chưa cập nhật từ 27/03/2026 |
| DevFlow trên điện thoại thật | Chỉ bật trên Windows và máy ảo | Điện thoại thật chỉ đi qua `vinaflash` |
| Sentry | Địa chỉ có `?access=inspect`, cộng luật chặn mọi tên bắt đầu bằng create, update, delete, add, remove, approve, link | Hai lớp, chỉ đọc |
| LottieFiles | Chặn tạo nội dung bằng AI, và chặn xuất mp4, webm | Tốn điểm |
| Stitch | Chặn gửi ảnh, tệp, và xóa dự án | Chỉ mô tả bằng lời |
| Blender | Bản nén, cấu hình nằm trong `D:\vf-mcp`. Mã chạy trong đó bị chặn `subprocess`, `socket`, và đường dẫn ra ngoài | **Đây là hàng rào mềm**: mã cố tình lách vẫn lách được, vì chính Blender MCP không có lớp bảo vệ |
| Trang blender.org từ chối truy cập tự động | Lấy từ `download.blender.org` và `projects.blender.org`, kiểm SHA-256 của Blender | Vẫn là nguồn chính thức. Blender MCP không công bố mã kiểm nên chưa đối chiếu được |
| `uv` | Đã cài nhưng chưa MCP nào cần | Blender MCP chạy bằng môi trường Python riêng |

## Phiên bản

Chỉ nhận bản đã phát hành ít nhất 7 ngày, nên không lấy bản mới nhất của hai gói.

| Gói | Ghim | Ngày phát hành | Bỏ qua |
|---|---|---|---|
| `@mobilenext/mobile-mcp` | 1.0.23 | 17/12/2026 | 1.0.24, mới 5 ngày |
| DevFlow (Agent và CLI) | preview.18.26618.3 | 18/12/2026 | preview.19, chưa đủ 7 ngày |
| `@playwright/mcp` | 0.0.88 | 17/12/2026 | |
| `chrome-devtools-mcp` | 1.17.0 | 17/12/2026 | Giấy phép là BSD-3, không phải Apache như đề bài ghi |
| `winapp-mcp` | 2.0.0 | 27/03/2026 | |
| SDK `mcp` cho `vinaflash` | 2.4.0 | 18/12/2026 | |
| Maestro CLI | 2.14.0 | 14/12/2026 | Đã kiểm SHA-256 |
| Blender, Blender MCP | 5.3.1, 1.0.3 | 08/12 và 11/09/2026 | |

## Quy ước cho lượt 2

- Giọng đọc: `Resources/Raw/voice/index.json`. Tranh: `Resources/Raw/pictures.json`. Cả hai là chữ tiếng Anh viết thường → tên tệp. `tra_khoa_hoc` đọc hai tệp này.
- MCP `vinaflash` không thấy được thông báo nổi hiện đè lên app, nên ảnh chụp điện thoại thật vẫn phải xem lại trước khi đưa vào repo.

## Lượt 2 (30/12/2026)

| Chỗ không rõ | Đã chọn | Vì sao |
|---|---|---|
| Thử ở đâu | Bản Release Windows, có thêm phòng thử `VfLab`. Không dùng máy ảo | Bạn yêu cầu |
| Sentry, LottieFiles | Bỏ | Bạn yêu cầu |
| Độ nén giọng đọc | AAC 28 kbps, 24 kHz, một kênh. Tổng 5,27 MB | 24 kbps ra 4,60 MB. Còn dư chỗ dưới trần 6 MB nên lấy mức nén nhẹ tay hơn |
| Truyện | Chưa thu, vẫn dùng giọng của máy | Hết phần dung lượng |
| Bản đọc chậm | Đọc chậm bằng mô hình, chỗ nào ra tiếng lạ thì đọc thường rồi kéo giãn | Kokoro đọc quá chậm hay chèn âm thừa ở đầu từ ngắn |
| Vosk nghe lệch | Dựng lại nhiều cách, giữ bản nghe rõ nhất, còn lại ghi vào `nghe-thu.html` | Câu nối âm như "Whatcha doin'" lệch là đúng, vì cố ý đọc nuốt |
| Từ nào có tranh | Chỉ từ có hình vẽ rõ nghĩa. Từ trừu tượng thì để trống | Tranh gượng làm hiểu sai nghĩa |
| Mã định danh | Lấy khóa của chữ trong AppStrings: `nut_`, `o_`, `tab_` | Đổi ngôn ngữ mã vẫn thế, không phải đặt tay từng nút |
| L33, bộ nhớ khi mở nhiều trang | Không sửa | Chỉ đo được trên điện thoại với bản đã ký. Sửa mà không đo thì dễ hỏng thêm |
| L35, sổ lỗi sai | Đã sửa cả app và API. Câu nói chưa đạt không ghi vào sổ | Micro nghe nhầm không phải lỗi của người học |
| Kịch bản đổi ngôn ngữ | Không áp dụng cho app, vì app chỉ có tiếng Việt. Web đã thử ở N09, N10 | Không có nút để bấm |
| API và database thử | Hai container riêng `vf-mcp-api`, `vf-mcp-db`, khóa ngẫu nhiên | Không đụng container đang có của bạn |
| Nạp tiền giả | Webhook tự ký bằng khóa ngẫu nhiên của API trên máy, ngân hàng không có thật | Đi trọn đường tiền mà không có tiền thật |
| Bố cục Stitch | Lấy ý, dựng lại bằng thành phần của app: Sổ làm được (danh sách có dấu trạng thái), Thống kê thẻ (biểu đồ lên đầu), Hộp giọng nói (ba mốc theo thời gian) | Chỉ gửi lời mô tả, không gửi mã hay ảnh app |
| Video | Dựng từ ảnh app đã có trên web, mỗi khung tính theo thời gian | Không lộ dữ liệu thật, dựng lại được |
| MCP không ra kết quả | Gỡ 9 trên 12, giữ `vinaflash`, `chrome-devtools`, `stitch` | Đề bài. Luật chặn và người gác vẫn để lại |
| DevFlow | Gỡ cả gói khỏi app. Test mới canh app không mở cổng điều khiển nào | Không đọc được cây giao diện khi có hoạt ảnh, mà giữ lại thì phải canh thêm |
| Nghé đè Bác Cò trên màn thấp | Màn thấp hơn 680 thì ẩn Nghé ở trang Học | Dạy Nghé vẫn mở được từ tab Luyện tập |
| Dung lượng Android tăng 17% | Giữ | Đề cho giọng đọc tới 6 MB. Mốc 10% dành cho phần còn lại |
| Hồ sơ mới mặc định Riêng tư, bạn bè cũng không xem được | Không đổi | Luật bảo vệ người dùng có sẵn, đúng thiết kế |
| Thử trên điện thoại | Bỏ, chỉ kiểm trên Windows | Bạn quyết định giữa chừng. Ca nào cần điện thoại thì ghi CHƯA THỬ |
| Rương 3D không chứa xu và kim cương | Bên trong chỉ có ánh sáng vàng | Quà bay ra là xu và kim cương phẳng; để cả hai thì một món vừa phẳng vừa 3D trên cùng màn |
| Lửa 3D ở mốc chuỗi | Ô ngày trong tuần đổi từ ngọn lửa nhỏ sang dấu tích | Cùng lý do. Ngày thường vẫn là lửa phẳng |
| Màn nạp xong | Viên kim cương 3D thay chiếc ví phẳng, bỏ viên nhỏ cạnh con số | Trong ví có kim cương phẳng |
| Giữ hạng, xuống hạng | Vẫn là cúp phẳng | Bạn chỉ chọn 3D cho lên hạng |
| Hộp quà bạn tặng | Vẫn là hình phẳng | Không có trong bốn món được chọn |
