# Phát hành VinaFlash

Một thẻ phiên bản trên GitHub tạo ra mọi tệp cài. Các cửa hàng chỉ nhận lại đúng những tệp đó.

| Tệp trong bản phát hành | Dùng cho |
|---|---|
| `VinaFlash-android-arm64-X.Y.Z.apk` | Hầu hết điện thoại. Trang tải, APKPure, Uptodown, Aptoide |
| `VinaFlash-android-universal-X.Y.Z.apk` | Máy cũ 32 bit, máy ảo |
| `VinaFlash-Setup-x64-X.Y.Z.exe` | Windows, trang tải, Uptodown, winget |
| `VinaFlash-macos-universal-X.Y.Z.dmg` | Máy Mac chip Apple và Intel, macOS 12 trở lên. Trang tải |
| `VinaFlash-ios-unsigned-X.Y.Z.ipa` | iPhone, iPad. Chưa ký, chỉ dành cho người biết tự cài |
| `SHA256SUMS.txt` | Kiểm tra tệp |
| `VinaFlash-store-X.Y.Z.msix` | Microsoft Store. Nằm ở mục Artifacts của lần chạy, không ở trang phát hành, vì chưa ký |

## 0. Sao lưu khóa ký, làm trước mọi việc

Khóa nằm ở `D:\key vinaflash` (`vinaflash.keystore` và `signing.txt`). **Mất khóa là không bao giờ cập nhật được app đã cài.**

1. Chép cả thư mục vào hai nơi khác nhau: một USB cất ở nhà, một kho mật khẩu (Bitwarden, KeePass) có đính kèm tệp.
2. Mở thử bản sao để chắc tệp đọc được:
```powershell
keytool -list -v -keystore "D:\key vinaflash\vinaflash.keystore"
```
   Nhập mật khẩu. Dòng `SHA256:` phải giống với bản sao.
3. Không gửi qua chat, email, không đưa lên GitHub.

## 1. Mỗi lần ra bản mới

1. Sửa `ApplicationDisplayVersion` trong `src/VinaFlash.Mobile/VinaFlash.Mobile.csproj`. Đây là nơi **duy nhất** ghi phiên bản.
2. Đẩy code lên `main`, chờ **VinaFlash CI** và **Deploy API** xanh. Máy chủ phải lên trước app.
3. Gắn thẻ trùng với số ở bước 1:
```powershell
git tag v1.2.0
```
```powershell
git push origin v1.2.0
```
4. Tab **Actions → Release Installers**, khoảng 20 đến 40 phút. Báo đỏ ngay bước đầu nghĩa là thiếu khóa ký hoặc thẻ lệch phiên bản, đọc dòng lỗi.
5. Mở **Releases**, sửa phần mô tả thành vài câu tiếng Việt dễ hiểu.
   Phần macOS hoặc iOS đỏ mà Android, Windows xanh thì bản phát hành vẫn ra, chỉ thiếu tệp đó và trang tải tự ẩn nút. Sửa xong thì ra bản mới, đừng chạy lại thẻ cũ.
6. Mở `https://<web>/download`, tải thử từng tệp. App cũ sẽ báo có bản mới trong vòng một giờ. Chọn hệ máy nào được báo, hẹn giờ hoặc giữ lại một bản lỗi ở trang quản trị → **Phiên bản**.

`versionCode` là số lần chạy của workflow nên luôn tăng. Chỉ phát hành từ workflow này để mọi kênh dùng chung một dãy số.
Workflow **Bản thử mỗi lần đẩy code** dùng khóa tạm: đừng gửi tệp của nó cho người dùng.

## 2. Danh sách kiểm trước khi gửi bất kỳ đâu

- [ ] Đã sao lưu khóa ký
- [ ] Cài đè lên bản cũ trên điện thoại thật, còn đăng nhập, còn bài đã học
- [ ] `/privacy`, `/terms`, `/refund`, `/contact`, `/delete-account` mở được ở cửa sổ ẩn danh và hiện đúng email
- [ ] Nạp tiền: đã thử gói 2.000 đ, hoặc đang tắt
- [ ] Ảnh giới thiệu không lộ email, tên thật
- [ ] Đã tự đọc lại mô tả trong [phat-hanh/cua-hang](phat-hanh/cua-hang/)

## 3. Lịch gợi ý

| Ngày | Việc |
|---|---|
| 1 | Sao lưu khóa, điền biến môi trường, đẩy code, thử máy chủ |
| 2 | Thử gói 2.000 đ, gắn thẻ, kiểm trang tải |
| 3 | Đăng ký Microsoft Store (chờ xác minh giấy tờ), đăng ký tên gói với Google |
| 4 | Gửi Uptodown và APKPure |
| 5 | Có Product identity: điền biến `MSIX_*`, chạy lại workflow, nộp Store |
| 7 | Gửi Aptoide, winget |
| Hằng tuần | Xem phản hồi của người duyệt, tab Issues của Sentry, trang Nạp tiền |

