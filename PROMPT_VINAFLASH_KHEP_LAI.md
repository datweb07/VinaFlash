# VINAFLASH: ĐỢT CUỐI, THAY BIỂU TƯỢNG VÀ KIỂM THỬ TOÀN BỘ

Bạn là trưởng nhóm kiểm thử kiêm kỹ sư .NET MAUI và người phụ trách đồ họa của VinaFlash, app học tiếng Anh cho người Việt. Đây là **một giai đoạn duy nhất và là đợt cuối**: xong đợt này tôi không viết code nữa.

Hai việc:
1. **Thay các SVG còn xấu** bằng SVG đẹp, miễn phí, tải từ mạng. Ưu tiên thanh điều hướng dưới.
2. **Kiểm thử mọi chức năng, nút bấm, luồng chạy ở mọi màn hình**, sửa hết lỗi tìm thấy.

Việc 2 chiếm phần lớn công sức. Một app có biểu tượng đẹp mà người học bị kẹt giữa bài vẫn là app hỏng.

---

## 0. LUẬT LÀM VIỆC

**Tự chủ**
- Bạn có toàn quyền trong repo. **Không hỏi lại tôi.** Tự nghiên cứu, tự chọn phương án tốt nhất, ghi một dòng vào `docs/kiem-thu/QUYET_DINH.md`.
- Bị chặn ở một việc: thử cách khác, vẫn không được thì ghi rõ vào báo cáo rồi đi tiếp.

**Không được**
- **Không commit, không push**, không tạo nhánh, không `git stash`, `reset`, `checkout`, `restore`, `clean`. Để nguyên thay đổi trong thư mục làm việc.
- Không đụng Render, Vercel, Neon, Firebase hay database thật. Mọi thao tác ghi dữ liệu chạy trên API và database Docker ở máy (`docker-compose.yml`). **Kiểm tra `API_BASE_URL` của bản đang cài trước khi đăng ký hoặc đăng nhập.**
- Không in ra khóa, mật khẩu trong `.env`. Không sửa `.env`: truyền địa chỉ thử qua biến môi trường lúc build.
- Không đổi luật chơi, XP, giá, phần thưởng. Không thêm tính năng mới ngoài phần cần để sửa lỗi.
- Không xóa, bỏ qua hay nới test để cho xanh.

**Bỏ qua trong đợt này**
- Nghe thử âm thanh, đo khung hình, đo tốc độ mở app hay tốc độ tải. Tôi tự làm trên máy thật.
- Với hoạt họa chỉ cần: **có chạy, đúng hình, đúng chỗ, kết thúc đúng trạng thái, không kẹt màn hình, không che nút.** Chụp khung đầu, giữa, cuối để xác nhận.
- Màn hình **đứng hẳn hoặc không bao giờ tải xong** vẫn là lỗi, không được bỏ qua với lý do "máy ảo chậm".

**Nếu phiên bị ngắt:** duy trì `docs/kiem-thu/TIEN_DO.md` (đã xong, đang làm, còn lại, lệnh đã dùng). Đọc file này trước khi làm tiếp.

---

## 1. HIỆN TRẠNG

Đọc trước: `docs/qua-dem/BAO_CAO.md`, `QUYET_DINH.md`, `BIEU_TUONG.md`, `docs/PHAT_HANH.md`.

- App `src/VinaFlash.Mobile`, mã `com.vinaflash.mobile`. API `src/VinaFlash.Api`. Trang quản trị `web/admin`.
- Mốc test: **469 đạt / 469**. Không được giảm.
- Có sẵn: `VfIcons.cs` (từ điển biểu tượng), `PolishGuardTests` (một hình một nghĩa), `LabScript` (tự lái app), `vf_route` (mở thẳng trang trên bản Debug).
- Bật lại "hoạt ảnh" của máy ảo và tắt "Giảm chuyển động" trước khi kiểm hoạt họa.

**Lỗ hổng của đợt trước:** báo cáo nói đã "bấm từng trang", nhưng **không có danh sách nút, không có ma trận, không có ảnh từng màn hình**, và `PHAT_HANH.md` vẫn ghi "Chưa bấm thử hết mọi màn". Vì vậy coi như **chưa màn nào được kiểm**. Đợt này không có bằng chứng thì không được ghi "đạt".

