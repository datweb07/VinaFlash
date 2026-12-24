# Hướng dẫn Triển khai Production - VinaFlash Ecosystem

Tài liệu này hướng dẫn cấu hình đầy đủ hạ tầng production cho **VinaFlash** (ASP.NET Core 8 API, PostgreSQL, Next.js 15 Admin BFF, Cloudflare R2 / AWS S3 / Cloudinary, AI Tutor & FCM Push) mà **không bao giờ hard-code bí mật vào mã nguồn**.

---

## 1. Kiến trúc triển khai khuyến nghị

```mermaid
flowchart LR
    Mobile["Mobile App (.NET MAUI Android/Windows)"] -->|HTTPS + JWT| API["VinaFlash API (Render / AWS)"]
    Browser["Admin Browser"] -->|HTTPS + httpOnly Cookie| BFF["Web Admin Next.js BFF (Vercel / Render)"]
    BFF -->|Server-to-Server Bearer| API
    API --> PG["PostgreSQL 16 (Render / Neon / AWS RDS)"]
    API --> R2["Cloudflare R2 / AWS S3 / Cloudinary"]
    API -.->|Feature Flag OFF by default| AI["Gemini / OpenAI-Compatible REST"]
    API -.->|Feature Flag OFF by default| FCM["FCM HTTP v1"]
```

---

## 2. Cơ sở dữ liệu PostgreSQL (Render / Neon / Supabase / AWS RDS)

1. Tạo database PostgreSQL 16 (khuyến nghị region gần Việt Nam như **Singapore `ap-southeast-1`**).
2. Lấy chuỗi kết nối dạng Npgsql:
   ```text
   Host=<db-host>;Port=5432;Database=vinaflash;Username=<user>;Password=<password>;SSL Mode=Require;Trust Server Certificate=true
   ```
3. Chạy EF Core Migration trước khi bật traffic (hoặc bật `Database__AutoMigrate=true` cho môi trường staging/internal):
   ```powershell
   dotnet ef database update --project src/VinaFlash.Infrastructure.Server --startup-project src/VinaFlash.Api
   ```
4. Tạo tài khoản Admin đầu tiên qua CLI (không hard-code mật khẩu):
   ```powershell
   dotnet run --project src/VinaFlash.Api -- seed-admin --email admin@yourdomain.com --password "<StrongPassword>"
   ```

---

## 3. Lưu trữ Media & CDN (Cloudflare R2 / AWS S3 / Cloudinary)

VinaFlash API đã tích hợp sẵn `MediaStorageService` theo chuẩn S3-compatible (`R2Storage:*`), tương thích trực tiếp với **Cloudflare R2** và **AWS S3**.

### Phương án A - Cloudflare R2 (Khuyên dùng: 0 phí egress)
1. Vào **Cloudflare Dashboard → R2 Object Storage → Create bucket** (ví dụ: `vinaflash-media`).
2. Gắn Custom Domain (ví dụ: `https://cdn.vinaflash.vn`) hoặc bật Public R2.dev URL cho ảnh/audio học tập công khai.
3. Tạo API Token (**Manage R2 API Tokens → Object Read & Write** cho bucket `vinaflash-media`).
4. Cấu hình biến môi trường trên server API:
   - `R2Storage__AccountId=<cloudflare-account-id>`
   - `R2Storage__AccessKeyId=<r2-access-key>`
   - `R2Storage__SecretAccessKey=<r2-secret-key>`
   - `R2Storage__BucketName=vinaflash-media`
   - `R2Storage__PublicBaseUrl=https://cdn.vinaflash.vn`

### Phương án B - AWS S3 + CloudFront
1. Tạo bucket S3 tại `ap-southeast-1` (Singapore), tắt public bucket access trực tiếp và gắn **CloudFront OAC**.
2. Tạo IAM User chỉ có quyền tối thiểu `s3:PutObject`, `s3:GetObject`, `s3:DeleteObject` trên `arn:aws:s3:::vinaflash-media/*`.
3. Điền endpoint S3 vào `R2Storage__EndpointUrl=https://s3.ap-southeast-1.amazonaws.com`, `R2Storage__PublicBaseUrl=https://<cloudfront-domain>`.

### Phương án C - Cloudinary (nếu muốn tự động tối ưu ảnh/WebP)
- Nếu chuyển sang Cloudinary cho ảnh sự kiện/avatar tĩnh: tạo Upload Preset (signed), lưu `CLOUDINARY_CLOUD_NAME`, `CLOUDINARY_API_KEY`, `CLOUDINARY_API_SECRET` trong biến môi trường server và trả URL tối ưu (`f_auto,q_auto`) vào bảng `media_assets`.

