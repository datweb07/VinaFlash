# Trước khi nghỉ dài

## 1. Lịch chạy tự động sẽ tự tắt sau 60 ngày

Bốn việc định kỳ chạy bằng GitHub Actions (`.github/workflows/scheduled-jobs.yml`). GitHub tắt lịch của repo công khai khi 60 ngày không có hoạt động. Lần cuối bạn đẩy mã là ngày bắt đầu đếm. Tắt rồi thì:

| Việc | Khi không chạy, người dùng Windows thấy gì |
|---|---|
| `payment-reconcile`, 3 lần mỗi ngày | Webhook SePay vẫn cộng kim cương ngay như thường. Nhưng khoản nào webhook lỡ (máy chủ đang ngủ, mất mạng) sẽ **không được đối soát**: khách mất tiền mà chưa có kim cương cho tới khi bạn vào xem |
| `league-settle`, thứ Hai | Tuần giải đấu không chốt, không ai lên hạng, không có thưởng |
| `daily-maintenance`, mỗi đêm | **Yêu cầu xóa tài khoản quá 14 ngày không được thực hiện**, trái với trang quyền riêng tư. Thông báo và bảng tin cũ không được dọn |
| `reminders` | Bản Windows không nhận nhắc học nên không ảnh hưởng |

**Cách giữ chạy, miễn phí.** Dùng một lịch ngoài GitHub gọi thẳng vào máy chủ. Hai lịch cùng chạy cũng không sao: việc nào đang chạy thì lần gọi sau được trả 409 và bỏ qua.

1. Mở [cron-job.org](https://cron-job.org), tạo tài khoản miễn phí.
2. **Create cronjob**. URL: `https://<địa chỉ API>/api/internal/jobs/payment-reconcile`. Lịch: 07:33, 13:33, 21:33, múi giờ Asia/Ho_Chi_Minh.
3. Tab **Advanced**: Request method `POST`; thêm Header `X-Job-Key` với giá trị của biến `Jobs__Secret` trên Render.
4. Máy chủ miễn phí cần tới một phút để thức, lâu hơn thời gian trang đó chịu chờ. Tạo thêm một lịch `GET https://<địa chỉ API>/health` chạy **trước ba phút** (07:30, 13:30, 21:30).
5. Làm lại bước 2 tới 4 cho `daily-maintenance` (02:13 mỗi ngày) và `league-settle` (07:23 thứ Hai).
6. Bật thông báo lỗi qua email của trang đó. Hôm sau vào trang quản trị → **Tình trạng**, thấy ba việc có giờ chạy mới là xong.

Không muốn thêm trang ngoài: đặt lịch nhắc **mỗi 50 ngày** vào GitHub → tab Actions → Scheduled jobs → bấm **Enable workflow** nếu thấy dòng báo đã tắt, rồi **Run workflow**.

Tôi chưa thử các bước trên với máy chủ thật, vì không được đổi gì ở đó.

## 2. Thứ có thể hết hạn

| Thứ | Hết hạn hoặc hết mức thì app Windows ra sao | Làm gì trước khi nghỉ |
|---|---|---|
| Mô hình Gemini | Google cho nghỉ một mô hình thì máy chủ tự chuyển sang mô hình kế. Cả ba cùng nghỉ thì Bông báo đang nghỉ và mời học bài khác; bài học không ảnh hưởng | Khi có thư báo của Google: đổi `AiTutor__Models` trên Render, không cần ra bản app mới |
| Khóa Gemini | Như trên | Đừng đặt ngày hết hạn cho khóa |
| Render Free, Neon Free | Hết giờ trong tháng thì máy chủ dừng tới đầu tháng sau. App vẫn học được, tiến độ chờ trên máy rồi tự gửi | Đừng để dịch vụ nào gọi `/health/ready` đều đặn, vì đường đó chạm database |
| Tên miền | Nếu trang web dùng tên miền riêng mà quên gia hạn: trang quyền riêng tư chết, Store có thể gỡ app | Bật tự gia hạn, kiểm tra thẻ còn hạn |
| Địa chỉ API | **Nằm cứng trong gói app.** Đổi địa chỉ là mọi máy đã cài mất kết nối tới khi cập nhật | Đừng đổi tên dịch vụ trên Render |
| SePay | 50 giao dịch miễn phí mỗi tháng. Vượt thì tính phí | Xem mục 3 |
| Brevo | Hết mức thư trong ngày thì mã đặt lại mật khẩu không tới | Không cần làm gì |
| Tài khoản nhà phát triển Microsoft | App vẫn ở Store | Để ý thư từ Partner Center: khảo sát xếp hạng tuổi, thông tin liên hệ. Không trả lời đúng hạn có thể bị gỡ |

## 3. Có nên tắt nạp tiền trong lúc nghỉ không

**Nên tắt, nếu bạn chưa từng chuyển thử bằng tiền thật từ đầu tới cuối, hoặc nếu có lúc cả tuần không xem được trang quản trị.** Đợt này mọi ca chỉ thử với ngân hàng giả. Khoản chuyển sai nội dung luôn cần người gắn tay, và khách sẽ chờ bạn.

Tắt ở trang quản trị → **Tính năng** → `Nạp kim cương` và `Pro và Max` → Tắt, ghi lý do. Có tác dụng trong vài giây, không cần ra bản mới. App ẩn mục nạp; đơn đã chuyển tiền trước đó vẫn được cộng đủ, đã thử.

Nếu vẫn bán: thử gói rẻ nhất một lần bằng tiền thật, và làm xong mục 1.

## 4. Mỗi tháng năm phút

1. Trang quản trị → **Tình trạng**: ba việc định kỳ đều có lần chạy trong 24 giờ (giải đấu: trong 7 ngày), không đỏ.
2. **Nạp tiền**: mục khoản lạc và đơn chờ xem xét đều trống.
3. **Báo cáo vi phạm → câu của AI**: đọc câu mới, đánh dấu đã xem.
4. **Partner Center**: đọc thông báo; xem mục **Health** có số lần app tự đóng tăng không. Bản Store 2.0.0 không gửi lỗi tới Sentry, nên đây là chỗ duy nhất thấy lỗi của nó.
5. Mở app trên máy bạn, gửi Bông một câu. Trả lời được là máy chủ, database và Gemini đều sống.

## Điện thoại: bản thu chưa giữ trong Hộp giọng nói

Trên Windows đã sửa (M23). Android và iOS dùng chung trang này: thu xong chưa bấm Giữ mà rời trang thì tệp còn nằm lại trong máy. Bản sau bỏ hai chỗ `OperatingSystem.IsWindows()` ở `VoiceBoxPage.cs` là xong.

## Bàn phím: thanh tab ở quá xa

Trang Học cho Tab dừng ở từng bài, kể cả bài khóa, nên từ bài đang học tới thanh tab mất 37 lần bấm. Bỏ các bài khóa khỏi đường Tab thì người dùng bàn phím không nghe được lý do khóa. Cách nên làm: phím tắt Ctrl+1 tới Ctrl+5 cho năm tab, và ghi nó trong Cài đặt.