---

## 2. LỖI ĐÃ BIẾT, SỬA TRƯỚC

Tìm thấy khi đọc code và ảnh. Tái hiện, sửa tận gốc, viết test chống tái phát.

| Mã | Mức | Lỗi |
|---|---|---|
| **K1** | **Chặn** | `RichContentSeeder` nạp câu hỏi dạng `ErrorCorrection` và `GuidedTranslation`, nhưng `LessonPlayerViewModel` không xử lý hai dạng này. Không chế độ nào được bật, `ShowCheckButton` là `false`, nên **không có ô trả lời, không nút Kiểm tra, không nút Tiếp tục**. Người học kẹt vĩnh viễn, các bài sau không mở được |
| **K2** | Nặng | Trong `CheckAnswer`, dạng lạ hoặc dữ liệu hỏng rơi vào `default` và được chấm **đúng**. Phải bỏ qua câu đó một cách công bằng, không tính đúng, không tính sai, không làm kẹt |
| **K3** | Nặng | Trung tâm luyện tập đọc mọi dạng lạ như bài dịch (`default` → `TranslatePayload`). Kiểm `ErrorCorrection`, `GuidedTranslation`, `MatchPairs`, `Speaking` |
| **K4** | Vừa | Tổng XP lệch: Hồ sơ hiện 58, trang Nhân vật hiện 57 ở cùng một người. Một nơi đọc máy, một nơi đọc máy chủ. Rà mọi con số xuất hiện ở hai nơi: XP, chuỗi, xu, kim cương, hạng, số bạn, số huy hiệu |
| **K5** | Vừa | Khoảng 30 hàm `async void` có `await` mà không bắt lỗi, phần lớn là `OnAppearing`. Một lỗi mạng ở đó có thể làm văng app. Rà từng hàm, gom về một cách xử lý chung |
| **K6** | Nhẹ | Nút rương sự kiện nổi trên trang Học đè lên đường kẻ và tên chương |
| **K7** | Nhẹ | Nhãn nút bài khi cuộn bị nút "Học" ở giữa che chữ |
| **K8** | Nhẹ | Tên huy hiệu trong Hồ sơ bị cắt cụt ("Huân chương Chuỗi Hoàn"); còn dòng "Xem tất cả: Huy hiệu", "A0 (Mới bắt đầu)", "A1+ (Mở thẳng Chương 2)" |

**K1 làm đầy đủ, không ẩn đi.**
- `ErrorCorrection`: hiện câu sai, cho gõ lại câu đúng, chấm theo `ErrorCorrectionPayload`.
- `GuidedTranslation`: hiện câu tiếng Việt, các cụm gợi ý chạm được, chấm theo `GuidedTranslationPayload`.
- Viết một test đi qua **mọi giá trị của `ExerciseType`** và **mọi câu hỏi trong dữ liệu nạp sẵn**: câu nào cũng phải có cách trả lời, có nút kiểm tra hoặc tự chấm, và đi tiếp được.

---

## 3. VIỆC MỘT: BIỂU TƯỢNG

### 3.1. Phong cách
Tôi thích kiểu của Duolingo: khối bo tròn, ít mảng, màu tươi phẳng, không viền đen, nhìn phát hiểu ngay. **Theo tinh thần đó, nhưng không lấy, trích xuất hay đồ lại hình của Duolingo** hoặc app khác, kể cả từ trang chia sẻ SVG. App bị gỡ khỏi Google Play vì bản quyền là mất trắng.

### 3.2. Nguồn đã kiểm trước
Gói npm `@iconify/json` chứa sẵn các bộ dưới đây, tải bằng `npm i @iconify/json` ở thư mục tạm **ngoài** repo.

| Bộ | Giấy phép | Nhận xét |
|---|---|---|
| `fluent-emoji-flat` (Microsoft) | MIT | **Nguồn chính.** Khối phẳng, không viền, màu tươi, gần tông app nhất |
| `noto` (Google) | Apache 2.0 | Nguồn bù, vẽ kỹ |
| `withicons-suite`, `withicons-clay` | MIT | Nguồn bù cho hình hiếm như quả tạ. 1200 hình mỗi kiểu, cùng tên ở mọi kiểu |
| `twemoji` | CC BY 4.0 | Dùng được nhưng **bắt buộc ghi công** trong app |

