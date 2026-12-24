# Cách ghi VinaFlash vào CV & Ngân hàng Câu hỏi Phỏng vấn (18 Giai đoạn)

---

## 1. Gợi ý viết vào CV (Staff / Senior Full-Stack Engineer)

### Bản Tiếng Anh (khuyên dùng cho công ty product/global)
> **VinaFlash - Gamified Offline-First English Learning Ecosystem** *(Full-Stack Architect & Developer)*
> *Tech stack: .NET 10 (ASP.NET Core, EF Core, PostgreSQL, Identity/JWT), .NET 10 MAUI (Android/Windows, SQLite), Next.js 15 BFF (TypeScript, React Query, Tailwind), xUnit, k6, Playwright.*
> - Architected a **Clean Architecture** monorepo sharing core domain logic (SM-2 spaced repetition, pronunciation Levenshtein scoring, adaptive CEFR placement, economy & privacy policies) across Mobile and API.
> - Engineered a **60fps zero-dependency reward & avatar rendering engine** (`GraphicsView` + `IDrawable` + MAUI animations + `IRewardQueue`) with priority coalescing, haptic/SFX feedback, and Reduce Motion support.
> - Designed a **server-authoritative virtual economy** (Coins/Gems, Shop, Streak Freeze) backed by an **immutable append-only ledger**, client-generated idempotency keys, DB transactions, and daily earning caps to prevent XP/currency farming.
> - Built **social & retention loops**: Privacy-first Friends, system-generated Fan-out-on-Read Feed with Base64URL keyset pagination, timezone-fair Friend Streaks, Seasonal Events with WCAG AA remote themes, Weekly League 2.0 with `BackgroundService` settlement & XP anomaly detection.
> - Implemented a **guardrailed AI Roleplay Tutor** behind a default-OFF feature flag with PII/prompt-injection moderation, per-user daily quotas, global USD budget caps, and Admin emergency kill-switch.
> - Delivered **Admin 2.0 Console** using Next.js BFF (`httpOnly` cookies) featuring economy inflation monitoring, separation-of-duties content review (`Draft → InReview → Published`), moderation queues, and full `AuditLog` traceability.
> - Verified reliability & security with **249 automated xUnit tests** (including an automated security suite for IDOR, XP payload tampering, RBAC matrix, and idempotency replay).

### Bản Tiếng Việt
> **VinaFlash - Hệ sinh thái học tiếng Anh game hóa (Offline-First)**
> - Thiết kế hệ thống **Clean Architecture** dùng chung lõi nghiệp vụ giữa **.NET MAUI (Android/Windows, SQLite offline-first)**, **ASP.NET Core 10 + PostgreSQL** và **Next.js 15 Admin BFF**.
> - Xây dựng **Reward Engine 60fps** thuần `GraphicsView` (0 package đồ họa ngoài), **kinh tế sổ cái bất biến** chống race condition/replay, **Luyện nói & Shadowing** chấm phát âm từng từ, **Avatar 7 lớp vector**, **Feed tự đăng Fan-out on Read**, **League 2.0**, **AI Gia sư sau feature flag** và **tuân thủ bảo vệ dữ liệu cá nhân VN** (cổng tuổi dưới 16, xuất JSON, ẩn danh 14 ngày).
> - Đảm bảo chất lượng với **249 test tự động (Unit + Integration + Security Pen-Tests)**, kịch bản tải **k6** và **Playwright E2E**.

---

## 2. Ngân hàng Câu hỏi Phỏng vấn Tổng hợp (18 Giai đoạn)

1. **(Kiến trúc) Vì sao chia sẻ tầng `Application` giữa Mobile (.NET MAUI) và Server (ASP.NET Core)?**
   - Tránh viết lặp thuật toán SM-2, chấm điểm phát âm, kiểm duyệt PII/tên hiển thị, công thức Radar trình độ; đảm bảo dự đoán offline trên Mobile khớp với xác nhận của Server.
2. **(GĐ1 - Reward Engine) Vì sao cần `IRewardQueue` có ưu tiên và gộp sự kiện thay vì hiện popup ngay lập tức?**
   - Khi hoàn thành 1 bài học có thể đồng thời nhận XP, hoàn thành bài, đạt mốc streak và mở khóa huy hiệu. Hàng đợi ưu tiên + gộp sự kiện cùng loại đảm bảo không bao giờ chồng 2 overlay lên nhau và lưu pending local để không mất cảm xúc thưởng nếu app bị đóng giữa chừng.
3. **(GĐ2 - Kinh tế) Làm sao chống script farm XP/Xu và lỗi trừ âm khi người dùng bấm mua 2 lần song song?**
   - Server là nguồn sự thật, mọi thay đổi số dư ghi vào sổ cái bất biến (`WalletTransaction`) có `UNIQUE(IdempotencyKey)`, chạy trong DB transaction, áp trần kiếm xu/ngày và kiểm tra số dư không âm trước khi trừ.