## 4. GitHub Releases và trang tải riêng

Nguồn gốc của mọi bản, đã tự động. Chỉ cần đưa cho mọi người địa chỉ `https://<web>/download`. Trang tự nhận Android, Windows, Mac, iPhone, iPad, có mã QR, mã SHA-256 và cách cài.

## 5. Microsoft Store (Windows)

Cá nhân đăng ký [miễn phí](https://learn.microsoft.com/en-us/windows/apps/publish/partner-center/partner-center-developer-account), Store [tự ký MSIX miễn phí](https://learn.microsoft.com/en-us/windows/msix/package/signing-package-overview).

**Tạo tài khoản**
1. Chỉ vào từ https://storedeveloper.microsoft.com, đăng nhập bằng tài khoản Microsoft cá nhân, chọn **Individual**.
2. Xác minh danh tính: chụp giấy tờ tùy thân và ảnh chân dung theo màn hình.

**Tạo app**
1. Partner Center → **Apps and games → New product → MSIX or PWA app**, đặt tên `VinaFlash`.
2. **Product management → Product identity**: chép ba giá trị vào GitHub Variables `MSIX_IDENTITY_NAME`, `MSIX_PUBLISHER`, `MSIX_PUBLISHER_NAME`.
3. Chạy lại workflow phát hành, tải tệp `store-msix` ở mục **Artifacts**.

**Điền hồ sơ**

| Mục | Điền |
|---|---|
| Pricing | Free, mọi thị trường hoặc chỉ Việt Nam |
| Category | Education → Language |
| Privacy policy URL | `https://<web>/privacy` |
| Website, Support contact | `https://<web>/`, email liên hệ |
| Product declarations | Đánh dấu app có mua hàng trong app bằng **hệ thống thanh toán riêng** |
| Age ratings | Trả lời bảng câu hỏi: có tương tác giữa người dùng, có mua hàng, không bạo lực |
| Packages | Tệp `.msix` |
| Store listing | Chép từ `phat-hanh/cua-hang/mo-ta-vi.md` và `mo-ta-en.md` |
| Notes for certification | Tài khoản thử cho người duyệt, và câu dưới đây |

> VinaFlash is a non-game language learning app. runFullTrust is needed because this is a packaged .NET MAUI desktop app. Microphone is used only for optional speaking exercises. In-app gems are sold by Vietnamese bank transfer (VietQR). The app never asks for card or bank credentials.

[Chính sách 10.8](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies) cho app không phải trò chơi trên PC dùng thanh toán bên thứ ba, với điều kiện: khai trong Partner Center, ghi loại hàng và **khoảng giá** trong mô tả (đã có sẵn: 19.000 đến 99.000 đ), xác nhận người mua lúc mua. Mục 10.8.3 đòi tài khoản **công ty** nếu app *yêu cầu thông tin tài khoản tài chính*. VinaFlash không hỏi thông tin đó, nhưng người duyệt có thể hiểu khác: khi bị hỏi, gửi câu tiếng Anh ở trên, hoặc nộp bản tắt nạp tiền trước.

**Cập nhật:** cùng app → **Update** → thay tệp `.msix`. Bản từ Store không hiện thông báo bản mới trong app, Store tự lo.

## 6. APKPure (Android)

Trang của họ chặn đọc tự động nên các bước dưới đây **chưa kiểm được**, hãy theo màn hình thực tế.

1. Mở https://developer.apkpure.com, đăng ký tài khoản nhà phát triển.
2. Tạo app mới, tải `VinaFlash-android-arm64-X.Y.Z.apk`. Có chỗ cho nhiều tệp thì thêm bản universal.
3. Chép tên, mô tả, ảnh từ `phat-hanh/cua-hang/`. Trang web: `https://<web>/`. Chính sách: `/privacy`.
4. Nếu app đã có sẵn do người khác đăng lại: chọn nhận quyền sở hữu và chứng minh bằng chữ ký hoặc email trên trang web.

**Bị từ chối** thường do thiếu chính sách quyền riêng tư, ảnh không khớp app, hoặc chưa chứng minh được quyền sở hữu.

## 7. Uptodown (Android, Windows)

Trang của họ cũng chặn đọc tự động, các bước **chưa kiểm được**.

1. Mở https://www.uptodown.com, vào mục dành cho nhà phát triển, tạo và xác minh tài khoản.
2. Thêm hai app riêng: Android (tệp arm64) và Windows (tệp `.exe`).
3. Trước khi gửi, tự quét hai tệp tại https://www.virustotal.com. Tệp `.exe` chưa ký hay bị một hai máy quét ít tên báo nhầm: gửi báo cáo nhầm cho hãng đó, kèm liên kết GitHub.

## 8. Aptoide và Samsung Galaxy Store

- **Aptoide:** https://connect.aptoide.com. Đọc điều khoản về mua hàng trong app trước khi gửi; nếu họ bắt dùng cổng thanh toán của họ thì bỏ qua kênh này.
- **Samsung Galaxy Store: bỏ qua.** Từ 30/09/2026, Seller Portal [không nhận đăng ký hay cập nhật app phân phối ở Việt Nam](https://developer.samsung.com/galaxy-store).

## 9. winget (Windows)

Làm sau khi đã có ít nhất một bản trên GitHub Releases.
```powershell
winget install Microsoft.WingetCreate
```
```powershell
wingetcreate new https://github.com/datweb07/VinaFlash/releases/download/v1.2.0/VinaFlash-Setup-x64-1.2.0.exe
```
Công cụ hỏi từng ô: PackageIdentifier `VinaFlash.VinaFlash`, Publisher `VinaFlash`, License `Proprietary` (hoặc giấy phép của repo), ShortDescription lấy câu mô tả ngắn tiếng Anh. Chọn gửi, đăng nhập GitHub, nó tự mở yêu cầu vào `microsoft/winget-pkgs`. [Quy định](https://learn.microsoft.com/en-us/windows/package-manager/package/repository): liên kết tải trực tiếp HTTPS từ nhà phát hành, cài im lặng được. Bản sau dùng `wingetcreate update`.

## 10. Đăng ký tên gói với Google (nên làm sớm)

Google yêu cầu app cài trên máy Android chính hãng phải do nhà phát triển đã xác minh đăng ký, **kể cả app ngoài Google Play**. Đã áp dụng từ 30/09/2026 ở Brazil, Indonesia, Singapore, Thái Lan; mở rộng toàn cầu từ 2027 ([trang chính thức](https://developer.android.com/developer-verification)). Việt Nam chưa bị, nhưng nên giữ tên gói trước.

| | Phân phối giới hạn | Phân phối đầy đủ |
|---|---|---|
| Phí | Không | 25 USD |
| Xác minh giấy tờ | Không | Có |
| Số máy | Tối đa 50 | Không giới hạn |
| Hợp với VinaFlash | Chỉ khi cho bạn bè dùng thử | **Nên chọn** nếu phát hành rộng |

1. Mở Android Developer Console từ trang chính thức ở trên, chọn loại tài khoản, xác minh.
2. **Packages → Add**: `com.vinaflash.mobile`.
3. Dán dấu vân tay SHA-256 của khóa ký (lệnh ở mục 0).
4. Chứng minh quyền sở hữu: Google đưa một đoạn chữ để đặt vào thư mục `assets` của APK, ký bằng đúng khóa đó rồi tải lên. Trong dự án, đặt tệp đó vào `src/VinaFlash.Mobile/Platforms/Android/Assets/`, build, tải lên, xong xóa đi.

## 11. macOS và iOS

- Thử trước khi gắn thẻ: workflow **Thử macOS và iOS** chạy khi đẩy lên nhánh `da-nen-tang`, hoặc bấm chạy tay sau khi tệp đó đã nằm trên `main`. Nó dựng bản Release, mở app trên máy ảo và để lại ảnh ở mục Artifacts. Không phát hành gì, không cần khóa.
- **Trước lần phát hành đầu tiên có bản Mac, iPhone**: phải thấy workflow đó xanh, tự mở từng ảnh, và nhờ người có máy thật thử theo mục 4 của [BAO_CAO.md](da-nen-tang/BAO_CAO.md).
- Đổi phiên bản Xcode hoặc .NET: sửa một chỗ ở `.github/actions/apple-setup/action.yml`. Đọc [QUYET_DINH.md](da-nen-tang/QUYET_DINH.md) trước khi lên Xcode 27.
- Hướng dẫn cho người dùng: [CAI_DAT.md](da-nen-tang/CAI_DAT.md). Có tài khoản Apple Developer: [APP_STORE.md](da-nen-tang/APP_STORE.md).

## 12. Bị từ chối thì làm gì

1. Đọc đúng điều họ trích dẫn, chụp lại.
2. Sửa hồ sơ nếu là mô tả, ảnh, chính sách. Sửa code nếu là lỗi khi chạy, rồi ra phiên bản mới, **không** thay tệp dưới cùng số phiên bản.
3. Trả lời lịch sự bằng tiếng Anh, nói đã sửa gì. Không tạo tài khoản thứ hai để nộp lại.