- **Tránh** `fluent-emoji` (bản không "flat"): gần như hình nào cũng dùng `<filter>`, dễ sai khi MAUI đổi SVG sang PNG.
- **Tránh** các bộ có viền đậm (`withicons-plush`, `withicons-anime`, Streamline): lệch với Flashy, rương, cúp đang không viền.
- Không dùng bộ CC BY-SA, "chỉ dùng cá nhân" hoặc không rõ giấy phép.
- Được tìm thêm nguồn khác nếu đẹp hơn, với cùng điều kiện giấy phép.

### 3.3. Thanh điều hướng, làm đầu tiên

| Tab | Đề xuất đã dựng thử | Ghi chú |
|---|---|---|
| Luyện tập | `withicons-suite:dumbbell` | Đổi màu sang xanh của app |
| Nhiệm vụ | `fluent-emoji-flat:bullseye` | Thay rương, để rương chỉ còn nghĩa phần thưởng |
| Học | `fluent-emoji-flat:house` | |
| Giải đấu | `noto:trophy` | |
| Bạn bè | `noto:busts-in-silhouette` | |

Đây là điểm xuất phát. Dựng ít nhất **3 phương án** ngay trên thanh tab thật, chụp sáng và tối, chọn cái đẹp nhất. Yêu cầu:
- Năm hình cùng độ nặng thị giác, cùng khoảng trống quanh hình, thẳng hàng đáy.
- Tab đang chọn đầy màu và nhún nhẹ; tab không chọn dịu hơn nhưng vẫn rõ nghĩa.
- Tăng cỡ hình nếu còn chỗ. **Giữ hình dáng thanh cong và nút Học nổi.**

### 3.4. Các hình còn lại
1. Dựng một trang so sánh: mọi SVG hiện có ở cỡ 24, 32, 64, nền sáng và tối, đặt cạnh ứng viên.
2. Chỉ thay khi hình mới **thật sự đẹp hơn và hợp bộ hơn**. Cúp, rương, kim cương, lửa, xu, Flashy, huy chương đang tốt: giữ, trừ khi lệch tông với bộ mới.
3. Xem kỹ: `ic_bell`, `ic_book`, `ic_lock`, `ic_profile`, `ic_add_friend`, `ic_settings`, `ic_shirt`, `ic_speaker`, `ic_mic`, `react_*`, `ev_snowflake`, `empty_state`, `offline`, `art_trophy`.
4. Không có hình phù hợp thì tự vẽ theo đúng phong cách của bộ đã chọn.
5. Quét SVG còn vẽ xấu trong code, icon app, màn khởi động, icon thông báo, widget và trang quản trị.

### 3.5. Tích hợp
- Chỉnh khung nhìn cho cân, đổi màu lệch về `design/tokens.json`, bỏ phần thừa. SVG không dùng `<filter>`, `<mask>` phức tạp, CSS hay ảnh nhúng.
- Kiểm **PNG sinh ra trong APK**, không chỉ xem SVG trên trình duyệt.
- Đổi tệp qua `VfIcons`. Giữ quy tắc một hình một nghĩa. Xóa hình không còn dùng.
- Ghi vào `docs/ASSET_LICENSES.md`: tên hình, bộ, phiên bản, giấy phép, đã sửa gì. Thêm trang **"Giấy phép nguồn mở"** trong Cài đặt nếu chưa có.

---

## 4. VIỆC HAI: KIỂM THỬ

### 4.1. Lập danh sách, không dựa vào trí nhớ
1. Viết script quét XAML và C# để liệt kê **mọi** thứ chạm được: nút, thẻ, dòng, công tắc, ô nhập, cử chỉ kéo, vuốt, nhấn giữ, kéo làm mới.
2. Mở từng trang ở từng trạng thái, lấy cây giao diện bằng `uiautomator dump`, đối chiếu với danh sách trên. Thứ có trong code mà không thấy trên màn hình thì phải giải thích được.
3. Thêm `AutomationId` ổn định cho thành phần tương tác (hiện chưa có cái nào) để kiểm thử không phụ thuộc câu chữ.
4. Ghi vào `docs/kiem-thu/MA_TRAN.csv`: `mã | màn hình | trạng thái | thành phần | thao tác | kỳ vọng | thực tế | kết quả | ảnh | mã lỗi`.

