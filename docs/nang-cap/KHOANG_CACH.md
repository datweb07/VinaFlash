# Khoảng cách giữa VinaFlash và Duolingo

Cột Duolingo lấy từ số đo trên máy thật (phiếu trong `soi/`, `BANG_CHUYEN_DONG.csv`, `BANG_AM_THANH.csv`). Cột VinaFlash lấy từ **đọc mã nguồn** ngày 26/12/2026, không quay màn hình, theo yêu cầu của chủ dự án. Số ms của Duolingo đo khi máy để tốc độ hoạt họa hệ thống 0,5×.

Xếp theo tác động (5 là nhiều nhất), rồi tới công sức (1 là ít nhất).

| mã | màn | Duolingo làm gì | VinaFlash đang làm gì | chênh lệch | tác động | công sức | quyết định | lý do |
|---|---|---|---|---|---|---|---|---|
| K02 | Bài học | Bảng đúng lên sau 0 ms, chạy 150 ms | Chờ 100 ms rồi trượt 220 ms | Chậm hơn khoảng 170 ms mỗi câu | 5 | 1 | làm | Cảm giác "ăn" ngay khi chạm |
| K01 | Bài học | Câu sai gom lại, làm lại cuối bài | Sai là qua luôn, không gặp lại trong bài | Mất dịp sửa ngay khi còn nhớ | 5 | 3 | làm | Lợi ích học rõ nhất trong cả bảng. Điểm vẫn tính theo lần đầu |
| K05 | Sổ tay chương | Mẫu câu có loa, mẹo ngắn | Hộp thoại chữ mô tả chương | Có nút mà gần như rỗng | 5 | 3 | làm | Nội dung từ vựng và câu mẫu đã có sẵn trong bài |
| K03 | Đường học | Biết còn bao nhiêu lượt học ngay ở đầu trang | Chưa có năng lượng | Thiếu hẳn | 5 | 5 | làm khác | Trừ một lần lúc vào bài, không trừ từng câu, không cắt bài đang học |
| K04 | Hội thoại AI | Nhân vật nói chuyện, gọi thoại, có gói | Có gia sư chữ, 4 tình huống | Thiếu gợi ý, tổng kết, lưu từ, gọi thoại | 5 | 5 | làm | Luyện nói là thứ người học thiếu nhất |
| K07 | Thoát bài | Nhân vật buồn, câu gây áy náy | Hộp thoại đỏ kiểu cảnh báo | Cả hai đều chưa tốt | 4 | 1 | làm khác | Flashy bình thường, hai nút ngang nhau, nói rõ có hoàn năng lượng không |
| K09 | Bài học | Thanh chạy 100–180 ms, vượt đà 9–13% | 500 ms, đều đều | Thanh chạy xong khi người học đã bấm tiếp | 4 | 1 | làm | Rút ngắn và cho vượt đà nhẹ |
| K11 | Kết quả | Thẻ cách nhau 0,5–0,75 s, nốt lên dần | Ba ô nối nhau, nốt lên dần, chạm là bỏ qua | Gần như ngang | 4 | 1 | làm | Chỉ rút nhịp để tổng dưới 2,5 s |
| K14 | Bài nói | Bỏ một câu nói thì ẩn mọi câu nói còn lại | Bỏ từng câu, có giới hạn lượt | Ở chỗ đông phải bấm nhiều lần | 4 | 1 | làm | Câu nghe đã làm đúng kiểu này, câu nói thì chưa |
| K15 | Đường học | Thẻ bài mở 84 ms | Bật ra 420 ms | Chậm gấp năm | 4 | 1 | làm | Thao tác gặp mỗi lần học |
| K08 | Bài học | Câu mới 235 ms, câu cũ trượt ra cùng lúc | Câu mới trượt 40 dp, 220 ms, câu cũ biến mất | Đổi câu như chớp | 4 | 2 | làm khác | Câu cũ mờ và lùi nhanh, câu mới trượt vào; không chụp ảnh câu cũ để khỏi tốn bộ nhớ |
| K10 | Truyện | Từng dòng hiện ra, câu hỏi xen giữa | Cả bài hiện một lúc kèm bản dịch | Dễ đọc bản dịch trước | 4 | 3 | làm | Hiện từng dòng, dịch chỉ hiện khi chạm |
| K12 | Hết lượt học | Chưa thấy (tài khoản có gói) | Chưa có | Không so được | 4 | 3 | làm khác | Nói khi nào đầy lại; ôn miễn phí to bằng nút trả xu |
| K06 | Bài học | Nhân vật nói câu hỏi, có nét mặt | Câu gốc chỉ là chữ | Bài khô | 4 | 4 | làm | Ba bạn đồng hành tự vẽ, có giọng riêng |
| K13 | Gói trả phí | Nhãn gói ở mục thuộc gói | Chưa có gói | Thiếu | 4 | 5 | làm khác | Tắt bán mặc định; không đếm ngược, không giảm giá giả |
| K17 | Đường học | Ánh lướt trên nút mỗi 1,98 s, mãi mãi | Mỗi 2,6 s, mãi mãi | Cả hai tốn pin | 3 | 1 | làm khác | Lướt hai lần rồi thôi |
| K19 | Bài học | Tiếng sai nhỏ hơn tiếng đúng 15 dB | Tiếng sai bằng 0,7 tiếng đúng, tức 3 dB | Sai nghe như bị mắng | 3 | 1 | làm | Hạ tiếng sai |
| K22 | Luyện tập | Mục không tốn năng lượng nằm lẫn | Không nói gì về năng lượng | Người hết lượt không biết đi đâu | 3 | 1 | làm | Ghi "+5 năng lượng" ở đầu trang Luyện tập |
| K27 | Bài học | Chờ phản hồi rồi mới có tiếng, trễ 137 ms | Tiếng kêu ngay khi chấm | Ta nhanh hơn | 3 | 1 | bỏ | Nghe ngay tốt hơn, giữ |
| K28 | Bài học | COMBO từ câu thứ hai, thanh vàng từ câu năm | Giống vậy, thêm lời mừng ở 5 và 10 | Ngang | 3 | 1 | bỏ | Đã có |
| K29 | Bài học | Cao độ tiếng đúng tăng theo chuỗi | Có năm bậc | Ngang | 3 | 1 | bỏ | Đã có |
| K30 | Bài học | Lỗi chính tả nhỏ vẫn đúng, giữ chuỗi | "Gần đúng", giữ chuỗi, gạch chân chỗ khác | Ta rõ hơn | 3 | 1 | bỏ | Giữ màu hổ phách riêng |
| K32 | Bài học | Cảnh khen riêng chen giữa bài, 1 trong 2 lần | Flashy ló ra ở câu 5, bay ngang ở câu 10, không chặn nút | Ta không ngắt nhịp | 3 | 1 | bỏ | Giữ cách không chặn |
| K37 | Sau bài | 0–2 màn phụ, chỉ khi có việc thật | Tối đa 4 màn, chỉ khi có việc thật | Ngang | 3 | 1 | bỏ | Đã đủ; mọi màn chạm là qua |
| K60 | Giảm chuyển động | Không thử | Có, hiện thẳng trạng thái cuối | Ta có | 3 | 1 | bỏ | Giữ và áp dụng cho phần mới |
| K18 | Đường học | 42 khung mỗi giây khi máy đứng yên | Vòng xung và linh vật lặp mãi khi đang thấy | Tốn pin | 3 | 2 | làm khác | Dừng sau khoảng 20 giây, mở lại trang thì chạy tiếp |
| K20 | Bài học | Đúng liên tiếp có lúc tặng lại năng lượng | Chưa có | Thiếu | 3 | 2 | làm | Quà nhỏ, có trần, máy chủ kiểm |
| K21 | Đường học | Bốn ô ở đầu trang, không nền | Ảnh đại diện, lửa, xu, kim cương | Cần thêm bình năng lượng | 3 | 2 | làm khác | Gộp xu và kim cương vào một ô để không chật |
| K24 | Lỗi sai | Ôn lỗi theo chủ điểm (gói) | Ôn lỗi chung, miễn phí | Thiếu nhóm theo chủ điểm | 3 | 2 | làm | Ôn lỗi chung vẫn miễn phí |
| K52 | Cửa hàng | Mua lại lượt học | Chưa có | Thiếu | 3 | 2 | làm | Bằng xu hoặc kim cương, nói rõ còn mấy lần hôm nay |
| K59 | Chuyển động | Một bộ nhịp thống nhất | Có bộ nhịp, còn số viết tay rải rác | Dễ lệch dần | 3 | 2 | làm | Đưa nhịp bài học vào `design/tokens.json` |
| K16 | Đường học | Nhân vật có cảnh riêng ở khúc lượn | Chỉ có Flashy | Ít thay đổi | 3 | 3 | làm | Dùng lại ba bạn đồng hành |
| K23 | Chuỗi ngày | Ngày được cứu hiện riêng | Có khiên, có lịch; mất chuỗi thì thôi | Không sửa được chuỗi vừa đứt | 3 | 3 | làm | Quyền của gói, khiên miễn phí giữ nguyên |
| K25 | Giải thích | Nút giải thích câu trả lời (gói) | Có lời giải soạn sẵn, miễn phí | Không hỏi thêm được | 3 | 3 | làm | Lời giải sẵn vẫn miễn phí, AI chỉ thêm phần hỏi sâu |
| K26 | Bài nghe | Loa đọc, chữ sáng theo tiếng | Câu trong bài học, thẻ ôn và AI đã sáng từng từ khi đọc | Ngang | 3 | 1 | bỏ | Đã có (`SpokenLabel`); lần đọc mã đầu bỏ sót |
| K53 | Radio | Chương trình nghe dài | Không có | Thiếu | 3 | 5 | bỏ | Cần giọng thu sẵn; giọng máy đọc 5 phút rất mệt tai |
| K31 | Bài học | Câu đúng thường có mây, hạt bay | Cánh sen ở mép bảng | Khác kiểu | 2 | 1 | bỏ | Nhiều hạt ở mọi câu làm loãng lúc đáng mừng |
| K33 | Xếp từ | Từ bay 155 ms, để lại ô xám | Bay 120 ms, để lại ô xám | Ngang | 2 | 1 | bỏ | Đã đủ |
| K34 | Xếp từ | Từ đáp xuống im lặng | Kêu lúc chạm, đáp im | Ngang | 2 | 1 | bỏ | Đã đủ |
| K38 | Sau bài | Tắt được màn sự kiện | Không tắt được | Thiếu lựa chọn | 2 | 1 | làm | Một công tắc trong Cài đặt |
| K39 | Kết quả | Gọi kết quả thấp là "tốt", lâu là "kiên trì" | Chỉ có "Xong bài" và "Hoàn hảo" | Ít khen đúng việc | 2 | 1 | làm khác | Lời khen dựa trên số thật, không gọi điểm thấp là tuyệt vời |
| K42 | Thanh tab | Không có chữ dưới tab | Có chữ | Ta rõ hơn | 2 | 1 | bỏ | Người mới khỏi đoán |
| K44 | Trang chuỗi | Khoảng 250 ms màn trống khi tải | Khung xương rồi tới nội dung | Ta tốt hơn | 2 | 1 | bỏ | Giữ |
| K45 | Giải đấu | Dọa xuống hạng | Có vùng xuống hạng, không nhắc dọa | Ta nhẹ hơn | 2 | 1 | bỏ | Giữ |
| K46 | Nhiệm vụ | Nhiệm vụ cùng bạn đứng trên | Nhiệm vụ hằng ngày đứng trên | Ta đúng thứ tự hơn | 2 | 1 | bỏ | Giữ |
| K49 | Cửa hàng | Giảm giá theo mùa đặt đầu trang | Không giảm giá | Ta sạch hơn | 2 | 1 | bỏ | Không tạo gấp gáp giả |
| K54 | Phát âm | Bảng âm, luyện từng âm | Có bảng âm và trò nghe phân biệt | Ngang | 2 | 1 | bỏ | Đã có |
| K55 | Thẻ từ | Lật thẻ, tự chấm | Có, theo lịch ôn SM-2 | Ta sâu hơn | 2 | 1 | bỏ | Đã có |
| K58 | Tải về máy | Theo gói | Gói đọc tải được, miễn phí | Ta rộng hơn | 2 | 1 | làm khác | Giữ những gì đang miễn phí, không khóa lại |
| K35 | Xếp từ | Gần đúng thì sửa tại chỗ | Tính sai, làm lại cuối bài (K01) | Khác | 2 | 2 | làm khác | K01 đã cho làm lại, thêm luật nữa gây rối |
| K56 | Hồ sơ | Kỷ lục cá nhân tách khỏi giải thưởng | Huy hiệu và chuỗi bạn | Thiếu kỷ lục | 2 | 2 | bỏ | Số liệu đã ở trang Thống kê, thêm nữa là trùng |
| K36 | Câu gõ | Sai cả câu thì lượt làm lại chỉ điền một chỗ | Chưa có làm lại | Khác | 2 | 3 | làm khác | Làm lại y nguyên: dễ hiểu, không cần soạn thêm nội dung |
| K40 | Đường học | Mỗi chương một màu | Hai màu xen kẽ | Ít màu | 2 | 3 | bỏ | Hai màu đã qua kiểm tương phản sáng, tối; thêm màu phải soát lại cả bộ |
| K50 | Cửa hàng | Rương miễn phí sớm và tối | Rương cuối chương, quà sự kiện | Ít lý do ghé | 2 | 3 | bỏ | Ép mở app theo giờ; ôn tập nhận năng lượng đã là lý do tốt hơn |
| K57 | Huyền thoại | Làm lại cửa ở mức khó | Có "học lại" | Thiếu mức khó | 2 | 4 | bỏ | Cần kho câu khó riêng mới có ý nghĩa |
| K43 | Chuyển trang | Đổi tab, mở bảng đều im | Bảng có tiếng rất nhỏ | Khác | 1 | 1 | làm khác | Hạ tiếng mở và đóng bảng thêm nữa |
| K41 | Đường học | Tuyết rơi phủ lên chữ | Không có | Ta sạch hơn | 1 | 2 | bỏ | Che chữ, tốn pin |
| K47 | Bạn bè | Nút nhắc bạn vào học | Không có | Khác | 1 | 2 | bỏ | Làm phiền người khác |
| K48 | Đường học | Bài giả làm cuộc gọi đến | Không có | Khác | 1 | 2 | bỏ | Dễ tưởng thật, tự mở micro khi chưa sẵn lòng |
| K51 | Cửa hàng | Bán thêm giờ trong trò tính giờ | Không có trò tính giờ | Khác | 1 | 4 | bỏ | Áp lực thời gian, bán ngay lúc đang chơi |

Tổng 60 dòng: 33 làm hoặc làm khác theo cách của mình ngay trong đợt này, còn lại là đã ngang, đã tốt hơn, hoặc cố ý bỏ với lý do ghi ở trên.
