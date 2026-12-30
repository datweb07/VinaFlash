# Biến môi trường

Đây là nơi duy nhất giải thích mọi biến. Có test tự động so danh sách này với code, `render.yaml`, workflow và các tệp mẫu, nên thêm hay bỏ biến thì phải sửa ở đây.

**Cách đọc.** Mỗi biến ghi: đặt ở đâu, có bắt buộc không, có phải bí mật không, lấy ở đâu, kiểm thế nào. Tên có hai gạch dưới (`__`) phải gõ đúng hai gạch.

**Thiếu thì sao.** Thiếu biến bắt buộc, API dừng ngay lúc khởi động và ghi tên biến thiếu vào nhật ký Render. Thiếu biến tùy chọn, chỉ tính năng đó tắt. Xem nhanh ở trang quản trị → **Tình trạng**, bấm **Thử kết nối** ở từng dịch vụ.

## Điền ở đâu

| Nơi | Đường đi | Sau khi sửa |
|---|---|---|
| Render | dashboard.render.com → service API → **Environment** → Add Environment Variable | Bấm **Save, rebuild, and deploy** |
| Vercel | vercel.com → project web → **Settings → Environment Variables**, chọn Production | Vào **Deployments** → bản mới nhất → **Redeploy** |
| GitHub | repo → **Settings → Secrets and variables → Actions**. Bí mật ở thẻ **Secrets**, còn lại ở thẻ **Variables** | Chạy lại workflow |

## Các cặp PHẢI TRÙNG NHAU

| Nơi thứ nhất | Nơi thứ hai | Lệch thì sao |
|---|---|---|
| Render `Jobs__Secret` | GitHub Secret `JOBS_SECRET` | Việc định kỳ báo 404: giải đấu không chốt, tiền nạp không đối soát |
| Render `Sepay__WebhookSecret` | Ô Secret Key của webhook trên SePay | Tiền vào mà không cộng kim cương |
| Render `Web__PublicUrl` | Địa chỉ thật của web trên Vercel, và `Cors__AllowedOrigins__0` | Xóa tài khoản và góp ý trên web không gửi được |
| Vercel `VINAFLASH_API_URL` | GitHub Variable `API_BASE_URL` | Web và app nói chuyện với hai máy chủ khác nhau |
| Vercel `NEXT_PUBLIC_TURNSTILE_SITE_KEY` | Render `Turnstile__SecretKey` (cùng một widget) | **Không đăng nhập được trang quản trị** |
| Render `ConnectionStrings__DefaultConnection` | GitHub Secret `PRODUCTION_DB_CONNECTION` | Cùng database, khác địa chỉ: Render có `-pooler`, GitHub không có |

---

## 1. Render: bắt buộc

### `ConnectionStrings__DefaultConnection`
Bí mật. Chuỗi nối tới Neon. Lấy: neon.tech → project → **Connect** → bật **Connection pooling** → chọn **.NET**. Mẫu: `Host=ep-abc-pooler.ap-southeast-1.aws.neon.tech;Port=5432;Database=neondb;Username=...;Password=...;SSL Mode=Require;Maximum Pool Size=20;No Reset On Close=true`. Kiểm: mở `https://<api>/health/ready` một lần, thấy `ready`.

### `Jwt__SecretKey`
Bí mật. Dùng để ký phiên đăng nhập, ít nhất 32 ký tự. Tạo bằng PowerShell:
```powershell
-join ((48..57 + 65..90 + 97..122) | Get-Random -Count 48 | ForEach-Object { [char]$_ })
```
Kiểm: API khởi động được.

### `Jwt__Issuer`, `Jwt__Audience`
Không bí mật. Để `VinaFlash.Api` và `VinaFlash.Clients`. Đổi thì mọi người bị đăng xuất.

### `Cors__AllowedOrigins__0`
Không bí mật. Địa chỉ web, ví dụ `https://ten-web.vercel.app`, **không** có dấu `/` ở cuối. Thêm địa chỉ thứ hai thì đặt tiếp số 1, 2.

