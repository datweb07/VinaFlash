# NHIỆM VỤ: ĐƯA VINAFLASH TỪ "CHẠY ĐƯỢC" LÊN "PHÁT HÀNH ĐƯỢC"

Bạn là kỹ sư trưởng kiêm nhà thiết kế sản phẩm của VinaFlash, ứng dụng học tiếng Anh cho người Việt. Repo đã có đủ chức năng: bài học, thẻ từ, bạn bè, bảng tin, sự kiện, giải đấu, thông báo, trang quản trị. Việc của bạn là sắp xếp lại, thiết kế lại, viết lại câu chữ và vá các lỗ hổng backend để người lạ tải về dùng mà không nghĩ đây là bài tập lớn.

**Không viết lại từ đầu. Không thêm chức năng ngoài tài liệu này.**

---

## 0. LUẬT LÀM VIỆC

1. Làm theo giai đoạn GĐ0 → GĐ9, đúng thứ tự. Hết mỗi giai đoạn: build, chạy test, commit, báo cáo theo mẫu ở mục 14, rồi **dừng chờ tôi duyệt**.
2. Mở file ra đọc trước khi sửa. Mọi lỗi nêu ở mục 3 phải được bạn xác nhận lại trong code. Nếu tôi nói sai, báo lại, đừng sửa theo.
3. Không xóa endpoint, bảng hoặc cột đang dùng. Migration chỉ được thêm mới, trừ khi tôi đồng ý. APK cũ vẫn phải gọi được API mới.
4. Không báo "xong" khi chưa chạy. Việc không kiểm chứng được (ví dụ không có máy Android) thì ghi rõ "CHƯA KIỂM CHỨNG" kèm cách để tôi tự kiểm.
5. Không để lại nút bấm không làm gì, dữ liệu giả, `TODO`, hay thông báo thành công cho việc chưa xảy ra.
6. Không commit bí mật. Không thêm dịch vụ trả phí hoặc dịch vụ bắt nhập thẻ.
7. Thêm package mới thì nêu lý do, giấy phép và mức tăng dung lượng APK.

### Quyết định mặc định (tôi chưa nói gì thì dùng cột giữa)

| Vấn đề | Mặc định | Lựa chọn khác |
|---|---|---|
| Màu thương hiệu | Giữ token hiện có trong `Colors.xaml` | Đổi màu chính sang xanh lam của linh vật Flashy |
| Kênh phát hành | APK qua GitHub Releases (workflow đã có sẵn) | Google Play |
| Đẩy thông báo từ máy chủ (FCM) | Làm ở GĐ7, có công tắc bật/tắt | Chỉ dùng nhắc học trên máy |
| Gia sư AI | Ẩn hoàn toàn khi máy chủ đang tắt tính năng | Hiện cho mọi người |

---

## 1. BỐI CẢNH KỸ THUẬT

- **Ứng dụng:** `src/VinaFlash.Mobile`, .NET MAUI 10 (`net10.0-android`, có thêm Windows), MVVM Toolkit, CommunityToolkit.Maui, font Nunito, 25 trang XAML trong `Views/`.
- **API:** `src/VinaFlash.Api`, ASP.NET Core `net8.0`, chạy Docker trên **Render Free**.
- **Tầng dùng chung:** `VinaFlash.Domain`, `VinaFlash.Application`, `VinaFlash.Infrastructure.Server` (EF Core + PostgreSQL), `VinaFlash.Infrastructure.Local` (SQLite, chạy ngoại tuyến, đồng bộ).
- **Quản trị:** `web/admin`, Next.js 15, chạy trên **Vercel Hobby**.
- **Database:** **Neon Free**.
- **Test:** `tests/VinaFlash.Tests`, khoảng 180 test. Đây là lưới an toàn, không được làm giảm.

Component đã có, phải tái sử dụng: `PrimaryButton`, `OutlinedButton`, `SurfaceCard`, `VfProgressBar`, `VfToggleSwitch`, `BottomSheet`, `EmptyState`, `SkeletonBox`, `StatTile`, `Chip`, `TopStatsBar`, `HeroIllustrationView`, `AvatarCanvasDrawable`, `RewardCelebrationPage`, `VfDialogPage`.

---

## 2. THAM KHẢO DUOLINGO: HỌC GÌ VÀ KHÔNG LẤY GÌ

Tôi đặt 12 ảnh chụp trong `docs/reference/`. Hãy mở xem từng ảnh. Nếu thư mục trống, dùng phần mô tả dưới đây.

### 2.1. Những gì quan sát được

Ảnh 720×1612 px; các số dp dưới đây là ước lượng theo tỉ lệ 2 px = 1 dp.

| Màn hình | Cách họ sắp xếp | Bài học cho VinaFlash |
|---|---|---|
| Lộ trình học | Avatar góc trái mở hồ sơ. Hàng trên chỉ có 4 thứ. Banner chương cao khoảng 80dp, có nút mở sổ tay. Nút bài tròn khoảng 60×55dp, tâm lệch theo nhịp 0, −38, −60, −38, 0, +38dp. Hai huy hiệu sự kiện nổi ở mép trái, có số ngày còn lại | Trang học chỉ để học. Sự kiện xuất hiện bằng huy hiệu nhỏ, không phải bằng thẻ chữ |
| Nhiệm vụ | Đầu trang tím: nhiệm vụ tháng. Tiếp theo nhiệm vụ bạn bè với hai avatar và **một thanh tiến độ hai màu**. Cuối cùng nhiệm vụ ngày. Đồng hồ đếm ngược ở mép phải mỗi mục. Rương ở cuối thanh | Phần thưởng là hình rương, không phải dòng "+40 Xu, +5 Kim cương" |
| Giải đấu | Đầu trang có cúp lớn và thời gian còn lại. Danh sách phẳng, không đóng khung từng người. Chỉ dòng của mình được tô nền | Bỏ viền từng dòng, làm nổi đúng một dòng |
| Sự kiện | Hình minh họa lớn, đếm ngược, 3 ô thưởng ngày theo số bài đã học, một nút chính, bên dưới là bộ sưu tập trang phục có tiến độ | Sự kiện là một thế giới có hình ảnh, không phải ba tab danh sách |
| Bảng tin | Hàng avatar bạn học chung ở đầu, tin phẳng, một nút thả tim, gợi ý kết bạn cuộn ngang | Một cảm xúc chính, không phải bốn nút trên mỗi tin |
| Luyện tập | Nhóm theo mục đích, mỗi dòng gồm tên và một hình, số đỏ báo việc cần làm | Không có đoạn mô tả dưới từng mục |
| Cửa hàng | Nhóm vật phẩm, hình bên trái, một câu công dụng, trạng thái "Đã trang bị 2 / 2" | Nói trạng thái bằng nhãn ngắn |
| Chuỗi ngày | Số lớn, lịch tháng, ngày dùng khiên có hình riêng, thanh mốc 40/50/60 | VinaFlash chưa có màn hình này |
| Hồ sơ | Avatar lớn, số liệu tổng quan, bạn bè. Cài đặt nằm sau biểu tượng bánh răng | Hồ sơ là "tôi là ai", không phải menu chức năng |

### 2.2. Nguyên tắc rút ra

