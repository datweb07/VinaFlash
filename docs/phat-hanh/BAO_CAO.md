# Báo cáo phát hành VinaFlash 1.2.0

Ngày 25/12/2026. Chưa commit, chưa đẩy, chưa đụng tới máy chủ thật.

## 1. Kết luận

**Sẵn sàng đẩy code và phát hành bản 1.2.0 với nạp tiền đang TẮT.** Nạp tiền chỉ nên bật sau khi bạn tự thử gói 2.000 đ (mục 6, bước 5 và 6), vì chưa có đồng tiền thật nào đi qua hệ thống.

Căn cứ:
- 617 test đạt trên cả SQLite và PostgreSQL (mốc cũ 513).
- Android arm64, Android đủ kiến trúc, Windows EXE, MSIX, API và web đều build bản Release. Hai APK mang đúng chữ ký cũ.
- Bản chính thức đã cài đè lên bản 1.1.0 trên OPPO, còn đăng nhập, còn nguyên dữ liệu, không có lỗi chưa bắt trong logcat.
- Migration chạy hai lần trên bản sao database có dữ liệu cũ, số dòng không đổi.

## 2. Lỗi máy thật

Ảnh sau khi sửa ở [may-that](may-that/). Ảnh trước là các `Screenshot_*.png` bạn chụp; đã xóa khỏi thư mục gốc theo yêu cầu, còn trong lịch sử Git.

| Lỗi | Nguyên nhân gốc | Cách sửa | Ảnh |
|---|---|---|---|
| **L1** Cả chương 1 hiện đã xong | Bài kiểm tra đầu vào tạo ba lượt học giả | Bảng riêng cho bài được bỏ qua, nhãn "Đã bỏ qua", người học tự chọn vào chương 2 hay học từ đầu. Lượt giả cũ được dọn ở máy chủ và trên máy | [sau bài 1](may-that/L1-chi-bai-1-hoan-thanh.png), [hai lựa chọn](may-that/L1-kiem-tra-hai-lua-chon.png) |
| **L2** "bed" hiện thành "be" | Đo chữ hụt một phần điểm ảnh, máy đẩy chữ cuối xuống dòng | Làm tròn lên ở gốc cho mọi nhãn và nút (`TextRoom`) | [đủ chữ](may-that/L2-chu-bed-day-du.png) |
| **L3** Điền từ viết hoa sai, ô nhập rời | Lựa chọn dùng nút tự viết hoa | Dạng bài mới: từ bay lên chỗ gạch chân, chạm để trả về, nội dung không bao giờ bị tự viết hoa | [giữa câu](may-that/L3-dien-tu-giua-cau.png), [đầu câu](may-that/L3-dien-tu-dau-cau.png) |
| **L4** Nội dung | Thiếu bộ kiểm; database cũ không nhận câu đã sửa | Bộ kiểm chạy trong test và khi lưu bài, đã đọc cả 648 câu, chỉ cập nhật câu còn nguyên bản gốc | [danh sách câu](NOI_DUNG_DA_SUA.md) |
| **L5** Tải trang, kéo làm mới | Nền tròn sau con chim; trang trống trong lúc đọc phiên và dựng danh sách | Bỏ nền, nội dung được đẩy xuống. Khung xương riêng từng trang, đặt ngay lúc dựng trang | [kéo làm mới](may-that/L5-keo-lam-moi.png), [khung xương](may-that/L5-khung-xuong-mo-tab.png) |
| **L6** Giải đấu một người, giọng đọc, máy im lặng | Thiếu lời giải thích; thiếu khai báo `TTS_SERVICE` | Thẻ mời bạn, khai báo giọng đọc, dòng nhắc trong Cài đặt | Không lưu ảnh giải đấu vì có tên thật |

**Tìm thêm khi thử trên OPPO, đã sửa:**
- Nút **Mở ngân hàng** luôn báo không mở được, vì Android 11 trở lên đòi khai báo trước việc mở liên kết. Đã thử lại: mở ra trình duyệt, quay về app đơn còn nguyên.
- Trang nhảy xuống khoảng một giây sau khi mở, vì lề hệ thống tới trễ một lượt vẽ.
- Lệnh build trong workflow phát hành làm hỏng bước tải gói với SDK mới. Đã sửa và build thử bằng cách mới.

