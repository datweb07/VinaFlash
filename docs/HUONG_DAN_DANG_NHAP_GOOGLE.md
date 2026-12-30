# Bật đăng nhập bằng Google

Người học bấm **Tiếp tục với Google** trong app → trình duyệt mở trang chọn tài khoản của Google → Google báo máy chủ → app tự đăng nhập. Chỉ app có nút này. Trang quản trị vẫn dùng email và mật khẩu.

Mất khoảng 20 phút, miễn phí. Làm đúng thứ tự. Chỗ có ⚠ là chỗ hay sai.

Chưa làm các bước dưới thì không có gì hỏng: máy chủ thiếu khóa nên app tự ẩn nút Google.

## 1. Tạo dự án trên Google Cloud

1. Mở https://console.cloud.google.com, đăng nhập bằng tài khoản Google của bạn.
2. Bấm ô chọn dự án ở góc trên bên trái. Đã có dự án dùng cho Firebase thì chọn luôn dự án đó, chưa có thì **New project**, đặt tên `VinaFlash`.

Không cần thẻ ngân hàng. Google có mời dùng thử thì bỏ qua.

## 2. Khai thông tin app

Mở https://console.cloud.google.com/auth/overview, kiểm tra đúng dự án, bấm **Get started** rồi điền:

| Ô | Điền |
|---|---|
| App name | `VinaFlash` |
| User support email | Email của bạn |
| Audience | **External** |
| Contact information | Email của bạn |

Tiếp theo mở mục **Branding**, phần **App domain**:

| Ô | Điền |
|---|---|
| Application home page | Địa chỉ web của bạn, giống `Web__PublicUrl` |
| Application privacy policy link | Địa chỉ web, thêm `/privacy` |
| Application terms of service link | Địa chỉ web, thêm `/terms` |

⚠ **Đừng tải logo lên lúc này.** Có logo là Google bắt đầu quy trình xét duyệt, xem mục 7.

## 3. Quyền xin từ người dùng

Không cần thêm gì ở mục **Data Access**. App chỉ xin ba quyền cơ bản là `openid`, `email`, `profile`, tức là email và tên. Đừng thêm quyền khác: thêm là phải qua xét duyệt và bị giới hạn 100 người.

## 4. Tạo khóa

1. Mở mục **Clients** → **Create client**.
2. **Application type**: chọn **Web application**. ⚠ Không chọn Android hay Desktop, kể cả khi app chạy trên Android và Windows. Người nói chuyện với Google là máy chủ, nên một khóa dùng chung cho mọi máy.
3. **Name**: `VinaFlash API`.
4. **Authorized JavaScript origins**: để trống.
5. **Authorized redirect URIs** → **Add URI**, dán đúng dòng này:

```
https://vinaflash-api.onrender.com/api/auth/google/callback
```

6. Bấm **Create**. Google hiện **Client ID** và **Client secret**.

⚠ **Client secret chỉ hiện một lần.** Chép ngay vào nơi cất mật khẩu của bạn, đừng đóng cửa sổ trước khi chép. Lỡ mất thì mở lại khóa đó, bấm **Add secret** để tạo cái mới.

⚠ Địa chỉ phải khớp từng ký tự: có `https`, không có `/` ở cuối. Sau này đổi tên miền máy chủ thì thêm địa chỉ mới vào đây trước.

## 5. Mở cho mọi người

Mở mục **Audience**, bấm **Publish app** rồi xác nhận. Trạng thái phải đổi thành **In production**.

## 6. Đưa khóa lên Render

1. Đưa bản mã mới lên máy chủ trước, vì bản đang chạy chưa có phần này.
2. Render → dịch vụ `vinaflash-api` → **Environment**, thêm hai biến:

| Tên | Giá trị |
|---|---|
| `Google__ClientId` | Client ID, kết thúc bằng `.apps.googleusercontent.com` |
| `Google__ClientSecret` | Client secret |

⚠ Hai dấu gạch dưới liền nhau. Không có dấu cách hay dấu ngoặc kép.

3. Lưu, đợi máy chủ chạy lại.
4. Không ghi khóa vào mã nguồn, ảnh chụp hay tin nhắn.

## 7. Kiểm tra

1. Trang quản trị → **Tình trạng** → dòng **Google** → **Thử kết nối**. Đúng thì báo "Google nhận khóa".
2. Mở app bản mới, ra màn đăng nhập, thấy nút **Tiếp tục với Google**. ⚠ Bản 1.9.0 đã phát hành chưa có nút, phải phát hành bản mới hơn.
3. Bấm nút, chọn tài khoản Google. Trình duyệt báo xong thì quay lại app, app đã đăng nhập.
4. Thử thêm một tài khoản Google có email trùng với tài khoản VinaFlash cũ. App hỏi mật khẩu cũ **một lần** rồi nối hai bên. Làm vậy để không ai chiếm được tài khoản của người khác.

### Màn chọn tài khoản hiện tên miền thay vì "VinaFlash"

Đây là bình thường khi chưa qua xét duyệt thương hiệu. Người học vẫn đăng nhập được, không bị cảnh báo và không bị giới hạn số người.

Muốn hiện tên và logo thì phải bấm **Verify branding** ở mục **Branding**. Google đòi trang chủ nằm trên tên miền **của bạn**, đã xác nhận trong Google Search Console. Địa chỉ miễn phí dạng `.vercel.app` hoặc `.onrender.com` có thể không được chấp nhận, nên để dành việc này tới khi bạn có tên miền riêng.

## 8. Khi gặp lỗi

| Thấy gì | Vì sao | Làm gì |
|---|---|---|
| App không có nút Google | Máy chủ thiếu khóa, chưa lên bản mới, hoặc app là bản cũ | Xem lại mục 6. Mở `https://vinaflash-api.onrender.com/api/auth/features`, phải thấy `"google":true` |
| Google báo `redirect_uri_mismatch` | Địa chỉ ở mục 4 chưa khớp | Chép lại nguyên dòng. Vừa sửa thì đợi, Google cần từ 5 phút tới vài giờ |
| Google báo `invalid_client`, hoặc **Thử kết nối** báo sai khóa | Dán nhầm hoặc thừa dấu cách | Dán lại cả hai biến trên Render |
| Google báo `access_denied` | Người học bấm hủy, hoặc app còn ở trạng thái thử | Kiểm tra mục 5 đã là **In production** |
| App báo lượt đăng nhập đã hết hạn | Để quá 10 phút, hoặc máy chủ vừa khởi động lại giữa chừng | Bấm lại nút Google |
| App báo không dùng được tài khoản này | Tài khoản quản trị, hoặc tài khoản đang bị khóa | Quản trị viên đăng nhập bằng email và mật khẩu |

## 9. Về sau

- **Đổi khóa khi nghi bị lộ:** mục **Clients** → mở khóa → **Add secret**, dán cái mới lên Render, thử lại theo mục 7, rồi **Disable** và xóa cái cũ.
- **Khóa bỏ không sáu tháng thì Google tự xóa.** Google gửi email báo trước 30 ngày. Chỉ cần có người đăng nhập là khóa được giữ.
- **Tắt đăng nhập Google:** xóa hai biến trên Render. Người chỉ dùng Google vẫn vào được bằng cách bấm **Quên mật khẩu** để đặt mật khẩu.

Nguồn, xem ngày 30/12/2026: [Clients](https://support.google.com/cloud/answer/15549257), [Audience](https://support.google.com/cloud/answer/15549945), [Branding](https://support.google.com/cloud/answer/15549049). Google hay đổi tên nút, nếu chữ trên màn hình khác một chút thì chọn mục gần nghĩa nhất.
