# Cài đặt thông báo, quên mật khẩu và việc định kỳ

Nhắc học, nhắc giữ chuỗi và nhắc sự kiện do **điện thoại tự hẹn**, không cần cài đặt gì ở đây. Ba phần dưới là tùy chọn, làm phần nào dùng được phần đó.

| Phần | Chưa cài thì sao |
|---|---|
| A. Việc định kỳ (GitHub Actions) | Chiến dịch đặt lịch không tự gửi, tài khoản đến hạn không tự xóa |
| B. Email qua Brevo | App ẩn nút "Quên mật khẩu" |
| C. Firebase (đẩy thông báo) | Thông báo từ máy chủ chỉ nằm trong hộp thư của app |

Không cần Cloudflare Worker: việc hẹn giờ dùng GitHub Actions có sẵn trong repo.

Trước hết: chạy workflow **Deploy API** để áp migration `AddNotificationsAndPasswordReset`.

## A. Việc định kỳ

1. Tạo chuỗi bí mật ít nhất 32 ký tự. Trong PowerShell:

```powershell
-join ((48..57 + 65..90 + 97..122) | Get-Random -Count 48 | ForEach-Object { [char]$_ })
```

2. Render → service API → **Environment**: thêm `Jobs__Secret` = chuỗi trên.
3. GitHub → repo → **Settings → Secrets and variables → Actions**:
   - Secret `JOBS_SECRET` = cùng chuỗi đó.
   - Variable `API_BASE_URL` = địa chỉ API, ví dụ `https://ten-cua-ban.onrender.com`.
4. Thử: tab **Actions → Scheduled jobs → Run workflow**, chọn `reminders`. Kết quả đúng là `HTTP 200`.

Lịch: `reminders` lúc 12:00 và 19:00, `daily-maintenance` 02:10, `league-settle` sáng thứ Hai (giờ Việt Nam). GitHub tự tắt lịch của repo công khai sau 60 ngày không có hoạt động.

## B. Quên mật khẩu (Brevo, miễn phí 300 thư/ngày)

1. Đăng ký tại https://www.brevo.com.
2. **Senders, Domains & Dedicated IPs → Senders**: thêm email người gửi và bấm xác nhận trong thư Brevo gửi về.
3. **SMTP & API → API Keys**: tạo khóa (chỉ hiện một lần).
4. Render → Environment:
   - `Email__BrevoApiKey` = khóa vừa tạo
   - `Email__FromAddress` = email đã xác nhận
   - `Email__FromName` = `VinaFlash`
5. Thử: mở app (chưa đăng nhập) → màn đăng nhập có nút **Quên mật khẩu?** → nhập email → nhận mã 6 số. Xem cả thư mục Spam.

Nếu dùng địa chỉ Gmail làm người gửi, thư dễ vào Spam. Có tên miền riêng thì xác thực tên miền trong Brevo.

## C. Đẩy thông báo bằng Firebase (FCM, miễn phí)

### C1. Lấy hai file từ Firebase
1. https://console.firebase.google.com → **Add project** (không cần Google Analytics).
2. **Add app → Android**. Package name: **`com.vinaflash.mobile`**.
3. Tải `google-services.json`, đặt vào `src/VinaFlash.Mobile/Platforms/Android/`.
4. **Project settings → Service accounts → Generate new private key**. File JSON này là **bí mật**: không commit, không gửi cho ai.

### C2. Cấu hình máy chủ
Đổi file tài khoản dịch vụ thành một dòng base64 và chép vào clipboard (sửa đường dẫn):

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("C:\duong-dan\service-account.json")) | Set-Clipboard
```

Render → Environment: `Fcm__ServiceAccountJson` = dán vào.

### C3. Bật công tắc
Trang quản trị → **Thành tích & Cấu hình** → khóa `notifications.fcm.enabled` → đổi `false` thành `true` → lưu. (Migration mới đã tạo sẵn khóa này.)

### C4. Build app có Firebase
- Build trên máy: chỉ cần file `google-services.json` đúng chỗ.
- Build trên GitHub Actions: file đã nằm trong `.gitignore`, hai workflow build Android ghi nó ra từ secret. Tạo chuỗi base64 rồi lưu thành secret `GOOGLE_SERVICES_JSON_BASE64` (Settings → Secrets and variables → Actions):

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("src\VinaFlash.Mobile\Platforms\Android\google-services.json")) | Set-Clipboard
```

Không có file, app vẫn build và chạy bình thường, chỉ không nhận tin đẩy.

## D. Trang chính sách quyền riêng tư và xóa tài khoản

Hai trang công khai nằm trong trang web quản trị: `/privacy` và `/delete-account` (không cần đăng nhập quản trị).

1. Vercel → project → **Settings → Environment Variables**: thêm `CONTACT_EMAIL` = email nhận yêu cầu (bắt buộc với Google Play), kiểm tra `VINAFLASH_API_URL` trỏ đúng API. Deploy lại.
2. Render → Environment:
   - `Web__PublicUrl` = địa chỉ web, ví dụ `https://ten-web.vercel.app`
   - `Cors__AllowedOrigins__0` phải đúng bằng địa chỉ đó (không có dấu `/` cuối).
3. Cài mục A (việc định kỳ): không có nó thì yêu cầu xóa **không bao giờ được thực hiện**.
4. Mở hai địa chỉ trên bằng cửa sổ ẩn danh; thử gửi rồi hủy yêu cầu xóa bằng một tài khoản thử.
5. Google Play Console: dán `/privacy` vào **Privacy policy**, `/delete-account` vào **Data safety → Account deletion URL**.

Trước khi phát hành, hãy tự đọc lại nội dung trang chính sách: bạn là người chịu trách nhiệm về nó.

## Kiểm thử trên điện thoại thật (bắt buộc cho GĐ7)

1. Cài bản mới. Vào **Cài đặt → Thông báo**, bật "Nhắc học hằng ngày", đặt giờ sau 3-5 phút, **Lưu**, cấp quyền thông báo.
2. Vuốt đóng app. Đến giờ phải có thông báo (có thể trễ vài phút vì báo thức không chính xác).
3. Đặt lại giờ sau 10 phút, **khởi động lại máy**, không mở app. Đến giờ vẫn phải có.
4. Học một bài rồi đặt giờ sau 3 phút: **không** được nhắc (hôm nay đã học).
5. Chạm thông báo: mở đúng màn hình.

Không thấy thông báo: kiểm tra quyền Thông báo, và trên Xiaomi/Oppo/Vivo bật **Tự khởi chạy (Autostart)**, bỏ giới hạn pin cho VinaFlash. Các máy này chặn báo thức của app đã đóng.
