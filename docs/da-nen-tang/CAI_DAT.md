# Cài VinaFlash trên máy Mac, iPhone và iPad

Nội dung này cũng có ở trang `/download`, chỉ hiện khi bản phát hành có tệp tương ứng.

## Máy Mac

Cần macOS 12 trở lên, chip Apple hay Intel đều được.

1. Mở tệp `.dmg`, kéo VinaFlash vào **Applications**.

   ![Kéo VinaFlash vào Applications](../../web/admin/public/install/mac-1.png)
2. Mở VinaFlash. Máy chặn vì ứng dụng chưa được Apple xác nhận. Bấm **Xong** (Done), đừng bấm Chuyển vào Thùng rác (Move to Trash).

   ![Bấm Xong](../../web/admin/public/install/mac-2.png)
3. Vào **Cài đặt hệ thống → Quyền riêng tư & Bảo mật** (System Settings → Privacy & Security), kéo xuống **Bảo mật**, bấm **Vẫn mở** (Open Anyway).

   ![Bấm Vẫn mở](../../web/admin/public/install/mac-3.png)
4. Bấm **Vẫn mở** lần nữa, nhập mật khẩu máy hoặc Touch ID.

   ![Xác nhận lần cuối](../../web/admin/public/install/mac-4.png)

Mỗi bản chỉ làm một lần. macOS 14 trở về trước còn cách khác: giữ Control, bấm vào ứng dụng, chọn **Open**. Hình là hình vẽ minh họa. Không cần tắt lớp bảo vệ nào của máy, ai bảo bạn làm vậy là sai.

Kiểm tệp trước khi mở, dãy hiện ra phải trùng với `SHA256SUMS.txt`:

```
shasum -a 256 ~/Downloads/VinaFlash-macos-universal-X.Y.Z.dmg
```

## iPhone, iPad

**Bản thử nghiệm, dành cho người biết tự cài.** Tệp `.ipa` chưa ký, bạn ký bằng Apple ID của mình.

1. Cài một công cụ lên máy tính: [AltStore](https://altstore.io), [SideStore](https://sidestore.io) hoặc [Sideloadly](https://sideloadly.io). Đây không phải phần mềm của VinaFlash. Nên dùng Apple ID phụ.
2. Nối iPhone với máy tính, dùng công cụ đó để cài tệp `VinaFlash-ios-unsigned-X.Y.Z.ipa`.
3. Trên iPhone: **Settings → Privacy & Security → Developer Mode**, bật lên và khởi động lại (iOS 16 trở lên).
4. **Settings → General → VPN & Device Management**, chọn Apple ID của bạn, bấm **Trust**.

Giới hạn với Apple ID miễn phí:

- Hết hạn sau **7 ngày**, phải làm mới bằng công cụ trên trước khi hết hạn.
- Tối đa **3** ứng dụng tự cài cùng lúc trên một máy.
- Không có thông báo đẩy từ máy chủ. Nhắc học hằng ngày vẫn có.
- Đừng xóa app khi muốn cập nhật: cài đè, dùng đúng Apple ID cũ, để giữ dữ liệu.
