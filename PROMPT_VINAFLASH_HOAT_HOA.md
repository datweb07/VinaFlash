# NHIỆM VỤ: THỔI HỒN CHO VINAFLASH BẰNG HOẠT HỌA, ÂM THANH VÀ CỬ CHỈ

Bạn là trưởng nhóm motion design kiêm kỹ sư .NET MAUI của VinaFlash, ứng dụng học tiếng Anh cho người Việt. Chức năng đã đủ. Đợt này làm cho mỗi lần chạm, mỗi câu đúng, mỗi phần thưởng có **chuyển động, âm thanh và độ rung khớp nhau**, đủ để người học muốn quay lại ngày mai.

Làm trong **3 giai đoạn**. Hết mỗi giai đoạn: build, chạy test, commit, báo cáo theo mục 12, rồi **dừng chờ tôi duyệt**.

---

## 0. LUẬT LÀM VIỆC

1. Đọc code trước khi sửa. Xác nhận lại từng lỗi ở mục 2; tôi sai thì báo, đừng sửa theo.
2. **Không đổi luật chơi, XP, phần thưởng, API hay database.** Chỉ thêm logic phía app khi hoạt họa cần (ví dụ đếm chuỗi câu đúng), và đặt logic đó trong `VinaFlash.Application` để có test.
3. **Phải nhìn thấy thứ mình vẽ.** Mọi hoạt họa phải được xuất thành ảnh nhiều khung hình, tự mở ra xem và sửa trước khi báo xong. Không được suy ra "đẹp" từ code.
4. Hoạt họa không bao giờ chặn việc học. Phản hồi bắt đầu trong 100ms. Mọi màn ăn mừng bỏ qua được bằng một chạm.
5. Không kiểm chứng được trên máy thật thì ghi "CHƯA KIỂM CHỨNG" và cách tôi tự thử.
6. Tôn trọng test sẵn có, nhất là `UserFacingCopyTests`: chữ nằm trong `AppStrings.resx`, nút tối đa 3 từ, tiêu đề tối đa 5 từ, không emoji.
7. Không dùng nhân vật, hình, âm thanh, tên gọi hay khung hình của Duolingo, kể cả bản vẽ lại. Học **nhịp điệu và nguyên tắc**, không lấy tài sản.
8. Không thêm dịch vụ trả phí. Package mới phải nêu lý do, giấy phép, mức tăng APK.

---

## 1. BỐI CẢNH

- App: `src/VinaFlash.Mobile`, .NET MAUI 10, Android 5.0 trở lên (API 21), có bản Windows. Đã có `CommunityToolkit.Maui`, `Plugin.Maui.Audio`, `Microsoft.Maui.Graphics`. **Chưa có** SkiaSharp, Lottie hay Rive.
- Phần thưởng đi qua `IRewardQueue` → `RewardCelebrationHost` → `RewardCelebrationPage`.
- Component mới kế thừa `VfComponent` (`Components/Vf/`), trang mới kế thừa `VfPage` / `VfDataPage`.
- Linh vật: **Flashy**, chim xanh lam quàng khăn đỏ, có 6 tư thế `flashy_*.svg`.
- 4 ảnh `Screenshot_*.png` ở thư mục gốc chụp **giao diện cũ**, đừng dựa vào. Hãy chụp lại.

---

## 2. HIỆN TRẠNG CẦN SỬA

### 2.1. Khoảnh khắc quan trọng đang im lặng

- **M1. Trả lời đúng hay sai đều không có âm thanh, không có chuyển động.** `LessonPlayerViewModel` chỉ rung. Bảng phản hồi hiện ra đột ngột bằng `IsVisible`.
- **M2. Không có chuỗi câu đúng liên tiếp.** Code chỉ đếm tổng `_correctCount`.
- **M3. Hoàn thành bài học không có hoạt họa.** Màn tổng kết là bốn ô `StatTile` tĩnh. `RewardEvent.LessonCompleted` cùng tiếng `LessonComplete` có sẵn nhưng **không nơi nào gọi**. `LeagueChanged` cũng vậy: thăng hạng không có tiếng hay hiệu ứng.
- **M4. Chuỗi ngày và mục tiêu ngày bị báo hai lần.** Một lần bằng `ResultStep` (ảnh tĩnh và chữ), một lần bằng popup từ `EnqueueCompletionRewardsAsync`. Popup còn bật lên **đè lên** màn tổng kết trong khi các bước kết quả đang chờ phía dưới.
- **M5. Mở rương không phải là mở rương.** `RewardChest` đổi ảnh `chest_ready` sang `chest_open` trong một khung hình rồi rắc giấy. Trong popup, hộp quà mở ra bằng cách đổi biểu tượng hộp thành biểu tượng ngôi sao.
- **M6. Mọi phần thưởng dùng chung một thẻ:** vòng tròn màu và một biểu tượng trắng 44dp. Huy hiệu, xu, chuỗi 100 ngày trông như nhau.

