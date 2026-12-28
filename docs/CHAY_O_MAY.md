# Chạy VinaFlash ở máy

Cần: .NET 10 SDK, Node.js 22, Docker Desktop, Android SDK (ở đây ví dụ `D:\Sdk`). Chạy lệnh từ thư mục gốc của repo.

## 1. API và database

Tạo `.env` từ `.env.example` nếu chưa có, đặt `JWT_SECRET_KEY` từ 32 ký tự ngẫu nhiên (API từ chối khóa mẫu), rồi:
```powershell
docker compose up -d --build api
```
Mở http://localhost:8080/health, thấy `healthy` là xong. Tạo tài khoản quản trị:
```powershell
dotnet run --project src/VinaFlash.Api -- seed-admin --email admin@example.test --password "<mật khẩu mạnh>"
```

## 2. Web

```powershell
npm --prefix web/admin ci
```
```powershell
npm --prefix web/admin run dev
```
Mở http://localhost:3000/login (quản trị) hoặc http://localhost:3000 (trang công khai), thêm `/en` để xem tiếng Anh.

## 3. App

Windows:
```powershell
dotnet build src/VinaFlash.Mobile -f net10.0-windows10.0.19041.0 -p:MobileTargetFramework=net10.0-windows10.0.19041.0 -p:VfDev=true -p:API_BASE_URL=http://localhost:8080
```
Có `VfDev=true` thì dữ liệu nằm riêng ở `%LOCALAPPDATA%\VinaFlashDev`. Thiếu cờ này là app thử mở chung dữ liệu với bản đang dùng trên máy.

**Bản Dev trên điện thoại thật.** Cài song song với bản chính, tên "VinaFlash Dev", nối API ở máy qua cáp USB. Chỉ bản này được phép dùng HTTP, và chỉ tới `localhost`.
```powershell
dotnet build src/VinaFlash.Mobile -c Release -f net10.0-android -p:MobileTargetFramework=net10.0-android -p:RuntimeIdentifier=android-arm64 -p:VfDev=true -p:AndroidPackageFormat=apk -p:API_BASE_URL=http://localhost:8080 -p:AndroidSdkDirectory=D:\Sdk
```
```powershell
adb -s <serial> reverse tcp:8080 tcp:8080
```
```powershell
adb -s <serial> install -r src/VinaFlash.Mobile/bin/Release/net10.0-android/android-arm64/com.vinaflash.mobile.dev-Signed.apk
```
Xong thì gỡ: `adb -s <serial> uninstall com.vinaflash.mobile.dev`. Đừng gõ nhầm tên bản chính.

## 4. Kiểm thử

```powershell
dotnet test tests/VinaFlash.Tests
```
Chạy trên PostgreSQL thật như CI:
```powershell
docker run -d --name vf-test-pg -e POSTGRES_PASSWORD=ci_only -p 55432:5432 postgres:16-alpine
```
```powershell
$env:VINAFLASH_TEST_POSTGRES='Host=localhost;Port=55432;Username=postgres;Password=ci_only'; dotnet test tests/VinaFlash.Tests
```
Luồng bấm app thật trên máy ảo: [tests/e2e/README.md](../tests/e2e/README.md).

## 5. Thử nạp tiền ở máy

Đặt các biến `Payment__*` và `Sepay__WebhookSecret` bằng giá trị giả, rồi gửi webhook ký đúng chuẩn:
```powershell
python tools/payment/gui_webhook.py --secret "<Sepay__WebhookSecret>" --account "<Payment__AccountNumber>" --code VFXXXXXXXXXX --amount 19000
```