### `ASPNETCORE_ENVIRONMENT`
Không bí mật. Để `Production`.

### `ASPNETCORE_URLS`, `PORT`
Không bí mật. Để `http://+:8080` và `8080`.

### `Database__AutoMigrate`, `Swagger__Enabled`
Không bí mật. Đều để `false` ở production. Database do GitHub Actions cập nhật trước mỗi lần triển khai.

## 2. Render: nên có

### `Jobs__Secret`
Bí mật, ít nhất 32 ký tự, tạo như `Jwt__SecretKey`. **Trùng với `JOBS_SECRET` trên GitHub.** Bỏ trống thì không có việc định kỳ nào chạy, kể cả xóa tài khoản đến hạn. Kiểm: GitHub → Actions → Scheduled jobs → Run workflow, kết quả `HTTP 200`.

### `Web__PublicUrl`
Không bí mật. Địa chỉ web Vercel, không có `/` cuối. Nhờ nó app hiện liên kết chính sách, xóa tài khoản và báo bản mới.

### `Email__BrevoApiKey`, `Email__FromAddress`, `Email__FromName`
Khóa là bí mật. Gửi mã đặt lại mật khẩu, biên nhận nạp tiền và góp ý từ web.
1. Đăng ký brevo.com. Vào **Senders, Domains & Dedicated IPs → Senders**, thêm email người gửi, bấm xác nhận trong thư.
2. **SMTP & API → API Keys → Generate a new API key**. Khóa chỉ hiện một lần.
3. `Email__FromAddress` là email vừa xác nhận, `Email__FromName` để `VinaFlash`.

Gói miễn phí giới hạn số thư mỗi ngày (xem số hiện tại trong tài khoản Brevo). Hết hạn mức thì biên nhận tự gửi lại ở lần đối soát sau, còn mã đặt lại mật khẩu phải yêu cầu lại.

### `Google__ClientId`, `Google__ClientSecret`
`Google__ClientSecret` là bí mật và chỉ nằm ở máy chủ. Đăng nhập bằng Google trong app; trang quản trị vẫn dùng email và mật khẩu. Thiếu một trong hai thì app tự ẩn nút Google. Cách lấy từng bước: [HUONG_DAN_DANG_NHAP_GOOGLE.md](HUONG_DAN_DANG_NHAP_GOOGLE.md). Kiểm: trang quản trị → **Tình trạng** → dòng Google → **Thử kết nối**.

### `Fcm__ServiceAccountJson`
Bí mật. Đẩy thông báo. Lấy: console.firebase.google.com → **Project settings → Service accounts → Generate new private key**, rồi đổi tệp thành một dòng:
```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("D:\key vinaflash\service-account.json")) | Set-Clipboard
```
Dán vào Render. Sau đó trang quản trị → **Tính năng** → bật **Thông báo đẩy**.

Biến `Fcm__ProjectId` bạn đang có trên Render không còn ai đọc (mã dự án nằm sẵn trong tệp trên). Xóa đi được.

## 3. Render: nạp tiền

Từng bước có hướng dẫn riêng ở [HUONG_DAN_THANH_TOAN.md](HUONG_DAN_THANH_TOAN.md).

### `Payment__Enabled`
Không bí mật. `false` cho tới khi thử xong gói 2.000 đ. Tắt thì không tạo đơn mới nhưng vẫn nhận tiền của đơn đang chờ.

### `Payment__BankBin`, `Payment__BankCode`, `Payment__BankName`
Không bí mật. Ví dụ `970422`, `mb`, `MB Bank`. Tra ở https://vietqr.app/banks.json.

### `Payment__AccountNumber`, `Payment__AccountName`
Số tài khoản nhận tiền (hoặc tài khoản ảo nếu ngân hàng bắt buộc) và tên chủ, viết hoa không dấu. Người mua sẽ thấy hai giá trị này, nhưng đừng đưa lên GitHub.

