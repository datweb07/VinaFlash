# Báo cáo đợt đánh bóng VinaFlash

## 1. Tóm tắt

- Đường học: mỗi bài một hình theo chủ đề, bài khóa vẫn nhìn rõ hình và có ổ khóa nhỏ, mỗi chương một màu, Flashy đổi dáng theo chương.
- Làm bài: loa to, có nút nghe chậm, ô trả lời lớn hơn và nằm vừa tầm tay, từ bay từ kho lên câu, lời khen đổi mỗi lần.
- Mỗi người có một ảnh đại diện riêng ngay từ đầu, tủ đồ xem trước ngay trên chính nhân vật của mình.
- 53 tệp âm thanh cho 38 tình huống, tiếng hay gặp có nhiều bản nên không lặp y hệt.
- Khách thấy bản xem trước mờ riêng của từng trang thay cho một màn chung.

## 2. Ảnh trước / sau

Bên trái là trước, bên phải là sau. Chỉ có 4 cặp vì ảnh gốc chỉ chụp ở các trang này. Ảnh "sau" dùng tài khoản thử trên máy chủ tại chỗ nên số liệu khác nhau.

| Đường học | Hồ sơ |
|---|---|
| ![](anh/duong-hoc.jpg) | ![](anh/ho-so.jpg) |

| Luyện tập | Nhân vật |
|---|---|
| ![](anh/luyen-tap.jpg) | ![](anh/nhan-vat.jpg) |

## 3. Hãy thử 5 việc này trước

Nếu đang bật "Giảm chuyển động" trong Cài đặt thì tắt đi trước (máy ảo của bạn đang bật).

1. Tab Học, chạm bài đang nhấp nháy, bấm "Bắt đầu", làm tới câu xếp từ và chạm vài từ.
2. Trong bài nghe, bấm hình con ốc để nghe chậm.
3. Hồ sơ, "Đổi trang phục", thử vài món ở từng ngăn.
4. Luyện tập, "Thẻ từ vựng", "Ôn tập ngay", lật thẻ rồi chấm Quên, Khó, Nhớ, Dễ.
5. Đăng xuất rồi mở Nhiệm vụ, Giải đấu, Bạn bè.

## 4. Điểm lạ đã sửa

Phần lớn các mục B1–B29 trong prompt. Các mục chưa trọn nằm ở phần 5. Ngoài danh sách, khi tự dùng app tôi gặp và sửa thêm:

| Trước | Sau |
|---|---|
| Có câu trắc nghiệm mà loa đọc luôn đáp án (7 câu trong dữ liệu mẫu) | Chỉ đọc sau khi đã kiểm tra |
| Giờ và pin trên thanh trạng thái biến mất ở nền sáng | Màu theo nền của app |
| Ô từ bị gãy chữ ("ver / y") | Từ luôn nằm một dòng |
| Khung kết quả bật lên làm đáp án giật chỗ | Đáp án đứng yên |
| Thẻ bài học bị nút Học ở giữa che | Tự kéo lên khỏi thanh tab |
| Hồ sơ bạn bè lấy "Hủy kết bạn" làm nút xanh chính | Thành nút phụ |
| Thẻ huy hiệu có hai nút xanh ngang nhau | Mỗi thẻ một nút nổi bật |
| Hồ sơ riêng tư báo "Không tìm thấy" | Nói rõ là riêng tư hoặc không tồn tại |
| Dòng bảng tin bị ép thành cột chữ hẹp | Chữ rộng hết thẻ, cảm xúc ở dòng dưới |
| Khách thấy "Mã kết bạn: ----" và tủ đồ rỗng | Ẩn đi |

## 5. Chưa đạt, chưa kiểm chứng

- **Âm thanh chưa ai nghe.** Tôi chỉ đo độ dài, đỉnh và khoảng lặng.
- **Rung, micro, nhận giọng nói** chưa thử vì máy ảo không làm được.
- **Chưa chạy trên máy thật.** Trên máy ảo khung hình còn nặng: 59% khung bị trễ khi mở bài (bản Release, đang quay màn hình). Tôi không có số đo của bản cũ để so, nên chưa biết có chậm đi không. Hãy thử trên điện thoại tầm trung.
- **Luyện nói theo mẫu, trợ giảng AI, thư viện truyện, gửi quà, mua hàng**: compile và test qua, chưa bấm hết trên máy ảo.
- **Flashy (B29)**: có thêm dáng trên đường học và sau khi ăn mừng, nhưng nhiều trang vẫn dùng dáng chào. Chưa vẽ dáng mới.
- **Bảng tin mới**: đã sửa bố cục nhưng chưa thấy với dữ liệu thật, vì tài khoản thử không có tin.
- **Câu xếp từ trong Trung tâm luyện tập** vẫn phải gõ, chưa có ô từ như trong bài học.
- **1 test hỏng có từ trước**: `EconomyAndShopIntegrationTests.CompleteLesson_ShouldAwardCoinsAndGemsIntoImmutableLedger` (chờ 30 xu, nhận 0). Tôi không sửa vì đụng luật thưởng.

## 6. Số đo

| | Trước | Sau |
|---|---|---|
| Test | 445 đạt / 446 | 464 đạt / 465 |
| Âm thanh | 223 KB | 399 KB |
| Hình | 153 KB | 180 KB |
| APK Release (x64) | chưa đo | 31,3 MB |
| Mở app nguội, máy ảo, Release | chưa đo | khoảng 3 giây |
| Bấm "Bắt đầu" tới câu đầu, máy ảo, Release | chưa đo | khoảng 1,5 giây |

## 7. Quyết định tôi đã tự chọn

Xem [QUYET_DINH.md](QUYET_DINH.md). Đáng xem nhất: hình trên nút bài theo chủ đề thay vì theo dạng bài, và nút viết hoa chữ đầu thay cho IN HOA.

## 8. Việc cần bạn

1. Mở [NGHE_THU.html](NGHE_THU.html) bằng trình duyệt, nghe và đánh dấu tiếng chưa ưng.
2. Triển khai lại máy chủ để có món đồ mới cho nhân vật (tự thêm khi khởi động) và ảnh đại diện trong bảng hạng. App vẫn chạy với máy chủ cũ, chỉ thiếu hai phần đó.
3. Chạy thử trên máy thật: `run-android.ps1`.
4. Không có APK kèm theo. Tôi không commit và không push.

## 9. Quay lui

Không có thư mục sao lưu, theo ý bạn. Mọi thay đổi nằm trong thư mục làm việc: so với commit `d3e4a62` bằng `git diff`, bỏ từng tệp bằng `git restore <tệp>`. Tệp mới thì xóa tay.