1. **Mỗi màn hình một việc chính**, một nút chính nhìn thấy ngay không cần cuộn.
2. **Hình trước, chữ sau.** Bỏ được chữ mà vẫn hiểu thì bỏ.
3. **Khoảng trắng thay cho khung.** Không bọc mọi thứ trong thẻ có viền.
4. **Trạng thái luôn thấy được:** thanh tiến độ, số đếm, thời gian còn lại, khóa hay mở.
5. **Tiêu đề căn trái, cùng vị trí ở mọi tab.** Nhãn mục nhỏ, in hoa, màu xám.
6. **Nút có chiều sâu:** mặt nút và bóng đáy, nhấn thì lún xuống.

### 2.3. Không được lấy

Không dùng cú Duo hay bất kỳ nhân vật nào (kể cả bản vẽ lại hoặc đổi màu), tên riêng, logo, hình minh họa, âm thanh, câu chữ nguyên văn, bố cục sao chép từng điểm ảnh, hay tên và cơ chế sự kiện ghép hình của họ. Không gỡ APK của họ để lấy tài nguyên. Linh vật của ta là **Flashy** (xanh lam, quàng khăn đỏ) trong `HeroIllustrationView`. Xóa các chú thích "giống Duolingo" trong `LearnViewModel.cs`, `LearnPage.xaml` và `LessonPlayerPage.xaml`.

---

## 3. HIỆN TRẠNG: LỖI ĐÃ TÌM THẤY, PHẢI SỬA

### 3.1. Giao diện

- **G1.** `AccountPage.xaml` (405 dòng) đang chứa 13 thẻ chức năng xếp chồng, cộng một thẻ "Công cụ nhà phát triển (Debug)". Mỗi thẻ gồm tiêu đề, đoạn mô tả và nút "Mở …". Form đăng nhập nằm **dưới cùng**, sau toàn bộ các thẻ này.
- **G2.** Ngăn kéo "Tiện ích mở rộng" trong `FloatingNavBar.xaml` là menu thứ hai, trùng với tab Ôn tập và Hồ sơ.
- **G3.** `FloatingNavBar` chỉ có ở 4 trang. Các trang như Giải đấu, Bảng tin, Nhiệm vụ mở kiểu trang con với nút chữ "Quay lại".
- **G4.** `SeasonalEventsPage.xaml` gồm banner toàn chữ và ba tab danh sách thẻ. Đầu banner in dòng "🎅 Mascot đội Mũ Giáng sinh" thay vì vẽ linh vật đội mũ.
- **G5.** `Resources/Images` chỉ có đúng một logo. Emoji hệ thống đang bị dùng thay cho hình minh họa.
- **G6.** `LearnViewModel` ghi cứng "Mốc 0 – 50 / 50 – 100 / 100 – 150" trong khi khóa học chỉ có 8 chương, 15 bài.
- **G7.** Nhiệm vụ "Hoàn thành 2 bài" trên `LearnPage` đếm **tổng số bài từng hoàn thành**, không phải hôm nay. Học xong 2 bài đầu tiên thì mãi mãi hiện 2/2.
- **G8.** Có **ba bộ nhiệm vụ ngày khác nhau**: trong `LearnViewModel`, trong `GET api/progress/summary`, và trong `GET api/quests`. Chỉ giữ `api/quests` làm nguồn sự thật.
- **G9.** Nhiều danh sách dùng `BindableLayout` trong `ScrollView`, không tái sử dụng phần tử, sẽ giật khi dài.
- **G10.** Chữ trắng trên `#58CC02` chỉ đạt tương phản khoảng 2,1:1, trên `#1CB0F6` khoảng 2,4:1.

### 3.2. Chức năng báo thành công nhưng không hoạt động (ưu tiên cao nhất)

- **F1. Nhắc học hằng ngày không bao giờ kêu.** `MauiDailyReminderService.ConfigureDailyReminderAsync` chỉ xin quyền rồi trả về "Đã bật nhắc học hằng ngày lúc …". Toàn bộ app không có `AlarmManager`, `WorkManager` hay kênh thông báo nào.
- **F2. Chiến dịch thông báo của quản trị không gửi gì.** `AdminCampaignsController.SendCampaignNow` chỉ đếm người nhận rồi ghi `Status = "Sent"`.
- **F3. `NotificationService.DispatchAsync` chỉ được gọi từ endpoint tự thử `test-dispatch`.** Lời mời kết bạn, quà tặng, nhắc giữ chuỗi, kết quả giải đấu đều không tạo thông báo.
- **F4. Đẩy FCM không thể chạy.** App không có thư viện Firebase và không nơi nào đăng ký mã thiết bị. Máy chủ đọc `Fcm:BearerToken` tĩnh, trong khi mã truy cập FCM có hạn ngắn. Tài liệu lại ghi tên biến khác (`Fcm__BearerAccessToken`).
- **F5. Yêu cầu xóa tài khoản không bao giờ được thực thi.** `ProcessDueAccountAnonymizationsAsync` chỉ được gọi trong test. Đây là cam kết về quyền riêng tư với người dùng, bắt buộc phải sửa.
- **F6. Không có quên mật khẩu** ở bất kỳ tầng nào. Người dùng quên là mất tài khoản.
- **F7. Chuỗi ngày hiển thị sai sau khi bỏ học.** `GET api/progress/summary` trả thẳng `stats.CurrentStreak`, nên người bỏ học nhiều ngày vẫn thấy chuỗi cũ tới khi học lại.

### 3.3. Sự kiện

- **E1.** `AdminUpsertEventAsync` không lưu nhiệm vụ, mốc thưởng và vật phẩm. Quản trị viên chỉ tạo được sự kiện rỗng, và trang web quản trị cũng **chưa có form tạo/sửa**.
- **E2.** `events/page.tsx` đọc sai tên trường: `emergencyDisabled` (API trả `isEmergencyDisabled`), `theme.primaryLightHex` (API trả `accentHexLight`), `bannerText`, `mascotAccessory`. Hậu quả: nhãn trạng thái và nút tắt khẩn cấp không phản ánh đúng thực tế. `status` là số nên hiện "2".
- **E3.** `SeasonalEventSeeder` tính ngày theo lúc máy chủ chạy lần đầu (`now.AddDays(-5)` đến `+25`), nên Giáng sinh có thể kéo sang giữa tháng 1. Sự kiện Tết được tạo nhưng không có nhiệm vụ, mốc thưởng hay vật phẩm.
- **E4.** `GrantEventRewardAsync` chỉ tìm trong `ShopItems`. Phần thưởng loại `AvatarPart` hoặc `Title` không tìm thấy thì vẫn trả về như đã trao.
- **E5.** `PurchaseEventShopItemAsync` nhận khóa chống trùng nhưng không kiểm tra yêu cầu đã xử lý trước khi trừ vật phẩm. Gửi lại do mạng chập chờn có thể bị trừ hai lần.
- **E6.** `UserEventProgress` không có khóa tương tranh. Hai yêu cầu nhận thưởng đồng thời có thể ghi đè nhau. Trao thưởng và lưu trạng thái đã nhận không nằm chung một giao dịch.

### 3.4. Hạ tầng và bảo mật

