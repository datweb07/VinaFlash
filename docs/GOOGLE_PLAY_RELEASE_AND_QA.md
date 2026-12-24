# Hướng dẫn Ký App Android, Google Play Internal Testing & Checklist QA

---

## 1. Tạo Keystore & Ký bản Release Android (`.aab`)

> **QUAN TRỌNG**: Tuyệt đối không commit file `.keystore` hay mật khẩu lên Git. Lưu keystore vào password manager/CI Secrets.

### Bước 1: Tạo Upload Keystore (chỉ làm 1 lần)
```powershell
keytool -genkeypair -v `
  -keystore vinaflash-upload.keystore `
  -alias vinaflash_release `
  -keyalg RSA -keysize 2048 -validity 10000
```

### Bước 2: Build & ký Android App Bundle (`.aab`)
Truyền tham số qua CLI / biến môi trường (không ghi cứng đường dẫn SDK hay mật khẩu vào `.csproj`):
```powershell
dotnet publish src/VinaFlash.Mobile/VinaFlash.Mobile.csproj `
  -f net10.0-android `
  -c Release `
  -p:AndroidSdkDirectory=D:\Sdk `
  -p:AndroidPackageFormat=aab `
  -p:AndroidKeyStore=true `
  -p:AndroidSigningKeyStore="C:\Secrets\vinaflash-upload.keystore" `
  -p:AndroidSigningKeyAlias="vinaflash_release" `
  -p:AndroidSigningKeyPass="$env:VINAFLASH_KEY_PASS" `
  -p:AndroidSigningStorePass="$env:VINAFLASH_STORE_PASS"
```
File `.aab` đã ký nằm tại: `src/VinaFlash.Mobile/bin/Release/net10.0-android/publish/*-Signed.aab`.

---

## 2. Phát hành lên Google Play Internal Testing

1. Đăng nhập **Google Play Console** → tạo ứng dụng **VinaFlash** (ngôn ngữ mặc định: Tiếng Việt).
2. Bật **Play App Signing** (Google giữ App Signing Key, bạn dùng Upload Key ở bước 1).
3. Vào **Testing → Internal testing → Create new release** → tải file `*-Signed.aab`.
4. Khai báo **Data Safety (An toàn dữ liệu)** khớp đúng kiến trúc Giai đoạn 17:
   - **Dữ liệu thu thập**: Email, tên hiển thị, tiến độ học tập.
   - **Âm thanh luyện nói**: xử lý cục bộ qua Android `SpeechRecognizer`, **không lưu bản ghi âm lên máy chủ mặc định**.
   - **Quyền xóa tài khoản**: cung cấp hướng dẫn xóa trong app (*Hồ sơ → Quyền riêng tư & Dữ liệu cá nhân → Yêu cầu xóa tài khoản*, ẩn danh sau 14 ngày) và URL chính sách `/api/privacy/policy`.
   - **Bảo vệ trẻ em dưới 16 tuổi**: cổng tuổi tự động chuyển hồ sơ sang Riêng tư, khóa Xã hội/Feed/Quà tặng/AI.
   - **Kiếm tiền / In-app purchases**: chưa triển khai (không bán vật phẩm tiền thật, không bán lợi thế League).
5. Thêm danh sách email tester vào Internal Testing track và chia sẻ opt-in link.

---

## 3. Checklist Chất lượng, Hiệu năng & Khả năng truy cập (Accessibility)

### Hiệu năng & 60fps
- [ ] **Hiệu ứng ăn mừng GĐ1**: Mở *Hồ sơ → Phòng thử hiệu ứng (Debug)* trên máy Android tầm trung, bật *Developer Options → Profile HWUI rendering (On screen as bars)* xác nhận mọi khung hình Confetti/XP/Huy hiệu/Hộp quà/Lửa streak nằm dưới vạch xanh 16.6ms (60fps).
- [ ] **Chỉ mục DB**: Đã đánh index composite trên `activity_events(UserId, CreatedAt)`, `wallet_transactions(IdempotencyKey UNIQUE)`, `league_members(LeagueGroupId, WeeklyXp)`, `ai_tutor_usage_logs(UserId, UsageDateUtc UNIQUE)`, `user_privacy_compliances(UserId UNIQUE)`.
- [ ] **Kiểm thử tải (k6)**:
  ```powershell
  k6 run -e BASE_URL=http://localhost:5000 -e ACCESS_TOKEN=<jwt> -e LESSON_ID=<guid> scripts/loadtest/k6-vinaflash.js
  ```
  Mục tiêu: `p(95) < 300ms`, tỷ lệ lỗi `< 1%`.

### Khả năng truy cập (Accessibility)
- [ ] **WCAG AA Light/Dark**: Toàn bộ design tokens + 11 theme sự kiện mùa đã được kiểm tra tỷ lệ tương phản `>= 4.5:1` bằng công thức W3C trong `SeasonalEventPolicy`.
- [ ] **Reduce Motion**: Bật công tắc *Giảm chuyển động* trong Hồ sơ (hoặc cài đặt hệ điều hành) → `RewardCelebrationHost` tắt pháo giấy/chuyển động mạnh, chuyển sang hiển thị tĩnh dịu mắt.
- [ ] **TalkBack & Cỡ chữ lớn**: Kiểm tra đọc màn hình TalkBack trên Học bài, Luyện nói, Shop và Quyền riêng tư; các layout đều bọc `ScrollView` + `Grid` co giãn để không bị cắt chữ khi tăng cỡ chữ hệ thống lên 130%.

### Bảo mật & Kiểm thử tự động
- [ ] Chạy toàn bộ **249 Unit + Integration + Security Pen-Tests**:
  ```powershell
  dotnet test tests/VinaFlash.Tests/VinaFlash.Tests.csproj --verbosity minimal
  ```
- [ ] Chạy Typecheck & Playwright E2E cho Web Admin:
  ```powershell
  npm --prefix web/admin run typecheck
  npx playwright test web/admin/e2e/admin-smoke.spec.ts
  ```
