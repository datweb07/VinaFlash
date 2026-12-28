**Nộp Store được.** Gói 1.6.0 không văng trong 300 lần mở, học được với máy chủ đang chạy, và bộ kiểm của Microsoft không báo hỏng mục bắt buộc nào. Còn một điều chưa rõ: lô chạy dài hai giờ dừng ở phút 26 vì app đóng (mục Số liệu).

# Báo cáo VinaFlash 1.6.0 trên Windows

## Gói nộp

- Tệp: `dist\store\VinaFlash-store-1.6.0.msix` trong thư mục dự án (không vào git)
- 132.361.255 byte (126 MB), phiên bản 1.6.0.0, x64, Windows 10 bản 1809 trở lên. Chưa ký, Store tự ký.
- SHA-256: `0C94DEC9470B92FEB43188E0ACED1C19B664447E26422C866A3795F797EC9AB2`
- Dựng từ commit `f2f359c` cộng phần sửa chưa commit. Danh sách tệp ở [TIEN_DO.md](TIEN_DO.md).
- `SENTRY_DSN` để trống như gói 1.4.1, nên bản này không gửi báo cáo lỗi về Sentry. Muốn có thì phải dựng lại với giá trị đó.

## Lỗi văng khi mở

- **Người dùng gặp thật:** bấm mở hai lần gần nhau. Hai bản cùng giành một tệp cài đặt, một bản tắt. Bản 1.5.0 văng 3 trong 5 lượt. Nay chỉ một bản chạy, lần bấm sau đưa bản đó lên trước; 0 trong 5 lượt.
- **Mã `0xC00000FD` ở báo cáo cũ:** do đoạn mã phòng thử ghi log vào tệp đang bị khóa. Bản Store không có đoạn mã này. Đã sửa cả ở đó.
- **Lỗi trong một số nút làm app tắt:** đã chặn ở gốc và có test canh.
- **Mở thử bản cuối:** nội dung gói Store 200 lần, bản chạy thẳng 100 lần, 0 văng. Gói mở giữa chừng 1,45 giây, chậm nhất 5,04; bản chạy thẳng 1,6 và 1,85.

Tôi chưa có dấu vết văng từ máy người dùng, nên không khẳng định được mọi ca họ gặp đều là lỗi bấm mở hai lần.

## Lỗi đã sửa

38 mục, chi tiết và cách thử lại ở [LOI.md](LOI.md). Các lỗi đáng kể:

| Mức | Lỗi |
|---|---|
| Chặn | Mở hai lần thì tự tắt |
| Nặng | Lỗi trong vài nút làm app tắt; nút X trong bài không bấm được bằng chuột; ảnh đại diện bị cắt; đổi tab nhanh thì cửa sổ trống; tài khoản sau thấy bài và thẻ của người trước; tệp dữ liệu hỏng thì không tự hồi phục; ôn thẻ, luyện ngắn và trang Học không dùng được bằng bàn phím |
| Vừa | Cửa sổ co mất nút; nội dung kéo dài hết màn hình; bảng "Có gì mới" chưa từng hiện trên Windows; trang Từ điển trống; con trỏ không nằm trong ô gõ; nút micro chết; biểu tượng có nền trắng |
| Nhẹ | Tên cửa sổ Bắt chữ lỗi dấu, chữ sai ngữ cảnh, đóng app chậm khi mất mạng |

## Lỗi còn lại, đều nhẹ

| Người dùng gặp khi | Chuyện gì xảy ra |
|---|---|
| Bấm Esc ở trang thường | Không lui về, phải bấm mũi tên |
| Dùng trình đọc màn hình lúc bảng trượt đang mở | Vẫn đọc cả nội dung phía sau |
| Dùng trình đọc màn hình ở trang sửa thẻ | Tên ô đọc bằng chữ gợi ý |
| Xóa tài khoản | Dữ liệu cũ còn trên máy đó, trên máy chủ thì đã xóa |
| Tìm bạn bằng tên hiển thị | Không ra, chỉ tìm được bằng tên người dùng hoặc mã |

Hai điều chỉ thấy một lần, không gặp lại được: thanh tab kẹt (đã thêm đường thoát, thử lại 11 lần) và một câu nghe gõ đúng bị chấm sai (24 câu sau đều đúng).