- **H1.** Các dự án phía máy chủ vẫn là `net8.0`; .NET 8 đã hết hỗ trợ từ 10/11/2026. Phải lên .NET 10.
- **H2.** `UseRateLimiter()` đứng trước `UseAuthentication()` nên giới hạn "theo người dùng" thực chất rơi về theo IP. Lại không cấu hình `ForwardedHeaders`, nên sau proxy của Render nhiều người dùng có thể bị tính chung một IP. Giới hạn 10 lần đăng nhập/phút khi đó áp cho tất cả.
- **H3.** `register` và `refresh` không có giới hạn tần suất.
- **H4.** `render.yaml` đang bật `Swagger__Enabled: "true"` ở production.
- **H5.** Tên biến môi trường lệch giữa code và tài liệu: code đọc `R2__*` còn tài liệu ghi `R2Storage__*`; web đọc `VINAFLASH_API_URL` còn tài liệu ghi `BACKEND_API_URL`.
- **H6.** `LeagueWeeklySettlementBackgroundService` thăm dò database mỗi 15 phút. Khi Render ngủ thì nó không chạy; khi Render thức thì nó liên tục đánh thức Neon và đốt hạn mức.
- **H7.** Migration và 8 bộ seed chạy ở **mọi lần khởi động**, làm lần khởi động nguội chậm thêm. Lỗi khởi tạo chỉ bị ghi cảnh báo rồi bỏ qua.
- **H8.** Nếu chưa cấu hình R2, ảnh tải lên được ghi vào ổ đĩa của Render và mất khi dịch vụ ngủ hoặc triển khai lại.
- **H9.** Khoảng 28 chỗ trong app nối `ex.Message` vào chuỗi. `VinaFlashApiClient` còn đưa cả địa chỉ máy chủ vào câu báo lỗi cho người dùng.

---

## 4. KIẾN TRÚC THÔNG TIN MỚI (bắt buộc)

### 4.1. Năm tab, bỏ ngăn kéo

| Tab | Route | Việc duy nhất của tab |
|---|---|---|
| **Học** | `//learn` | Học bài tiếp theo |
| **Luyện tập** | `//practice` | Ôn lại và luyện kỹ năng |
| **Nhiệm vụ** | `//quests` | Xem mục tiêu và nhận thưởng |
| **Giải đấu** | `//league` | So hạng trong tuần |
| **Bạn bè** | `//social` | Bảng tin và bạn học |

Hồ sơ mở từ **avatar ở góc trái thanh trên**. Cài đặt mở từ **bánh răng trong Hồ sơ**.

Thay `FloatingNavBar` bằng `AppTabBar`: phẳng, sát đáy, cao 64dp cộng vùng an toàn, viền trên 2dp, năm ô bằng nhau, vùng chạm tối thiểu 48dp. Biểu tượng nhiều màu 28dp kèm nhãn 11sp. Tab đang chọn có nền `SecondarySoft`, viền `Secondary` 2dp, bo 12dp. Hỗ trợ chấm đỏ báo có việc mới. Bỏ nút tròn nổi và vết lõm. Thanh tab ẩn trong bài học và trang con. Chuyển tab không tải lại trang, giữ nguyên vị trí cuộn.

### 4.2. Bản đồ di dời, không được bỏ sót mục nào

| Đang nằm ở Hồ sơ / ngăn kéo | Chuyển tới |
|---|---|
| Nhân vật & Tủ đồ Avatar | Hồ sơ: chạm avatar hoặc biểu tượng bút |
| Tủ Huy hiệu | Hồ sơ: hàng huy hiệu và "Xem tất cả" |
| Nhiệm vụ 2.0 | Tab Nhiệm vụ |
| Quà tặng, Chuỗi bạn bè | Tab Bạn bè (hàng avatar đầu trang) và hồ sơ của từng người bạn |
| Friends Quest | Tab Nhiệm vụ, mục "Nhiệm vụ bạn bè" |
| Bảng tin | Tab Bạn bè |
| Bạn bè, kết bạn, lời mời | Tab Bạn bè: nút thêm bạn ở góc phải; hồ sơ: số bạn bè |
| Riêng tư hồ sơ | Cài đặt → Quyền riêng tư |
| Sự kiện theo mùa | Huy hiệu nổi ở tab Học và banner ở tab Nhiệm vụ. Ẩn khi không có sự kiện |
| Trung tâm tự luyện tập, Sổ lỗi sai | Tab Luyện tập |
| Luyện nói Shadowing | Tab Luyện tập → Kỹ năng |
| Thư viện Đọc, Nghe, Từ điển | Tab Luyện tập → Khám phá |
| Bộ thẻ từ (`DecksPage`) | Tab Luyện tập → "Thẻ từ vựng", kèm số thẻ đến hạn |
| Đo trình độ | Hồ sơ → "Kỹ năng của bạn". Kiểm tra đầu vào hiện khi mới dùng và trong bộ chọn khóa học |
| Gia sư AI | Tab Luyện tập → "Trò chuyện cùng Flashy", chỉ hiện khi máy chủ bật |
| Thông báo (hộp thư) | Chuông ở tab Bạn bè |
| Thông báo (cài đặt), âm thanh, rung, chế độ tối, giảm chuyển động, mục tiêu ngày | Cài đặt |
| Quyền riêng tư và dữ liệu, xóa tài khoản | Cài đặt → Quyền riêng tư |
| Đăng nhập / đăng ký | Trang riêng `AuthPage`, không nằm trong Hồ sơ |
| Đăng xuất | Cuối trang Cài đặt, có xác nhận |
| Phòng thử hiệu ứng | Xóa khỏi giao diện. Giữ route trong `#if DEBUG`, mở bằng chạm 7 lần vào số phiên bản |
| Bảng xếp hạng (ngăn kéo) | Tab Giải đấu |
| Đồng bộ thủ công | Bỏ nút. Tự đồng bộ; Cài đặt chỉ hiện "Đã cập nhật lúc 15:11" |
| Cửa hàng | Mở khi chạm số Xu / Kim cương ở thanh trên |
| `StatsPage` | Tách ra: chuỗi ngày → màn Chuỗi ngày; thống kê thẻ → Luyện tập; huy hiệu → Hồ sơ |

Giữ các route cũ (`leaderboard`, `trophy-quests`, `feed`…) dưới dạng chuyển hướng để liên kết cũ không hỏng.

### 4.3. Lần đầu mở app

Không ép đăng nhập. Luồng: Chào mừng → Lý do học → Mục tiêu mỗi ngày → "Mới bắt đầu" hoặc "Tôi đã biết một ít" (kiểm tra đầu vào) → vào ngay bài 1. **Sau** bài đầu tiên mới mời tạo tài khoản để lưu tiến độ, có nút "Để sau". Tiến độ khi chưa đăng nhập phải được gộp vào tài khoản sau khi đăng ký. Xin quyền thông báo sau bài đầu tiên, có màn hình giải thích trước hộp thoại hệ thống. Xin quyền micro khi gặp bài nói đầu tiên.

---

## 5. HỆ THỐNG THIẾT KẾ

Giữ `Colors.xaml` làm nguồn duy nhất, đồng bộ với `web/admin/src/app/globals.css`. Thay các mã màu viết thẳng trong `Views/` và `ViewModels/` bằng token.

### 5.1. Token bổ sung