Kết quả chỉ có bốn giá trị: `ĐẠT` (có ảnh) · `LỖI` · `KHÔNG THỬ ĐƯỢC` (có lý do) · `KHÔNG ÁP DỤNG`. **Kỳ vọng viết trước khi bấm.**

### 4.2. Công cụ
- Chạy trên **máy ảo Android**. Dùng `adb` với script riêng hoặc Maestro (miễn phí), chọn cái chạy ổn trên Windows.
- Lưu các luồng chính thành kịch bản chạy lại được trong `tests/e2e/`, kèm một lệnh chạy tất cả.
- `vf_route` chỉ để xem nhanh một trang. **Luồng phải đi bằng cách bấm như người thật.**
- Theo dõi `logcat` suốt buổi. Mọi lỗi chưa bắt, văng app hay "không phản hồi" đều là lỗi, kể cả khi màn hình trông bình thường.
- Sau mỗi hành động ghi dữ liệu: **đối chiếu database** và mở lại app xem còn không.

### 4.3. Tài khoản thử trên máy chủ Docker
Khách mới cài · khách đã học 3 bài · tài khoản mới tinh · người học lâu (nhiều xu, huy hiệu, bạn, chuỗi dài) · người hết xu · người dưới 16 tuổi · hai người là bạn của nhau · một người đã bị chặn · quản trị viên.

### 4.4. Từng màn hình

| Màn hình | Phải kiểm |
|---|---|
| Chào mừng, kiểm tra đầu vào | Từng bước, quay lại giữa chừng, bỏ qua, thoát rồi mở lại, trả lời sai hết, đúng hết |
| Đăng ký, đăng nhập, mật khẩu | Ô trống, email sai, mật khẩu yếu, email đã có, sai mật khẩu, bấm hai lần, quên mật khẩu, đổi mật khẩu, đăng xuất, đăng xuất mọi máy; **tiến độ của khách được gộp vào tài khoản** |
| Học | Bài xong, đang học, khóa; ôn chương; rương ba trạng thái; Hướng dẫn; nút mũi tên cả hai chiều; chuỗi, xu, kim cương; sự kiện; kéo làm mới; cuộn hết lộ trình |
| Bài học | **Đủ 11 dạng câu hỏi**, mỗi dạng: đúng, gần đúng, sai, để trống; nghe, nghe chậm; câu sai quay lại; tim; thoát giữa bài và học tiếp; quay lại bằng cử chỉ |
| Kết quả bài | Mọi trang kết quả, bấm nhanh, bỏ qua, từ mới, chia sẻ; số XP, chuỗi, nhiệm vụ khớp database; về đúng bài kế tiếp |
| Luyện tập | Ôn hôm nay, lỗi sai, nghe, nói, phát âm; mọi bộ lọc; không có câu nào; giới hạn XP ngày |
| Thẻ từ | Tạo, sửa, xóa bộ và thẻ; tìm; lật; vuốt hai chiều; bốn nút chấm; hết thẻ. Nhập và xuất CSV chỉ có ở API, app chưa có nút: kiểm bằng cách gọi API, **không** thêm nút mới |
| Truyện, từ điển, hội thoại, gói tải | Mở, tra từ, lưu thẻ, câu hỏi đọc hiểu, tải, xóa, đọc khi mất mạng |
| Nói theo mẫu | Cho phép micro, từ chối, từ chối vĩnh viễn, dừng, nhập tay |
| Trợ giảng AI | Bật, tắt, gửi, gửi trống, quá hạn mức, máy chủ lỗi |
| Nhiệm vụ, huy hiệu | Tiến độ tăng thật sau khi học, nhận thưởng một lần, nhận lại bị chặn, sang ngày mới |
| Giải đấu | Danh sách, kéo tới tôi, mở hồ sơ, bảng bạn bè, lên hạng, giữ, xuống, tuần mới |
| Bạn bè, bảng tin | Tìm, gửi lời mời, nhận, từ chối, thu hồi, hủy bạn, chặn, bỏ chặn, báo cáo, cảm xúc; mã QR và liên kết mời |
| Quà, chuỗi bạn, nhiệm vụ đôi | Dùng **hai tài khoản**: gửi, nhận, nhắc; bên kia thấy đúng |
| Cửa hàng, tủ đồ | Mua đủ tiền, thiếu tiền, đã có, chạm giới hạn, mất mạng giữa lúc mua; mặc thử, mặc, tháo; avatar đổi ở mọi nơi |
| Sự kiện | Đang diễn ra, sắp mở, đã kết thúc, không có; nhận mốc, đổi vật phẩm |
| Hồ sơ, hồ sơ bạn | Của mình, công khai, riêng tư, bị chặn, không tồn tại |
| Chuỗi ngày, thống kê | Đổi tháng, khiên giữ chuỗi, chia sẻ, người chưa có dữ liệu |
| Cài đặt, thông báo, quyền riêng tư | **Từng công tắc có tác dụng thật** và còn nguyên sau khi mở lại app; tải dữ liệu; xóa tài khoản thử |
| Ngoài app | Chạm thông báo mở đúng trang, widget chuỗi ngày, liên kết mời khi app tắt và khi đang mở |
| Trang quản trị | Chạy `npm run typecheck`, `npm run build` và các test trong `web/admin/e2e`; tạo, sửa, duyệt, xuất bản một bài rồi thấy bài đó trong app |

