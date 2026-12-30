# Chi phí AI ước tính

Đây là **phép tính từ độ dài lời nhắc trong mã**, chưa phải số đo: chưa có lượt gọi Gemini thật nào trong đợt này. Tỉ giá lấy tròn 26.300 đ một USD.

Giá Gemini 3.6 Flash gói trả phí: 1,50 USD mỗi triệu token vào, 7,50 USD mỗi triệu token ra, tính cả phần "nghĩ". Tới 31/12/2026 đang giảm một nửa. Các bản trang giá tìm được không khớp nhau hoàn toàn, nên xem lại [trang giá](https://ai.google.dev/gemini-api/docs/pricing) trước khi bán.

| Một lượt | Token | USD |
|---|---|---|
| Vào: lời nhắc khoảng 500, 10 câu gần nhất khoảng 300 | 800 | 0,0012 |
| Ra: lời đáp, góp ý, gợi ý, phần nghĩ | 300 đến 600 | 0,0023 đến 0,0045 |
| **Tổng** | | **0,0035 đến 0,0057** |
| Xấu nhất, chạm trần 1.200 token ra | 2.000 | 0,0102 |

| Một người Max mỗi tháng | Số lượt | Chi phí |
|---|---|---|
| Dùng vừa, 5 lượt mỗi ngày | 150 | 14.000 đến 22.000 đ |
| Dùng hết 20 lượt mỗi ngày | 600 | 55.000 đến 90.000 đ |
| Nếu nâng lên 60 lượt và dùng hết | 1.800 | 166.000 đến 270.000 đ, **lỗ** |

- Max tháng thu 99.000 đ: 20 lượt là vừa đủ. Max năm thu khoảng 66.600 đ mỗi tháng: người ngày nào cũng dùng hết **có thể lỗ**. Đa số không dùng hết, nhưng chưa có số thật để biết.
- Trần toàn hệ thống 5 USD mỗi ngày đủ khoảng 880 đến 1.430 lượt, tức 44 đến 71 người dùng hết 20 lượt. Bán nhiều hơn thì phải nâng, không thì người đã trả tiền bị báo hết lượt.
- Trang quản trị, mục **Gói và năng lượng**, có chi phí ước tính mỗi người trong 14 ngày. Xem số đó sau tuần đầu rồi chỉnh.
- Gói miễn phí của Gemini không tốn tiền nhưng hạn mức thấp và Google được dùng nội dung để cải thiện sản phẩm. Bán Max thì nên dùng gói trả phí.

## Từ 1.8.0: gói miễn phí, ba mô hình (30/12/2026)

Máy chủ gọi lần lượt ba mô hình của Google AI Studio. Mô hình đầu hết lượt, chậm quá 4 giây hay báo lỗi thì chuyển sang mô hình sau, người học không thấy gì.

| Thứ tự | Mô hình | Lượt mỗi phút | Lượt mỗi ngày |
|---|---|---|---|
| 1 | `gemini-helium` | 5 | 20 |
| 2 | `gemini-3.5-flash-lite` | 15 | 500 |
| 3 | `gemini-3.1-flash-lite` | 15 | 500 |
| **Cộng** | | **35** | **1.020** |

- Hạn mức tính cho **cả app**, không phải mỗi người, và làm mới lúc 0 giờ theo giờ California: 15 giờ ở Việt Nam, mùa hè là 14 giờ.
- 1.020 lượt mỗi ngày nghĩa là: 68 người dùng hết 15 lượt, 51 người dùng hết 20 lượt, hoặc khoảng 200 người nói chuyện 5 lượt.
- Hỏi Flashy, nhập vai và Bông dùng chung số lượt này.
- 35 lượt mỗi phút đủ cho khoảng 10 người nói chuyện cùng lúc, mỗi người ba đến bốn câu một phút.
- Cả app hết lượt thì Bông "đi ngủ", ghi giờ có lượt mới và mời học bài khác. Trang quản trị, mục **AI Gia sư**, có số lượt đã dùng của từng mô hình.
- Chi phí bằng 0. Đổi lại Google được dùng câu chữ để cải thiện sản phẩm và có thể có người đọc: app đã nói rõ điều này trước khi xin đồng ý.
- Điều khoản của Gemini API đòi người dùng đủ 18 tuổi, nên app hỏi năm sinh trước.
- Đông người hơn thì chuyển dự án Google sang gói trả phí rồi sửa hạn mức trong `AiTutor__Models`. Không tạo nhiều dự án hay nhiều khóa để có thêm lượt: trái điều khoản.