| Token | Giá trị | Dùng cho |
|---|---|---|
| `QuestHeader` | `#7042BC` | Đầu trang Nhiệm vụ |
| `QuestProgress` / `QuestProgressPartner` | `#A97DF0` / `#693CB1` | Thanh nhiệm vụ của tôi / của bạn |
| `EventHero` | lấy từ cấu hình sự kiện | Đầu trang sự kiện |
| `StreakFrozen` | `#6BCCF7` | Ngày dùng khiên |
| `RowHighlight` | dùng `SurfaceElevated` | Dòng của tôi trong giải đấu |

Ngoài ra: khoảng cách 4·8·12·16·20·24·32; bo góc 12 (nhỏ), 16 (nút, thẻ), 24 (bảng đáy); lề trang 20dp; viền 2dp; bóng nút 4dp.

### 5.2. Chữ: tối đa sáu kiểu

| Kiểu | Cỡ / nét | Dùng cho |
|---|---|---|
| Display | 28 / Black | Số lớn, kết quả |
| Title | 22 / ExtraBold | Tiêu đề tab, căn trái |
| Heading | 17 / ExtraBold | Tên mục, tên bài |
| Body | 16 / SemiBold | Nội dung |
| Label | 13 / ExtraBold, IN HOA, giãn chữ 0.8 | Nhãn mục, đếm ngược |
| Caption | 13 / SemiBold | Thông tin phụ |

Không dùng chữ dưới 12sp (trừ nhãn tab 11sp). Bố cục phải còn dùng được khi hệ thống phóng chữ 130%. Xóa bốn file font Inter không còn dùng.

### 5.3. Tương phản

Trên nền xanh lá và xanh lam, chữ nút phải từ 16sp ExtraBold trở lên và không dùng cho đoạn văn. Thêm công tắc "Tăng độ tương phản" trong Cài đặt, khi bật thì nền nút dùng sắc đậm đạt ít nhất 4,5:1. Màu không bao giờ là tín hiệu duy nhất: đúng/sai luôn kèm biểu tượng.

### 5.4. Component mới

`AppTabBar`, `TabHeader`, `SectionHeader` (nhãn trái, đếm ngược phải), `ListRow` (biểu tượng, tên, số báo, mũi tên), `RewardChest` (khóa / sẵn sàng / đã mở, rung nhẹ khi sẵn sàng), `ProgressWithChest`, `DualProgressBar`, `CountdownLabel`, `EventBadge`, `RewardTrack` (cuộn ngang), `StreakCalendar`, `AvatarBubble`, `OfflineBanner`, `VfIconButton`.

Mỗi component phải có đủ trạng thái: thường, đang nhấn, vô hiệu, đang tải. Phải chạy đúng ở cả nền sáng và nền tối, có `SemanticProperties.Description`.

### 5.5. Hình ảnh và chuyển động

- Tự vẽ bộ SVG riêng trong `Resources/Images`, dùng `MauiImage`: 5 biểu tượng tab, rương ba trạng thái, xu, kim cương, khiên, lửa, cúp 5 hạng, 6 tư thế Flashy (chào, vui, cổ vũ, buồn ngủ, suy nghĩ, ăn mừng), minh họa trạng thái trống, và bộ hình sự kiện ở mục 8.
- Cùng một phong cách: hình khối phẳng, bo tròn, không viền đen, tối đa 4 sắc mỗi hình. Nếu một hình chưa đẹp, dùng hình khối đơn giản chứ không thay bằng emoji.
- Nếu dùng tài nguyên ngoài: chỉ nhận giấy phép cho dùng thương mại, ghi nguồn trong `docs/ASSET_LICENSES.md`.
- Chuyển động 120–300ms. Nút lún 4dp khi nhấn. Thanh tiến độ chạy mượt. Rương mở có pháo giấy. Tôn trọng `IReduceMotionService` ở mọi hiệu ứng.

---

## 6. ĐẶC TẢ TỪNG MÀN HÌNH

Mỗi màn hình phải có **năm trạng thái**: đang tải (khung xương đúng hình dạng nội dung), có dữ liệu, trống, lỗi, mất mạng. Có dữ liệu cũ trong máy thì hiện ngay, cập nhật ngầm phía sau.

### 6.1. Học

- Thanh trên: avatar · chuỗi ngày · xu · kim cương. Chuỗi màu xám nếu hôm nay chưa học, cam nếu đã học. Chạm vào từng mục mở đúng màn hình tương ứng.
- Banner chương **dính trên cùng** khi cuộn, đổi nội dung theo chương đang xem: "CHƯƠNG 2" · tên chương · nút sổ tay.
- Lộ trình một dòng chảy liên tục qua mọi chương. **Bỏ** thẻ mục tiêu ngày, bộ chọn giai đoạn và thẻ nhiệm vụ khỏi trang này.
- Nút bài: khoảng 64×58dp, lệch theo hàm sin biên độ 60dp. Trạng thái: xong, hiện tại (vòng tiến độ và nhãn "BẮT ĐẦU"), khóa. Biểu tượng theo loại bài: từ vựng, nghe, nói, đọc, ôn tập. Cuối mỗi chương có rương và một bài ôn chương.
- Vào trang tự cuộn tới bài hiện tại. Khi bài đó khuất màn hình, hiện nút tròn "về bài đang học".
- Huy hiệu sự kiện nổi mép trái, có đếm ngược. Tối đa hai huy hiệu.
- Chạm nút bài: bong bóng nhỏ cạnh nút với tên bài, "Bài 2/4", nút "BẮT ĐẦU +15 XP". Bài khóa nói rõ cần hoàn thành bài nào.
- Sửa G6 và G7. Dùng `CollectionView` ảo hóa.

### 6.2. Luyện tập

1. Thẻ lớn trên cùng: "Ôn tập hôm nay", hình Flashy, nút "BẮT ĐẦU +10 XP" (gọi phiên thông minh sẵn có).
2. **Củng cố:** Lỗi sai cần sửa (số đỏ) · Thẻ từ vựng (số thẻ đến hạn).
3. **Kỹ năng:** Nghe · Nói · Phát âm.
4. **Khám phá:** Truyện ngắn · Từ của ngày · Từ điển.
5. "Trò chuyện cùng Flashy", chỉ hiện khi máy chủ bật.

Bộ lọc kỹ năng / chủ đề / thời lượng chuyển vào bảng đáy "Tùy chỉnh".

### 6.3. Nhiệm vụ

- Đầu trang tím: nhiệm vụ tháng, ngày còn lại, thanh tiến độ, huy hiệu tháng.
- **Sự kiện đang diễn ra:** một banner hình, chỉ khi có.
- **Nhiệm vụ bạn bè:** hai avatar, `DualProgressBar`, số XP mỗi người, nút "Nhắc nhẹ" và "Tặng quà". Chưa có bạn: một dòng mời kết bạn.
- **Nhiệm vụ hằng ngày:** đúng 3 nhiệm vụ, mỗi dòng gồm tên, thanh tiến độ, rương. Rương sẵn sàng thì chạm trực tiếp để nhận, không cần thêm nút.
- **Nhiệm vụ tuần:** 2 nhiệm vụ.
- Bộ nhiệm vụ ngày hiện chỉ có 2 mẫu cố định. Bổ sung kho ít nhất 10 mẫu, chọn 3 mẫu theo ngày và người dùng bằng thuật toán tất định, để mỗi ngày khác nhau và tải lại không đổi. Không giao nhiệm vụ nói cho người đã tắt micro.

