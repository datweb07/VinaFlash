# Lỗi đã gặp, đợt 1.7.0

Mức: Chặn, Nặng, Vừa, Nhẹ. Mỗi lỗi ghi cách gặp lại, nguyên nhân gốc, cách sửa và kết quả thử lại.

## App Windows

### 1. Micro không nghe được gì trên Windows (Nặng, ĐÃ SỬA)

- **Gặp lại:** 1.6.0 ẩn hết nút micro. Bật nút lên thì chỉ báo "chưa hỗ trợ".
- **Nguyên nhân:** nhánh Windows của phần nghe chưa bao giờ được viết, và gói không khai quyền micro.
- **Sửa:** viết phần thu bằng WASAPI, tự biết lúc nói xong, nhận giọng bằng Vosk chạy trong máy. Khai lại quyền micro. Mở lại Luyện nói, Nói theo mẫu, Máy nghe bạn thành gì, Hộp giọng nói, micro và gọi thoại của Gia sư AI.
- **Thử lại:** xem bảng bằng chứng trong [BAO_CAO.md](BAO_CAO.md).

### 2. Hiệu ứng âm thanh im lặng hoặc cụt đầu (Nặng, ĐÃ SỬA)

- **Gặp lại:** thu riêng tiếng của app rồi so với tệp gốc. Nhiều tiếng không kêu lần đầu, tiếng ngắn mất đầu.
- **Nguyên nhân:** mỗi tiếng dùng một `MediaPlayer` riêng, mở chậm hơn cả độ dài của tiếng. Thử thay bằng `AudioGraph` thì chạy trong chương trình nhỏ nhưng im lặng trong app.
- **Sửa:** `WindowsSoundPlayer.cs` tự trộn mọi tiếng rồi đưa thẳng ra loa, giữ loa mở 30 giây sau lần dùng cuối.
- **Thử lại:** 50/50 tiếng giống tệp gốc (0,97 đến 1,0), trễ 75 đến 85 ms, không tiếng nào vỡ.

### 3. Tiếng đầu tiên sau lúc im lặng muộn tới 0,6 giây (Vừa, ĐÃ SỬA)

- **Gặp lại:** để yên hơn 30 giây rồi mở một bảng. Tiếng tới sau 637 ms.
- **Nguyên nhân:** loa của máy đã nghỉ, mất nửa giây mới dậy.
- **Sửa:** chuột nhúc nhích hoặc có phím bấm trong cửa sổ thì đánh thức loa trước.
- **Thử lại:** 110 ms.

### 4. Bấm rương không mở nữa cho tới khi tắt app (Nặng, ĐÃ SỬA)

- **Gặp lại:** mở rương ở Nhiệm vụ, chưa chạm thì app nhảy sang trang khác. Từ đó mọi rương và mọi màn ăn mừng đều không hiện.
- **Nguyên nhân:** màn ăn mừng xếp hàng, mỗi lúc một màn. Trang đổi thì khung app tự gỡ màn đang hiện mà không ai báo là đã xong, nên cả hàng chờ mãi.
- **Sửa:** `VfOverlayService.cs`: màn bị gỡ cũng tính là xong. Dùng chung cho mọi hộp thoại và bảng.
- **Thử lại:** lặp lại đúng cảnh trên hai lần, rương vẫn mở. Lỗi này có thể gặp cả trên điện thoại vì dùng chung mã.

### 5. Bấm "Nghe từ" lúc máy đang đọc thì thẻ bị lật (Vừa, ĐÃ SỬA)

- **Gặp lại:** ôn thẻ, bấm "Nghe từ" ba lần liền.
- **Nguyên nhân:** nút tự khóa trong lúc đọc, cú bấm rơi xuống thẻ bên dưới.
- **Sửa:** trên Windows, bấm lần nữa thì đọc lại từ đầu. **Thử lại:** 6 lần bấm, 6 lần đọc, không đè tiếng, thẻ không lật.

### 6. Nút "Lưu nhân vật" bị cắt mất một nửa (Vừa, ĐÃ SỬA)

- **Gặp lại:** Nhân vật của tôi, đổi một món đồ. **Nguyên nhân:** hàng hai nút co theo chữ ngắn nhất.
- **Sửa:** đặt bề ngang tối thiểu trên Windows. **Thử lại:** đủ chữ, lưu được.

### 7. Tên app trên thanh tiêu đề không đọc được (Vừa, ĐÃ SỬA)

- **Gặp lại:** Windows để nền tối, app để nền sáng: chữ trắng trên nền nhạt.
- **Nguyên nhân:** chữ tô theo màu của Windows, nền tô theo màu của app. **Sửa:** tô cả hai theo app.

### 8. Không mở rương được bằng bàn phím (Nhẹ, ĐÃ SỬA)

