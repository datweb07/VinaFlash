# Báo cáo bản 1.5.0 (28/12/2026)

## 1. Kết luận

Đủ 12 tính năng, phần tự báo bản mới và các lỗi tìm thấy khi thử đã nằm trong mã. Chưa commit, chưa push, chưa phát hành.

**Chưa xong hoặc chưa chứng minh được:**

- Cập nhật ngay trong app trên Android: mọi bước chạy đúng cho tới hộp quét của Google Play Protect. Tôi dừng ở đó nên **chưa thấy app tự thay bản mới tới cùng**.
- Cập nhật bằng EXE và Microsoft Store: mới có mã và test, chưa chạy thật.
- Phím tắt Ctrl + Alt + V của Bắt chữ trên Windows: chưa bấm thử.
- Phần đọc to của "Máy nghe bạn thành gì": chưa có giọng người thật để thử.
- App Windows từng văng khi mở (mã 0xC00000FD), 3 tới 4 lần trong khoảng 40 lần. Hôm nay mở 20 lần liền không gặp lại. **Chưa tìm ra nguyên nhân.**

## 2. Mười hai tính năng

Ảnh Android trái, Windows phải.

| Tính năng | Người dùng được gì | Android | Windows |
|---|---|---|---|
| Dạy Nghé | Tìm chỗ sai trong câu của Nghé, sửa và giảng lại | <img src="anh/A-nghe-2.jpg" width="36"> | <img src="anh/W-teach-1.jpg" width="110"> |
| Truyện lớn dần | Truyện tiếng Việt đổi dần sang tiếng Anh theo từ đã nhớ | <img src="anh/A-truyen-cau.jpg" width="36"> | <img src="anh/W-story.jpg" width="110"> |
| Chuyện thật sắp tới, Phao | Chia sẵn câu cần nói theo số ngày còn lại, có câu cứu nguy | <img src="anh/A-viec-2.jpg" width="36"> | <img src="anh/W-event-2.jpg" width="110"> |
| Sổ làm được | Thấy mình đã làm được việc gì bằng tiếng Anh | <img src="anh/A-so.jpg" width="36"> | <img src="anh/W-cando.jpg" width="110"> |
| Bắt chữ | Bôi hoặc chép một từ ở app khác để xem nghĩa, không cần mạng | <img src="anh/A-batchu-2.jpg" width="36"> | <img src="anh/W-capture-2.jpg" width="110"> |
| Từ bạn đã biết | Người mới bắt đầu từ những từ mượn đang dùng hằng ngày | <img src="anh/A-phut-dau.jpg" width="36"> | <img src="anh/W-phut-dau.jpg" width="110"> |
| Máy nghe bạn thành gì | Phân biệt từ dễ nhầm, đọc rồi xem máy viết ra chữ gì | <img src="anh/A-maynghe.jpg" width="36"> | <img src="anh/W-heard-1.jpg" width="110"> |
| Tai thật | Nghe câu chậm, nhanh, nối âm, giữa quán ồn | <img src="anh/A-tai-2.jpg" width="36"> | <img src="anh/W-ear-1.jpg" width="110"> |
| Trở lại | Nghỉ lâu quay lại, thẻ cũ được giãn ra nhiều ngày | Chỉ thử bằng đồng hồ giả lập | <img src="anh/W-comeback.jpg" width="110"> |
| Hộp giọng nói | Thu hôm nay, ba tháng sau nghe lại | <img src="anh/A-hopgiong.jpg" width="36"> | Ẩn, không thu được |
| Hai người một máy | Một người tả tranh, người kia chọn | <img src="anh/A-hainguoi.jpg" width="36"> | <img src="anh/W-pair-ta.jpg" width="110"> |
| Bí thì chen tiếng Việt | Gõ "Can you giúp me?", app chỉ câu trọn vẹn và lưu từ thiếu | Đã thử, không có ảnh | <img src="anh/W-ai.jpg" width="110"> |