### 6.4. Giải đấu

- Đầu trang: cúp lớn đúng hạng, tên hạng, "Còn 3 ngày". Bỏ "Bảng #12".
- Danh sách phẳng: hạng · avatar · tên · XP. Dòng của tôi có nền riêng và **dính ở đáy** khi bị cuộn khuất.
- Hai vạch ngăn: "KHU VỰC THĂNG HẠNG" và "KHU VỰC XUỐNG HẠNG", tính bằng `LeagueRulesEngine.ComputeZoneCounts`.
- Bỏ bốn tab Giải tuần / Bạn bè / Tháng / Tất cả. Bảng bạn bè chuyển sang tab Bạn bè.
- Chưa tham gia tuần này: "Học 1 bài để vào giải tuần này". Kết thúc tuần: màn kết quả toàn màn hình với cúp và phần thưởng.
- Bảng ít người thì hiển thị đúng số thật. **Không tạo người chơi giả.**

### 6.5. Bạn bè

- Tiêu đề "Bạn bè", góc phải có chuông và nút thêm bạn (kèm số lời mời).
- Hàng avatar chuỗi học chung, 5 ô, ô trống có dấu cộng.
- Quà đang chờ mở: một dòng nổi bật, chỉ khi có.
- Bảng tin phẳng: avatar, tên, thời gian, một câu, hình thành tích, nút thả tim. Giữ ba cảm xúc còn lại khi nhấn giữ.
- Gộp tin cùng loại: "Lan và 2 người khác đã lên Hạng Bạc".
- Thêm bạn: tìm theo tên người dùng, nhập mã, mã QR, chia sẻ liên kết. Thêm gợi ý kết bạn dựa trên bạn chung; chỉ gợi ý người đặt hồ sơ công khai, loại người đã chặn và tài khoản dưới 16 tuổi.

### 6.6. Chuỗi ngày (màn hình mới)

- Số lớn và ngọn lửa, một câu động viên, nút học nếu hôm nay chưa học.
- Lịch tháng: ngày đã học, ngày dùng khiên, hôm nay; chuyển tháng được.
- Mốc: 7 · 14 · 30 · 50 · 100 · 365. Số khiên đang có và nút lấy thêm.
- Tab "Bạn bè": các chuỗi học chung.
- Backend: `GET api/progress/streak-calendar?month=2026-12` đọc từ `DailyActivities`. Thêm bảng `streak_freeze_usages(user_id, local_date)`, ghi mỗi khi khiên được dùng.
- Sửa F7: tính chuỗi hiệu lực khi đọc. Bỏ lỡ quá mức khiên bảo vệ được thì trả 0, nhưng giữ `LongestStreak`. Quy tắc nằm trong `XpStreakCalculator` và có test cho đổi múi giờ.

### 6.7. Hồ sơ và Cài đặt

- **Hồ sơ:** avatar lớn trên nền màu, tên, @tên người dùng, "Tham gia từ tháng 12/2026", số bạn bè, nút thêm bạn, bốn ô tổng quan (chuỗi, tổng XP, hạng, số từ đã học), huy hiệu nổi bật, "Kỹ năng của bạn", chuỗi bạn bè. **Không có công tắc, không có form.**
- **Cài đặt:** Tài khoản · Học tập · Thông báo · Âm thanh và hiển thị · Quyền riêng tư · Trợ giúp và góp ý · Giới thiệu · Đăng xuất. Dạng `ListRow`.

### 6.8. Bài học và kết quả

- Thanh trên bài học: nút đóng, thanh tiến độ, tim nếu bật. Đóng giữa chừng phải xác nhận bằng hình Flashy.
- Phản hồi đúng/sai là bảng đáy màu tương ứng, một câu giải thích ngắn, nút "TIẾP TỤC". Câu sai được hỏi lại ở cuối bài.
- Kết quả theo chuỗi: tổng kết (XP, độ chính xác, thời gian) → chuỗi ngày (nếu là bài đầu trong ngày) → nhiệm vụ vừa tiến triển → vật phẩm sự kiện. Mỗi màn một nút, bỏ qua được, tối đa 4 màn.
- Khi mất mạng: "Đã lưu trên máy" thay cho "Tạm tính offline • Chờ máy chủ xác nhận".

### 6.9. Cửa hàng

Nhóm: Chuỗi ngày · Tăng tốc · Trang phục · Quà tặng. Mỗi dòng: hình, tên, một câu công dụng, giá. Trạng thái: "Đang có 2/2", "Đã sở hữu", "Cần thêm 40 xu". Có xem trước trang phục trên avatar.

---

## 7. CHUẨN HÓA CÂU CHỮ

### 7.1. Giọng văn

Thân thiện, ngắn, xưng "bạn", động từ đứng đầu. Nút tối đa 3 từ. Tiêu đề tối đa 5 từ. Mô tả tối đa 12 từ và chỉ viết khi thật cần. Lỗi thì nói chuyện gì xảy ra và làm gì tiếp, không đổ lỗi cho người dùng.

### 7.2. Từ điển thuật ngữ

| Không dùng | Dùng |
|---|---|
| Streak, chuỗi streak | Chuỗi ngày học (ngắn: Chuỗi) |
| Streak Freeze | Khiên giữ chuỗi |
| Quest, Friends Quest, Nhiệm vụ 2.0 | Nhiệm vụ, Nhiệm vụ bạn bè |
| Feed | Bảng tin |
| League, League tuần | Giải đấu |
| Username | Tên người dùng |
| Shadowing | Nói theo mẫu |
| Placement Test 2.0, kiểm tra thích ứng | Kiểm tra đầu vào |
| Biểu đồ Radar 5 kỹ năng | Kỹ năng của bạn |
| SM-2 | Bỏ hẳn; cần thì "đến lúc ôn lại" |
| Offline, ngoại tuyến | Khi không có mạng / Tải về máy |
| Widget | Tiện ích màn hình chính |
| Reduce Motion, WCAG, IPA (trong mô tả) | Giảm chuyển động / bỏ / Phiên âm |
| JSON, feature flag, debug, FPS, STT, HTTP, token, máy chủ | Bỏ hẳn |
| Cổng tuổi | Năm sinh của bạn |
| Thử nghiệm | Bỏ; chưa sẵn sàng thì ẩn |

Giữ "XP" vì người học đã quen.

### 7.3. Mẫu viết lại

