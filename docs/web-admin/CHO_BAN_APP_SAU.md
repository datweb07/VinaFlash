# Bản app sau 1.4.1 cần làm gì

Máy chủ và trang quản trị đã sẵn sàng cho mục 1. Mục 2 và 3 cần thêm việc ở cả hai phía. Chưa sửa dòng nào trong app.

## 1. Nhắc và bắt buộc cập nhật

**App gửi** thêm hai tham số trong `Services/AppUpdate.cs`:

`GET api/app/latest?platform=<ThisDevice.Platform>&version=<AppInfo.Current.VersionString>`

`platform` là một trong `android`, `windows`, `macos`, `ios`, `linux` (đã có ở `AppPlatform`).

**App đọc** thêm trường `advice` của `LatestAppDto` (đã thêm trong `VinaFlash.Application`, có thể null):

| Trường | Ý nghĩa |
|---|---|
| `level` | `none`: đang là bản mới nhất. `gentle`: hỏi một lần như hiện nay. `recommended`: hỏi lại mỗi lần mở app, vẫn học được. `required`: phải cập nhật mới học tiếp |
| `minimumVersion` | Bản thấp nhất còn được dùng |
| `messageVi`, `messageEn` | Lời nhắn do bạn viết. Null thì dùng câu có sẵn trong app |
| `notesVi`, `notesEn` | Có gì mới, dạng Markdown đơn giản |

Cần giữ khi viết phần này trong app:

- `advice` null hoặc `level` lạ thì coi như `gentle`.
- Không hỏi được máy chủ thì **không bao giờ khóa app**. Người học ngoại tuyến vẫn phải học được.
- `required` vẫn cho đồng bộ tiến độ trước khi đưa sang trang tải.
- Bản cài từ cửa hàng: hiện nay `FromStore()` bỏ qua hẳn. Muốn bắt buộc cả bản này thì mở trang của cửa hàng, không mở trang tải.
- Hiện chữ của `messageVi`, `notesVi` như chữ thường, không chạy mã.

Phía quản trị: trang **Phiên bản**, tab **Cho bản app sau**. Máy chủ không cho đặt mức thấp nhất cao hơn bản đang báo.

## 2. Công tắc theo hệ máy, theo phiên bản

App gửi hai tiêu đề ở **mọi** lần gọi API, đặt ở chỗ tạo `HttpClient` chung:

- `X-App-Platform: android`
- `X-App-Version: 1.5.0`

Máy chủ thêm vào `FeatureRule` hai điều kiện: danh sách hệ máy, và phiên bản thấp nhất. Không có tiêu đề nghĩa là app 1.4.1 trở về trước. Hai tiêu đề do máy người dùng gửi nên chỉ dùng để chọn giao diện, không dùng để bảo vệ tiền hay dữ liệu.

App cũng nên đọc mã lỗi `FEATURE_OFF` để hiện đúng câu của máy chủ khi thả cảm xúc, thay vì báo lỗi mạng.

## 3. Đếm người dùng theo phiên bản

Dùng lại hai tiêu đề ở mục 2. Mỗi ngày máy chủ ghi một dòng cho mỗi cặp hệ máy và phiên bản, kèm số người dùng khác nhau. Không cần mã thiết bị. Khi làm phải thêm một câu vào Chính sách quyền riêng tư, mục dữ liệu thu thập.