Ảnh khác: [11 dạng câu hỏi, phần 1](may-that/cau-hoi-1.png), [phần 2](may-that/cau-hoi-2.png), [nền sáng, chữ 130%](may-that/sang-chu-130.png), [mất mạng](may-that/mat-mang.png).

## 3. Điện thoại

- Máy: OPPO CPH2407, Android 14.
- Khác với bạn nói, máy **đã có** VinaFlash 1.1.0 và đang đăng nhập một tài khoản thật. Mình không gỡ mà **cài đè**: phiên, chuỗi 2 ngày, xu, kim cương và lộ trình còn nguyên ([trước và sau](may-that/cai-de-truoc-sau.png)).
- Chữ ký bản mới **khớp** bản cũ, SHA-256 bắt đầu bằng `437484f4`.
- Trên tài khoản thật chỉ xem, không học, mua hay gửi gì. Mọi phép thử khác làm bằng bản Dev riêng nối vào laptop, đã gỡ.
- Khóa phát hành ở `D:\key vinaflash` và trong GitHub Secrets. Không tạo khóa mới. **Chưa thấy bản sao lưu nào khác.**
- Mở app nguội mất 4,7 đến 4,8 giây (bản 1.1.0: 5,1 đến 6,4 giây), lần đầu sau khi cài khoảng 7 đến 8 giây. Máy cấu hình thấp nên vẫn chậm.
- Trong lúc chụp, một thông báo của app khác hiện chồng lên màn hình. Ảnh đó đã xóa ngay, không chạm vào thông báo.

## 4. Thanh toán

**Đã thử, bằng webhook giả lập có chữ ký đúng:**

| Tình huống | Kết quả |
|---|---|
| Đúng tiền, webhook gửi lặp 3 lần; trong test là 20 lần cùng lúc | Cộng một lần |
| Thiếu, tắt app, chuyển nốt, mở lại | [Hiện số còn thiếu, đủ thì cộng](may-that/nap-tien-2-thieu-roi-du.png) |
| Thừa | Cộng đúng gói, phần thừa chờ quản trị viên xem |
| Hết giờ rồi tiền mới tới | [Vẫn cộng](may-that/nap-tien-4-het-gio-van-cong.png) |
| Sai nội dung | Không đoán, nằm ở "Giao dịch chưa khớp" |
| Chữ ký sai, thiếu khóa webhook | Từ chối |
| Mã VietQR | Giải mã ra đúng ngân hàng, số tiền, nội dung |

**Chưa thử:** chuyển tiền thật, SePay thật (kể cả Test mode), quét mã bằng app ngân hàng thật, một app ngân hàng mở ra và tự điền sẵn. Trên OPPO nút Mở ngân hàng mở ra Chrome, mình dừng ở đó.

## 5. Dịch vụ

| Chạy ngay, không cần thêm gì | Chờ bạn điền khóa |
|---|---|
| Học, ôn, đồng bộ, giải đấu, bạn bè, trang web, trang tải bản mới, kiểm tra phiên bản | SePay (nạp tiền), Cloudinary hoặc R2 (ảnh), Turnstile, Sentry, Cloudflare Analytics, Gemini, Microsoft Store |

Bỏ trống thì chỉ phần đó tắt; đã chạy API với mọi biến tùy chọn để trống. Trang quản trị → **Tình trạng hoạt động** cho biết cái nào đang tắt. Turnstile đã thử bằng khóa mẫu công khai của Cloudflare. Các dịch vụ còn lại chưa thử với khóa thật.

## 6. Việc của bạn, đúng thứ tự