Enter và phím cách nay mở rương như chạm.

### 9. "Lưu ra ngoài" trong Hộp giọng nói không lưu được tệp (Vừa, ĐÃ SỬA)

Bảng chia sẻ của Windows không có chỗ lưu thành tệp. Nay mở hộp chọn nơi lưu và báo tên tệp đã lưu.

### 10. App tự thoát với mã 0xC000027B khi đóng (Vừa, chỉ có trong lúc làm, ĐÃ SỬA)

Tôi gây ra khi thêm phần 3 và 7: đụng vào cửa sổ đã đóng. Bắt được nhờ ghi mã thoát của mọi lần đóng. Sau khi sửa, mã thoát là 0.

## App, tìm ra khi mở cùng lúc trang quản trị và app

Mã dùng chung nên điện thoại cũng được sửa theo, trừ mục 23.

| # | Lỗi và cách gặp lại | Nguyên nhân | Mức | Sửa và thử lại |
|---|---|---|---|---|
| 18 | Tài khoản bị khóa, đăng nhập thì app báo "Email hoặc mật khẩu chưa đúng" | Trang đăng nhập coi mọi lần bị từ chối là sai mật khẩu | Nặng | ĐÃ SỬA: hiện đúng lời "Tài khoản của bạn đã bị khóa" |
| 19 | Quản trị dừng khẩn cấp AI hoặc nạp tiền, app chỉ nói "Có chút trục trặc" | App nuốt lời giải thích khi máy chủ báo tạm dừng (mã 503) | Vừa | ĐÃ SỬA: hiện lời của máy chủ, thêm 2 test. Câu đang gõ vẫn còn trong ô |
| 20 | Gia sư AI đang tắt mà nút "Nhập vai" vẫn sáng | Nút không theo trạng thái | Vừa | ĐÃ SỬA: nút mờ, lời giải thích ở đầu trang |
| 21 | Tắt "Thả cảm xúc", người học bấm thì bị bảo kiểm tra kết nối | Câu báo viết cứng | Nhẹ | ĐÃ SỬA: hiện lời của máy chủ |
| 22 | Hộp thông báo ghi 08:18 lúc 15:18 | Hiện thẳng giờ quốc tế | Vừa | ĐÃ SỬA: đổi sang giờ trên máy, ở Hộp thông báo và Lịch sử tiến bộ |
| 23 | Tắt một tính năng nhóm Học, app đang mở không hề biết | App chỉ hỏi công tắc một lần mỗi lần mở; máy tính hay để app mở nhiều ngày | Vừa | ĐÃ SỬA: bản máy tính hỏi lại mỗi 10 phút |

### 24. Có mạng lại mà tiến độ học không tự gửi lên (Vừa, ĐÃ SỬA)

- **Gặp lại:** tắt máy chủ, học một bài, bật máy chủ. App để mở 95 giây vẫn chưa gửi; đóng mở lại thì mới gửi. Không mất dữ liệu.
- **Nguyên nhân:** app chỉ gửi lại khi Windows báo mạng thay đổi. Máy vẫn có mạng, chỉ máy chủ ngủ hoặc trục trặc, thì Windows không báo gì.
- **Sửa:** bản máy tính tự gửi lại sau 30 giây, 2, 5 rồi 15 phút. Điện thoại giữ nguyên cách cũ.
- **Thử lại:** máy chủ sống lại, 32 giây sau điểm đã lên, không cộng hai lần.

### 25. Bản đóng gói báo "Windows đang tắt quyền micro" ngay lần đầu (Nặng, ĐÃ SỬA)

- **Gặp lại:** cài gói lần đầu, bấm micro. App báo quyền bị tắt dù Windows chưa hỏi lần nào. Bản chạy thẳng không bị, nên chỉ lộ ra khi thử chính gói nộp Store.
- **Nguyên nhân:** `DeviceAccessInformation` trả lời "người dùng đã từ chối" cho gói chưa được hỏi. Hỏi theo quyền của gói thì Windows trả lời đúng là "chưa hỏi".
- **Sửa:** `MicAccess.cs` hỏi theo quyền của gói, và để Windows hiện hộp hỏi của nó.
- **Thử lại:** hộp hỏi của Windows đã hiện đúng. Bạn bấm Có và đọc thử được trên gói. Đóng app lúc hộp đang mở thì Windows ghi là từ chối, khi đó phải bật lại trong Cài đặt

### 26. Gói Store khai app hỗ trợ tiếng Amhara (Vừa, ĐÃ SỬA)

