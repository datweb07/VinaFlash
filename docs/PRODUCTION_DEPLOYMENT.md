# Hướng dẫn Triển khai Production - VinaFlash Ecosystem

Tài liệu này hướng dẫn cấu hình đầy đủ hạ tầng production cho **VinaFlash** (ASP.NET Core 10 API, PostgreSQL, Next.js 15 Admin BFF, Cloudflare R2, AI Tutor & FCM Push) mà **không bao giờ hard-code bí mật vào mã nguồn**.

---

## 1. Kiến trúc triển khai khuyến nghị

```mermaid
flowchart LR
    Mobile["Mobile App (.NET MAUI Android/Windows)"] -->|HTTPS + JWT| API["VinaFlash API (Render / AWS)"]
    Browser["Admin Browser"] -->|HTTPS + httpOnly Cookie| BFF["Web Admin Next.js BFF (Vercel / Render)"]
    BFF -->|Server-to-Server Bearer| API
    API --> PG["PostgreSQL 16 (Render / Neon / AWS RDS)"]
    API --> R2["Cloudflare R2"]
    API -.->|Feature Flag OFF by default| AI["Gemini / OpenAI-Compatible REST"]
    API -.->|Feature Flag OFF by default| FCM["FCM HTTP v1"]
```

---

## 2. Cơ sở dữ liệu PostgreSQL (Render / Neon / Supabase / AWS RDS)

1. Tạo database PostgreSQL 16 (khuyến nghị region gần Việt Nam như **Singapore `ap-southeast-1`**).
2. Lấy **hai** chuỗi kết nối dạng Npgsql. Với Neon, địa chỉ có `-pooler` dành cho API, địa chỉ trực tiếp dành cho migration:
   ```text
   API:       Host=ep-xxx-pooler.<region>.aws.neon.tech;Port=5432;Database=neondb;Username=<user>;Password=<password>;SSL Mode=Require;Maximum Pool Size=20;No Reset On Close=true
   Migration: Host=ep-xxx.<region>.aws.neon.tech;Port=5432;Database=neondb;Username=<user>;Password=<password>;SSL Mode=Require
   ```
3. Migration và dữ liệu gốc chạy bằng lệnh `migrate`, **trước** khi triển khai bản mới. Bình thường `.github/workflows/deploy-api.yml` làm việc này (mục 4). Muốn chạy tay:
   ```powershell
   $env:ConnectionStrings__DefaultConnection = "<chuỗi trực tiếp>"; dotnet run --project src/VinaFlash.Api -- migrate
   ```
   Khi `Database__AutoMigrate=false`, API **từ chối khởi động** nếu database còn migration chưa chạy. Render giữ nguyên bản cũ đang chạy, nên người dùng không bị ảnh hưởng.
   Sửa nội dung trong một seeder thì phải tăng `DatabaseInitializer.SeedVersion`, nếu không dữ liệu mới sẽ không được nạp.
4. Tạo tài khoản Admin đầu tiên qua CLI (không hard-code mật khẩu):
   ```powershell
   dotnet run --project src/VinaFlash.Api -- seed-admin --email admin@yourdomain.com --password "<StrongPassword>"
   ```

---

## 3. Lưu trữ Media & CDN (Cloudflare R2)

Khi chưa cấu hình R2, máy dev lưu tạm trên ổ đĩa. Production **từ chối tải lên** với mã `MEDIA_STORAGE_NOT_CONFIGURED`, vì ổ đĩa của Render bị xóa sau mỗi lần ngủ hoặc triển khai.

1. Vào **Cloudflare Dashboard → R2 Object Storage → Create bucket** (ví dụ: `vinaflash-media`).
2. Gắn Custom Domain hoặc bật Public R2.dev URL cho ảnh/audio học tập công khai.
3. Tạo API Token (**Manage R2 API Tokens → Object Read & Write** cho bucket đó).
4. Cấu hình biến môi trường trên server API:
   - `R2__AccountId=<cloudflare-account-id>`
   - `R2__AccessKeyId=<r2-access-key>`
   - `R2__SecretAccessKey=<r2-secret-key>`
   - `R2__BucketName=vinaflash-media`
   - `R2__PublicBaseUrl=https://<tên miền ảnh>`