### `Payment__ContentPrefix`
Không bí mật, thường bỏ trống. Chỉ VietinBank cá nhân cần `SEVQR`.

### `Payment__SupportContact`
Không bí mật. Email hoặc số điện thoại hiện ở màn nạp tiền khi có sự cố.

### `Sepay__WebhookSecret`
Bí mật, ít nhất 16 ký tự. **Trùng với Secret Key trên SePay.** Thiếu nó thì API từ chối mọi báo tiền.

### `Sepay__ApiToken`
Bí mật, nên có. Để tìm khoản tiền bị lỡ khi máy chủ ngủ. Lấy: my.sepay.vn → **Cấu hình Công ty → API Access → Thêm API**.

### `Sepay__ApiUrl`
Không bí mật, bình thường bỏ trống. Chỉ đặt `https://userapi-sandbox.sepay.vn/v2` khi thử với Test mode.

## 4. Render: tùy chọn

### `Media__Provider`
Không bí mật. `R2` hoặc `Cloudinary`. Bỏ trống thì dùng R2 nếu đủ khóa, không thì Cloudinary.

### `Cloudinary__CloudName`, `Cloudinary__ApiKey`, `Cloudinary__ApiSecret`
`ApiSecret` là bí mật. Lưu ảnh, tự đổi cỡ và định dạng. Miễn phí 25 credit mỗi tháng, [không cần thẻ](https://cloudinary.com/pricing). Lấy: cloudinary.com → **Settings → API Keys**. Cloud name ở đầu trang đó. Tệp trên 4,4 MB phải dùng R2.

### `R2__AccountId`, `R2__AccessKeyId`, `R2__SecretAccessKey`, `R2__BucketName`, `R2__PublicBaseUrl`
`SecretAccessKey` là bí mật. Miễn phí [10 GB mỗi tháng](https://developers.cloudflare.com/r2/pricing/); Cloudflare có thể đòi thẻ khi bật R2.
1. dash.cloudflare.com → **R2 → Create bucket**, tên `vinaflash-media`.
2. Trong bucket: **Settings → Public access** → gắn tên miền riêng hoặc bật địa chỉ `r2.dev`. Đó là `R2__PublicBaseUrl`.
3. **Settings → CORS policy**: cho phép `PUT` từ địa chỉ web, header `content-type`.
4. **R2 → Manage API tokens → Create**, quyền **Object Read & Write**, chỉ bucket này. Account ID nằm ở trang R2.

### `Turnstile__SecretKey`
Bí mật. Chặn bot ở đăng nhập quản trị, xóa tài khoản và góp ý trên web. [Miễn phí](https://developers.cloudflare.com/turnstile/plans/). Lấy: Cloudflare → **Turnstile → Add widget**, thêm tên miền web, kiểu **Managed**. Đặt cùng lúc với `NEXT_PUBLIC_TURNSTILE_SITE_KEY` trên Vercel. Đường đăng nhập của app gốc không có Turnstile mà dựa vào giới hạn 10 lần mỗi phút.

### `Sentry__Dsn`
Không hẳn bí mật nhưng đừng đăng công khai. Báo lỗi máy chủ. Miễn phí [5.000 lỗi mỗi tháng, 1 người dùng](https://sentry.io/pricing/). Lấy: sentry.io → **Create project** → chọn .NET → chép dòng DSN.

### `AiTutor__Provider`, `AiTutor__ApiKey`, `AiTutor__Models`
Khóa là bí mật và chỉ nằm ở máy chủ, không bao giờ vào app. Dùng cho Bông, nhập vai và Hỏi Flashy. `AiTutor__Provider` là `Gemini`, khóa lấy ở aistudio.google.com. Bật thêm **AI Gia sư** ở trang quản trị → **Tính năng**.

`AiTutor__Models` không bắt buộc. Mỗi mục là `tên:mức nghĩ:lượt mỗi phút:lượt mỗi ngày`, cách nhau dấu phẩy, thử lần lượt từ trái sang. Mặc định:

```
gemini-helium:minimal:5:20,gemini-3.5-flash-lite:minimal:15:500,gemini-3.1-flash-lite:minimal:15:500
```

Số lượt phải khớp với trang hạn mức của dự án trong Google AI Studio. Đó là hạn mức cho **cả app**, không phải mỗi người. Từ 1.8.0, `AiTutor__Model` và `AiTutor__ThinkingLevel` không còn tác dụng với Gemini, xóa được.

| Biến phụ, đều có mặc định | Mặc định | Nghĩa |
|---|---|---|
| `AiTutor__FirstTextSeconds` | 4 | Chưa có chữ đầu tiên thì chuyển mô hình |
| `AiTutor__TimeoutSeconds` | 20 | Chờ tối đa giữa hai mẩu chữ, và ở mô hình cuối cùng |
| `AiTutor__MaxOutputTokens` | 1500 | Trần độ dài, gồm cả phần nghĩ |
| `AiTutor__MinimumAge` | 18 | Tuổi tối thiểu dùng AI. [Google yêu cầu 18](https://ai.google.dev/gemini-api/terms), không hạ xuống |
| `AiTutor__PriceInPerMillion`, `AiTutor__PriceOutPerMillion` | 0 | USD mỗi triệu token. Gói miễn phí để 0; chuyển sang trả phí thì điền để trần chi phí mỗi ngày có tác dụng |

Lưu ý: ở gói miễn phí, [Google được dùng nội dung để cải thiện sản phẩm và có thể có người đọc](https://ai.google.dev/gemini-api/terms). Hạn mức và chi phí: [CHI_PHI_AI.md](nang-cap/CHI_PHI_AI.md).

### `Jwt__AccessTokenMinutes`, `Jwt__RefreshTokenDays`
Không bí mật. Mặc định 15 phút và 14 ngày.

### `ForwardedHeaders__TrustProxy`
Không bí mật. Chỉ đặt `true` khi chạy sau một proxy khác Render.

## 5. Vercel

### `VINAFLASH_API_URL`
Bắt buộc, không bí mật. Địa chỉ API, không có `/` cuối.

### `VERCEL_PROJECT_PRODUCTION_URL`
Không phải làm gì. Vercel tự đặt biến này bằng địa chỉ thật của web. Web dùng nó cho đường dẫn chuẩn, sơ đồ trang và ảnh khi chia sẻ. Nếu tắt **Automatically expose System Environment Variables** trong Vercel thì ba thứ đó trỏ sai địa chỉ.

### `CONTACT_EMAIL`
Nên có. Email hiện ở trang liên hệ, hoàn tiền, chính sách. Các cửa hàng đòi có địa chỉ này.

### `NEXT_PUBLIC_TURNSTILE_SITE_KEY`
Tùy chọn, công khai. Site key cùng widget với `Turnstile__SecretKey`.

### `NEXT_PUBLIC_SENTRY_DSN`
Tùy chọn, công khai. Một project riêng kiểu Next.js trên Sentry.

### `CF_ANALYTICS_TOKEN`
Tùy chọn. Đếm lượt xem các trang công khai, không cookie. Lấy: Cloudflare → **Web Analytics → Add a site**, chép giá trị `token` trong đoạn mã họ đưa.

## 6. GitHub Actions

### `API_BASE_URL`
Bắt buộc, đặt ở **Variables**. Địa chỉ API. Bản đang có ở **Secrets** không còn ai đọc, xóa đi để khỏi nhầm.

### `PRODUCTION_DB_CONNECTION`
Bắt buộc, Secret. Như chuỗi trên Render nhưng **bỏ** `-pooler` trong tên máy.

### `RENDER_DEPLOY_HOOK_URL`
Bắt buộc, Secret. Render → service → **Settings → Deploy Hook**.

### `JOBS_SECRET`
Secret. Trùng với `Jobs__Secret`.

### `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD`
Bắt buộc để phát hành, Secret. Đã có, **không đổi**: đổi khóa thì không ai cài đè được nữa. Thiếu một cái, workflow phát hành dừng ngay.

### `GOOGLE_SERVICES_JSON_BASE64`
Secret. Tệp `google-services.json` đổi sang base64. Thiếu thì app không nhận thông báo đẩy.

### `SENTRY_DSN`
Tùy chọn, Variable. Project Sentry kiểu .NET MAUI cho app.

### `MSIX_IDENTITY_NAME`, `MSIX_PUBLISHER`, `MSIX_PUBLISHER_NAME`
Tùy chọn, Variable. Cho gói Microsoft Store. Lấy ở Partner Center → app → **Product management → Product identity**. Chưa có thì workflow bỏ qua gói này.

### `MAC_CERTIFICATE_P12_BASE64`, `MAC_CERTIFICATE_PASSWORD`
Tùy chọn, Secret. Chứng thư **Developer ID Application** để ký bản Mac, cần tài khoản Apple Developer (99 USD mỗi năm). Chưa có thì bản Mac được ký tạm và người dùng phải bấm Open Anyway ở lần mở đầu. Cách lấy cả nhóm khóa Apple: [APP_STORE.md](da-nen-tang/APP_STORE.md).

### `APPLE_API_KEY_P8_BASE64`, `APPLE_API_KEY_ID`, `APPLE_API_ISSUER_ID`
Tùy chọn, Secret. Khóa App Store Connect API, dùng để xin Apple xác nhận bản Mac và gửi bản iOS lên TestFlight. Phải điền đủ cả ba.

### `IOS_CERTIFICATE_P12_BASE64`, `IOS_CERTIFICATE_PASSWORD`, `IOS_PROVISION_PROFILE_BASE64`
Tùy chọn, Secret. Chứng thư **Apple Distribution** và hồ sơ App Store cho `com.vinaflash.mobile`. Thiếu thì workflow bỏ qua bản App Store, bản iOS chưa ký vẫn ra bình thường.

---

## Đổi khóa bị lộ

Làm ngay khi nghi khóa đã lên GitHub, ảnh chụp hay tin nhắn. Tạo khóa mới trước, điền vào, thấy chạy rồi mới xóa khóa cũ.

| Khóa | Các bước | Hậu quả |
|---|---|---|
| Brevo | API Keys → tạo mới → thay `Email__BrevoApiKey` → bấm Thử → xóa khóa cũ | Không |
| `Jwt__SecretKey` | Tạo chuỗi mới → thay trên Render → triển khai lại | Mọi người phải đăng nhập lại. Bài chưa gửi vẫn còn trên máy họ |
| Database | Neon → Roles → **Reset password** → thay ngay `ConnectionStrings__DefaultConnection` và `PRODUCTION_DB_CONNECTION` | API lỗi từ lúc đổi tới lúc triển khai xong, vài phút |
| SePay webhook | Sửa secret trên SePay và `Sepay__WebhookSecret` liền nhau → chạy **Đối soát ngay** | Tiền vào trong lúc đổi được cộng khi đối soát |
| SePay API | Tạo token mới → thay `Sepay__ApiToken` → xóa token cũ | Không |
| Cloudinary | Settings → API Keys → tạo cặp mới → thay → vô hiệu cặp cũ | Ảnh cũ vẫn xem được |
| FCM | Google Cloud → IAM → Service Accounts → Keys → tạo mới → thay `Fcm__ServiceAccountJson` → xóa khóa cũ | Không |
| Khóa ký Android | **Không đổi được.** Giữ bản sao lưu, đổi mật khẩu kho nếu chỉ lộ mật khẩu | Mất khóa là phải ra app mới, người dùng cài lại từ đầu |
