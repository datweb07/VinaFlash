# Quyết định, đợt 1.7.0

| Chỗ chưa rõ | Chọn | Vì sao |
|---|---|---|
| Bộ nhận giọng | Vosk 0.3.38, mô hình `small-en-us-0.15` | Chạy trong máy, trả lời trong 1,3 đến 1,7 giây, đủ đúng ngay từ lần thử đầu nên không cần tải Whisper |
| Mô hình đi kèm hay tải sau | Đi kèm gói | Dùng được ngay và khi mất mạng. Tệp được kiểm mã SHA-256 lúc dựng |
| Bộ nhớ của mô hình | Nạp khi vào chỗ luyện nói, nhả sau 3 phút không dùng | Đo được 637 MB lúc nạp, 508 MB sau khi nhả |
| Mức "đúng" của câu nói | Khớp 70% trở lên | Giữ mức đang dùng trên Android |
| Máy có biết trước đáp án không | Không, trừ "Máy nghe bạn thành gì" | Biết trước đáp án thì đọc sai cũng được khen. Trang phân biệt từ chỉ cho máy chọn trong nhóm từ, các từ ngang nhau |
| Lời khen | "Máy nghe khớp 85% câu mẫu", không ghi "phát âm" | App chỉ biết máy nghe ra chữ gì |
| Nhãn "Thử nghiệm" | Ban đầu có, đã bỏ trước khi nộp | Bạn đọc thử trên gói và thấy nghe tốt. Vẫn giữ câu "máy nghe thành...", vì bộ nghe không chấm phát âm |
| Không nói được | Sau hai lượt không khớp thì mời gõ, luôn có Bỏ qua | Không ai bị kẹt vì micro |
| Chuyển sang app khác lúc đang nghe | Vẫn nghe tiếp, tối đa 12 giây. Thu nhỏ thì tắt micro ngay | Người học có thể liếc sang ghi chú |
| Nút dừng nghe | Chỉ mở trên Windows | Android và Apple giữ cách chạy cũ vì đợt này không thử lại |
| Phát hiệu ứng trên Windows | Tự trộn, tệp `.wav` riêng, thêm khoảng 3 MB | Là cách duy nhất đo được đủ 50 tiếng, không cụt đầu |
| Bấm "Nghe từ" khi đang đọc | Đọc lại từ đầu, chỉ trên Windows | Như trên |
| Test bộ nhận giọng | Dự án riêng `tests/VinaFlash.Speech.Tests` | Cần Windows và mô hình 40 MB, không bắt bộ test chính phải kéo theo |
| Trang quản trị thử bằng gì | Edge chạy ẩn, hồ sơ trình duyệt riêng | Không đụng hồ sơ trình duyệt của bạn, không phải tải thêm |
| Phòng có người lúc thử micro | Thu ngắn, xóa bản thu sau mỗi lượt | Chỉ giữ số liệu và hình sóng âm |
| Sửa câu báo và chặn dữ liệu xấu ở máy chủ | Có sửa, nhưng app không phụ thuộc | 1.7.0 phải chạy được với máy chủ đang có |
| Hỏi lại công tắc tính năng | 10 phút một lần, chỉ trên máy tính | Máy tính hay để app mở nhiều ngày. Điện thoại giữ cách cũ |
| Gửi lại tiến độ khi máy chủ trục trặc | 30 giây, 2, 5, 15 phút rồi thôi, chỉ trên máy tính | Đủ để máy chủ ngủ kịp dậy, không gõ cửa mãi |
| Thử lại đúng cảnh mất mạng | Tắt API ở máy, không ngắt mạng của máy | Ngắt mạng là đổi cài đặt Windows |
| Hộp hỏi quyền micro của Windows trên gói thử | Không bấm, để bạn bấm | Bấm Có là đổi quyền micro, việc bạn đã dặn không làm |
| Số lần mở app | Dừng ở 80, gói thử được 34 lần | Trần chung 80 lần quan trọng hơn mốc 60 lần riêng cho gói |
| Kịch bản đăng ký gói thử | Để lại `thu-goi.ps1` | Bạn cần nó cho bước thử micro cuối cùng |
