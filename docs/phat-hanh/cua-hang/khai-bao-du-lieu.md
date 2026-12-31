# Khai báo dữ liệu và quyền

Dùng khi cửa hàng hỏi app thu thập gì. Khớp với trang `/privacy`. Đổi app thì đổi cả hai nơi.

## Dữ liệu

| Loại | Có thu thập | Bắt buộc | Dùng để | Chia sẻ cho ai |
|---|---|---|---|---|
| Email, tên hiển thị, tên người dùng | Có, khi tạo tài khoản | Không, học được khi chưa đăng nhập | Đăng nhập, đồng bộ | Brevo (gửi thư) |
| Năm sinh | Nếu người dùng khai | Không | Chế độ dưới 16 tuổi | Không |
| Tiến độ học, câu sai, thẻ ôn | Có | Có khi đăng nhập | Đồng bộ, tính thưởng | Không |
| Bạn bè, quà, báo cáo vi phạm | Nếu dùng | Không | Tính năng xã hội | Người dùng khác thấy tên và thành tích |
| Năng lượng, gói học đang dùng và ngày hết hạn | Có | Có khi đăng nhập | Tính lượt học và quyền lợi | Không |
| Đơn mua: gói, số tiền, mã giao dịch, nội dung chuyển khoản | Nếu mua | Không | Cộng kim cương, mở gói học, hoàn tiền | SePay và ngân hàng nhận tiền là nơi báo cho app |
| Số thẻ, mật khẩu ngân hàng | **Không** | | | |
| Bản ghi giọng nói | **Không lưu** | Không | Máy tự nhận dạng thành chữ để chấm | Android: bộ nhận dạng của điện thoại, thường của Google. Windows từ 1.7.0: không ai, nhận dạng ngay trong app |
| Đoạn thu trong Hộp giọng nói | Chỉ nằm trên máy, không tải lên | Không | Nghe lại giọng mình | Không |
| Mã nhận thông báo, tên máy | Khi bật thông báo | Không | Gửi thông báo | Firebase |
| Địa chỉ IP | Có, trong nhật ký máy chủ | Có | Bảo mật, chống phá | Render |
| Lỗi kỹ thuật (loại lỗi, phiên bản) | Chỉ khi đã đặt khóa Sentry | Không | Sửa lỗi | Sentry |
| Câu nhắn, câu nói thành chữ với AI; câu làm sai khi hỏi vì sao | Khi bật và người dùng đồng ý | Không | Trả lời, giải thích | Nhà cung cấp AI (Gemini). Gói miễn phí của Gemini cho phép Google dùng nội dung để cải thiện sản phẩm; gói trả phí thì không |
| Vị trí, danh bạ, ảnh, mã quảng cáo | **Không** | | | |

- Mã hóa khi truyền: có, HTTPS.
- Người dùng tự xóa tài khoản: có, trong app (Cài đặt) và ở `/delete-account`.
- Bán dữ liệu, quảng cáo, theo dõi qua app khác: không.

## Quyền trên Android

| Quyền | Giải thích để dán vào ô của cửa hàng |
|---|---|
| `INTERNET`, `ACCESS_NETWORK_STATE` | Tải bài học, đồng bộ, biết khi nào mất mạng |
| `RECORD_AUDIO` | Chỉ cho bài luyện nói và nói chuyện, gọi thoại với nhân vật AI, hỏi khi người dùng bấm micro. Bỏ qua được |
| `POST_NOTIFICATIONS` | Nhắc học. Chỉ hỏi sau khi người dùng bấm bật nhắc |
| `RECEIVE_BOOT_COMPLETED` | Đặt lại giờ nhắc học sau khi khởi động máy |
| `VIBRATE` | Rung nhẹ khi trả lời |
| `WAKE_LOCK` | Giữ máy thức một lát để nhận thông báo |
| `REQUEST_INSTALL_PACKAGES` | Chỉ có trong bản tải từ web, để app tự cài bản mới. Bản `store-android` không có |

Windows: `internetClient` và, từ 1.7.0, `microphone` (chỉ mở khi người dùng bấm nút micro, tự đóng khi nói xong; bản 1.6.0 không khai quyền này); `runFullTrust` là yêu cầu của ứng dụng .NET MAUI trên máy bàn.

## Câu hỏi xếp độ tuổi

Có tương tác giữa người dùng (kết bạn, quà, cảm xúc có sẵn, không nhắn tin tự do). Có nội dung do AI tạo (trò chuyện luyện tiếng Anh, có bộ lọc, chỉ cho người khai đủ 18 tuổi, mỗi câu có nút báo cáo từ bản Windows 2.0.0). Có mua hàng bằng tiền thật: kim cương 19.000 đến 99.000 đ, và gói Pro, Max theo thời hạn khi được bật bán. Không bạo lực, cờ bạc, nội dung người lớn. Không bán vật phẩm ngẫu nhiên: rương quà chỉ nhận nhờ học. Gói nạp tên "Rương lớn" luôn cho đúng 600 kim cương.