### 2.2. Đồ họa và âm thanh

- **M7. Có hai Flashy khác nhau:** bản vẽ bằng code trong `HeroIllustrationView` (trang Học, Bộ thẻ, Thống kê) và bộ `flashy_*.svg` (các trang còn lại). Khác màu, khác mắt, khác mỏ.
- **M8. SVG là hình phẳng một khối**, chưa tách thành bộ phận nên không diễn hoạt được.
- **M9. Âm thanh là sóng sin tổng hợp ở 22kHz**, chỉ 8 tiếng, và tạo một trình phát mới cho mỗi lần phát.
- **M10. Rung đi hai đường:** `IHapticFeedbackService` và hàm `PerformHaptic` riêng trong `LessonPlayerViewModel`. Cả app chỉ có hai kiểu rung.

### 2.3. Thiếu thống nhất

- **M11. Lớp phủ gồm ba hệ riêng:** `VfDialogPage`, `BottomSheet`, `RewardCelebrationPage`. Cách mở khác nhau, **không cái nào có hiệu ứng đóng**. `BottomSheet` vẽ thanh kéo nhưng không kéo được.
- **M12. Token bị phân mảnh:** 14 cỡ chữ, 15 giá trị bo góc, hai bộ kiểu chữ song song (`Vf*` và `CaptionStyle`, `SectionTitleStyle`…), hàng loạt mã màu dự phòng `Color.FromArgb("#…")` lặp lại trong component. Không có token nào cho thời lượng và đường cong chuyển động.
- **M13. Rung lắc viết ba lần:** `RewardChest`, `SeasonalEventsPage.ShakeAsync`, `RoadCell.Breathe`. `ShakeAsync` bỏ qua "Giảm chuyển động". `Breathe` chỉ đọc cài đặt trong app, bỏ qua cài đặt của hệ điều hành. Hộp thoại, bảng đáy, công tắc và lật thẻ cũng không kiểm tra.
- **M14. `VfComponent.Render()` dựng lại toàn bộ nội dung mỗi khi một thuộc tính đổi**, nên không thể chạy tiếp từ giá trị cũ. `VfProgressBar.UpdateBar` nhảy thẳng tới độ rộng mới.
- **M15. `RequestedThemeChanged +=` ở 11 chỗ**, nhiều chỗ không hủy đăng ký. Chuyển hết sang `OnDesignThemeChanged`.
- **M16. Thư mục `Views/Debug` không có trong repo** nhưng `AppShell.xaml.cs` và `MauiProgram.cs` vẫn gọi `RewardPlaygroundPage` và `ComponentGalleryPage` trong `#if DEBUG`. Nguyên nhân: luật `[Dd]ebug/` trong `.gitignore`. Người clone mới sẽ không build được bản Debug. Đổi thư mục thành `Views/DevTools`; nếu file không còn trên máy tôi thì tạo lại.

---

## 3. CÔNG NGHỆ VÀ KẾT NỐI

### 3.1. Chọn gì cho việc gì

| Lớp | Công nghệ | Dùng cho |
|---|---|---|
| Vi tương tác | API hoạt họa sẵn có của MAUI, qua `Motion` (mục 4.2) | Nút, thẻ, thanh tiến độ, lớp phủ |
| Nhân vật và vật thể | **Lottie** qua `SkiaSharp.Extended.UI.Maui` (`SKLottieView`, MIT) | Flashy, rương, lửa, cúp, huy hiệu |
| Hạt và hiệu ứng nền | SkiaSharp canvas; nâng cấp từ `CelebrationCanvasDrawable` | Pháo giấy, tia sáng, xu bay, tuyết, tàn lửa |
| Âm thanh | File `.ogg` ngắn, `SoundPool` trên Android, `Plugin.Maui.Audio` trên Windows | Mọi hiệu ứng tiếng |
| Rung | `VibrationEffect` dựng sẵn, có phương án cho máy cũ | Mọi phản hồi chạm |

**Rive:** phù hợp với nhân vật tương tác nhưng **không chọn cho đợt này**. File xuất từ gói miễn phí kèm màn hình chờ của Rive, bỏ đi tốn từ 9 USD/người/tháng; các gói cho MAUI vẫn ở bản thử nghiệm. Hãy bọc sau `IVfAnimationView` để sau này đổi được mà không sửa màn hình.

**Bước thử bắt buộc, làm đầu tiên ở GĐ1:** gắn `SkiaSharp.Extended.UI.Maui` bản ổn định mới nhất, chạy một file Lottie trên Android bản Release và Windows. Đo mức tăng APK và thời gian mở app. Nếu không chạy với .NET 10, thử `SkiaSharp.Skottie` trực tiếp trên `SKCanvasView`. Nếu vẫn hỏng, dừng và báo tôi.