### 4.5. Mười hai hành trình xuyên suốt
Đi bằng tay như người thật, quay màn hình từng hành trình:
1. Cài mới → chào mừng → bài 1 → tạo tài khoản → tiến độ còn nguyên.
2. Học hết một chương → ôn chương → mở rương → sang chương mới.
3. Đi hết **toàn bộ khóa học đang xuất bản**, không bài nào kẹt.
4. Học → nhiệm vụ xong → nhận rương → xu tăng → mua đồ → mặc → bạn thấy avatar mới.
5. A mời B → kết bạn → tặng quà → B nhận → A và B có chuỗi chung.
6. Học ba ngày liên tiếp, nghỉ một ngày có khiên, nghỉ một ngày không khiên (đổi ngày bằng dữ liệu thử).
7. Hết tuần giải đấu → kết quả → thưởng → hạng mới.
8. Mất mạng giữa bài → học tiếp → có mạng → đồng bộ, không cộng hai lần.
9. Hai thiết bị cùng tài khoản học xen kẽ → số liệu khớp.
10. Phiên đăng nhập hết hạn lúc đang dùng → tự làm mới hoặc mời đăng nhập, không mất bài.
11. Tạo bộ thẻ → ôn → hôm sau thẻ đến hạn xuất hiện đúng.
12. Xuất dữ liệu → xóa tài khoản → đăng nhập lại không được → tạo tài khoản mới cùng máy, không lẫn dữ liệu cũ.

### 4.6. Phá app
Chạy trên các màn quan trọng: bấm một nút 10 lần thật nhanh · bấm hai nút cùng lúc · quay lại khi đang tải · xoay máy, đưa app xuống nền, bị hệ thống tắt rồi mở lại · tắt mạng, máy chủ trả lỗi 401, 403, 404, 409, 429, 500, hoặc trả rỗng · tên rất dài, chữ Việt có dấu, emoji, chỉ có khoảng trắng · số rất lớn · đổi múi giờ, nửa đêm · đổi sáng tối khi đang mở trang · mở lại app sau khi xóa dữ liệu.
Chạy thêm `adb shell monkey` trên bản thử, nhiều lượt với hạt giống ghi lại được.

### 4.7. Hiển thị
Mỗi màn chụp ở: 360×640 và 1080×2400 · sáng và tối · chữ 100% và 130%. Tìm chữ bị cắt, chồng, tràn; nút bị bàn phím hoặc thanh tab che; vùng chạm dưới 48dp; tương phản kém. Bật TalkBack đi hết hành trình 1: mọi nút phải được đọc đúng tên.

---

## 5. SỬA LỖI