- **Thấy ở đâu:** Partner Center ghi "Languages: vi-vn am" sau khi tải gói 1.7.0 lên. Bộ kiểm của Microsoft không báo.
- **Nguyên nhân:** mô hình giọng nói có thư mục con tên `am` (acoustic model). Công cụ đóng gói dò ngôn ngữ theo tên thư mục nên hiểu đó là tiếng Amhara.
- **Sửa:** `Package.appxmanifest` ghi thẳng `vi-VN` thay cho dò tự động.
- **Gặp thêm khi đóng lại:** thư mục tạm `obj/Release` còn giữ biểu tượng app của bản trước 1.6.0 và đưa nhầm vào gói. `build-msix.ps1` giờ dọn thư mục tạm của Windows trước khi đóng.
- **Thử lại:** so từng tệp với gói cũ, khai báo chỉ mất đúng dòng tiếng Amhara, biểu tượng y nguyên.

## Chạy lại 10 ca cốt lõi của 1.6.0

| Ca | Kết quả | Thấy gì |
|---|---|---|
| Mở lần đầu | ĐẠT | Bản gói: chào hỏi, chọn mục tiêu, vào thẳng bài 1, không cần tài khoản |
| Học một bài | ĐẠT | 8 câu, 24 XP và 30 xu, khớp số trên máy chủ; bài sau mở khóa |
| Học khi mất mạng rồi đồng bộ | ĐÃ SỬA | Lỗi 24 ở trên |
| Ôn thẻ bằng bàn phím | ĐẠT | 10 thẻ chỉ dùng phím cách và phím 3, đủ 10 lượt trên máy chủ |
| Đăng ký | ĐẠT | Tạo tài khoản trong app, vào thẳng trang Học |
| Đổi tài khoản | ĐẠT | Tiền và tiến độ của người nào về người đó |
| Năng lượng | ĐẠT | Một bài tốn 15. Hết thì có bốn lối: ôn tập, 45 xu, 8 kim cương, gói học. Làm đầy bằng xu trừ đúng |
| Mua đồ | ĐẠT | Mua Tăng tốc XP 150 xu: hỏi lại trước khi mua, ví và sổ cùng trừ đúng 150 |
| Bắt chữ | ĐẠT | Ctrl + Alt + V, cửa sổ góc màn hình hiện nghĩa ba từ, Esc đóng |
| Cập nhật từ 1.6.0 | ĐẠT | Học bài 1 trên 1.6.0 rồi cập nhật: bài đã xong, chuỗi 1 ngày còn nguyên, học tiếp được bài 2 |

## Máy chủ và trang quản trị

Các sửa này chỉ có tác dụng sau khi triển khai máy chủ và web. App 1.7.0 không cần chúng.

| # | Lỗi | Mức | Kết quả |
|---|---|---|---|
| 11 | Sửa vật phẩm giá âm thì lưu thành 0 xu: cho không | Nặng | ĐÃ SỬA, từ chối kèm lý do |
| 12 | Tên vật phẩm trống hoặc quá dài làm máy chủ báo lỗi 500; loại tiền lạ vẫn nhận | Vừa | ĐÃ SỬA |
| 13 | Cộng tiền cho người không tồn tại vẫn tạo ví | Vừa | ĐÃ SỬA, báo không tìm thấy |
| 14 | Thông báo quá dài, hoặc giờ hẹn ở múi giờ khác, làm máy chủ báo lỗi 500 | Vừa | ĐÃ SỬA |
| 15 | Sự kiện có tên trống, quá dài hoặc múi giờ không có thật vẫn lưu được | Vừa | ĐÃ SỬA |
| 16 | Khôi phục chuỗi cho người chưa học bài nào chỉ báo "Có chút trục trặc" | Nhẹ | ĐÃ SỬA, nói rõ lý do |
| 17 | Duyệt bài hiện "Bài Bài 1: ..." | Nhẹ | ĐÃ SỬA |

## Còn lại, chưa sửa

| Lỗi | Mức | Vì sao để lại |
|---|---|---|
| Bỏ quyền quản trị rồi, người đó vẫn dùng được tới 15 phút nếu đang mở sẵn trang | Nhẹ | Do thời hạn của phiên đăng nhập. Cần cắt ngay thì bấm "Đăng xuất mọi thiết bị" hoặc khóa tài khoản |
| Tệp giả đuôi ảnh vẫn tải lên được vào kho ở máy | Nhẹ | Chỉ quản trị viên tải được |
| Nhật ký ghi "Mã: Không có thành pro-30" khi chỉ sửa giá gói | Nhẹ | Thiếu giá trị cũ, không sai số tiền |
| Sửa hoặc ẩn bài, người học thấy muộn nhất sau 2 phút | Nhẹ | Máy chủ nhớ tạm 2 phút để chịu tải |
| Người bị khóa chưa thấy lý do cụ thể mà quản trị viên đã gõ, chỉ được mời liên hệ | Nhẹ | Lý do hiện chỉ nằm trong nhật ký. Muốn hiện phải thêm cột vào database |