### 3.2. Sản xuất hoạt họa bằng code (đường chính, không cần tài khoản nào)

Tạo `tools/animation/`, gồm:

1. **`rigs/*.svg`**: hình gốc tách lớp, mỗi bộ phận là một nhóm có tên và điểm xoay. Ví dụ Flashy: thân, bụng, đầu, mắt trái/phải, mí mắt, mỏ trên/dưới, cánh trái/phải, khăn, đuôi khăn, chân.
2. **`build.py` hoặc `build.ts`**: đọc hình gốc và kịch bản chuyển động, sinh ra Lottie JSON trong `Resources/Raw/anim/`.
3. **`preview`**: dùng `lottie-web` trên Chromium không giao diện, chụp 10 khung hình rải đều, ghép thành một ảnh trên nền sáng và nền tối, lưu vào `docs/animation/`.
4. **`check`**: báo lỗi khi file quá 60KB, có ảnh nhúng, font, biểu thức, hiệu ứng làm mờ, hoặc tính năng Skottie không hỗ trợ.

Các trình phát Lottie **không vẽ giống nhau**. Ảnh xem trước chỉ dùng để duyệt hình; kết luận cuối phải dựa trên ảnh chụp từ app thật.

**Vòng tự phê bình, tối đa 3 lượt mỗi hoạt họa:** mở ảnh ghép và chấm theo năm câu hỏi. Chưa đạt câu nào thì sửa rồi dựng lại.
- Che chữ đi, có hiểu chuyện gì đang xảy ra không?
- Có lấy đà trước, vượt đà và dừng êm không?
- Các bộ phận có lệch nhịp nhau 40–80ms, hay cứng như một tấm bìa?
- Khung hình cuối có đẹp khi đứng yên không?
- Nhìn cỡ 64dp có còn rõ không?

### 3.3. Nền tảng có thể kết nối thêm

Đầu GĐ1, kiểm tra công cụ hoặc MCP nào bạn đang có, rồi hỏi tôi **một lần** muốn dùng cái nào. Không có gì thì cứ làm theo 3.2, không được đứng chờ.

| Nền tảng | Dùng để | Lưu ý |
|---|---|---|
| Kenney (`Interface Sounds`, `Music Jingles`) | Nguồn âm thanh chính | CC0, dùng thương mại được |
| LottieFiles, thư viện công khai | Hiệu ứng trung tính: pháo giấy, tia sáng | Giấy phép Lottie Simple cho dùng thương mại. **Không** dùng công cụ chỉnh sửa của họ với gói miễn phí cho sản phẩm thương mại |
| Figma (qua MCP) | Đọc hoặc lưu hình gốc nếu tôi có file | Chỉ đọc, trừ khi tôi cho phép ghi |
| Công cụ tạo ảnh AI xuất SVG | Tham khảo bối cảnh, trang phục | Kiểm tra quyền thương mại; phải vẽ lại theo bảng màu; không dùng tên hay phong cách của ứng dụng khác trong câu lệnh |

Mọi tài nguyên ngoài phải ghi vào `docs/ASSET_LICENSES.md`: tên, liên kết, tác giả, giấy phép, ngày tải, file dùng. Không rõ giấy phép thì không dùng. Không tải được file thì đưa tôi đúng liên kết và nơi cần đặt.

---

## 4. HỆ THỐNG THIẾT KẾ THỐNG NHẤT

### 4.1. Một nguồn token

Tạo `design/tokens.json` làm nguồn duy nhất. Script sinh ra `Colors.xaml`, `Tokens.xaml`, `MotionTokens.g.cs` và phần biến trong `web/admin/src/app/globals.css`. CI thất bại nếu file sinh ra lệch với nguồn.

| Nhóm | Giá trị được phép |
|---|---|
| Khoảng cách | 4 · 8 · 12 · 16 · 20 · 24 · 32 |
| Bo góc | 8 (nhãn) · 12 (ô nhỏ) · 16 (nút, thẻ) · 24 (hộp thoại, bảng đáy) · 999 (tròn) |
| Viền / bóng nút | 2dp / 4dp |
| Chữ | Đúng 6 kiểu `VfDisplay`, `VfTitle`, `VfHeading`, `VfBody`, `VfLabel`, `VfCaption` |
| Màu | Giữ nguyên giá trị hiện có. Gộp các tên trùng nghĩa |

Chuyển hết màn hình khỏi bộ kiểu cũ rồi xóa. `ThemeTokenHelper` bỏ tham số màu dự phòng; thiếu token thì báo lỗi ở Debug. Màu trong file vẽ tranh (avatar, cảnh lễ hội) được phép để riêng, gom vào một bảng màu đầu file.

