# Lên App Store và ký thật cho Mac

Chỉ làm khi đã có **tài khoản Apple Developer (99 USD mỗi năm)**. Chưa có thì bỏ qua, mọi thứ khác vẫn chạy. Mã và workflow đã viết sẵn nhưng **chưa chạy lần nào** vì chưa có khóa.

## Được thêm gì

| | Không trả phí | Có 99 USD |
|---|---|---|
| Mac | Phải bấm Open Anyway ở lần mở đầu | Mở được ngay |
| iPhone, iPad | Tự ký, hết hạn sau 7 ngày | TestFlight, App Store, cập nhật tự động |
| Thông báo đẩy trên iOS | Không | Làm được, cần viết thêm |

## Bước 1: tạo khóa

Cần một máy Mac, hoặc OpenSSL để tạo yêu cầu cấp chứng thư. Tất cả làm ở [developer.apple.com/account](https://developer.apple.com/account) và [App Store Connect](https://appstoreconnect.apple.com).

1. **Certificates**: tạo `Developer ID Application` (cho Mac) và `Apple Distribution` (cho iOS). Xuất mỗi cái ra một tệp `.p12` có mật khẩu.
2. **Identifiers**: đăng ký `com.vinaflash.mobile`.
3. **Profiles**: tạo hồ sơ loại **App Store Connect** cho mã trên, tải tệp `.mobileprovision`.
4. App Store Connect → **Users and Access → Integrations → App Store Connect API**: tạo khóa quyền **App Manager**. Tệp `.p8` chỉ tải được một lần. Ghi lại Key ID và Issuer ID.
5. Sao lưu cả bốn tệp cùng chỗ với khóa Android.

## Bước 2: điền vào GitHub

**Settings → Secrets and variables → Actions → Secrets.** Tên và ý nghĩa ở [BIEN_MOI_TRUONG.md](../BIEN_MOI_TRUONG.md), mục 6. Đổi tệp thành chữ:

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("D:\key vinaflash\ten-tep.p12")) | Set-Clipboard
```

Có chứng thư Mac thì bản `.dmg` tự được ký thật. Có thêm khóa `.p8` thì tự gửi Apple xác nhận. Có đủ khóa iOS thì tự gửi lên TestFlight.

## Bước 3: tạo app trong App Store Connect

1. **My Apps → +**, chọn mã `com.vinaflash.mobile`, ngôn ngữ chính tiếng Việt, nhóm Education.
2. **App Privacy**: khai theo trang `/privacy`. Dữ liệu có gắn với người dùng: email, tên, tiến độ học. Không theo dõi, không quảng cáo.
3. **Age Rating**: có tính năng xã hội và AI, trả lời đúng thực tế.
4. Ảnh chụp: iPhone 6,9 inch và iPad 13 inch. Lấy từ `platform-check.yml`, chọn máy iPhone 17 Pro Max và iPad Pro 13 inch.
5. **App Review Information**: tạo một tài khoản thử cho người duyệt.

## Bước 4: nộp

Gắn thẻ phát hành như thường lệ, chờ bản hiện ở TestFlight, tự cài lên iPhone thật để thử, rồi mới bấm **Submit for Review**.

## Dễ bị từ chối ở đâu

- **Nạp tiền ngoài Apple.** Bản này đã ẩn nạp kim cương và mua gói. Đừng nhắc tới trang nạp tiền trong mô tả hay ảnh. Người đã mua gói ở nơi khác vẫn dùng được gói đó, nhưng [mục 3.1.3(b)](https://developer.apple.com/app-store/review/guidelines/#in-app-purchase) đòi gói ấy cũng phải bán qua Apple. Người duyệt có thể hỏi. Muốn chắc thì làm mua hàng qua Apple, đó là một đợt việc riêng.
- **Đăng nhập, xóa tài khoản**: đã có trong app, chỉ cho người duyệt đường tới **Cài đặt → Quyền riêng tư**.
- **Nội dung người dùng**: đã có báo cáo và chặn, nói rõ trong ghi chú cho người duyệt.

## Mac App Store

Chưa làm. Cần bật App Sandbox và khai quyền mạng trong `Platforms/MacCatalyst/Entitlements.plist`, chứng thư riêng, và thử lại nơi lưu dữ liệu.
