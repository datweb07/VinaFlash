# Nhận tiền nạp kim cương

Người học chọn gói → app hiện mã VietQR → họ chuyển khoản → ngân hàng báo SePay → SePay báo máy chủ → kim cương được cộng. Tiền vào thẳng tài khoản của bạn, không ai giữ hộ.

Hướng dẫn này cho người chưa làm bao giờ. Làm đúng thứ tự, mất khoảng một giờ. Chỗ có ⚠ là chỗ hay sai.

## 1. Đăng ký SePay và liên kết ngân hàng

1. Mở https://my.sepay.vn → **Đăng ký**, xác nhận email và số điện thoại.
2. Mở một tài khoản ngân hàng **chỉ để nhận tiền app**. Gói miễn phí tính **mọi** khoản tiền vào tài khoản, kể cả lương hay người thân chuyển.
3. Trong SePay: **Ngân hàng → Thêm tài khoản**, chọn ngân hàng, làm theo màn hình. Bạn tự nhập mã OTP, không đưa cho ai.

| Ngân hàng (tài khoản cá nhân) | Lưu ý |
|---|---|
| MB, ACB, Vietcombank, Techcombank, TPBank | Dùng thẳng số tài khoản nếu SePay cho liên kết |
| BIDV, OCB, KienLongBank, MSB | ⚠ Phải tạo **tài khoản ảo (VA)** trong SePay. Dùng số VA làm `Payment__AccountNumber`, không dùng số tài khoản gốc |
| VietinBank | ⚠ Đặt `Payment__ContentPrefix` = `SEVQR` |

Danh sách ngân hàng SePay hỗ trợ có thay đổi: xem lại trên trang của họ trước khi mở tài khoản mới. Nên chọn MB hoặc ACB: app ngân hàng của hai nơi này tự điền sẵn số tiền và nội dung khi mở từ VinaFlash.

## 2. Khai báo mã thanh toán

**Cấu hình Công ty → Cấu hình chung → Cấu trúc mã thanh toán → Thêm mẫu**

| Ô | Điền |
|---|---|
| Tiền tố | `VF` |
| Độ dài hậu tố, từ | `10` |
| Độ dài hậu tố, đến | `10` |
| Loại ký tự | Số và chữ |

⚠ Sai độ dài thì SePay không tách được mã. VinaFlash vẫn tự tìm mã trong nội dung chuyển khoản, nhưng nên điền đúng.

## 3. Tạo webhook

**Tích hợp → Webhooks → Thêm webhook**

| Ô | Điền |
|---|---|
| Tên | VinaFlash |
| Sự kiện | Có tiền vào |
| Tài khoản | Chỉ tài khoản nhận tiền app |
| Bỏ qua nếu nội dung không có mã thanh toán | **Không** bật. Bật thì khoản ghi sai nội dung sẽ biến mất, bạn không thấy để xử lý |
| URL | `https://<địa chỉ API>/api/payments/sepay/webhook` |
| Kiểu nội dung | `application/json` |
| Kiểu chứng thực | **HMAC-SHA256** |
| Secret Key | Chuỗi bạn tự tạo, từ 32 ký tự (lệnh ở [BIEN_MOI_TRUONG.md](BIEN_MOI_TRUONG.md), mục `Jwt__SecretKey`) |
| Tự động gửi lại khi server trả lỗi | **Bật** |

⚠ URL là địa chỉ **API** trên Render, không phải địa chỉ web trên Vercel.

SePay gửi lại tối đa 7 lần trong khoảng 33 phút. Máy chủ Render ngủ có thể lỡ vài lần đầu, nên lần gửi lại và đối soát là cần thiết.

## 4. Điền biến trên Render

| Biến | Giá trị |
|---|---|
| `Payment__BankBin` | 6 số, tra ở https://vietqr.app/banks.json (ô `bin`) |
| `Payment__BankCode` | Mã ngắn cùng trang đó, ví dụ `mb` |
| `Payment__BankName` | Tên cho người mua đọc, ví dụ `MB Bank` |
| `Payment__AccountNumber` | Số tài khoản hoặc số VA |
| `Payment__AccountName` | Tên chủ tài khoản, hoa, không dấu |
| `Payment__SupportContact` | Email hỗ trợ |
| `Sepay__WebhookSecret` | ⚠ Đúng Secret Key ở bước 3, không thừa dấu cách |
| `Sepay__ApiToken` | SePay → **Cấu hình Công ty → API Access → Thêm API** |
| `Payment__Enabled` | `false` |