Viết `DesignTokenTests`: thất bại khi `Views/` hoặc `Components/` có mã màu, cỡ chữ, bo góc, thời lượng ngoài danh sách. Ngoại lệ phải ghi lý do.

### 4.2. Token chuyển động

| Tên | Thời lượng | Đường cong | Dùng cho |
|---|---|---|---|
| `Instant` | 0ms | không | Nút lún xuống |
| `Quick` | 120ms | CubicOut | Nút nảy lên, đổi trạng thái ô |
| `Standard` | 220ms | CubicOut | Mở lớp phủ, bảng phản hồi |
| `Exit` | 160ms | CubicIn | Đóng lớp phủ |
| `Emphasis` | 420ms | Vượt đà nhẹ (khoảng 1,08) | Biểu tượng, số, huy hiệu xuất hiện |
| `Progress` | 500ms | CubicInOut | Thanh tiến độ |
| `Celebrate` | 1200–2400ms | Theo kịch bản | Màn ăn mừng |
| `Stagger` | 60ms | không | Độ trễ giữa các phần tử |

Lớp `Motion` là nơi **duy nhất** được gọi `ScaleToAsync`, `TranslateToAsync`, `new Animation`…: `PressIn/Out`, `PopIn`, `SlideUp`, `Shake`, `Pulse`, `CountUp`, `FlyTo`, `FadeSwap`, `StaggerIn`. Mọi hàm tự hủy khi view bị gỡ, tự kiểm tra `IReduceMotionService`, và kết thúc ở trạng thái đúng khi bị ngắt giữa chừng. Thay ba bản rung lắc ở M13 bằng `Motion.Shake` và `Motion.Pulse`.

Sửa M14: component có chuyển động phải giữ nguyên phần tử giao diện và chỉ cập nhật giá trị, để chạy từ giá trị cũ sang mới.

### 4.3. Khi bật "Giảm chuyển động"

Hiện thẳng khung hình cuối với mờ dần 80ms. Không hạt, không rung lắc, không xoay, không lặp vô hạn. **Âm thanh và rung vẫn chạy** theo công tắc riêng. Thông tin không được mất đi: số, tên phần thưởng, trạng thái phải đầy đủ.

### 4.4. Một hệ lớp phủ

Tạo `IVfOverlayService` với bốn loại, dùng chung nền mờ, chuyển động mở/đóng, phím quay lại, trình đọc màn hình và chặn mở trùng:

| Loại | Khi nào | Hành vi |
|---|---|---|
| **Dialog** | Phải quyết định ngay | Giữa màn hình, tối đa 2 nút. Có thể có Flashy minh họa. Việc nguy hiểm: nút đỏ, nút an toàn nổi bật, chạm ra ngoài là hủy |
| **Sheet** | Xem thêm hoặc chọn | Trượt từ đáy. **Kéo xuống để đóng thật**: theo ngón tay, thả quá 30% hoặc vuốt nhanh thì đóng, chưa đủ thì nảy về |
| **Toast** | Báo việc đã xong | Trượt từ trên, tự ẩn sau 2,5 giây, vuốt để bỏ, không chặn thao tác |
| **Celebration** | Phần thưởng | Toàn màn hình, theo mục 6 |

Giữ `IVfDialogService` làm lớp vỏ để khoảng 37 chỗ đang gọi không phải sửa cùng lúc. Lập bảng mọi hộp thoại hiện có. Hộp thoại chỉ để báo thành công thì đổi sang Toast.

---

## 5. NÚT, CỬ CHỈ VÀ PHẢN HỒI

### 5.1. Nút và thẻ chạm được

- Nhấn: lún 4dp **tức thì**, bóng ẩn, rung `Tap`. Thả: nảy lên theo `Quick`. Kéo ngón ra ngoài thì hủy.
- `PrimaryButton`, `OutlinedButton`, `ListRow`, `AnswerOption`, nút lộ trình, rương dùng chung một `PressBehavior`.
- Trạng thái đang tải: ba chấm nhịp nhàng thay vòng xoay, giữ nguyên kích thước nút.
- Nút chuyển từ vô hiệu sang dùng được: chuyển màu theo `Quick` và nhún một lần.
- Nút chính trên màn ăn mừng xuất hiện sau cùng.

### 5.2. Cử chỉ