## 3. Kiểm thử

| Máy | Đạt | Lỗi còn lại | Một phần | Chưa thử được | Chỉ đọc mã |
|---|---|---|---|---|---|
| Android (OPPO CPH2407) | 115 | 0 | 1 | 9 | 41 |
| Windows | 11 | 0 | 0 | 1 | 0 |
| Web | 18 | 0 | 0 | 0 | 0 |

Chưa thử được vì phải đổi cài đặt máy, mở ngăn thông báo, cần Firebase thật hoặc giọng người thật. Mất mạng được thử bằng cách cắt đường tới máy chủ, không tắt Wi-Fi. Trợ lý AI chạy bằng câu trả lời giả lập ở máy.

Ma trận chạy trên hai gói cuối gần nhau. Sau ba lần sửa cuối tôi chạy lại phần liên quan, các ca cốt lõi và toàn bộ test; **MSIX chưa dựng lại sau ba lần sửa đó**.

Chi tiết từng ca ở [MA_TRAN.csv](MA_TRAN.csv). Ngoài ra: 918 test đạt; Android, Windows, MSIX, API và web đều dựng được. App 1.4.1 chạy với máy chủ mới, app 1.5.0 chạy với máy chủ 1.4.1.

| Đo trên điện thoại | 1.4.1 | 1.5.0 | Chênh |
|---|---|---|---|
| Mở nguội, trung vị 5 lần | 4,76 giây | 5,09 giây | +7% |
| Mở lại từ nền | 0,37 giây | 0,38 giây | +3% |
| Cuộn đường học, 95% khung hình | 61 ms | 65 ms | +7% |
| Bộ nhớ sau khi cuộn | 231 MB | 242 MB | +5% |
| Gói APK | 32,9 MB | 34,0 MB | +3% |

Tất cả trong mức 10%, nhưng mở nguội 5 giây là chậm, và đã chậm từ bản 1.4.1. Chưa đo thời gian vào bài.

**Lỗi đã sửa đáng chú ý:**

| Lỗi | Nguyên nhân gốc |
|---|---|
| **Mở lại app sau hơn 15 phút thì có lúc bị đăng xuất ở mọi máy.** Có từ 1.4.1 | Nhiều yêu cầu cùng gửi một mã làm mới; máy chủ tưởng mã bị trộm. App giờ chỉ gửi một lần. Mạng yếu cũng không còn làm mất đăng nhập |
| Người mới có lúc phải xem màn chào lần hai. Gặp 1 trong 4 lượt, sau khi sửa cài mới 8 lần đều đúng | Android dựng lại màn khi mở app, trang Học mở màn chào hai lần |
| Android: trình đọc màn hình, và mọi app có quyền trợ năng, đọc được mật khẩu đang gõ. Có từ 1.4.1 | Nhãn mô tả gắn lên ô mật khẩu kéo theo chữ bên trong |
| Tải bản mới: mạng treo thì nút Dừng tải không ăn | Luồng mạng Android bỏ qua lệnh hủy khi đang chờ đọc |
| Từ điển hiện nghĩa cổ ("mail: áo giáp") | Wiktionary xếp nghĩa cổ lên đầu. Đã viết lại hơn 2.700 nghĩa |
| Bản Dev Windows mở chung dữ liệu với bản đang dùng | Cách tách thư mục trong tài liệu hết tác dụng từ 1.2.0 |

## 4. Cập nhật trong app

| Kiểu cài | Tình trạng |
|---|---|
| Android, tải từ web | Thử thật tới hộp Play Protect. Thử thật: sai mã kiểm tra, sai chữ ký, rớt mạng rồi tải tiếp, từ chối cài. Chỉ có test: hết bộ nhớ, máy chủ ngủ, số bản 1.10.0 |
| Windows EXE | Chưa thử thật |
| Microsoft Store | Chỉ thử được trong ngày phát hành, các bước ở [cua-hang.md](../phat-hanh/v1.5.0/cua-hang.md) |
| Google Play | Bản cửa hàng không có quyền tự cài, chưa thử |

