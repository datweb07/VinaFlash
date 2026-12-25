# Kế hoạch đưa VinaFlash lên production

Kết quả GĐ0, ngày 24/12/2026, tại commit `4516c86` (nhánh `main`). Trong GĐ0 không có dòng code nào bị sửa.

Tài liệu gồm: [1. Mốc ban đầu](#1-mốc-ban-đầu) · [2. Bảng xác nhận lỗi](#2-bảng-xác-nhận-lỗi-mục-3) · [3. Lỗi mới phát hiện](#3-lỗi-mới-phát-hiện) · [4. Kế hoạch từng giai đoạn](#4-kế-hoạch-từng-giai-đoạn) · [5. Rủi ro](#5-rủi-ro-xuyên-suốt) · [6. Câu hỏi](#6-câu-hỏi-cần-trả-lời)

---

## 1. Mốc ban đầu

### 1.1. Kết quả chạy

| Hạng mục | Kết quả | Ghi chú |
|---|---|---|
| Test .NET (Release) | **249 đạt / 249, 0 lỗi, 0 bỏ qua** | 180 hàm test, sinh ra 249 ca. Từ GĐ1 trở đi số ca không được dưới 249 |
| Web: `npm run typecheck` | Đạt | |
| Web: `npm run build` | Đạt, 22 trang | Next.js 15.5.31 |
| Web: test E2E | **CHƯA CHẠY** | `web/admin/e2e/admin-smoke.spec.ts` có sẵn nhưng `@playwright/test` không nằm trong `package.json` và CI không chạy file này |
| App Windows (Debug) | Đạt, 357 cảnh báo | Gần như toàn bộ là `MVVMTK0045` (tương thích AOT) |
| App Android (Debug) | Đạt, 8 cảnh báo | |
| APK Android (Release, riêng arm64) | Đạt, **23,7 MB** | Mốc để so mức tăng dung lượng khi thêm hình và Firebase |
| APK Android (Release, đủ kiến trúc) trên máy này | **Lỗi `NU1102`** | Xem N10. Trên CI thì đạt, artifact 37,6 MB |
| CI trên GitHub tại `4516c86` | Xanh cả hai workflow | |
| Docker image | **CHƯA CHẠY trên máy** | Docker Desktop đang tắt. Bước này nằm trong workflow CI đã xanh |
| Chạy app trên điện thoại hoặc máy ảo | **CHƯA CHẠY** | Không có thiết bị nào kết nối `adb` |

### 1.2. Độ phủ test (theo dòng, không tính migration)

| Dự án | Độ phủ |
|---|---|
| Domain | 95,5% |
| Application | 86,5% |
| Infrastructure.Server | 83,3% |
| Api | 64,9% |
| Infrastructure.Local | 59,6% |
| Mobile (ViewModel, giao diện) | **Không có test nào** |

Hai giới hạn của bộ test:

- Test chạy trên SQLite với `EnsureCreated`, nên 17 migration và mọi hành vi riêng của PostgreSQL (gồm `xmin` ở mục 8.4) chưa được kiểm tra.
- Môi trường `Testing` tắt giới hạn tần suất, bỏ qua bước khởi động và không chạy tác vụ nền. Vì vậy H2, H3, H6, H7 tồn tại mà test vẫn xanh.

### 1.3. Lệnh tái lập

```powershell
dotnet test tests/VinaFlash.Tests/VinaFlash.Tests.csproj -c Release
```
```powershell
npm --prefix web/admin run typecheck
```
```powershell
npm --prefix web/admin run build
```
```powershell
dotnet build src/VinaFlash.Mobile/VinaFlash.Mobile.csproj -p:MobileTargetFramework=net10.0-windows10.0.19041.0 -f net10.0-windows10.0.19041.0 -c Debug
```
```powershell
dotnet publish src/VinaFlash.Mobile/VinaFlash.Mobile.csproj -p:MobileTargetFramework=net10.0-android -f net10.0-android -c Release -r android-arm64 -p:AndroidSdkDirectory=D:\Sdk -p:AndroidPackageFormat=apk -p:AndroidKeyStore=false
```

---

## 2. Bảng xác nhận lỗi (mục 3)

**Tổng: 32 mã. 28 đúng, 4 đúng nhưng chi tiết đã khác (G2, G8, E6, H9), 0 sai.**

Cột "Cách xác nhận": **Chạy** = đã tái hiện bằng test tạm, gọi API thật trên SQLite, đặt ngoài repo. **Đọc** = đọc mã nguồn.

### 2.1. Giao diện

| Mã | Kết luận | Cách | Bằng chứng |
|---|---|---|---|
| G1 | **Đúng** | Đọc | `AccountPage.xaml` dài 405 dòng: 13 thẻ "Mở …" (dòng 184-324), thẻ Debug (327), form đăng nhập ở dòng 338. Thẻ Debug chỉ hiện ở bản debug |
| G2 | **Đã khác** | Đọc | Ngăn kéo có 5 mục. "Ôn tập từ vựng" và "Mục tiêu XP" trùng với tab. Ba mục còn lại **không trùng**: Bảng xếp hạng, Kiểm tra xếp lớp, đổi Sáng/Tối. Khi bỏ ngăn kéo ở GĐ3 phải có chỗ mới cho cả ba |
| G3 | **Đúng** | Đọc | Chỉ có ở `LearnPage`, `DecksPage`, `StatsPage`, `AccountPage`. Nút "Quay lại" bằng chữ xuất hiện ở các trang con |
| G4 | **Đúng** | Đọc | `SeasonalEventsPage.xaml:110-121` (ba tab), `SeasonalEventsViewModel.cs:398-403` (chuỗi "🎅 Mascot đội Mũ Giáng sinh") |
| G5 | **Đúng** | Đọc | `Resources/Images` chỉ có `vinaflash_logo.png`. Có 58 ký tự emoji trong mã nguồn Mobile, 92 nếu tính cả tầng dùng chung và máy chủ |
| G6 | **Đúng** | Đọc | `LearnViewModel.cs:371-377`. Khóa mẫu có 8 chương, số bài 3-3-2-2-2-1-1-1 = 15 bài |
| G7 | **Đúng** | Đọc | `LearnViewModel.cs:309-312` đếm mọi bài có `IsCompleted` |
| G8 | **Đã khác** | Chạy | Có **bốn** bộ, không phải ba. Bộ thứ tư nằm ở `StatsViewModel.PopulateLocalGamification` (dùng khi mất mạng) |
| G9 | **Đúng** | Đọc | `BindableLayout` ở 21 trang. `CollectionView` chỉ có ở `DeckDetailPage` |
| G10 | **Đúng** | Tính | Chữ trắng trên `#58CC02` là 2,09:1, trên `#1CB0F6` là 2,44:1. Sắc bóng đậm hơn (`#58A700` 3,02:1, `#1899D6` 3,20:1) **vẫn chưa đạt 4,5:1**, nên chế độ "Tăng độ tương phản" cần màu mới |

### 2.2. Báo thành công nhưng không hoạt động

| Mã | Kết luận | Cách | Bằng chứng |
|---|---|---|---|
| F1 | **Đúng** | Đọc | `AppExperienceServices.cs:65-89` chỉ xin quyền rồi trả câu "Đã bật". Toàn app không có `AlarmManager`, `WorkManager`, `NotificationChannel` hay `BOOT_COMPLETED` |
| F2 | **Đúng** | Chạy | Gửi chiến dịch: trạng thái `Sent`, `TargetCount = 3`, số bản ghi thông báo = **0**. Xem thêm N8 |
| F3 | **Đúng** | Chạy | Gửi lời mời kết bạn trả 200, số bản ghi thông báo = 0. `DispatchAsync` chỉ được gọi ở `NotificationsController.cs:70` |
| F4 | **Đúng** | Đọc | Không có gói Firebase. `RegisterDeviceTokenAsync` có trong API client nhưng không ViewModel hay service nào gọi. `FcmHttpPushNotificationSender.cs:58` đọc `Fcm:BearerToken`, tài liệu ghi `Fcm__BearerAccessToken` |
| F5 | **Đúng** | Chạy | `ProcessDueAccountAnonymizationsAsync` chỉ được gọi trong test. Gọi được rồi thì vẫn xóa **chưa đủ**, xem N3 |
| F6 | **Đúng** | Đọc | Không có mã nào liên quan ở API, app và web. Đổi mật khẩu cũng chưa có |
| F7 | **Đúng** | Chạy | Học lần cuối 10 ngày trước, API vẫn trả `CurrentStreak = 12`. Giá trị thô này còn được đọc ở bảng xếp hạng, giải đấu, hồ sơ, bạn bè, đồng bộ, trang quản trị và tiện ích màn hình chính |

### 2.3. Sự kiện

| Mã | Kết luận | Cách | Bằng chứng |
|---|---|---|---|
| E1 | **Đúng** | Chạy | Tạo sự kiện kèm `tasks[]`: trả 201, lưu 0 nhiệm vụ. DTO `AdminUpsertSeasonalEventRequest` không có các trường này. Web không có form |
| E2 | **Đúng, nặng hơn mô tả** | Chạy + đọc | JSON thật trả `isEmergencyDisabled`, `accentHexLight`, `bannerTitle`, `mascotHatKey`, `status: 1`. Hậu quả thêm: xem N4 |
| E3 | **Đúng** | Chạy | Seed hôm nay cho Giáng sinh 19/12 → **18/01**, Tết 23/01 → 12/02 với 0 nhiệm vụ, 0 mốc, 0 vật phẩm |
| E4 | **Đúng** | Chạy | Đổi quà `AvatarPart` không tồn tại: trả 200, trừ 10 vật phẩm, túi đồ vẫn trống |
| E5 | **Đúng** | Chạy | Gửi hai lần cùng khóa: số dư 100 → 85 → **70**, xu chỉ cộng một lần (25). Người dùng trả hai lần, nhận một lần. App cũng góp phần gây lỗi, xem N9 |
| E6 | **Đã khác** | Chạy + đọc | Mất cập nhật: **đúng**. 60 cộng đồng thời 15 và 25 ra 85 thay vì 100, không có ngoại lệ. Tách giao dịch: **chỉ đúng khi nhận mốc thưởng bằng xu/kim cương** (`ClaimTierAsync`). Nhận nhiệm vụ chỉ có một lần lưu. Đổi quà ghi chung một lần lưu nhưng bỏ qua kết quả thất bại của `CreditAsync` |

### 2.4. Hạ tầng và bảo mật

| Mã | Kết luận | Cách | Bằng chứng |
|---|---|---|---|
| H1 | **Đúng** | Đọc | 6 dự án là `net8.0`: Api, Application, Domain, Infrastructure.Server, Infrastructure.Local, Tests. Thêm Dockerfile, `ci.yml` và `dotnet-ef` 8.0.11 |
| H2 | **Đúng, nặng hơn mô tả** | Chạy | Người A gửi 31 lần, **lần gọi đầu tiên của người B bị 429**. Đổi `X-Forwarded-For` không tạo phân vùng mới. **Chỉ đổi thứ tự middleware là chưa đủ**: `Identity.Name` là `null` kể cả sau khi xác thực, nên vẫn rơi về IP. Phải phân vùng theo `NameIdentifier` |
| H3 | **Đúng** | Chạy | 40 lần `register` đều 201, 60 lần `refresh` đều 401, không lần nào 429 |
| H4 | **Đúng** | Đọc | `render.yaml:16`. `.env.example:14` cũng để `true`. Khi không bật cờ, Swagger trả 404 đúng như mong đợi |
| H5 | **Đúng** | Đọc | `R2__*` / `R2Storage__*`, `VINAFLASH_API_URL` / `BACKEND_API_URL`, `Fcm:BearerToken` / `Fcm__BearerAccessToken`. Tài liệu còn hướng dẫn `R2Storage__EndpointUrl` mà code không hỗ trợ |
| H6 | **Đúng** | Đọc | `LeagueWeeklySettlementBackgroundService.cs:14`. Chưa có chốt lười: chỉ tác vụ này và nút của quản trị viên gọi việc chốt tuần |
| H7 | **Đúng** | Đọc | `Program.cs:179-200`: migration (khi bật `AutoMigrate`, `render.yaml` đang bật), 8 seeder, `catch` chỉ ghi cảnh báo |
| H8 | **Đúng** | Đọc | `AdminMediaController.cs:115-175`. Container chạy bằng tài khoản không phải root trong thư mục do root sở hữu, nên nhiều khả năng việc ghi còn **bị từ chối (lỗi 500)** thay vì ghi tạm. CHƯA KIỂM CHỨNG vì Docker đang tắt |
| H9 | **Đã khác** | Đếm | 26 chỗ đưa `ex.Message` ra giao diện: 24 trong 16 ViewModel, 2 trong `VinaFlashApiClient.cs` (dòng 401, 443, kèm địa chỉ máy chủ). Một chỗ nữa chỉ ghi nhật ký debug. Nguồn rò rỉ gián tiếp: 37 chỗ gán thẳng `res.ErrorMessage`, gồm cả "Lỗi HTTP 500 (…)" ở dòng 532. Sửa riêng `ex.Message` là chưa đủ |

### 2.5. Điểm khác trong tài liệu yêu cầu

| Tài liệu ghi | Thực tế |
|---|---|
| Khoảng 180 test | 180 hàm, 249 ca |
| 12 ảnh trong `docs/reference/` | 9 ảnh: lộ trình, nhiệm vụ, giải đấu, sự kiện, bảng tin, phát âm, luyện tập, chuỗi ngày, hồ sơ. Thiếu cửa hàng, sẽ dùng mô tả ở mục 2.1 |
| Bốn file font Inter không còn dùng | Đúng là không file nào được nạp (thừa 1,6 MB). Nhưng `StudyPage` và `DeckDetailPage` vẫn dùng tên `InterBold`, `InterSemiBold`, vốn đang trỏ sang Nunito. Đổi tên ở hai trang này trước khi bỏ các bí danh |

---

## 3. Lỗi mới phát hiện

Chưa có trong mục 3, đề xuất gán vào giai đoạn ở cột cuối.

| Mã | Mức | Nội dung | Cách | GĐ |
|---|---|---|---|---|
| N1 | **Cao** | **Giới hạn tài khoản dưới 16 tuổi không được máy chủ thực thi.** API báo `socialAndAiRestrictedByAge: true`, nhưng ngoài `ComplianceService` không service nào đọc `IsUnder16`. Tài khoản khai 11 tuổi vẫn gửi được lời mời kết bạn và xem bảng tin (200). Gia sư AI cũng không kiểm tra tuổi hay đồng ý (đọc mã) | Chạy + đọc | 1 |
| N2 | **Cao** | **Luyện tập làm mất chuỗi dù có khiên.** `PracticeService.cs:303` gọi `UpdateStreak` thay vì `UpdateStreakWithFreeze`. Bỏ lỡ một ngày rồi luyện tập trước khi học bài thì chuỗi về 1, khiên không được dùng | Đọc | 1 |
| N3 | **Cao** | **Xóa tài khoản chưa xóa hết.** Sau khi ẩn danh vẫn còn tên người dùng, mã kết bạn, lý do xóa, mật khẩu băm. Mã truy cập cũ vẫn gọi được `/api/auth/me` (200) tới khi hết hạn (15 phút) | Chạy | 1 |
| N4 | **Cao** | **Nút "Tắt khẩn cấp" chỉ có một chiều.** Trường đọc sai luôn là `undefined`, nên nút luôn gửi `disabled: true`. Tắt sự kiện rồi thì không mở lại được từ web. Phần "Lịch mẫu 11 ngày lễ" cũng đọc sai mã, ngày và màu | Đọc | 6, vá trước ở 1 |
| N5 | Vừa | Trang kiểm duyệt đọc `id` và `status === "Open"` cho cảnh báo XP, còn API trả `flagId` và `status` là số. Nút duyệt không bao giờ hiện | Đọc | 8, vá trước ở 1 |
| N7 | Vừa | "Ôn tập 5 thẻ" trong `progress/summary` tính từ 10:00 UTC (17:00 giờ Việt Nam) **hôm trước**, nên thẻ ôn tối qua được tính cho hôm nay. Hết khi bỏ bộ nhiệm vụ này (G8) | Đọc | 5 |
| N8 | Vừa | Nhóm nhận `Inactive3Days` không có nhánh xử lý nên thành **toàn bộ người dùng**. Chiến dịch đặt lịch không có gì kích hoạt | Đọc | 7 |
| N9 | Vừa | App tạo khóa chống trùng **mới cho mỗi lần bấm** ở cửa hàng sự kiện (và cửa hàng thường). Máy chủ sửa đúng E5 thì bấm lại sau khi mất mạng vẫn bị trừ hai lần. Phải giữ khóa tới khi có kết quả cuối | Đọc | 5, 6 |
| N10 | Thấp | `dotnet publish` APK Release không kèm `-r` lỗi `NU1102` trên máy này. Đạt khi thêm `-r android-arm64`, và đạt trên CI | Chạy | 9 |
| N11 | Vừa | Gói có lỗ hổng đã công bố: `SQLitePCLRaw.lib.e_sqlite3.android` 2.1.11 (mức cao, nằm trong APK). Web có 3 cảnh báo `npm audit` (2 cao, 1 vừa). Gói của API: không có | Chạy | 1 |
| N12 | Vừa | `DispatchAsync` bị chặn bởi giờ yên tĩnh hoặc giới hạn ngày thì **không ghi cả vào hộp thư**, và bản ghi chưa có trạng thái đã đọc. Phải tách "ghi hộp thư" khỏi "đẩy thông báo" | Đọc | 7 |
| N13 | Thấp | Tài liệu triển khai cũ khuyên đặt health check là `/health/ready`, đường dẫn này chạm database và giữ Neon thức. `render.yaml` dùng `/health` là đúng | Đọc | 1 |

Phát hiện N6 (phân vùng theo `Identity.Name`) đã gộp vào H2.

---

## 4. Kế hoạch từng giai đoạn

Mỗi giai đoạn làm trên một nhánh riêng, dừng chờ duyệt. "Chỉ đạt khi" theo mục 13 của tài liệu yêu cầu.

### GĐ1. Nền hạ tầng

> **Trạng thái (24/12/2026): đã làm xong trong thư mục làm việc, chờ duyệt.** 314 test đạt trên cả SQLite và PostgreSQL 16 (249 cũ + 65 mới). APK arm64 23,5 MB.
> Chưa kiểm chứng: Render thật (IP người dùng, Deploy Hook), Neon thật, lịch GitHub Actions, app trên điện thoại.
> Hạn mức tra ngày 24/12/2026: Render Free 750 giờ/tháng, ngủ sau 15 phút, thức dậy khoảng 1 phút. Neon Free 100 CU-giờ/tháng mỗi dự án (khoảng 400 giờ ở mức 0,25 CU), ngủ sau 5 phút.

**Mã:** H1-H5, H7, H8, F5, F7, N1-N3, N11, N13; đề xuất thêm H6 và bản vá N4, N5.

1. **.NET 10** cho 6 dự án, Dockerfile, CI, `dotnet-ef`. Tách thành commit riêng để dễ quay lui.
2. **Middleware** theo mục 9.4. Phân vùng theo `NameIdentifier`. Thêm giới hạn cho `register`, `refresh`. Test bằng môi trường không phải `Testing`.
3. **Khởi động:** thiếu khóa JWT hoặc chuỗi kết nối thì dừng ngay. Migration chuyển sang bước CI. Seed có số phiên bản.
4. **F7:** thêm `XpStreakCalculator.GetEffectiveStreak(...)`, dùng cho mọi nơi đọc chuỗi ở máy chủ và app. Test đổi múi giờ, khiên, 0/1/2 ngày bỏ lỡ.
5. **N2:** dùng chung một đường cập nhật chuỗi cho bài học và luyện tập.
6. **F5, N3:** `POST api/internal/jobs/daily-maintenance`, bảng `job_runs`, workflow gọi hằng ngày. Bổ sung phần dữ liệu còn sót. Xử lý từng tài khoản một để một lỗi không chặn các tài khoản khác.
7. **N1:** một lớp kiểm tra tuổi dùng chung cho kết bạn, bảng tin, quà, tìm kiếm, gia sư AI.
8. **H8:** production chưa có R2 thì từ chối tải lên với câu báo rõ ràng.
9. Sửa tên biến, tắt Swagger trong `render.yaml`, cập nhật `.env.example`.

**Chỉ đạt khi:** 249 test cũ xanh; có test giới hạn theo người dùng và theo IP thật; `X-Forwarded-For` giả không vượt được giới hạn.

### GĐ2. Hệ thống thiết kế

> **Trạng thái (24/12/2026): đã làm xong trong thư mục làm việc, chờ duyệt.** 323 test đạt. APK arm64 22,41 MB. Ảnh trang trưng bày: `docs/screenshots/gd2-*.png` (máy ảo Pixel 8).
> Sửa thêm lỗi từ GĐ1: APK build kèm `RuntimeIdentifier` bị đóng gói SQLite của Linux. Số 23,5 MB ở GĐ1 là của một APK lỗi.
> Chưa kiểm chứng: điện thoại thật, TalkBack, APK do CI build.

**Mã:** G5 (phần hình), G10.

1. Token mới, sáu kiểu chữ, bỏ font Inter. Thay 79 dòng có mã màu viết thẳng trong `Views/` và `ViewModels/`.
2. 14 component ở mục 5.4, đủ trạng thái, có `SemanticProperties`.
3. Bộ SVG tự vẽ: biểu tượng tab, rương, xu, kim cương, khiên, lửa, cúp, 6 tư thế Flashy, trạng thái trống.
4. Trang trưng bày component, chỉ ở bản debug.

**Chỉ đạt khi:** chụp được trang trưng bày ở nền sáng và nền tối.

### GĐ3. Khung điều hướng

> **Trạng thái (24/12/2026): đã làm xong trong thư mục làm việc, chờ duyệt.** Theo yêu cầu, giữ thanh điều hướng cong cũ (không làm thanh phẳng). Bảng kiểm: `docs/GD3_BANG_KIEM.md`. Chỉ kiểm bằng compile và 332 test, chưa chạy trên máy.

**Mã:** G1, G2, G3.

1. `AppTabBar` 5 tab, bỏ `FloatingNavBar` và ngăn kéo, route cũ thành chuyển hướng.
2. `ProfilePage`, `SettingsPage`, `AuthPage` thay cho `AccountPage`.
3. Luồng lần đầu mở app. Gộp tiến độ khách vào tài khoản, có test chống nhân đôi XP.
4. Từ đây chuỗi mới viết vào `AppStrings.resx` đúng mục 7.

**Chỉ đạt khi:** mọi dòng ở bảng 4.2 tới được trong 3 lần chạm (lập bảng kiểm đủ từng dòng); không còn thẻ "Mở …".

### GĐ4. Học, Luyện tập, Bài học, Chuỗi ngày

> **Trạng thái (24/12/2026): đã làm trong thư mục làm việc, chờ duyệt.** Kiểm bằng compile và 341 test, chưa chạy trên máy. Đã bổ sung theo góp ý: trang Học theo kiểu cũ, hộp thoại riêng, thưởng rương chương (30 xu, 5 kim cương), ôn riêng từng chương, "Từ của ngày", số XP trên nút ôn tập. Chưa làm: `CollectionView` cho Trung tâm tự luyện.

**Mã:** G6, G7, G9 (các trang này).

1. `GET api/home`, `GET api/progress/streak-calendar`, bảng `streak_freeze_usages`.
2. `LearnPage` dùng `CollectionView` một dòng chảy, banner chương dính. Gọi `/health` ngầm khi mở app.
3. Trang Luyện tập, màn kết quả theo chuỗi, màn Chuỗi ngày.

**Chỉ đạt khi:** tắt mạng học trọn một bài, đồng bộ lại đúng, không nhân đôi XP.

### GĐ5. Nhiệm vụ, Giải đấu, Bạn bè, Cửa hàng

> **Trạng thái (24/12/2026): đã làm trong thư mục làm việc, chờ duyệt.** Kiểm bằng compile và 344 test, chưa chạy trên máy. Một nguồn nhiệm vụ (12 mẫu ngày, chọn 3); bốn màn mới dùng chung khung 5 trạng thái; gợi ý bạn `GET api/friends/suggestions`. Bổ sung cùng ngày: nhiệm vụ nói (migration `AddSpeakingQuestData`), trang mời bạn có mã QR và `GET /invite/{code}`, 5 trạng thái cho Thêm bạn, Quà và chuỗi chung, Tủ huy hiệu (346 test). Nhiệm vụ nói chỉ được giao khi có bài đã xuất bản chứa câu luyện nói; nội dung mẫu hiện **chưa có câu nào**. Chưa làm: xem trước danh hiệu.
**Mã:** G8, G9, N7, N9.

1. Kho ít nhất 10 mẫu nhiệm vụ ngày, chọn 3 theo thuật toán tất định. App thôi dùng ba bộ còn lại; trường `DailyQuests` trong API vẫn giữ, lấy dữ liệu từ `api/quests`, để APK cũ chạy được.
2. Giải đấu phẳng, vạch thăng/xuống hạng. Bảng tin gộp tin, gợi ý kết bạn (loại tài khoản dưới 16 tuổi, dùng lại lớp ở N1).
3. Cửa hàng theo nhóm, giữ khóa chống trùng khi thử lại.

**Chỉ đạt khi:** một nguồn nhiệm vụ; mọi màn đủ 5 trạng thái.

### GĐ6. Sự kiện
**Mã:** G4, E1-E6, N4, N9.

1. `event_claims`, `event_daily_gifts`, khóa tương tranh, một giao dịch cho mỗi lần nhận hoặc đổi. `EconomyService` tham gia giao dịch hiện hành (đang tự mở ở 3 chỗ).
2. Trao đủ 5 loại thưởng, không tìm thấy thì hoàn tác.
3. Ngày cố định, bước cập nhật bản ghi đã có, nội dung Tết đầy đủ kèm phép tính cân bằng.
4. Trang "Bức tranh lễ hội". Form quản trị nhiều bước. Kiểu TypeScript sinh từ OpenAPI.

**Chỉ đạt khi:** tạo sự kiện từ web, chơi hết trên app; có test nhận đồng thời và gửi trùng.

**Trạng thái (24/12/2026):** đã triển khai; 359 test, build Release Windows, compile Android và build trang quản trị đạt. **Chưa chạy trên thiết bị**, chưa chạy test với PostgreSQL.

- Khóa tương tranh dùng cột `Version` thay cho `xmin` để test được trên SQLite. Migration: `AddEventClaimsAndDailyGifts`.
- Ngày: Giáng sinh 15/12/2026 - hết 03/01/2027 (chủ dự án chọn kéo dài so với 26/12); Tết 01/02 - hết 12/02/2027.
- Cân bằng với người học 2 bài/ngày (5 mỗi bài + quà ngày 5 + 5 = 20/ngày): Giáng sinh 14 ngày x 20 + 70 thử thách = 350 = mốc cuối (ngày 14/20, 70%). Tết 8 x 20 + 80 = 240 = mốc cuối (ngày 8/12, 67%).
- Sửa thêm: Swagger trả lỗi 500 do trùng tên `EmergencyToggleRequest`; trang Luyện tập trong phiên sự kiện nay được tính.
- Nhắc khi còn khoảng 24 giờ: thông báo cục bộ trên Android (không nhắc ban đêm), Windows không có. Mặc thử trang phục trong phần đổi quà. Phát hiện cho GĐ7: công tắc "nhắc học hằng ngày" hiện chỉ xin quyền, không đặt lịch nhắc nào.
- Sự kiện tự tạo với mã vật phẩm lạ dùng tranh mùa đông.

### GĐ7. Thông báo, quên mật khẩu, việc định kỳ
**Mã:** F1-F4, F6, H6 (nếu chưa làm ở GĐ1), N8, N12.

1. Nhắc học bằng `AlarmManager`, khôi phục sau khi khởi động lại máy, 4 kênh Android.
2. Hộp thư tách khỏi đẩy thông báo, có trạng thái đã đọc. FCM sau công tắc.
3. Chiến dịch gửi theo lô. Quên và đổi mật khẩu qua `IEmailSender`.
4. `league-settle`, `reminders`, chốt lười.

**Chỉ đạt khi:** nhắc học kêu khi app đã đóng và sau khi khởi động lại máy. **Cần điện thoại thật.**

**Trạng thái (24/12/2026):** đã triển khai; 366 test, build Release Windows, Android tới bước dex và build trang quản trị đạt. **CHƯA ĐẠT tiêu chí:** chưa thử trên điện thoại thật.

- Hướng dẫn cài đặt và danh sách kiểm thử trên máy: `docs/BIEN_MOI_TRUONG.md`. Migration: `AddNotificationsAndPasswordReset`.
- Nhắc học, giữ chuỗi, sự kiện do máy tự hẹn; máy chủ không đẩy trùng các loại này.
- Firebase dùng `Xamarin.Firebase.Messaging` 124.1.2 để giữ Android 5 (bản 125 đòi Android 6). FCM chưa thử với dự án Firebase thật.
- Trang công khai `/privacy` và `/delete-account` (mục 9.3) đã có trong web quản trị; cấu hình ở mục D của tài liệu cài đặt.

### GĐ8. Câu chữ và trang quản trị
**Mã:** H9, G5 (emoji còn lại), N5.

`UserMessageMapper` thay cho cả `ex.Message` lẫn `res.ErrorMessage`; `UserFacingCopyTests`; rà seed, validator và trang quản trị.

**Chỉ đạt khi:** `UserFacingCopyTests` xanh; không còn `ex.Message` trên giao diện.

**Trạng thái (24/12/2026):** ĐẠT. `UserFacingCopyTests` xanh; app không còn đưa `ex.Message` lên giao diện.

- Lỗi đi qua `UserMessageMapper` (app) và `apiFetch` (trang quản trị).
- Test quét resx, XAML, chuỗi C#, seed và layout Android; ngoại lệ ghi kèm lý do trong test.
- N5 đã vá từ trước; kiểm lại đúng tên trường và kiểu trạng thái.
- Bổ sung sau: chữ của app đã nằm trong `AppStrings.resx`; nút tối đa 3 từ, tiêu đề tối đa 5 từ (có test); emoji thay bằng SVG; nhật ký quản trị hiện bằng chữ.
- Migration `ClearEventCurrencyEmoji` xóa biểu tượng ký tự của sự kiện trong dữ liệu; APK cũ sẽ thấy trống ở chỗ đó.

### GĐ9. Nội dung và phát hành
**Mã:** N10.

48 bài ở trạng thái bản nháp chờ duyệt, test kiểm tra nội dung, sao lưu mã hóa và thử khôi phục, trang quyền riêng tư, đo hiệu năng, danh sách trước khi phát hành ở mục 13.

**Trạng thái (24/12/2026):** ĐÃ LÀM, CHƯA ĐẠT HẾT. Còn các mục chưa kiểm trong [HUONG_DAN_PHAT_HANH.md](HUONG_DAN_PHAT_HANH.md).

- 48 bài (576 câu) nạp ở trạng thái Chờ duyệt, `SeedVersion` = 2; `CourseContentTests` kiểm tra nội dung.
- Sao lưu và khôi phục thử: bỏ theo quyết định ngày 24/12/2026.
- Trang góp ý `/feedback` và nút "Gửi góp ý" trong Cài đặt.
- Sửa: Hồ sơ trắng khi đang tải; cắt chữ ở 360dp chữ 130%.
- N10: build Release trên máy cần `-r`.

---

## 5. Rủi ro xuyên suốt

| Rủi ro | Cách xử lý |
|---|---|
| **EF Core 10 dừng khi model lệch snapshot.** Từ EF Core 9, `MigrateAsync` ném lỗi nếu còn thay đổi chưa tạo migration | Kiểm tra bằng `dotnet ef migrations has-pending-model-changes` ngay sau khi nâng cấp, trước khi triển khai |
| **Test SQLite không bắt được lỗi PostgreSQL.** `xmin`, khóa và migration không chạy trên SQLite | Từ GĐ1 thêm job CI dùng PostgreSQL: chạy đủ migration và nhóm test tương tranh. Giữ nguyên bộ SQLite |
| **Sửa E3 làm hỏng test cũ.** `SeasonalEventsIntegrationTests` cần sự kiện Giáng sinh đang mở theo giờ thật, sẽ hỏng sau 26/12 khi ngày cố định | Cho seeder và test dùng `IDateTimeProvider` giả, sửa cùng lúc |
| **Thử lại kết nối và giao dịch mở tay không tương thích** | Bọc 3 chỗ trong `EconomyService` bằng `CreateExecutionStrategy` trong cùng commit bật thử lại |
| **APK cũ gọi API mới** | Chỉ thêm trường và endpoint. Giữ `DailyQuests` trong `progress/summary` |
| **Mobile không có test** | Đưa logic mới xuống `Application` để kiểm tra được. Ghi rõ phần giao diện chưa kiểm chứng |
| **Ảnh tham khảo là của bên khác, repo đang công khai** | Không commit `docs/reference/`. Đề xuất thêm vào `.gitignore` |
| **Hạn mức gói miễn phí có thể đã đổi** | Chưa kiểm tra lại số liệu mục 10.1. Tra trang chính thức ngay trước phần dùng tới: Render và Neon ở GĐ1, Brevo và GitHub Actions ở GĐ7 |

---

## 6. Câu hỏi cần trả lời

**Trước GĐ1**

1. **Đưa khung việc định kỳ lên GĐ1?** F5 thuộc GĐ1 nhưng cần bộ hẹn giờ vốn xếp ở GĐ7. Đề xuất: làm `api/internal/jobs`, `job_runs`, `daily-maintenance` và `league-settle` ngay ở GĐ1, qua đó sửa luôn H6 để thôi đốt hạn mức Neon. GĐ7 chỉ còn `reminders`.
2. **Đồng ý thêm N1-N5, N11, N13 vào GĐ1?** N1 và N3 liên quan quyền riêng tư nên không nên đợi. N4 và N5 chỉ là vá tên trường.

**Trước GĐ6, nhưng nên xem sớm**

3. **Sự kiện Giáng sinh trên production.** Theo tài liệu, sự kiện kết thúc 26/12/2026, tức là trước khi GĐ6 xong. Bản ghi hiện tại có thể kéo dài tới khoảng 17-18/01 tùy ngày máy chủ chạy seed lần đầu. Rút ngắn về 26/12, giữ nguyên tới khi tự hết, hay đặt ngày khác? Xem ngày thật bằng lệnh SQL chỉ đọc trên Neon:

   ```sql
   SELECT * FROM seasonal_events WHERE "Code" IN ('xmas_winter_2026', 'tet_nguyen_dan_2027');
   ```