| Nơi | Cử chỉ | Phản hồi |
|---|---|---|
| Thẻ từ vựng | Kéo theo ngón tay, thẻ nghiêng tối đa 12° | Quá ngưỡng hiện nhãn "Nhớ" / "Chưa nhớ" và rung nhẹ. Thả chưa đủ thì nảy về |
| Sắp xếp từ | Kéo thả đã có | Từ được nhấc phóng 1,05; các từ khác dạt ra; thả vào có tiếng "cạch" nhẹ |
| Bảng đáy, toast | Kéo để đóng | Theo mục 4.4 |
| Bảng tin | Nhấn giữ để chọn cảm xúc | Các biểu tượng bật lên lần lượt |
| Kéo để làm mới | Kéo xuống | Flashy vỗ cánh thay vòng xoay |

Mỗi cử chỉ **phải có nút thay thế** cho người không vuốt được. Không giành cử chỉ quay lại ở mép màn hình của Android.

### 5.3. Âm thanh

Bỏ âm tổng hợp. Khoảng 20 file `.ogg` đơn âm 44,1kHz, tổng dưới 600KB, cùng một chất âm (gỗ, chuông nhỏ), đỉnh khoảng −3 dBFS, không có khoảng lặng ở đầu.

| Mã | Lúc nào | Độ dài |
|---|---|---|
| `tap_soft` | Chọn đáp án, nhặt từ | ≤80ms |
| `word_snap` | Thả từ vào chỗ | ≤100ms |
| `correct` | Đúng | ≤450ms |
| `correct_2` … `correct_5` | Đúng liên tiếp, cao dần từng bậc | ≤450ms |
| `almost` | Gần đúng | ≤400ms |
| `wrong` | Sai: trầm, mềm, không gắt | ≤400ms |
| `combo_5`, `combo_10` | Mốc câu đúng liên tiếp | ≤900ms |
| `lesson_done`, `lesson_perfect` | Xong bài / đúng tất cả | ≤2,2s |
| `count_tick` | Số đang đếm lên | ≤40ms |
| `streak_ignite`, `streak_milestone` | Lửa bùng / mốc lớn | ≤1,8s |
| `chest_shake`, `chest_open` | Rương lắc / mở | ≤1,2s |
| `coin`, `gem` | Từng xu, kim cương vào ví | ≤200ms |
| `badge`, `league_up`, `event_light` | Huy hiệu, lên hạng, thắp sáng cảnh lễ hội | ≤1,8s |

- Nạp sẵn khi vào bài học. Độ trễ từ lúc chạm tới lúc nghe dưới 80ms.
- **Im lặng khi:** máy ở chế độ im lặng hoặc rung, đang đọc mẫu (TTS), đang thu âm, app ở nền.
- Không cướp quyền phát của nhạc người dùng đang nghe.
- Tối đa 3 tiếng cùng lúc. Tiếng quan trọng hơn làm nhỏ tiếng còn lại.
- Cài đặt có hai công tắc: "Hiệu ứng âm thanh" và "Rung". Bấm bật thì phát thử ngay.

### 5.4. Rung

Đổi `IHapticFeedbackService` sang kiểu theo ý nghĩa: `Tap`, `Select`, `Success`, `Warning`, `Error`, `Milestone`, `ChestOpen`. Dùng hiệu ứng dựng sẵn của `VibrationEffect` từ Android 10; máy cũ hơn dùng `HapticFeedback` hiện tại. Thêm quyền `VIBRATE`. Kiểm tra máy hỗ trợ trước khi ghép nhiều nhịp. Xóa `PerformHaptic` trong ViewModel. Rung khớp với **đỉnh** của chuyển động, không phải lúc bắt đầu.

---

## 6. KỊCH BẢN CÁC KHOẢNH KHẮC

### 6.0. Quy tắc chung

- **Tỉ lệ ăn mừng theo độ hiếm:** cấp 1, mỗi câu đúng (dưới 0,6 giây, tại chỗ). Cấp 2, chuỗi câu đúng (dưới 0,9 giây, không chặn). Cấp 3, xong bài hoặc mở rương (1,5–2 giây). Cấp 4, mốc lớn, lên hạng, huy hiệu hiếm (tới 2,4 giây, toàn màn hình). Dùng cấp 4 cho mọi thứ thì không còn gì đặc biệt.
- **Bốn nhịp:** lấy đà → bùng nổ → khoe phần thưởng → lắng xuống, rồi mới hiện nút.
- **Bỏ qua:** chạm lần đầu nhảy tới khung cuối, chạm nút để đi tiếp. Không bắt chờ.
- **Một hiệu ứng toàn màn hình tại một thời điểm.**
- Thời gian dưới đây là điểm xuất phát, được chỉnh theo mắt nhìn trong khoảng ±20%.

### 6.1. Trong bài học (cấp 1 và 2)