---

## 4. Triển khai Backend API lên Render hoặc AWS

### Trên Render (Web Service - Docker)
1. Kết nối repo GitHub → **New Web Service** → Dockerfile `src/VinaFlash.Api/Dockerfile` (.NET 10).
2. **Health Check Path**: `/health`. Không dùng `/health/ready`: đường dẫn đó chạm database, Render gọi liên tục sẽ giữ Neon thức và đốt hết hạn mức.
3. Khai báo **Environment Variables** (mục 6).
4. Tắt **Auto-Deploy**, rồi chép **Deploy Hook** ở trang Settings.
5. Trên GitHub, vào **Settings → Secrets and variables → Actions**, tạo:

   | Tên | Giá trị |
   |---|---|
   | `PRODUCTION_DB_CONNECTION` | Chuỗi kết nối trực tiếp (không có `-pooler`) |
   | `RENDER_DEPLOY_HOOK_URL` | Deploy Hook ở bước 4 |
   | `JOBS_SECRET` | Trùng với `Jobs__Secret` trên Render |
   | `API_BASE_URL` | `https://<tên>.onrender.com` |

Từ đó mỗi lần `main` xanh CI, `deploy-api.yml` chạy migration rồi mới gọi Render triển khai.

**Chuyển từ cấu hình cũ sang, làm đúng thứ tự:** (1) thêm 4 secret trên GitHub và `Jobs__Secret` trên Render; (2) đẩy code; (3) khi bản mới đã chạy, đặt `Database__AutoMigrate=false`, `Swagger__Enabled=false` và tắt Auto-Deploy. Đảo thứ tự có thể làm bản mới không khởi động được vì database chưa migrate (bản cũ vẫn chạy).

### Việc định kỳ
`.github/workflows/scheduled-jobs.yml` gọi `POST /api/internal/jobs/{tên}` kèm header `X-Job-Key`:

| Việc | Lịch (giờ Việt Nam) | Nội dung |
|---|---|---|
| `league-settle` | 07:20 thứ Hai | Chốt tuần giải đấu |
| `daily-maintenance` | 02:10 mỗi đêm | Chốt tuần còn sót, xóa tài khoản đến hạn, dọn thông báo > 60 ngày, bảng tin > 90 ngày, nhật ký việc > 30 ngày |

Kết quả xem ở trang quản trị **Sức khỏe hệ thống**. Lỗi (kể cả lỗi một phần) làm workflow đỏ và GitHub gửi email. GitHub tự tắt lịch của repo công khai sau 60 ngày không có hoạt động; bật lại ở tab Actions.

### IP thật của người dùng
API chỉ đọc `X-Forwarded-For` khi chạy trên Render (biến `RENDER=true` có sẵn) hoặc khi đặt `ForwardedHeaders__TrustProxy=true`, và chỉ bỏ qua các chặng là mạng nội bộ hoặc Cloudflare. Kiểm tra sau khi triển khai: đăng nhập trang quản trị, sửa một mục bất kỳ, xem cột `IpAddress` của bảng `audit_logs` có đúng IP của bạn không.

### Trên AWS (ECS Fargate / App Runner)
1. Build & push Docker image lên **Amazon ECR**.
2. Lưu `Jwt__SecretKey`, `ConnectionStrings__DefaultConnection`, `AiTutor__ApiKey` trong **AWS Secrets Manager** (inject vào container dưới dạng environment variable).
3. Cấu hình ALB Target Group health check:
   - Liveness: `GET /health`
   - Readiness: `GET /health/ready` (chạm database, không dùng với Neon Free)

---

## 5. Triển khai Web Admin (Next.js 15 BFF) lên Vercel hoặc Render