## Số liệu

- **Ma trận:** 123 ca: 84 đạt, 29 đã sửa, 10 chưa thử hoặc chưa xong. Danh sách ở [MA_TRAN.csv](MA_TRAN.csv).
- **Chưa thử:** hộp cập nhật của Store (cần bản cài từ Store), bản EXE, gia sư AI (máy không có khóa), máy ngủ rồi thức, máy không có giọng tiếng Anh, qua nửa đêm khi app đang mở (test với đồng hồ giả đạt), máy sạch (Windows Home không có Sandbox), kênh hỗ trợ mở ra ngoài app.
- **Test:** trước 918 đạt, sau 926 đạt, 0 lỗi. Android biên dịch được, 0 lỗi, không dựng APK.
- **Chạy dài:** chưa đạt mốc hai giờ. App đi được 143 vòng qua 9 trang trong 26 phút rồi đóng lúc 1:56, sát lúc bạn nhắn dừng.
  - Windows không ghi lỗi văng nào cho lần đó, trong khi các lần văng cố ý trước đó đều có ghi. Có thể cửa sổ đã bị đóng, nhưng tôi không chứng minh được.
  - Bộ nhớ riêng tăng từ 228 lên 339 MB trong 25 phút, năm phút cuối vẫn tăng 20 MB. Chưa biết có dừng lại không.
  - CPU đo 5 đến 25 giây sau cú bấm cuối là khoảng 30% một nhân, thu nhỏ thì từ 0,2 đến 1,3%. Hoạt họa được viết để nghỉ sau 20 giây, tôi chưa kịp đo lúc đã nghỉ.
- **Bộ kiểm của Microsoft** (29/12, 2:07, đúng tệp nộp): kết quả chung "WARNING", không hỏng mục bắt buộc nào. Báo cáo gốc ở `TestResults\wack-1.6.0.xml`, không vào git.
  - Cảnh báo DPI ở mục bắt buộc: tệp chạy không tự khai DPI. Gói 1.4.1 cũng không khai.
  - Ba mục không bắt buộc báo hỏng: ảnh `appiconLargeTile.scale-400.png` nặng 507 KB (mức khuyên là 200 KB, gói 1.4.1 cũng vượt với 268 KB); mã định danh trùng trong thư viện giao diện của Microsoft; tên lệnh hệ thống xuất hiện trong các thư viện và mã mở liên kết.

## Việc của bạn

1. Xem mã, rồi commit.
2. Không phải triển khai API trước. Bản này chạy với máy chủ 1.5.0 đang có.
3. Mở app để dùng liền chừng hai giờ, xem có tự đóng hoặc nặng dần không.
4. Nộp tệp MSIX lên Partner Center.
5. Dán mô tả từ [cua-hang.md](../phat-hanh/v1.6.0/cua-hang.md), khai lại quyền: bỏ micro.
6. Đổi ảnh bằng tám ảnh trong [anh-store](../phat-hanh/v1.6.0/anh-store).
7. Store duyệt xong thì cài thử, nhất là phần cập nhật từ 1.4.1.

Bạn đã quyết định gắn thẻ `v1.6.0`: quy trình phát hành sẽ dựng cả Android, macOS và iOS. Đợt này tôi chỉ thử Windows; Android mới biên dịch, macOS và iOS chưa dựng.

## Đã chạm gì trên máy

- **Đã gỡ và xóa:** gói `VinaFlash.Test`, database Docker thử cùng dữ liệu của nó, máy chủ thử, dữ liệu của các bản thử, hai tệp ghi lỗi do tôi cố ý làm văng. Bộ nhớ tạm đã xóa sau lần thử Bắt chữ cuối.
- **Để nguyên vì có từ trước:** thư mục `VinaFlash` và `VinaFlash.Mobile` trong `%LOCALAPPDATA%`, các container Docker của bạn.
- **Còn lại, vô hại:** hai mục ghi lỗi trong nhật ký Windows từ lúc cố ý làm văng (28/12, 20:37).
- Không cài chứng thư, không đổi cài đặt Windows, không commit, không push.