**Đúng:** 0ms ô đáp án đổi xanh, `correct`, rung `Success` → 60ms dấu tích tự vẽ nét → 100ms bảng phản hồi trượt lên, nền xanh nhạt tràn viền → 150ms thanh tiến độ chạy tới, có vệt sáng quét qua.
**Sai:** ô lắc ngang 3 nhịp, biên độ 6dp, trong 280ms → bảng phản hồi đỏ nhạt → đáp án đúng nhún một lần. Flashy động viên, không buồn bã. Mất tim thì tim nứt nhẹ.
**Gần đúng:** màu vàng, gạch chân chỗ khác biệt.

Bảng phản hồi thay `SurfaceCard` hiện tại: tràn hai mép, có biểu tượng, tiêu đề, một câu giải thích; nút "TIẾP TỤC" cùng màu.

**Câu đúng liên tiếp:** tạo `AnswerComboTracker` trong `VinaFlash.Application`. Đúng thì cộng 1, sai thì về 0, gần đúng giữ nguyên.
- 2–4: tiếng đúng cao dần.
- **5:** "5 câu liền!" bật lên cạnh thanh tiến độ, thanh chuyển sang vàng cam có tia lửa, Flashy thò từ mép phải vỗ cánh rồi rút xuống.
- **10:** vầng sáng chạy quanh viền màn hình, Flashy bay ngang, `combo_10`.
- Sau 10: lặp lại ở mỗi mốc 5, bản ngắn. Ngắt chuỗi thì thanh về màu xanh nhẹ nhàng, không trách.
- Chỉ là hiệu ứng, **không thưởng thêm XP**. Không che đáp án, không làm chậm nút tiếp tục.

### 6.2. Xong bài: một chuỗi duy nhất

Sửa M3 và M4. Tạo `LessonResultSequence` gom mọi kết quả thành **tối đa 4 màn, mỗi việc chỉ xuất hiện một lần**. Gọi `PausePresentationAsync` khi vào bài học và `ResumePresentationAsync` khi chuỗi này kết thúc. Phần thưởng đã hiện trong chuỗi thì không đưa vào hàng đợi nữa.

1. **Tổng kết.** Flashy nhảy vào, đáp xuống có nén và giãn, pháo giấy từ hai góc, `lesson_done`. Ba ô XP, độ chính xác, thời gian lần lượt lật ra; số đếm lên kèm `count_tick`. Đúng 100%: bản đặc biệt với vầng sáng vàng và `lesson_perfect`. Xu nhận được nằm luôn trong màn này.
2. **Chuỗi ngày**, chỉ ở bài đầu tiên trong ngày (mục 6.3).
3. **Nhiệm vụ:** thanh tiến độ chạy từ giá trị cũ sang mới. Đủ thì rương nhảy lên và mở ngay tại chỗ **nếu** app nhận thưởng được lúc đó; nếu không, rương lắc và chờ ở tab Nhiệm vụ.
4. **Huy hiệu hoặc sự kiện**, nếu có. Nhiều hơn thì gộp lại.

Từ vựng của bài chuyển xuống dưới màn 1, thu gọn được.

### 6.3. Chuỗi ngày

- **Thêm một ngày:** ngọn lửa xám rung nhẹ → chụm lại 200ms → **bùng cháy**, tàn lửa bay, `streak_ignite`, rung `Milestone` → số cũ trượt lên, số mới đập xuống → hàng 7 ngày trong tuần, ô hôm nay được đóng dấu lửa.
- **Mốc 3 · 7 · 14 · 30 · 50 · 100 · 365:** Flashy biến đổi theo mốc: khăn bốc lửa (7), cánh lửa (30), chim lửa toàn thân (100), hào quang vàng (365). Có thẻ chia sẻ dạng ảnh, chỉ gồm tên hiển thị và số ngày.
- **Khiên đã cứu chuỗi:** ngọn lửa đóng băng, băng nứt rồi vỡ, lửa bùng lại: "Khiên đã giữ chuỗi của bạn". Chỉ hiện một lần mỗi lần dùng, dựa trên `FreezeDays` sẵn có.
- Lửa sống nhẹ ở trang Chuỗi ngày khi đã học, xám và đứng yên khi chưa học.

### 6.4. Rương và quà

Một file `chest.json` có các đoạn: `idle_locked`, `idle_ready`, `anticipate`, `open`, `idle_open`. Dùng cho lộ trình, nhiệm vụ, sự kiện, quà bạn bè; khác nhau ở màu rương.

1. **Sẵn sàng:** thở nhẹ, thỉnh thoảng nắp hé, ánh sáng lọt ra.
2. **Chạm** (0–350ms): rương nén xuống, lắc nhanh dần, `chest_shake`.
3. **Mở** (350–800ms): nắp bật ra sau, vượt đà rồi dừng; cột sáng, tia xoay chậm phía sau; `chest_open`, rung `ChestOpen` đúng lúc nắp bật.
4. **Khoe** (800–1500ms): từng vật phẩm bay lên, nảy, xoay nhẹ, kèm số lượng.
5. **Về ví:** xu và kim cương bay theo đường cong tới đúng vị trí ví. Mỗi xu chạm ví có `coin`, số ví nhảy lên. Không thấy ví trên màn hình thì vật phẩm thu nhỏ rồi biến mất.