1. **Sao lưu khóa ký** vào hai nơi khác nhau. [Cách làm](../HUONG_DAN_PHAT_HANH.md).
2. **Điền biến.** [Từng biến lấy ở đâu](../BIEN_MOI_TRUONG.md). Tối thiểu:
   - Render: `Jobs__Secret`, `Web__PublicUrl`, giữ `Payment__Enabled` là `false`
   - Vercel: `VINAFLASH_API_URL`, `CONTACT_EMAIL`
   - GitHub: `JOBS_SECRET` (trùng Render), `PRODUCTION_DB_CONNECTION`, `RENDER_DEPLOY_HOOK_URL`
3. **Xem lại thay đổi, commit và đẩy lên `main`.**
4. **Chờ CI và migration.** Tab Actions: **VinaFlash CI** xanh, rồi **Deploy API** xanh. Bước này cập nhật database trước, triển khai sau.
5. **Thử gói 2.000 đ.** Làm [mục 1 đến 5 của hướng dẫn nạp tiền](../HUONG_DAN_THANH_TOAN.md): giả lập trên SePay trước, tiền thật sau. Ẩn ba gói thường trong lúc thử. App trên OPPO đã là bản 1.2.0 nên thử được ngay.
6. **Bật thanh toán** cho mọi người khi bước 5 đạt.
7. **Gắn thẻ phiên bản:**
```powershell
git tag v1.2.0
```
```powershell
git push origin v1.2.0
```
8. **Nộp cửa hàng** theo lịch trong hướng dẫn: Microsoft Store, Uptodown, APKPure, Aptoide, winget. Ảnh và mô tả ở [cua-hang](cua-hang/).

Chưa muốn bán ngay thì bỏ qua bước 5 và 6, app vẫn phát hành được.

## 7. Chưa đạt, chưa kiểm chứng

- **Chưa nghe bằng tai.** Android báo có luồng tiếng nói đang phát; tiếng có rõ, đúng giọng hay không cần bạn nghe.
- **Bài nói** chỉ thử nút bỏ qua, chưa cấp quyền micro để nói thật.
- **App 1.1.0 chạy với máy chủ mới** chưa chạy thử thật. Chiều ngược lại, app mới với máy chủ cũ, đã thử: mục nạp tiền tự ẩn.
- **Chỉ thử một điện thoại.** Bản đủ kiến trúc mới kiểm chữ ký và các loại chip bên trong, chưa cài lên máy 32 bit.
- **Windows** mới build, chưa mở lên bấm thử. Trình cài đặt `Setup.exe` chưa tạo thử vì laptop không có Inno Setup. MSIX chưa cài thử vì chưa có chữ ký của Store.
- **Workflow GitHub** mới kiểm cú pháp và chạy tay các lệnh chính, chưa chạy trên GitHub.
- **Giảm chuyển động** mới xem ở vài trang. Dòng nhắc khi máy im lặng chưa thấy trên máy vì không đổi cài đặt máy của bạn.
- Kéo thả từ trong bài điền từ và TalkBack chưa thử trên máy.
- Mở tab lần đầu trên OPPO còn một khoảnh khắc trống ngắn trước khi khung xương hiện.
- Số giờ miễn phí 750 giờ của Render ghi trong tài liệu chưa kiểm lại được.
- Quy trình của APKPure và Uptodown chưa kiểm được vì trang của họ chặn đọc tự động.
- Ảnh app khác đã xóa khỏi repo nhưng **vẫn còn trong lịch sử Git**. Repo công khai thì nên cân nhắc viết lại lịch sử.
- Repo chưa có tệp `LICENSE`.

Quét bí mật: không thấy trong repo, lịch sử Git, ảnh hay tài liệu. `service-account.json` và `vinaflash.keystore` ở thư mục gốc đã được Git bỏ qua.

## 8. Quyết định tự chọn

Bảng đầy đủ ở [QUYET_DINH.md](QUYET_DINH.md). Ba điều nên xem lại:
- Gói nạp: 100, 280 và 600 kim cương cho 19.000, 49.000 và 99.000 đ.
- Hoàn tiền trong 7 ngày khi chưa dùng số kim cương vừa nạp.
- Tiền tới sau khi đơn hết giờ hoặc bị hủy vẫn được cộng.