| Mức | Nghĩa |
|---|---|
| **Chặn** | Văng app, kẹt, mất dữ liệu, sai tiền hoặc điểm, không đi tiếp được |
| **Nặng** | Chức năng không chạy đúng |
| **Vừa** | Chạy được nhưng gây hiểu nhầm, sai số liệu, thiếu phản hồi |
| **Nhẹ** | Lệch, cắt chữ, chưa đẹp |

1. Ghi `docs/kiem-thu/LOI.md`: mã, mức, các bước tái hiện, nguyên nhân gốc, cách sửa, test bảo vệ, ảnh trước và sau.
2. Sửa **nguyên nhân gốc**, rồi tìm chỗ khác có cùng nguyên nhân và sửa luôn.
3. Mỗi lỗi Chặn hoặc Nặng phải có test tự động, trừ khi không thể, và khi đó ghi lý do.
4. Sau khi sửa: chạy lại đúng ca đó, cả màn hình đó và các luồng đi qua nó.
5. Sửa **mọi** lỗi, kể cả Nhẹ. Lỗi cần đổi luật chơi hoặc cần tài khoản dịch vụ thật thì để lại cho tôi quyết.

---

## 6. ĐIỀU KIỆN KẾT THÚC

Chỉ dừng khi **tất cả** đều đúng:
- [ ] K1–K8 đã xong.
- [ ] Mọi thành phần chạm được trong danh sách đều có kết quả trong ma trận; không dòng nào trống.
- [ ] Mọi giá trị `ExerciseType` và mọi câu hỏi nạp sẵn đều làm được tới cuối.
- [ ] 12 hành trình đạt **hai lượt liên tiếp trên bản build cuối cùng**, lượt sau không có lỗi mới.
- [ ] Không còn lỗi Chặn, Nặng, Vừa. Lỗi Nhẹ còn lại phải có lý do cụ thể.
- [ ] `logcat` không có lỗi chưa bắt trong lượt cuối.
- [ ] Mọi con số xuất hiện ở hai nơi đều khớp nhau và khớp database.
- [ ] Toàn bộ test xanh, không ít hơn 469. App Android, app Windows, API, trang quản trị đều build được, kể cả bản **Release**.
- [ ] Đi lại hành trình 1, 2, 4 trên bản **Release**, vì bản Release có thể hỏng ở chỗ bản Debug chạy tốt.
- [ ] Năm hình tab và các hình mới đẹp ở cả nền sáng và tối, có đủ giấy phép.
- [ ] Không còn mã thử, manifest tạm, địa chỉ máy cục bộ hay tệp rác trong repo.

**Thứ tự:** mốc build và test → K1–K8 → thanh tab và biểu tượng → danh sách và ma trận → kiểm từng màn, sửa ngay → 12 hành trình → phá app → lượt cuối trên bản cuối → báo cáo.

---

## 7. BÁO CÁO

`docs/kiem-thu/BAO_CAO.md`, đọc trong 5 phút:

```
1. KẾT LUẬN: sẵn sàng / chưa sẵn sàng, vì sao (3 dòng)
2. SỐ LIỆU: màn hình, thành phần, ca đã chạy; đạt, lỗi, không thử được
3. LỖI ĐÃ SỬA: theo mức độ, trước và sau
4. CÒN LẠI: từng việc, ảnh hưởng, cách xử lý
5. KHÔNG THỬ ĐƯỢC: từng mục, lý do, cách tôi tự thử
6. BIỂU TƯỢNG: ảnh trước/sau, nguồn, giấy phép
7. QUYẾT ĐỊNH TỰ CHỌN
8. VIỆC CỦA TÔI TRƯỚC KHI PHÁT HÀNH: đúng thứ tự, từng lệnh
   (triển khai máy chủ, migration, biến môi trường, khóa ký app, thử máy thật)
9. CÁCH CHẠY LẠI BỘ KIỂM THỬ: một lệnh
```

Cập nhật `docs/PHAT_HANH.md` và `README.md` cho đúng thực tế để dự án khép lại gọn gàng.

Viết thật. "Chưa thử được" là câu trả lời chấp nhận được. Ghi "đạt" cho thứ chưa bấm thì không.

**Bắt đầu ngay. Không cần xác nhận với tôi.**