**Trung thực với dữ liệu:** bước 2 chạy trong lúc chờ máy chủ. Chờ lâu thì lặp nhịp lắc. Chỉ mở nắp khi máy chủ xác nhận. Lỗi thì rương đóng lại và báo thử lại, **không** cho thấy phần thưởng rồi rút lại.

### 6.5. Các khoảnh khắc khác

| Khoảnh khắc | Kịch bản ngắn |
|---|---|
| Lên hạng | Cúp cũ vỡ thành mảnh sáng, ghép thành cúp hạng mới; dòng của tôi trượt lên bảng. Nối vào `LeaguePage.WeekResult` |
| Trụ hạng / xuống hạng | Bản nhẹ, giọng khích lệ, không pháo giấy, không âm buồn |
| Huy hiệu | Rơi xuống, xoay một vòng, vệt sáng quét qua; viền theo cấp đồng, bạc, vàng, kim cương |
| Trang phục mới | Flashy quay một vòng và đang mặc đồ mới. Có nút "Mặc ngay" |
| Mở khóa bài mới | Quay về lộ trình: đường nối sáng dần, ổ khóa bật ra, nút bài đổi màu và nảy lên |
| Cảnh lễ hội | Mỗi mốc: tối nhẹ, lớp mới sáng lên từ tâm, `event_light`. Đủ 5 mốc: Flashy bước vào cảnh |
| Quà từ bạn | Hộp rơi xuống, dây ruy băng tự tháo, hiện avatar người gửi |

---

## 7. FLASHY VÀ ĐỒ HỌA

- **Hợp nhất M7:** một Flashy duy nhất, lấy bộ `flashy_*.svg` làm gốc rồi vẽ lại tinh hơn: mắt có hồn, mí mắt, má, lông đầu, khăn có nếp. Xóa phần vẽ Flashy trong `HeroIllustrationView`; hai hình còn lại chuyển thành SVG. Cho tôi xem **3 phương án vẽ** trước khi dựng khung xương.
- **Trạng thái:** `idle` (thở, chớp mắt ngẫu nhiên), `wave`, `cheer`, `celebrate`, `think`, `encourage` (khi sai), `sleep` (khi vắng), `fly`, `peek`. Chuyển trạng thái phải mượt.
- **Nơi xuất hiện:** lộ trình (đứng cạnh bài hiện tại, chạm vào thì phản ứng), bài học, kết quả, trạng thái trống, mất mạng, lần đầu mở app. **Không** để ở mọi trang.
- **Trang phục:** mũ và phụ kiện gắn theo xương đầu và thân, không trôi khi cử động.
- **Nâng cấp SVG:** rương, cúp, lửa, xu, kim cương, khiên, huy hiệu cùng một hướng sáng (từ trên bên trái), 3 sắc độ mỗi màu, không viền đen, có bản cho nền tối nếu chìm.
- **Màn hình mở app và khung xương:** chuyển tiếp từ logo sang trang đầu trong 400ms; khung xương có vệt sáng quét chậm, tan dần khi có dữ liệu.
- **Chuyển trang:** trang con trượt vào 220ms, đổi tab mờ nhẹ 120ms, biểu tượng tab nhún khi được chọn. Không làm chậm điều hướng.

---

## 8. GIỚI HẠN HIỆU NĂNG

| Chỉ số | Giới hạn |
|---|---|
| Khung hình trong bài học và khi mở rương | 95% khung hình dưới 16,7ms trên máy tầm trung, bản Release |
| Mở app nguội | Chậm thêm không quá 150ms so với trước đợt này |
| APK arm64 | Tăng không quá 8MB so với mốc đo ở GĐ1 |
| Mỗi file Lottie | ≤60KB, ≤2,5 giây trừ vòng lặp |
| Hạt trên màn hình | ≤80, không cấp phát bộ nhớ trong lúc vẽ |
| Bộ nhớ | Mở và đóng 30 màn ăn mừng liên tiếp không tăng dần |

- Dừng mọi vòng lặp khi rời trang, khi app xuống nền, khi phần tử cuộn khỏi màn hình.
- Máy yếu (khung hình tụt hai lần liên tiếp): tự giảm nửa số hạt, bỏ tia xoay.
- Đo bằng `dumpsys gfxinfo` hoặc Perfetto. Bộ đếm FPS trong `RewardCelebrationPage` chỉ đếm số lần gọi, không phải khung hình thật; đừng dùng làm bằng chứng.

---

## 9. PHÒNG THỬ HIỆU ỨNG

