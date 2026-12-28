# Các chức năng tắt mở được

Danh mục nằm trong mã: `src/VinaFlash.Infrastructure.Server/Features/FeatureCatalog.cs`. Mỗi công tắc nối với một chỗ chặn thật trên máy chủ, có hiệu lực trong một phút. Bị chặn thì máy chủ trả 403, mã `FEATURE_OFF`, kèm một câu tiếng Việt ngắn.

Cột "App 1.4.1 hiện gì" có được từ việc **đọc mã app**, chưa bấm thử trên máy thật.

| Công tắc | Chỗ bị chặn | App 1.4.1 hiện gì khi tắt |
|---|---|---|
| AI Gia sư | `POST api/ai-tutor/sessions`, `.../messages`, `.../practice-drill` | Ẩn mục Gia sư. Đang trò chuyện dở thì thấy câu "Gia sư đang tạm nghỉ" |
| Giải thích câu sai | `POST api/ai-tutor/explain` | Flashy trả lời bằng câu "đang tạm nghỉ" |
| Chấm phát âm trên mây | `POST api/speaking/assess` | Không đổi gì: app 1.4.1 chưa gọi địa chỉ này, luyện nói chấm ngay trên máy |
| Năng lượng | Luật năng lượng trả về "tắt" | Ẩn thanh năng lượng, học không giới hạn |
| Tim | Cờ tim trả về "tắt" | Trả lời sai không trừ tim |
| Nạp kim cương | `POST api/payments/orders` với gói kim cương | Trang nạp ghi "tạm đóng" |
| Bán Pro và Max | `POST api/payments/orders` với gói Pro, Max | Ẩn phần mua gói. Người đang có gói vẫn dùng tiếp |
| Dùng thử Pro | `POST api/plans/trial` | Ẩn lời mời dùng thử |
| Mua vật phẩm | `POST api/shop/purchase` | Hộp thoại báo cửa hàng tạm nghỉ, không trừ xu |
| Đổi quà sự kiện | `POST api/events/{id}/shop/purchase` | Hộp thoại báo quầy tạm nghỉ, không trừ điểm |
| Lời mời kết bạn | `POST api/friends/requests` | Hộp thoại báo tạm nghỉ |
| Tặng quà | `POST api/friends/gifts/send` | Hộp thoại báo tạm nghỉ. Quà đã nhận vẫn mở được |
| Nhắc bạn học | `POST api/friends/streaks/{id}/nudge` | Hộp thoại báo tạm nghỉ |
| Thả cảm xúc | `POST api/feed/{id}/reactions` | Tim trở về như cũ, app báo **nhầm** là lỗi mạng. Không mất gì |
| Thông báo đẩy | Chỗ gửi Firebase | Không có thông báo từ xa. Hộp thư và lời nhắc trên máy vẫn chạy |
| Đăng ký mới | `POST api/auth/register` | Báo ngay trong form. Học không cần tài khoản vẫn được |
| Form góp ý trên web | `POST api/feedback` | Không liên quan tới app. Trang góp ý chỉ còn địa chỉ email |
| Câu học thử trên web | Web tự ẩn | Không liên quan tới app |
| Dạy Nghé | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: ẩn hẳn, dữ liệu còn nguyên |
| Truyện lớn theo bạn | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: ẩn hẳn, dữ liệu còn nguyên |
| Chuyện thật sắp tới | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: ẩn hẳn, dữ liệu còn nguyên |
| Sổ làm được | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: ẩn hẳn, dữ liệu còn nguyên |
| Tra nhanh | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: Bỏ mục trên bảng chọn chữ Android, ngừng phím tắt Windows |
| Từ bạn đã biết | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: Người mới vào thẳng bài đầu tiên |
| Máy nghe thành gì | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: ẩn hẳn, dữ liệu còn nguyên |
| Tai thật | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: ẩn hẳn, dữ liệu còn nguyên |
| Trở lại không phải từ đầu | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: ẩn hẳn, dữ liệu còn nguyên |
| Hộp giọng nói | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: ẩn hẳn, dữ liệu còn nguyên |
| Hai người một máy | App tự ẩn | Không liên quan: app 1.4.1 chưa có. App 1.5.0: ẩn hẳn, dữ liệu còn nguyên |
| Gõ chen tiếng Việt | Lời dặn gửi AI | Không liên quan: app 1.4.1 chưa có. App 1.5.0: Ô nhắn chỉ mời gõ tiếng Anh. Máy chủ không thêm lời dặn về câu trộn |

## Dùng lại khóa cũ

`ai.tutor.enabled`, `ai.tutor.emergency_disabled`, `speakingSettings`, `energyRules`, `heartsEnabled`, `notifications.fcm.enabled` vẫn là nơi duy nhất giữ trạng thái bật tắt. Nhóm người dùng và giờ hẹn nằm ở khóa `feature.<mã>`.

Nạp tiền còn phụ thuộc biến `Payment__Enabled` trên Render. Công tắc chỉ tạm dừng thêm, không bật thay biến đó được.

## Không có công tắc, và vì sao

| Chức năng | Lý do |
|---|---|
| Học bài, lưu tiến độ, đồng bộ | Tắt là mất tiến độ hoặc app gửi lại mãi |
| Đăng nhập, làm mới phiên | Khóa người dùng khỏi app |
| Xóa tài khoản, tải dữ liệu về | Quyền của người dùng, cửa hàng bắt buộc có |
| Chặn người, báo cáo vi phạm | Cần cho an toàn |
| Webhook SePay, đối soát, nút "Tôi đã chuyển" | Tiền đã vào thì phải được cộng |
| Mua thêm năng lượng | Tắt Năng lượng là đủ. Tắt riêng nút mua thì người hết năng lượng bị kẹt |
| Mở quà đã nhận | Quà đã thuộc về người nhận |