Web Admin dùng mô hình **BFF + `httpOnly` cookie**, không bao giờ lưu JWT trong `localStorage`.

1. Root Directory: `web/admin`
2. Build Command: `npm ci && npm run build`
3. Start Command (Render): `npm run start`
4. Biến môi trường bắt buộc:
   - `VINAFLASH_API_URL=https://api.vinaflash.vn` (chỉ dùng phía server Next.js, không gắn `NEXT_PUBLIC_`)
   - `NODE_ENV=production`
5. Cấu hình CORS trên Backend API (`Cors__AllowedOrigins__0=https://admin.vinaflash.vn`).

---

## 6. Bảng tổng hợp biến môi trường (`.env` / Secrets Reference)

| Biến môi trường | Bắt buộc | Mặc định / Ghi chú |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | Có | `Production` |
| `ConnectionStrings__DefaultConnection` | Có | Chuỗi có `-pooler` (mục 2). Thiếu thì API dừng ngay khi khởi động |
| `Jwt__Issuer` | Có | `VinaFlash.Api` |
| `Jwt__Audience` | Có | `VinaFlash.Clients` |
| `Jwt__SecretKey` | Có | Chuỗi ngẫu nhiên ≥ 32 ký tự (nên 64), không commit Git. Thiếu, quá ngắn hoặc còn là giá trị mẫu thì API dừng ngay |
| `Jwt__AccessTokenMinutes` | Không | `15` |
| `Jwt__RefreshTokenDays` | Không | `14` |
| `Database__AutoMigrate` | Không | `false` ở production (chạy migration qua CI) |
| `Jobs__Secret` | Nên có | ≥ 32 ký tự. Bỏ trống thì việc định kỳ không chạy, tài khoản đã yêu cầu xóa sẽ **không** bị xóa |
| `ForwardedHeaders__TrustProxy` | Không | Chỉ đặt `true` khi chạy sau proxy khác Render |
| `Swagger__Enabled` | Không | `false` ở production |
| `Cors__AllowedOrigins__0` | Có | `https://admin.vinaflash.vn` |
| `R2__AccountId` | Tùy chọn | Cloudflare Account ID |
| `R2__AccessKeyId` | Tùy chọn | R2 / S3 Access Key |
| `R2__SecretAccessKey` | Tùy chọn | R2 / S3 Secret Key |
| `R2__BucketName` | Tùy chọn | `vinaflash-media` |
| `R2__PublicBaseUrl` | Tùy chọn | `https://cdn.vinaflash.vn` |
| `AiTutor__Provider` | Tùy chọn | `Fake` (mặc định), `Gemini`, hoặc `OpenAICompatible` |
| `AiTutor__ApiKey` | Tùy chọn | Key Gemini/OpenAI - **đọc qua User Secrets / Env, không log** |
| `AiTutor__Model` | Tùy chọn | `gemini-2.0-flash` |
| `Fcm__ProjectId` | Tùy chọn | Firebase Project ID (chỉ dùng khi bật flag FCM) |
| `Fcm__ServiceAccountJson` | Tùy chọn | File tài khoản dịch vụ Firebase (base64), xem `SETUP_THONG_BAO.md` |
| `Email__BrevoApiKey`, `Email__FromAddress` | Tùy chọn | Quên mật khẩu, xem `SETUP_THONG_BAO.md` |

### Feature Flags an toàn mặc định TẮT (bảng `app_settings` - bật từ Admin Console)
- `ai.tutor.enabled` = `"false"` (tắt khẩn cấp: `ai.tutor.emergency_disabled` = `"true"`)
- `ai.tutor.daily_turn_limit` = `"15"`
- `ai.tutor.daily_global_cost_cap_usd` = `"5.00"`
- `notifications.fcm.enabled` = `"false"`
- `speaking.cloud.enabled` = `"false"` (đang dùng Android `SpeechRecognizer` local = `$0`)