4. **(GĐ3 - Luyện nói) Vì sao tách `ISpeechRecognizer` và `IPronunciationAssessor`?**
   - Giúp bắt đầu với chi phí `$0` bằng Android `SpeechRecognizer` + `LocalPronunciationAssessor` (Levenshtein + tô màu từng từ), đồng thời dễ dàng cắm thêm nhà cung cấp cloud sau feature flag mà không sửa UI LessonPlayer.
5. **(GĐ5 - Avatar) Ghép ảnh Avatar 7 lớp ở Client hay Server?**
   - Ghép vector 7 lớp trực tiếp ở Client (`AvatarCanvasDrawable`) giúp xem trước thử đồ 0ms, không tốn băng thông ảnh tổng hợp và chỉ lưu 7 mã `string` nhỏ gọn trên DB.
6. **(GĐ8 - Feed) Tại sao chọn "Fan-out on Read" và phân trang con trỏ (Keyset Pagination) thay vì "Fan-out on Write" và `OFFSET`?**
   - Ở quy mô hàng chục nghìn user, Fan-out on Read không tốn nhân bản dữ liệu vào inbox từng bạn bè và tự động ẩn ngay sự kiện khi user đổi quyền riêng tư hoặc chặn; phân trang con trỏ (`CreatedAt + Id`) tránh bỏ sót/lặp item khi có sự kiện mới chèn vào đầu.
7. **(GĐ9 - Friend Streak) Xử lý Friend Streak thế nào khi 2 người bạn ở 2 múi giờ khác nhau?**
   - Quy đổi ngày học của từng người về múi giờ địa phương của chính họ rồi lấy `Min(DateA_local, DateB_local)` làm mốc đồng bộ chuỗi chung, đảm bảo công bằng mà không bị lệch ngày do UTC.
8. **(GĐ10 - Sự kiện mùa) Làm sao đảm bảo theme sự kiện cấu hình từ Server không làm chữ khó đọc?**
   - Kiểm tra độ tương phản W3C (`>= 4.5:1` WCAG AA) ngay tại `SeasonalEventPolicy` cho cả Light/Dark và luôn có bản dự phòng offline mặc định.
9. **(GĐ11 - League 2.0) Làm sao chốt bảng xếp hạng cuối tuần bằng `BackgroundService` mà chạy lại 2 lần vẫn không trao thưởng trùng?**
   - Kiểm tra trạng thái chốt mùa giải (`IsSettled`) + khóa `IdempotencyKey` theo `league_reward:{seasonId}:{userId}` trong sổ cái ví.
10. **(GĐ12 - Cá nhân hóa) Placement Test thích ứng (Adaptive) hoạt động ra sao và cần lưu ý gì về pháp lý/UX?**
    - Tăng/giảm độ khó CEFR (A1-B2) sau mỗi câu đúng/sai để hội tụ trình độ nhanh hơn bài thi cố định; luôn kèm tuyên bố rõ ràng đây là **ước lượng hỗ trợ học tập, không phải chứng chỉ chính thức**.
11. **(GĐ14 - Widget & Push) Giới hạn của Android Home Screen Widget trong .NET MAUI là gì?**
    - Không render được XAML/MAUI Controls (phải dùng XML `RemoteViews`), Android giới hạn chu kỳ làm mới tối thiểu 30 phút nên cần `WidgetStateBridge` ghi `SharedPreferences` + gửi broadcast cập nhật tức thì khi app đang mở.
12. **(GĐ15 - AI Gia sư) Các lớp bảo vệ bắt buộc khi đưa LLM vào app giáo dục?**
    - Feature flag mặc định TẮT, kiểm duyệt chặn PII/prompt injection trước khi gửi ra ngoài, kiểm duyệt đầu ra, hạn mức lượt/user/ngày, trần chi phí USD toàn hệ thống, `ClientIdempotencyKey` và công tắc tắt khẩn cấp từ Admin có `AuditLog`.
13. **(GĐ16 - Admin 2.0) Vì sao dùng Next.js BFF + `httpOnly` cookie và nguyên tắc tách quyền duyệt nội dung?**
    - `httpOnly` cookie chặn XSS đánh cắp JWT Admin; tách quyền `ReviewedByUserId != AuthorUserId` đảm bảo bài học không thể bị tự soạn tự xuất bản bởi 1 người.
14. **(GĐ17 - Quyền riêng tư) Xử lý yêu cầu xóa tài khoản và bảo vệ người dưới 16 tuổi thế nào?**
    - Áp thời gian ân hạn 14 ngày rồi ẩn danh PII + khóa đăng nhập + ẩn Feed/bạn bè (giữ toàn vẹn đối soát sổ cái); tài khoản dưới 16 tuổi vẫn học bình thường nhưng tự động ép hồ sơ Riêng tư và khóa Xã hội/AI.
15. **(GĐ18 - Bảo mật & Vận hành) Khác nhau giữa `/health` và `/health/ready`, và cách test bảo mật tự động?**
    - `/health` kiểm tra liveness tiến trình, `/health/ready` kiểm tra kết nối DB; viết `SecurityPenTestSuite` tự động test ma trận quyền 401/403, IDOR, sửa payload XP và replay idempotency ngay trong CI.
