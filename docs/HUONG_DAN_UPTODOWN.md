# Đưa VinaFlash lên Uptodown

Mất khoảng 30 phút, cộng thời gian chờ duyệt. Miễn phí toàn bộ. Chỗ có ⚠ là chỗ hay sai.

Các bước dưới lấy từ trang trợ giúp của Uptodown, đọc ngày 30/12/2026. Tên ô và nút ở mục 4 đã đối chiếu với trang quản lý thật khi điền bản 1.9.0, cùng ngày.

## Vì sao chọn Uptodown

| Nơi | Phí | Vì sao chọn hay bỏ |
|---|---|---|
| **Uptodown** | Đăng ký và đăng app [miễn phí](https://en.uptodown.com/developers-zone), không chia doanh thu | **Chọn.** Cho giữ cách thu tiền riêng, nên VietQR dùng được. Mọi tệp được quét bằng VirusTotal và có người duyệt. Hơn 100 triệu người dùng mỗi tháng, theo họ công bố |
| APKPure | Chưa kiểm được, trang của họ chặn đọc tự động | Để dành làm nơi thứ hai. Năm 2021, app của chính APKPure từng [bị cài mã độc](https://www.kaspersky.com/blog/infected-apkpure/), sau đó đã sửa |
| Aptoide | [69 USD mỗi năm](https://docs.connect.aptoide.com/docs/subscription) cho app Android tự gửi | Bỏ, mất phí |
| Samsung Galaxy Store | Không thấy ghi phí | Bỏ. Từ 30/09/2026 [không nhận app phát ở Việt Nam](https://developer.samsung.com/galaxy-store) |

⚠ **Uptodown duyệt khá gắt.** Tháng 9/2026 họ [từ chối khoảng 68% app mới](https://blog.uptodown.com/uptodown-publicacion-apps-ia/), chủ yếu vì chất lượng thấp. Bị từ chối vì chất lượng thì sửa ảnh hay mô tả rồi gửi lại cũng không được xét lại. Vì vậy hãy chuẩn bị đủ ngay lần đầu.

## 1. Lấy tệp APK

Có hai kiểu APK 1.9.0, khác nhau một quyền:

| Kiểu | Ở đâu | Dùng cho |
|---|---|---|
| Bản web | `dist/android/` | Trang tải của bạn. App tự tải và cài bản mới, nên có quyền cài app khác |
| **Bản cửa hàng** | `dist/uptodown/` | **Uptodown.** Không có quyền đó, nên ít bị nghi ngờ khi quét và duyệt |

⚠ Hai tệp universal **trùng tên**, chỉ khác thư mục. Đừng chép lẫn.

⚠ Bản 1.9.0 trong `dist/` dựng từ mã nguồn mới hơn bản 1.9.0 trên GitHub: có đăng nhập Google, và không gửi báo cáo lỗi về Sentry. Hai bản cùng số 1.9.0 (12), nên máy đã cài bản GitHub sẽ không được báo có bản mới. Lần sau phát hành thì tăng số phiên bản, rồi lấy **store-android** ở mục Artifacts của lần chạy GitHub Actions.

Chọn bản **universal** chứ không phải arm64, vì Uptodown loại app chỉ chạy được trên ít máy.

## 2. Tự quét trước

Mở https://www.virustotal.com, tải tệp APK lên. Uptodown cũng dùng VirusTotal. Không hãng nào báo, hoặc một hai hãng ít tên báo nhầm là bình thường. Nhiều hãng cùng báo thì dừng lại, đừng gửi.

⚠ Tệp gửi lên VirusTotal thì người khác xem được. APK này vốn đã công khai nên không sao. Đừng bao giờ tải khóa ký hay tệp `.env` lên đó.

## 3. Tạo tài khoản

1. Mở https://www.uptodown.dev/sign-up
2. **Organization name**: `VinaFlash`.
3. **Email**: dùng đúng email liên hệ đang ghi trên web của bạn. Họ dựa vào email này để biết bạn là chủ app.
4. Đặt mật khẩu, bấm **Register as developer**, rồi bấm liên kết trong email xác nhận.
5. Mở mục **Organization**, điền biểu tượng, email hỗ trợ, địa chỉ web, quốc gia. ⚠ Phần này **hiện công khai**, đừng ghi email riêng.

## 4. Tạo app

Vào **Apps** → **Add new app**. Chọn **Android**, chọn tệp APK ở mục 1, bấm **Add File**.

### Thông tin chung

| Ô | Điền |
|---|---|
| Icon | `dist/uptodown/bieu-tuong-512.png` |
| Name | `VinaFlash: Học tiếng Anh` |
| Category | `Education`. ⚠ Phải bấm chuột vào dòng trong danh sách, gõ rồi Enter thì không nhận |
| Package name | Tự hiện `com.vinaflash.mobile`. Khác thì dừng lại, bạn chọn nhầm tệp |
| Official website | Địa chỉ web của bạn |
| Age rating | `12+`. App có kết bạn, mua hàng và trò chuyện với AI |
| Country Restriction | Không chọn gì, tức là mọi nước |
| Nationality | Vietnam |
| Developer's name | `VinaFlash` |
| Contact email | Email hỗ trợ đang ghi trên web |
| Privacy policy URL | Địa chỉ web của bạn, thêm `/privacy` |

### Ảnh

- **Screenshots**: tám ảnh trong `dist/uptodown/anh/`, theo số thứ tự. Chọn ngôn ngữ **English** khi tải lên, vì ảnh ở mục này hiện cho mọi ngôn ngữ. Cần ít nhất ba ảnh. Ảnh tải sau bị xếp lên trước, kéo thả để sắp lại.
- **Featured image**: `dist/uptodown/anh-bia-1024x500.png`.
- **Video**: chỉ nhận video YouTube, bỏ qua được. Muốn có thì đăng `dist/video/vinaflash-doc.mp4` lên YouTube rồi dán **mã video**, không dán cả liên kết.

⚠ Đừng dùng tám ảnh cũ trong `docs/phat-hanh/cua-hang/`: chúng chụp từ bản 1.2.0 nên không còn giống app.

### Mô tả

| Ngôn ngữ | Short description, tối đa 70 ký tự | Mô tả đầy đủ |
|---|---|---|
| Vietnamese | `Bài học ngắn, luyện nghe nói và ôn từ vựng cho người Việt` | Chép từ `dist/uptodown/uptodown-vi.txt` |
| English | `Short English lessons and flashcards for Vietnamese speakers` | Chép từ `dist/uptodown/uptodown-en.txt` |

Bấm **Save** sau mỗi ngôn ngữ. Dòng nằm giữa `[h2]` và `[/h2]` là tiêu đề, cứ chép nguyên.

### Phiên bản

| Ô | Điền |
|---|---|
| Development stage | Final Release |
| Min SDK | 21, tức là Android 5.0 |
| File languages | Bấm **Unselect all**, rồi chỉ chọn Vietnamese. ⚠ Họ tự chọn sẵn gần 50 thứ tiếng, vì đọc nhầm từ thư viện Android đi kèm |
| New features | Chép `co-gi-moi-en.txt` và `co-gi-moi-vi.txt` trong `dist/uptodown/`. Đổi ngôn ngữ thì chữ cũ vẫn nằm trong ô, xóa đi rồi dán |
| **Disable uploads by Uptodown editors** | **Bật.** Nếu không, người của họ có thể tự lấy bản web trên GitHub thay vào |

### Giấy phép và thu tiền

Bấm **Manage App Licensing** ở mục Information:

| Ô | Điền |
|---|---|
| Distribution Model | Freemium |
| IAP | **Bật**, vì app bán kim cương |
| Subscription | Tắt, không có gói tự gia hạn |
| Ads | Tắt |
| License Type | Proprietary |
| License text URL | Địa chỉ web của bạn, thêm `/terms` |

⚠ Khai đúng mục IAP. Giấu việc bán hàng trong app là lý do để bị gỡ.

## 5. Gửi và chờ

Bấm **Submit for review**, rồi **Confirm**. Uptodown nói việc duyệt có thể mất vài ngày. Bản 1.9.0 đã gửi ngày 30/12/2026.

| Trạng thái | Nghĩa |
|---|---|
| Draft | Chưa gửi, còn sửa được |
| Pending revision | Đang chờ duyệt |
| Waiting for Publication | Đã đạt, vài phút nữa hiện |
| Published | Đã lên |
| Rejected | Bị từ chối, xem lý do ở mục **Alerts** |

Lên rồi thì tự tải về từ Uptodown, cài thử và đăng nhập một lần. Cài đè lên bản từ web được vì cùng chữ ký.

**Bị từ chối:** lý do cụ thể như ảnh, biểu tượng hay thiếu thông tin thì sửa rồi gửi lại. Lý do "minimum quality standards" thì đợi có bản mới nhiều thay đổi hơn hãy gửi. Đừng lập tài khoản thứ hai để lách, vì điều khoản cho họ quyền khóa tài khoản lạm dụng.

## 6. Mỗi lần ra bản mới

1. Phát hành trên GitHub như [thường lệ](HUONG_DAN_PHAT_HANH.md), rồi tải **store-android** của lần chạy đó.
2. Uptodown → **Apps** → **Edit** → **Files** → **+ Add new version**.

Bản cập nhật thường lên trong 24 giờ. Người tải từ Uptodown không tự nhận bản mới trong app như người tải từ web, nên đừng quên bước này.

## Điều nên biết cho năm 2027

Từ 2027, Google sẽ yêu cầu mọi app Android, **kể cả app tải ngoài Google Play**, phải do nhà phát triển đã xác minh đăng ký. Đăng ký đầy đủ mất [25 USD một lần](https://developer.android.com/developer-verification), loại miễn phí chỉ cho tối đa 50 máy. Google chưa công bố ngày cho Việt Nam. Đây là phí của Google, áp dụng cho cả bản trên web của bạn, không phải phí của Uptodown. Xem mục 10 của [hướng dẫn phát hành](HUONG_DAN_PHAT_HANH.md).