Làm lại trong `Views/DevTools`, chỉ có ở bản Debug: danh sách mọi hoạt họa, âm thanh, kiểu rung; phát lại, chậm 0,25×, bật/tắt giảm chuyển động, sáng/tối, giả lập máy chủ chậm 5 giây và lỗi; nút chạy cả chuỗi kết quả bài học với dữ liệu tùy chọn. Tôi duyệt mọi thứ ở đây.

---

## 10. BA GIAI ĐOẠN

### GĐ1. Nền móng và một mẫu hoàn chỉnh
1. Ghi mốc: số test, dung lượng APK, thời gian mở app, ảnh chụp mọi trang. Sửa M16.
2. Bước thử Lottie (3.1), quy trình sản xuất (3.2), hỏi kết nối (3.3).
3. `tokens.json`, `Motion`, `PressBehavior`, `IVfOverlayService`, âm thanh, rung. Sửa M9–M15.
4. Flashy: 3 phương án vẽ, chờ tôi chọn trong báo cáo.
5. **Mẫu chất lượng:** mở rương hoàn chỉnh theo 6.4, đủ hình, tiếng, rung, giảm chuyển động.

**Đạt khi:** tôi mở rương trong phòng thử và thấy đúng chất lượng mong muốn. Mẫu này là chuẩn cho mọi hoạt họa sau. **Chưa duyệt mẫu thì không làm hàng loạt.**

### GĐ2. Vòng lặp học hằng ngày
Bài học (6.1), câu đúng liên tiếp, chuỗi kết quả (6.2), chuỗi ngày (6.3), Flashy có khung xương, thẻ từ kéo theo ngón tay, sắp xếp từ, nhiệm vụ và lộ trình dùng rương mới. Chuyển token cho các trang này.

**Đạt khi:** học trọn một bài từ lộ trình tới lúc quay lại lộ trình, không có phần thưởng nào hiện hai lần, không có popup đè nhau, mất mạng vẫn chạy đúng.

### GĐ3. Phủ kín và tinh chỉnh
Mục 6.5, sự kiện, cửa hàng, bạn bè, hồ sơ, lần đầu mở app, trạng thái trống, chuyển trang. Chuyển token và hộp thoại cho **mọi** trang còn lại, xóa bộ kiểu cũ. Đo hiệu năng, sửa, kiểm trên máy thật.

**Đạt khi:** `DesignTokenTests` xanh và mọi giới hạn ở mục 8 có số đo thật.

---

## 11. DANH SÁCH KIỂM CUỐI

- [ ] Tắt tiếng vẫn hiểu mọi chuyện. Nhắm mắt nghe vẫn phân biệt được đúng, sai, thưởng.
- [ ] Bật "Giảm chuyển động" trong app **hoặc** trong Android: không còn chuyển động thừa ở bất kỳ trang nào.
- [ ] TalkBack đọc kết quả ngay, không chờ hoạt họa; không đọc các lớp trang trí.
- [ ] Không có gì nhấp nháy quá 3 lần mỗi giây.
- [ ] Chạm liên tục thật nhanh không làm nhận thưởng hai lần, mở trùng lớp phủ hay kẹt màn hình.
- [ ] Xoay máy, có cuộc gọi, khóa màn hình giữa màn ăn mừng: quay lại đúng trạng thái.
- [ ] Đang nghe nhạc: nhạc không dừng. Máy im lặng: app im lặng.
- [ ] 360dp, chữ hệ thống 130%, nền sáng và tối đều không vỡ.
- [ ] Học 10 bài liên tiếp không thấy phiền. Nếu phiền, giảm bớt cấp 1 và 2.
- [ ] Số test không giảm. Test mới cho `AnswerComboTracker`, `LessonResultSequence`, token và quy tắc bỏ qua.
- [ ] `docs/ASSET_LICENSES.md` đầy đủ.

---

## 12. MẪU BÁO CÁO

```
GĐ[n] – [tên]
ĐIỀU NGƯỜI HỌC CẢM NHẬN KHÁC ĐI: tối đa 5 dòng
MÃ ĐÃ SỬA: ví dụ M1, M4
ẢNH KHUNG HÌNH: đường dẫn từng hoạt họa, và video màn hình nếu quay được
SỐ ĐO: APK, thời gian mở app, khung hình; trước → sau
TEST: số đạt / tổng, lệnh đã chạy
CHƯA KIỂM CHỨNG: và cách tôi tự thử
TÀI NGUYÊN NGOÀI: tên, giấy phép
TÔI CẦN QUYẾT ĐỊNH: chỉ những gì chặn giai đoạn sau
```

**Bắt đầu GĐ1. Trước khi viết code, xác nhận bảng lỗi mục 2 và cho tôi biết kết quả bước thử Lottie.**