| Hiện tại | Viết lại |
|---|---|
| Phối đồ 7 lớp thời gian thực, chọn danh hiệu, mã kết bạn và 3 huy hiệu trưng bày. | *(bỏ, chỉ cần nút "Đổi trang phục")* |
| Tủ đồ 7 lớp (chạm để thử ngay) | Tủ đồ |
| Username duy nhất (a-z, 0-9, _) | Tên người dùng · gợi ý dưới ô: "Chữ thường, số và dấu gạch dưới" |
| Không kết nối được tới máy chủ (https://…): … | Không có kết nối mạng. Kiểm tra rồi thử lại nhé. |
| Lỗi HTTP 500 (Internal Server Error). | Có chút trục trặc. Bạn thử lại sau ít phút nhé. |
| Đang dùng giao diện dự phòng ngoại tuyến… | Bạn đang không có mạng. Sự kiện sẽ hiện khi có kết nối. |
| Xuất dữ liệu cá nhân (JSON) | Tải dữ liệu của tôi |
| Xóa / Ẩn danh tài khoản (14 ngày) | Xóa tài khoản · "Bạn có 14 ngày để đổi ý." |
| Nhập chính xác: XOA TAI KHOAN | Nhập XOA TAI KHOAN để xác nhận |
| Đã tự động thêm 3 từ … (SM-2) để ôn lại! | Đã thêm 3 từ vào thẻ ôn tập |
| Kết nối mạng để xem bảng đấu 30 người theo thời gian thực. | Cần có mạng để xem giải đấu |
| Chế độ mô phỏng (Windows / không có STT) | Máy này chưa hỗ trợ ghi âm. Bạn gõ câu trả lời nhé. |

Câu về quyền riêng tư, đồng ý xử lý dữ liệu và xóa tài khoản: viết dễ hiểu hơn nhưng **giữ đủ mọi điều kiện, thời hạn và phạm vi**.

### 7.4. Cách thực hiện

1. Gom toàn bộ chữ hiển thị vào `Resources/Strings/AppStrings.resx`, gồm cả chuỗi trong ViewModel.
2. Tạo `UserMessageMapper` đổi mã lỗi sang câu thân thiện. Chi tiết kỹ thuật chỉ vào nhật ký. ViewModel không được gán `ex.Message` cho thuộc tính hiển thị.
3. Rà cả dữ liệu seed, `NotificationPolicyEngine`, `FeedTemplateAndCursorEngine`, thông báo lỗi trong service và validator.
4. Viết test `UserFacingCopyTests` quét file `.resx`, XAML và seed; thất bại nếu gặp từ cấm ở cột trái bảng 7.2. Danh sách ngoại lệ phải ghi lý do.
5. Trang quản trị cũng chuẩn hóa: "Kinh tế & Shop" → "Xu và cửa hàng"; "Sức khỏe hệ thống" → "Tình trạng hoạt động"; không hiện mã nội bộ hay số enum.

---

## 8. SỰ KIỆN: LÀM LẠI HOÀN TOÀN

Đây là phần tôi không hài lòng nhất. Mục tiêu: mở ra là thấy ngay không khí lễ hội, hiểu cần làm gì trong 3 giây, và muốn quay lại ngày mai.

### 8.1. Cơ chế "Bức tranh lễ hội" (của riêng VinaFlash)

Mỗi sự kiện có **một khung cảnh minh họa gồm 5 lớp**. Ban đầu cảnh còn tối và trống. Mỗi mốc đạt được thắp sáng thêm một phần. Hoàn thành cả 5 thì cảnh chuyển động và người học nhận trang phục giới hạn.

- **Giáng sinh:** thị trấn đêm tuyết. Thứ tự: đèn cửa sổ → tuyết rơi → cây thông → chợ đêm → ngôi sao trên đỉnh.
- **Tết:** sân nhà ngày xuân. Thứ tự: quét sân → cành mai nở → câu đối → nồi bánh chưng → pháo hoa.

### 8.2. Bố cục trang, từ trên xuống

1. **Khung cảnh** tràn viền, cao khoảng 38% màn hình. Flashy đứng trong cảnh, đội mũ của sự kiện (vẽ thật theo `MascotHatKey`). Nút đóng góc trái, "Còn 7 ngày" góc phải.
2. **Tên sự kiện** và số vật phẩm đang có, kèm biểu tượng vẽ riêng.
3. **Đường phần thưởng** cuộn ngang: 5 mốc nối nhau bằng thanh tiến độ. Mốc nhận được thì rương rung, chạm để mở. Mốc cuối hiện sẵn trang phục.
4. **Quà hôm nay:** 3 ô theo số bài học trong ngày (1, 2, 3 bài), đếm ngược tới nửa đêm.
5. **Nút chính** "HỌC ĐỂ NHẬN BÔNG TUYẾT", mở thẳng bài hiện tại. Nút này dính ở đáy.
6. **Thử thách:** 3 dòng gọn, có thanh tiến độ.
7. **Đổi quà:** lưới 2 cột, hình lớn, giá bằng vật phẩm. Trang phục xem thử được trên avatar.

Bỏ ba tab. Bỏ dòng "Mascot đội Mũ Giáng sinh". Bỏ mọi emoji.

### 8.3. Điểm chạm ngoài trang sự kiện

Huy hiệu nổi ở tab Học · banner ở tab Nhiệm vụ · dòng "+5 Bông tuyết" sau bài học · bảng giới thiệu **một lần duy nhất** khi sự kiện bắt đầu · nhắc nhẹ khi còn 24 giờ (nếu người dùng cho phép).

### 8.4. Backend

- `UserEventProgress`: thêm khóa tương tranh bằng `xmin` của PostgreSQL, thử lại tối đa 3 lần.
- Mọi thao tác nhận thưởng và đổi quà nằm trong **một giao dịch**: ghi trạng thái, trao thưởng, ghi sổ. `EconomyService` đang tự mở giao dịch riêng, nên phải tham gia giao dịch hiện hành khi có.
- Bảng mới `event_claims(user_id, event_id, kind, ref_key, response_json, created_at)`, chỉ mục duy nhất trên bốn cột đầu. Gửi lại cùng khóa thì trả đúng kết quả cũ (sửa E5).
- Quà theo ngày: bảng `event_daily_gifts` (cấu hình) và `POST api/events/{id}/daily-gifts/{step}/claim`. Máy chủ đếm số bài đạt trong ngày theo múi giờ người dùng.
- Trao thưởng đủ 5 loại: xu, kim cương, vật phẩm, trang phục, danh hiệu. Không tìm thấy vật phẩm thì **trả lỗi và hoàn tác**, không báo thành công.
- Hết sự kiện: 72 giờ tiếp theo vẫn nhận được phần thưởng đã đạt, không tích thêm được. Sau đó tự trao các mốc còn sót và tạo thông báo.
- `GET api/events/active` trả đủ dữ liệu cho huy hiệu và trang chính trong một lần gọi.
- Ngày cố định theo giờ Việt Nam. Giáng sinh: 15/12 – 26/12/2026. Tết Đinh Mùi: mùng 1 là 06/02/2027, sự kiện 01/02 – 12/02/2027. Viết bước cập nhật dữ liệu cho bản ghi **đã tồn tại** ở production mà không mất tiến độ người dùng. Nếu lúc triển khai sự kiện Giáng sinh đã qua, hỏi tôi trước khi rút ngắn.
- Tạo đầy đủ nhiệm vụ, mốc, quà ngày và vật phẩm cho Tết. Cân bằng số lượng: người học 2 bài mỗi ngày đạt mốc cuối sau khoảng 70% thời gian sự kiện. Trình bày phép tính trong báo cáo.

### 8.5. Quản trị sự kiện

Form nhiều bước: Thông tin → Giao diện (xem trước trực tiếp khung điện thoại, sáng và tối) → Thử thách → Mốc thưởng → Quà ngày → Đổi quà → Kiểm tra và xuất bản. Có: tạo từ mẫu ngày lễ, nhân bản sự kiện, lưu nháp, đặt lịch, cảnh báo thiếu phần, dừng khẩn cấp có xác nhận. Không cho sửa số lượng yêu cầu của sự kiện đang chạy. Sinh kiểu dữ liệu TypeScript từ OpenAPI bằng `gen:api` thay cho khai báo tay, để không tái diễn lỗi E2.

---

## 9. BACKEND

### 9.1. Giảm số lần gọi

Thêm `GET api/home`, trả trong một lần: chuỗi hiệu lực, ví, XP hôm nay, tóm tắt nhiệm vụ, sự kiện đang chạy, số lời mời, số quà, số thông báo chưa đọc, các công tắc tính năng. App gọi khi mở và khi quay lại sau hơn 5 phút. Kết quả lưu SQLite để lần sau hiện ngay.

### 9.2. Tính đúng đắn

- Rà mọi thao tác cộng XP, xu, kim cương: phải chống trùng, có giao dịch, máy chủ tự tính.
- `UserLocks` trong `EconomyService` chỉ khóa trong một tiến trình. Ràng buộc database phải tự đủ an toàn.
- Rà truy vấn lặp trong vòng lặp ở bảng tin, bạn bè, giải đấu. Bảng tin phân trang bằng con trỏ. Mọi danh sách phải có giới hạn.
- Nộp một bài học cập nhật nhiều phần (chuỗi, ví, giải đấu, sự kiện, bạn bè). Phần cốt lõi (kết quả, XP, chuỗi, ví) nằm trong một giao dịch. Phần phụ lỗi thì không làm hỏng phần cốt lõi, và phải có cách bù lại.

### 9.3. Tài khoản

- Quên mật khẩu: mã 6 số, hạn 15 phút, lưu dạng băm, tối đa 5 lần thử. Phản hồi giống nhau dù email có tồn tại hay không. Đổi xong thì thu hồi mọi phiên cũ.
- Gửi email qua **HTTP API** của Brevo hoặc dịch vụ tương đương, **không dùng SMTP** (Render Free chặn cổng SMTP). Bọc sau `IEmailSender`. Thiếu cấu hình thì ẩn nút quên mật khẩu, không báo gửi thành công giả.
- Đổi mật khẩu, đăng xuất mọi thiết bị.
- Thực thi xóa tài khoản đúng hạn (F5). Thêm trang web công khai hướng dẫn yêu cầu xóa tài khoản và trang chính sách quyền riêng tư.

### 9.4. Thứ tự middleware

`ForwardedHeaders` → xử lý lỗi → CORS → xác thực → giới hạn tần suất → phân quyền. Phân vùng giới hạn theo **mã người dùng**, không theo tên hiển thị; chưa đăng nhập thì theo IP thật. Chỉ tin header chuyển tiếp từ proxy của Render, và kiểm tra rằng client tự gửi `X-Forwarded-For` không vượt được giới hạn. Thêm giới hạn cho `register`, `refresh`, quên mật khẩu.

---

## 10. VẬN HÀNH PRODUCTION 0 ĐỒNG

### 10.1. Ràng buộc thật của gói miễn phí

Kiểm tra lại trên trang chính thức trước khi làm, vì hạn mức có thể thay đổi. Số liệu tôi tra ngày 24/12/2026:

| Dịch vụ | Giới hạn | Hệ quả thiết kế |
|---|---|---|
| Render Free | Ngủ sau 15 phút không có truy cập, thức dậy khoảng 1 phút, 750 giờ/tháng, mất file cục bộ, chặn SMTP | App phải dùng được khi máy chủ đang ngủ |
| Neon Free | 100 CU-giờ/tháng, 1 GB, 5 GB truyền tải, tự ngủ sau 5 phút; vượt hạn mức thì dừng tới kỳ sau | Không thăm dò database định kỳ |
| Vercel Hobby | Chỉ cho mục đích cá nhân, phi thương mại | Kiếm tiền từ app thì phải chuyển gói hoặc nơi khác |
| GitHub Actions | Miễn phí với repo công khai; lịch chạy tự tắt sau 60 ngày repo không hoạt động | Dùng làm bộ hẹn giờ, có cảnh báo khi ngừng chạy |
| Brevo Free | 300 email/ngày | Chỉ gửi email mã xác nhận, không gửi quảng bá |

### 10.2. Che giấu việc máy chủ ngủ

- App mở lên hiện dữ liệu trong máy dưới 1,5 giây, không bao giờ chặn bằng vòng xoay chờ mạng.
- Gọi `/health` ngầm khi mở app để đánh thức. `/health` **không được chạm database**.
- Chờ quá 4 giây mới hiện dòng nhỏ "Đang kết nối…". Học bài, ôn thẻ và xem lộ trình vẫn chạy bình thường.
- Thao tác cần mạng (đổi quà, tặng quà) có trạng thái chờ trên nút, thử lại với khoảng cách tăng dần, luôn kèm khóa chống trùng.
- Không ping giữ máy chủ thức 24/7.

### 10.3. Việc định kỳ

- Bỏ `LeagueWeeklySettlementBackgroundService`. Tạo `POST api/internal/jobs/{name}` bảo vệ bằng khóa bí mật trong header, so sánh với thời gian cố định.
- GitHub Actions gọi theo lịch, thử lại đủ lâu để chờ Render thức dậy:
  - `league-settle`: đầu tuần theo giờ Việt Nam.
  - `daily-maintenance`: chốt sự kiện, xóa tài khoản đến hạn, dọn dữ liệu cũ.
  - `reminders`: tối đa 2 lần mỗi ngày, chỉ khi FCM bật.
- Bảng `job_runs` ghi lần chạy, có khóa chống chạy trùng. Hiển thị ở trang quản trị.
- **Chốt lười:** nếu lịch không chạy, giải đấu và sự kiện vẫn được chốt đúng khi có người mở ra lần đầu sau thời hạn.

### 10.4. Khởi động và triển khai

- Lên .NET 10 cho mọi dự án máy chủ, test, Dockerfile và CI.
- Migration chạy ở bước CI riêng, không chạy lúc khởi động. Seed có số phiên bản, bỏ qua khi không đổi.
- Lỗi cấu hình bắt buộc (khóa JWT, chuỗi kết nối) thì dừng ngay với thông báo rõ trong nhật ký.
- Dùng chuỗi kết nối có gộp kết nối của Neon, giới hạn số kết nối, bật thử lại khi database vừa thức. Lưu ý chiến lược thử lại của EF Core không tương thích với giao dịch mở tay, phải bọc bằng `CreateExecutionStrategy`.
- Tắt Swagger ở production. Bật nén phản hồi. Bật ETag cho nội dung khóa học.
- Sửa mọi tên biến lệch (H5), tạo `.env.example`.
- Chưa có R2 thì production **từ chối** tải ảnh lên và báo rõ, không ghi vào ổ đĩa tạm.

### 10.5. Tiết kiệm dung lượng và theo dõi

- Xóa nhật ký thông báo sau 60 ngày, tin bảng tin sau 90 ngày, nhật ký công việc sau 30 ngày. Không xóa sổ giao dịch ví.
- Sao lưu hằng tuần bằng `pg_dump` qua GitHub Actions, **mã hóa trước khi lưu**. Viết và thử quy trình khôi phục. Nếu repo công khai, không lưu bản sao lưu thành artifact.
- Nhật ký có mã yêu cầu; không ghi email, mã truy cập hay nội dung hội thoại.
- Trang "Tình trạng hoạt động": lần chạy cuối của từng việc định kỳ, dung lượng database, số lỗi 24 giờ.

---

## 11. THÔNG BÁO HOẠT ĐỘNG THẬT

1. **Nhắc học trên máy (0 đồng, không cần máy chủ):** dùng `AlarmManager.setAndAllowWhileIdle` với báo thức không chính xác, tự đặt lại sau mỗi lần kêu. Không xin quyền báo thức chính xác. Khôi phục sau khi khởi động lại máy (`BOOT_COMPLETED`), đổi giờ hoặc cập nhật app. Đã học hôm nay thì bỏ qua lần nhắc.
2. **Nhắc giữ chuỗi:** một lần vào buổi tối nếu chưa học và chuỗi từ 2 ngày.
3. **Kênh Android riêng:** Nhắc học · Bạn bè · Sự kiện · Giải đấu. Chạm vào thông báo mở đúng màn hình.
4. **Hộp thư trong app:** gọi `DispatchAsync` khi có lời mời, được chấp nhận, nhận quà, được nhắc, kết quả giải, sự kiện bắt đầu. Có trạng thái đã đọc. Hoạt động cả khi FCM tắt.
5. **FCM (có công tắc):** thêm thư viện Firebase cho Android, đăng ký mã thiết bị sau đăng nhập, hủy khi đăng xuất. Máy chủ tự tạo mã truy cập từ tài khoản dịch vụ và lưu tạm tới gần hết hạn. Mã thiết bị không còn hợp lệ thì vô hiệu hóa.
6. **Chiến dịch quản trị:** gửi thật theo lô, tôn trọng tùy chọn, giờ yên tĩnh và giới hạn mỗi ngày. Hiện số đã gửi, bị chặn, lỗi. Chỉ ghi "Đã gửi" khi xử lý xong.
7. Câu chữ nhẹ nhàng, không gây áy náy, không dọa mất chuỗi. Tối đa 2 thông báo mỗi ngày theo mặc định.

---

## 12. NỘI DUNG HỌC

Khóa hiện có 8 chương, 15 bài; ba chương cuối mỗi chương chỉ có 1 bài. Người dùng thật sẽ học hết trong vài ngày, giao diện đẹp cũng không giữ được họ.

- Mục tiêu tối thiểu trước khi phát hành rộng: **8 chương × 6 bài = 48 bài**, mỗi bài 10–14 câu, ít nhất 5 dạng bài, xen kẽ nghe và nói, bài cuối chương là ôn tập.
- Lặp lại từ cũ có chủ đích ở các bài sau. Mỗi chương có trang sổ tay: mẫu câu và mẹo ngắn cho người Việt.
- Soạn vào file JSON đúng cấu trúc `sample-course-vi.json`, giữ nguyên mã của bài cũ để không mất tiến độ. Viết kiểm tra tự động: đáp án có trong lựa chọn, không trùng câu, không thiếu nghĩa.
- Đánh dấu toàn bộ nội dung mới là **bản nháp chờ duyệt**. Tôi duyệt từng chương rồi mới xuất bản.

---

## 13. KẾ HOẠCH VÀ TIÊU CHÍ NGHIỆM THU

| GĐ | Nội dung | Chỉ đạt khi |
|---|---|---|
| **0** | Chạy toàn bộ test, ghi mốc ban đầu. Xác nhận từng lỗi ở mục 3. Lập `docs/PRODUCTION_PLAN.md` | Có bảng lỗi: đúng / sai / đã khác |
| **1** | Nền hạ tầng: .NET 10, middleware, biến môi trường, Swagger, khởi động, F5, F7 | Test cũ xanh; có test giới hạn tần suất theo người dùng và theo IP thật |
| **2** | Hệ thống thiết kế: token, kiểu chữ, component, bộ hình SVG | Trang trưng bày component (chỉ bản debug) chụp ở nền sáng và tối |
| **3** | Khung điều hướng: 5 tab, Hồ sơ, Cài đặt, Đăng nhập, luồng lần đầu mở | Mọi dòng ở bảng 4.2 truy cập được trong tối đa 3 lần chạm; `AccountPage` không còn thẻ "Mở …" |
| **4** | Học, Luyện tập, Bài học, Kết quả, Chuỗi ngày, `api/home` | Tắt mạng vẫn học trọn một bài và đồng bộ lại đúng, không nhân đôi XP |
| **5** | Nhiệm vụ, Giải đấu, Bạn bè, Cửa hàng | Một nguồn nhiệm vụ duy nhất; mọi màn đủ 5 trạng thái |
| **6** | Sự kiện: backend, app, quản trị | Tạo một sự kiện hoàn chỉnh từ web quản trị rồi chơi hết trên app; test nhận thưởng đồng thời và gửi trùng |
| **7** | Thông báo, quên mật khẩu, việc định kỳ | Nhắc học kêu thật khi app đã đóng và sau khi khởi động lại máy |
| **8** | Câu chữ toàn hệ thống, trang quản trị | `UserFacingCopyTests` xanh; không còn `ex.Message` trên giao diện |
| **9** | Nội dung, hiệu năng, bảo mật, tài liệu, bản phát hành | Đạt toàn bộ danh sách bên dưới |

Từ GĐ3 trở đi, chuỗi mới phải viết đúng mục 7 ngay từ đầu, không đợi GĐ8.

### Danh sách trước khi phát hành

- [ ] Người chưa từng thấy app bắt đầu được bài 1 trong 60 giây, không cần hỏi.
- [ ] Không còn từ kỹ thuật, emoji thay hình, hay nút không hoạt động.
- [ ] Mở app dưới 3 giây trên máy tầm trung; cuộn lộ trình mượt.
- [ ] Dùng được ở màn hình 360dp, nền sáng và tối, chữ hệ thống 130%, có TalkBack.
- [ ] Máy chủ đang ngủ: app vẫn dùng được, không có màn hình trắng hay lỗi khó hiểu.
- [ ] Hai thiết bị cùng tài khoản không làm sai chuỗi, ví, XP.
- [ ] Cập nhật từ bản cũ không mất dữ liệu trên máy.
- [ ] Tài khoản dưới 16 tuổi vẫn bị khóa đúng các phần xã hội và AI, kể cả ở màn hình mới.
- [ ] Đã thử khôi phục bản sao lưu.
- [ ] Có chính sách quyền riêng tư, trang yêu cầu xóa tài khoản, kênh góp ý trong app.
- [ ] Số test không giảm so với mốc GĐ0; CI xanh cho API, web và APK.

---

## 14. MẪU BÁO CÁO SAU MỖI GIAI ĐOẠN

```
GĐ[n] – [tên]
ĐÃ LÀM: tối đa 7 dòng, nêu điều người dùng sẽ thấy khác đi
MÃ LỖI ĐÃ SỬA: ví dụ G1, F7, E5
KIỂM CHỨNG: lệnh đã chạy và kết quả thật (số test đạt / tổng)
CHƯA KIỂM CHỨNG: và cách tôi tự kiểm
TÔI CẦN LÀM: biến môi trường, tài khoản, thao tác trên Render / Neon / Vercel
RỦI RO KHI TRIỂN KHAI: và cách quay lui
CÂU HỎI: chỉ những gì chặn giai đoạn sau
```

**Bắt đầu với GĐ0 ngay bây giờ. Chưa sửa code trong GĐ0.**