Lưu, chờ triển khai xong, mở trang quản trị → **Tình trạng**, bấm **Thử kết nối** ở dòng Nạp kim cương và SePay.

## 5. Thử, theo đúng ba bước

**Bước A, thử giả lập.** Trong SePay bật **Test mode** ở thanh bên. Tạo lại webhook và mã thanh toán trong Test mode (hai chế độ tách riêng), dùng **cùng** Secret Key. Mở **Mô phỏng giao dịch**, gửi một khoản nội dung bất kỳ. Trang quản trị → **Nạp tiền** phải thấy khoản đó ở "Giao dịch chưa khớp". Thấy là đường đi và chữ ký đã đúng. Bấm **Đã xử lý** cho khoản thử rồi tắt Test mode.

**Bước B, thử tiền thật.** Đặt `Payment__Enabled` = `true`. Đăng nhập app bằng tài khoản **quản trị viên**, vào Cửa hàng → **Nạp kim cương**. Chỉ quản trị viên thấy gói **2.000 đ**. Chuyển thật. Trong vòng một phút app phải báo thành công và cộng 1 kim cương.

⚠ Từ lúc này người dùng khác cũng thấy các gói thường. Muốn thử kín thì ẩn ba gói thường ở trang **Nạp tiền → Gói nạp** trước, xong hiện lại.

**Bước C, mở bán.** Bước B đạt thì hiện lại các gói. Muốn dừng bán bất cứ lúc nào: `Payment__Enabled` = `false`. Đơn đang chờ vẫn được cộng.

## 6. Khi có sự cố

| Hiện tượng | Làm gì |
|---|---|
| Tiền đã vào, app chưa cộng | Người dùng bấm **Tôi đã chuyển** trong app. Chưa được thì trang quản trị → **Đối soát ngay** |
| Đối soát xong vẫn chưa cộng | Xem Nạp tiền → **Khoản tiền chưa khớp**. Có khoản đó: bấm **Gắn vào đơn**, nhập mã `VF...`. Không có: kiểm tài khoản có liên kết SePay không |
| Không khoản nào tới | Xem nhật ký webhook trên SePay. Mã 401: secret hai bên khác nhau. Mã 503: chưa đặt `Sepay__WebhookSecret`. Mã 404: sai URL |
| Chữ ký sai dù secret đúng | Xem lại Kiểu chứng thực có phải HMAC-SHA256, Kiểu nội dung có phải JSON |
| Chuyển thiếu | Đơn thành "Chuyển thiếu". Người dùng chuyển nốt phần còn lại với cùng nội dung, đủ thì tự cộng. Không thì hoàn tiền |
| Chuyển thừa | Vẫn cộng đủ gói. Phần dư: bạn tự chuyển trả rồi ghi chú |
| Đơn hết hạn hoặc đã hủy mà tiền vẫn tới | Vẫn tự cộng nếu đủ tiền |
| Người dùng đòi hoàn | Tự chuyển trả ở ngân hàng, rồi trang quản trị → đơn → **Ghi nhận hoàn tiền**, chọn có thu hồi kim cương không |
| Cảnh báo webhook im lặng | Đối soát tìm ra tiền mà webhook không báo. Xem nhật ký webhook và Secret Key |

Mọi thao tác tay đều cần lý do và được lưu ở **Nhật ký thao tác**. App không có nút nào cho người dùng tự xác nhận đã trả tiền.

## 7. Chi phí SePay

Gói miễn phí: **50 giao dịch mỗi tháng**, vượt thì vẫn nhận nhưng tính phí theo từng giao dịch ([bảng giá](https://sepay.vn/bang-gia.html), xem ngày 25/12/2026; trang không ghi rõ đơn giá vượt của gói miễn phí, hãy hỏi SePay). Bán gần 50 đơn mỗi tháng thì so với gói trả phí.

## 8. Thuế và hóa đơn

Khi có doanh thu, bạn có thể phải kê khai thuế và xuất hóa đơn. Quy định thay đổi theo thời gian và mức doanh thu. Hãy hỏi cơ quan thuế nơi bạn ở hoặc người làm kế toán trước khi mở bán rộng. Tài liệu này không thay cho tư vấn thuế.