---

## 4. Triển khai Backend API lên Render hoặc AWS

### Trên Render (Web Service – Docker)
1. Kết nối repo GitHub → chọn **New Web Service** → trỏ tới Dockerfile của `VinaFlash.Api` (hoặc runtime .NET 8).
2. Cấu hình **Health Check Path**: `/health/ready` (Render sẽ chỉ chuyển traffic khi kết nối PostgreSQL thành công).
3. Khai báo đầy đủ **Environment Variables** (xem mục 6).

### Trên AWS (ECS Fargate / App Runner)
1. Build & push Docker image lên **Amazon ECR**.
2. Lưu `Jwt__SecretKey`, `ConnectionStrings__DefaultConnection`, `AiTutor__ApiKey` trong **AWS Secrets Manager** (inject vào container dưới dạng environment variable).
3. Cấu hình ALB Target Group health check:
   - Liveness: `GET /health`
   - Readiness: `GET /health/ready`

---

## 5. Triển khai Web Admin (Next.js 15 BFF) lên Vercel hoặc Render

Web Admin dùng mô hình **BFF + `httpOnly` cookie**, không bao giờ lưu JWT trong `localStorage`.

1. Root Directory: `web/admin`
2. Build Command: `npm ci && npm run build`
3. Start Command (Render): `npm run start`
4. Biến môi trường bắt buộc:
   - `BACKEND_API_URL=https://api.vinaflash.vn` (chỉ dùng phía server Next.js, không gắn `NEXT_PUBLIC_`)
   - `NODE_ENV=production`
5. Cấu hình CORS trên Backend API (`Cors__AllowedOrigins__0=https://admin.vinaflash.vn`).

---

## 6. Bảng tổng hợp biến môi trường (`.env` / Secrets Reference)

| Biến môi trường | Bắt buộc | Mặc định / Ghi chú |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | Có | `Production` |
| `ConnectionStrings__DefaultConnection` | Có | Chuỗi kết nối PostgreSQL 16 (SSL Require) |
| `Jwt__Issuer` | Có | `VinaFlash.Api` |
| `Jwt__Audience` | Có | `VinaFlash.Clients` |
| `Jwt__SecretKey` | Có | Chuỗi ngẫu nhiên ≥ 64 ký tự (không commit Git) |
| `Jwt__AccessTokenMinutes` | Không | `15` |
| `Jwt__RefreshTokenDays` | Không | `14` |
| `Database__AutoMigrate` | Không | `false` ở production (chạy migration qua CI) |
| `Swagger__Enabled` | Không | `false` ở production |
| `Cors__AllowedOrigins__0` | Có | `https://admin.vinaflash.vn` |
| `R2Storage__AccountId` | Tùy chọn | Cloudflare Account ID |
| `R2Storage__AccessKeyId` | Tùy chọn | R2 / S3 Access Key |
| `R2Storage__SecretAccessKey` | Tùy chọn | R2 / S3 Secret Key |
| `R2Storage__BucketName` | Tùy chọn | `vinaflash-media` |
| `R2Storage__PublicBaseUrl` | Tùy chọn | `https://cdn.vinaflash.vn` |
| `AiTutor__Provider` | Tùy chọn | `Fake` (mặc định), `Gemini`, hoặc `OpenAICompatible` |
| `AiTutor__ApiKey` | Tùy chọn | Key Gemini/OpenAI - **đọc qua User Secrets / Env, không log** |
| `AiTutor__Model` | Tùy chọn | `gemini-2.0-flash` |
| `Fcm__ProjectId` | Tùy chọn | Firebase Project ID (chỉ dùng khi bật flag FCM) |
| `Fcm__BearerAccessToken` | Tùy chọn | OAuth2 Bearer token cho FCM HTTP v1 |

### Feature Flags an toàn mặc định TẮT (bảng `app_settings` - bật từ Admin Console)
- `ai.tutor.enabled` = `"false"` (tắt khẩn cấp: `ai.tutor.emergency_disabled` = `"true"`)
- `ai.tutor.daily_turn_limit` = `"15"`
- `ai.tutor.daily_global_cost_cap_usd` = `"5.00"`
- `notifications.fcm.enabled` = `"false"`
- `speaking.cloud.enabled` = `"false"` (đang dùng Android `SpeechRecognizer` local = `$0`)
