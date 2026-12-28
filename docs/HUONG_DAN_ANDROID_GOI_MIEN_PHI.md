# Đăng ký gói miễn phí trên Android Developer Console

Đối chiếu với tài liệu của Google ngày 28/12/2026. Các màn hình sau khi đăng nhập **chưa được xem trực tiếp**, nên tên nút có thể khác đôi chút. Tên tiếng Anh in đậm là chữ lấy từ trang trợ giúp của Google.

## 1. Đọc trước khi làm

**Gói miễn phí nhiều khả năng không nhận `com.vinaflash.mobile`.** Google ghi rõ gói này chỉ đăng ký được [tên gói chưa từng xuất hiện trên Android](https://support.google.com/android-developer-console/answer/17131204?hl=en). VinaFlash đã phát hành APK và đã cài trên máy thật, nên có thể bị báo lỗi. Chỉ khi thử ở bước 5 mới biết chắc.

**Nếu được nhận thì cũng có cái giá.** Khi Google áp dụng kiểm tra ở Việt Nam, chỉ những máy bạn đã cấp quyền (tối đa 50) mới cài hoặc cập nhật được app. Người lạ tải APK từ trang `/download` sẽ không cài được theo cách thường.

**Hiện chưa có gì gấp:**

- Đợt 30/09/2026 chỉ áp dụng ở Brazil, Indonesia, Singapore, Thái Lan, và chỉ với app cài từ 7 kho: Google Play, Honor, OPPO, Samsung, Transsion, vivo, Xiaomi. App tải thẳng từ web [chưa bị ảnh hưởng](https://developer.android.com/developer-verification/guides/faq), kể cả ở bốn nước đó.
- Google sẽ mở rộng toàn cầu trong năm 2027, chưa công bố ngày cho Việt Nam.
- Khó bị người khác lấy mất tên gói. Khi một tên đã có người cài, Google [ưu tiên khóa ký chiếm trên 50% lượt cài](https://support.google.com/android-developer-console/answer/16640821?hl=en). Điều cần giữ là khóa ký.

| Bạn muốn | Nên chọn |
|---|---|
| Chỉ bạn bè, người thân dùng, tối đa 50 máy | Gói miễn phí, nếu bước 5 không báo lỗi |
| Ai cũng tải được APK từ web, APKPure, Uptodown | Gói đầy đủ 25 USD, đóng một lần |
| Sẽ đưa lên CH Play | Play Console, quản lý được cả app phát hành ngoài Play |
| Chưa chắc | Chưa đăng ký gì, theo dõi lịch 2027 |

Google mô tả gói miễn phí dành cho người học và người làm vì sở thích, [không có mục đích thương mại](https://developer.android.com/developer-verification/guides/limited-distribution). VinaFlash có bán kim cương, nên về lâu dài gói đầy đủ hợp hơn.

## 2. Chuẩn bị

- [ ] **Tài khoản Google** bạn định dùng lâu dài. Hồ sơ thanh toán sẽ gắn cố định với tài khoản này.
- [ ] **Xác minh 2 bước** đã bật: https://myaccount.google.com/signinoptions/two-step-verification
- [ ] **Hồ sơ thanh toán Google** loại cá nhân, quốc gia Việt Nam: https://payments.google.com. Nếu chưa có thì tạo trong lúc đăng ký.
- [ ] **Email liên hệ** đang dùng được, để nhận mã xác nhận.
- [ ] **Số điện thoại** để sẵn. Trang của gói miễn phí không liệt kê mục này, nhưng trang thông tin chung cho tài khoản cá nhân thì có.
- [ ] **Khóa ký** `D:\key vinaflash` đã sao lưu ở hai nơi.

Gói miễn phí không cần CCCD và không mất phí. Nếu bị đòi 25 USD hoặc giấy tờ tùy thân thì có thể bạn đã chọn nhầm **Full distribution**, hãy dừng lại và kiểm tra.

## 3. Tạo tài khoản

1. Mở https://android.google.com/developerconsole/developers và đăng nhập. Đây là địa chỉ từ [hướng dẫn của Google](https://developer.android.com/developer-verification/guides/android-developer-console).
2. Điền theo bảng. Thứ tự các ô trên màn hình có thể khác.

| Mục | Chọn hoặc điền |
|---|---|
| Gói phân phối | **Limited distribution** |
| Loại tài khoản | **Personal**. Gói miễn phí chỉ có loại này |
| **Developer name** | `VinaFlash`, hoặc tên bạn bè nhận ra. Người được mời sẽ thấy tên này |
| **Google payments profile** | Hồ sơ cá nhân ở mục 2 |
| **Legal name**, **Legal address** | Tên và địa chỉ thật, lấy từ hồ sơ thanh toán |
| **Preferred locale** | Tiếng Việt, hoặc tiếng Anh nếu không có |
| **Contact email address** | Email liên hệ. Google không hiện công khai |
| **Contact phone number** (nếu có) | Dạng quốc tế: `+84`, rồi số điện thoại bỏ số 0 đầu |

3. Nhập mã 6 số gửi về email, và về điện thoại nếu có.
4. Tự đọc rồi chấp nhận **Terms of Service**. Xem kỹ phần nói về mục đích thương mại, vì app có bán kim cương.
5. Hoàn tất. Nếu trang chủ còn báo việc xác minh chưa xong thì làm nốt, vì chưa xong thì chưa đăng ký tên gói được.

**Kiểm lại trước khi bấm tạo:** gói phân phối, loại tài khoản và quốc gia đều không đổi được trên tài khoản đã tạo.

## 4. Lấy mã SHA-256 của khóa ký

Mở PowerShell và chạy:

```powershell
keytool -list -v -keystore "D:\key vinaflash\vinaflash.keystore"
```

Nhập mật khẩu khóa. Lúc gõ màn hình không hiện gì là bình thường. Chép chuỗi sau chữ `SHA256:`, gồm 32 cặp ký tự cách nhau bằng dấu hai chấm.

Mã SHA-256 không phải bí mật. **Mật khẩu và tệp `.keystore` thì không gửi cho ai**, kể cả Google.

## 5. Đăng ký tên gói

Đọc lại mục 1 trước khi làm. Tài liệu không nói cách gỡ một tên gói đã đăng ký.

1. Mở trang **Package names** → **Register package name**.
2. Tên gói: `com.vinaflash.mobile`. Gõ đúng từng chữ, không dùng bản thử `com.vinaflash.mobile.dev`.
3. Tên gợi nhớ: `VinaFlash Android`. Chọn **Next**.
4. Chọn **Add key**, dán mã SHA-256 ở mục 4, rồi chọn **Add key** lần nữa.
5. Chờ trạng thái chuyển từ **In review** sang **Registered**. Google gửi email khi xong.

### Nếu báo tên gói đã tồn tại

Đây là giới hạn của gói miễn phí, không phải bạn làm sai.

- **Đừng đổi tên gói của VinaFlash để lách.** Android sẽ coi đó là một app khác: người đang dùng không cập nhật được, bài học chưa đồng bộ nằm lại ở app cũ, thông báo đẩy phải cấu hình lại.
- Để nguyên tài khoản miễn phí, không mất gì. Khi cần phát hành rộng thì làm mục 7.

## 6. Cấp quyền cho từng máy

Chỉ làm khi tên gói đã **Registered**.

1. Mở trang **Devices**, thêm máy mới, đặt tên dễ nhớ như `Điện thoại của Lan`. Tên này chỉ mình bạn thấy.
2. Máy ở cạnh bạn thì dùng máy đó quét mã QR. Máy ở xa thì gửi đường dẫn cho chủ máy.
3. Chủ máy xác nhận có quen và tin bạn, sau đó máy hiện một mã.
4. Nhập mã đó vào trang **Devices**, chọn **Add device**.
5. Cài APK trên máy đó như bình thường.

Đường dẫn mời hết hạn sau 7 ngày. Đủ 50 máy thì phải gỡ một máy mới thêm được máy khác. Máy bị gỡ sẽ không cài hay cập nhật app được nữa, trừ khi được cấp quyền lại.

## 7. Khi cần hơn 50 máy

Hai trang của Google đang nói khác nhau về việc nâng cấp:

- [Hỏi đáp](https://developer.android.com/developer-verification/guides/faq): sẽ hỗ trợ chuyển từ gói miễn phí lên gói đầy đủ, không có chiều ngược lại.
- [Trang chọn gói](https://support.google.com/android-developer-console/answer/16640817?hl=en): không đổi gói được, phải tạo tài khoản mới rồi chuyển tên gói sang.

Vì vậy, đừng tính là sẽ có nút nâng cấp. Trước khi trả tiền, hãy hỏi hỗ trợ trong console.

Gói đầy đủ cần 25 USD (thẻ Visa, Mastercard hoặc Amex, không nhận thẻ trả trước), giấy tờ tùy thân và giấy tờ chứng minh địa chỉ. Với tên gói đã có người cài, Google còn đưa một đoạn mã để đặt vào tệp `adi-registration.properties` trong thư mục assets của APK, ký bằng khóa thật rồi tải lên. Trong dự án, chỗ đặt là `src/VinaFlash.Mobile/Platforms/Android/Assets/`.

**Thời điểm nên làm:** khi Google công bố ngày áp dụng ở Việt Nam, hoặc trước khi gửi app lên kho nào bắt buộc xác minh. Nên chừa vài tuần cho việc duyệt giấy tờ.

## 8. Nguồn

- [Gói phân phối giới hạn](https://support.google.com/android-developer-console/answer/17131204?hl=en)
- [Bắt đầu với Android Developer Console](https://support.google.com/android-developer-console/answer/16604405?hl=en)
- [Thông tin cần điền](https://support.google.com/android-developer-console/answer/16640818?hl=en)
- [Đăng ký tên gói](https://support.google.com/android-developer-console/answer/16640821?hl=en)
- [Lấy mã SHA-256](https://support.google.com/android-developer-console/answer/16641489?hl=en)
- [Lịch áp dụng](https://developer.android.com/developer-verification)