Người dùng 1.4.1 vẫn phải cài tay lần này. Trên máy OPPO, họ sẽ gặp trang quét của OPPO rồi tới hộp Play Protect.

## 5. Điều chưa chắc

- Nội dung tiếng Anh chưa có người bản ngữ đọc. Đọc bảng đầu của [NOI_DUNG.md](NOI_DUNG.md) trước.
- Khoảng 3.500 từ hiếm trong từ điển chưa soát, có thể còn nghĩa cổ.
- Yếu nhất theo tôi: **Hộp giọng nói** (ba tháng sau mới thấy giá trị) và **Máy nghe bạn thành gì** (điện thoại nghe câu ngắn chưa chắc). Mức giữ hay bỏ từng phần ở [TINH_NANG.md](TINH_NANG.md).
- Số trên trang quản trị chỉ đếm người đồng ý phân tích, nên thấp hơn thật.
- Những chỗ tôi tự chọn ở [QUYET_DINH.md](QUYET_DINH.md).

## 6. Việc của bạn, theo thứ tự

1. Xem mã. Có một migration mới, chỉ thêm bảng: `AddLearnerItems`.
2. Đọc nội dung.
3. Commit.
4. Triển khai API trước. App 1.4.1 vẫn chạy bình thường với API mới.
5. Phát hành app sau, dùng [mo-ta.md](../phat-hanh/v1.5.0/mo-ta.md).
6. Trong ngày Store duyệt, thử bản Store. Khi có bản 1.5.1, thử lại nút cập nhật trên Android tới hết.
7. Xóa thư mục `D:\vf-tam-141`. Đây là mã 1.4.1 tôi chép ra để thử nâng cấp; lệnh xóa của tôi bị chốt an toàn chặn.

## 7. Đã chạm gì, đã dọn gì

**Điện thoại.** Cài và gỡ bản VinaFlash Dev nhiều lần, cho riêng nó quyền micro, thông báo và cài từ nguồn này. Máy không có bản VinaFlash chính thức. Ngoài app, tôi có đi qua: trang cho phép cài của Cài đặt, hộp cài đặt hệ thống, trang quét của OPPO, hộp Play Protect (bấm không cài). Xong đã gỡ bản Dev, bỏ mọi đường nối `adb reverse` và xóa tệp tạm.

- **Lỡ chụp dính bong bóng chat trong 76 ảnh**: 10 ảnh có bong bóng Messenger, 66 ảnh có hình đại diện một nhóm Zalo ở mép trái. Không ảnh nào có nội dung tin nhắn. Đã xóa hết, nên nhiều ca trong ma trận không có ảnh. Bộ chặn đầu tiên của tôi bị lọt, đã làm lại.
- Lúc 14:00 cửa sổ chat Zalo mở lên che app thử. Tôi dừng công cụ, không chụp, không đọc, và đưa VinaFlash lên lại. **Chưa rõ bạn mở hay một cú chạm của công cụ trúng bong bóng.** Từ đó mỗi cú chạm đều được kiểm là rơi đúng vào VinaFlash.
- Messenger và hộp tự điền mật khẩu cũng có lúc che app. Tôi đứng chờ, hoặc bấm Quay lại để đóng hộp tự điền.

**Laptop.** Lúc 10:36 một bản dựng thử **mở nhầm dữ liệu VinaFlash bạn đang dùng trên Windows**. Nó thêm vài bảng trống và ghi lại tệp cài đặt của app; bài học, thẻ không bị xóa hay sửa. Bản Dev giờ có thư mục riêng nên không lặp lại. Database và máy chủ thử chỉ nằm trong Docker ở máy, đã tắt nhưng còn dữ liệu thử. Thư mục dữ liệu bản Dev đã xóa.
