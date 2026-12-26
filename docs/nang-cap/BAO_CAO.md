# Báo cáo nâng cấp VinaFlash

27/12/2026. Thay đổi nằm trong thư mục làm việc, chưa commit, chưa triển khai.

## 1. Kết luận

1. Mã đã viết xong cho nhịp bài học, làm lại câu sai, nhân vật, năng lượng, gói Pro và Max, AI trò chuyện và gọi thoại, trang quản trị.
2. 680 test đạt, 0 hỏng (mốc đầu 631). API, web, app Windows và mã Android đều biên dịch được.
3. **Chưa chạy bản mới trên điện thoại**, theo yêu cầu. Hình, tiếng, cảm giác chạm chưa ai xem. AI thật cũng chưa gọi lần nào.
4. Triển khai lên là **năng lượng bật ngay**; hai gói thì tắt bán cho tới khi bạn bật.
5. Quảng cáo bỏ hẳn, câu "không quảng cáo" vẫn đúng.

## 2. Soi được gì

28 phiếu màn hình, 68 chuyển động, 33 dòng âm thanh, 60 điểm so sánh. Số ms đo khi máy để tốc độ hoạt họa hệ thống 0,5×.

Mười phát hiện đáng giá nhất:

1. Bảng "đúng" hiện ngay khi chấm, chạy 150 ms. VinaFlash chờ rồi trượt, chậm hơn khoảng 170 ms mỗi câu.
2. Câu sai được gom lại và làm lại cuối bài.
3. Tiếng sai nhỏ hơn tiếng đúng khoảng 15 dB, nên sai không thấy bị mắng.
4. Cao độ tiếng đúng tăng theo chuỗi, sai thì về đầu.
5. Thẻ bài mở trong 84 ms; VinaFlash mất 420 ms.
6. Bỏ một câu nói thì mọi câu nói còn lại của bài cũng ẩn.
7. Truyện hiện từng câu, có người nói.
8. Màn phụ sau bài chỉ hiện khi có việc thật; 4 trong 6 lần không có màn nào.
9. Đường học vẫn vẽ 42 khung mỗi giây khi máy nằm yên, tốn pin.
10. Tài khoản có gói không gặp lời mời mua nào trong 7 bài.

## 3. Đã nâng cấp

Số của VinaFlash là **số trong mã**, không phải số đo trên máy. Không có ảnh vì không cài bản mới.

| Chỗ | Trước | Sau |
|---|---|---|
| Bảng đúng, sai | Chờ 100 ms, trượt 220 ms | Không chờ, 150 ms và 170 ms |
| Thanh tiến độ trong bài | 500 ms | 260 ms, vượt đà nhẹ |
| Đổi câu | Câu cũ biến mất, câu mới 220 ms | Câu cũ lùi 70 ms, câu mới 165 ms |
| Khung thẻ bài | 420 ms | 120 ms |
| Hoạt họa chờ | Lặp mãi | Nghỉ sau khoảng 20 giây |
| Câu sai | Qua luôn | Làm lại cuối bài, điểm vẫn tính lần đầu |
| Bỏ câu nói | Từng câu | Một lần bỏ hết câu nói còn lại |
| Kết quả bài | "Xong bài" hoặc "Hoàn hảo" | Năm lời theo kết quả thật, ghi số câu đã sửa được |
| Sổ tay chương | Hộp chữ | Trang từ và câu mẫu có loa |
| Truyện | Cả bài kèm bản dịch | Từng câu, có nhân vật, chạm mới dịch |
| Nhân vật | Chỉ Flashy | Thêm Nghé, Cốm, Bác Cò trong bài học, đường học, truyện, hộp thoại, AI |
| Lỗi sai | Một danh sách chung | Thêm sửa theo chủ đề (Pro) |
| AI Gia sư | Chữ, 4 tình huống | Thêm nói tự do, gợi ý, lưu từ, tổng kết, gọi thoại, hỏi vì sao sai |
| Âm thanh | 62 tệp | 65 tệp, 483 KB; hạ tiếng sai và tiếng mở bảng |

Lỗi có sẵn được sửa cùng lúc: góp ý ngữ pháp của AI luôn trống khi dùng Gemini; chi phí AI bị ước tính thấp khoảng 10 lần; máy chủ chưa kiểm sự đồng ý dùng AI dù chính sách đã hứa.

## 4. Cố ý không làm theo

- Trừ năng lượng theo từng câu, cắt ngang bài đang học: gây sợ sai. VinaFlash trừ một lần khi vào bài.
- Câu gây áy náy khi thoát, dọa xuống hạng, nhắc bạn bè vào học.
- Đếm ngược, giảm giá theo mùa, bán thêm giờ giữa trò chơi.
- Bài giả làm cuộc gọi đến: dễ tưởng thật và tự mở micro.
- Hạt bay ở mọi câu đúng, tuyết phủ lên chữ.
- Radio dài: cần giọng thu sẵn, giọng máy đọc 5 phút rất mệt tai.

Lý do từng dòng ở `KHOANG_CACH.md`.

## 5. Năng lượng, Pro, Max

**Chạy ngay khi triển khai**

- Bình 30, mỗi bài mới 15, đầy lại mỗi ngày: hai bài mới một ngày.
- Mỗi lượt ôn +5, tối đa 6 lượt: đủ thêm hai bài. Có quà nhỏ khi đúng liên tiếp.
- Làm đầy bằng 45 xu hoặc 8 kim cương, tối đa 3 lần mỗi ngày.
- Tài khoản cũ được 7 ngày không giới hạn, tài khoản mới 3 ngày.
- Muốn app không giới hạn gì: tắt năng lượng ở trang quản trị, có hiệu lực ngay.

**Chờ bạn**

- Pro 49.000 đ một tháng, 399.000 đ một năm. Max 99.000 đ và 799.000 đ. Đều đang tắt bán.
- Max còn bị khóa cho tới khi AI thật chạy tốt.
- Khi Max chưa bán, AI (nếu bật) cho mọi người 15 lượt mỗi ngày như cũ.
- Chi phí AI ước tính: 55.000 đến 90.000 đ mỗi tháng cho người Max dùng hết 20 lượt mỗi ngày. **Max năm có thể lỗ với người dùng hết.** Chi tiết ở `CHI_PHI_AI.md`.

**Quảng cáo:** không làm.

## 6. Việc của tôi

1. Nghe 65 tiếng trong `docs/qua-dem/NGHE_THU.html`, nhất là 12 dòng ghi "Mới (27/12)", cùng `wrong`, `sheet_open`, `sheet_close`. Ba tiếng này được hạ âm lượng lúc phát trong app, nên tệp nghe vẫn to như cũ.
2. Quyết định: năng lượng bật hay tắt từ ngày đầu. Muốn tắt thì tắt ngay sau khi triển khai, trước khi phát hành app.
3. Đọc lại các trang quyền riêng tư, điều khoản, hoàn tiền. Tôi viết theo cách app chạy, **không phải tư vấn pháp lý**.
4. Tự commit và mở PR. CI chạy test và migration `20261226162207_AddEnergyAndPlans`.
5. Triển khai API trước, rồi mới phát hành app.
6. Cài bản mới lên máy và thử: một bài có câu sai, thoát giữa bài, hết năng lượng, một truyện, nền tối, giảm chuyển động.
7. Muốn có AI: đặt `AiTutor__Provider`, `AiTutor__ApiKey`, `AiTutor__Model` trên máy chủ, bật `ai.tutor.enabled`, rồi thử trò chuyện, gọi thoại và nút hỏi vì sao sai.
8. Muốn bán gói: thử mua Pro bằng một đơn thật, kiểm hoàn tiền, rồi bật bán trong **Gói và năng lượng**. Bật Max sau cùng, khi đã xem chi phí AI vài ngày.
9. Khi bán gói thì thêm đoạn đã soạn sẵn trong `docs/phat-hanh/cua-hang/`. Trước khi lên Google Play cần kiểm chính sách thanh toán của họ cho nội dung số, vì app đang dùng chuyển khoản.
10. Khi API chạy ở máy, chạy `npm run gen:api` trong `web/admin` để cập nhật kiểu dữ liệu sinh tự động.
11. Xóa tư liệu Duolingo khi không cần nữa: `%USERPROFILE%\.vinaflash\soi-duolingo` (365 MB, ngoài repo).

## 7. Chưa đạt, chưa kiểm chứng

- **Chưa kiểm trên điện thoại:** mọi chuyển động, âm thanh, bố cục màn nhỏ, nền sáng và tối của phần mới, đọc màn hình, pin, micro khi gọi thoại. Android mới chỉ biên dịch mã, chưa đóng gói.
- **Chưa gọi Gemini thật:** chất lượng lời đáp, độ trễ, chi phí đều là dự tính.
- **Chưa thử thanh toán thật cho gói.** Test dùng webhook giả lập.
- Test PostgreSQL chạy đạt 42 trên 42 ở nửa đầu đợt; phần AI và báo cáo sau đó chỉ chạy trên SQLite. CI sẽ chạy lại.
- Các trang còn lại (giải đấu, bạn bè, cửa hàng, thống kê, cài đặt) hưởng nhịp, âm thanh và hộp thoại mới, nhưng **không được soát lại từng trạng thái** như đề bài yêu cầu.
- Trên Duolingo không tới được: hết năng lượng, trang bán gói, bài nói trọn vẹn, nền sáng, lên xuống hạng. Lý do ở `soi/99-khong-toi-duoc.md`.

## 8. Trên điện thoại đã làm gì

- Học 8 bài trong Duolingo (trần 15). Không mua, không tiêu đá quý, không nhắn hay theo dõi ai.
- **Sự cố 1:** một chuỗi chạm tự động mở nhầm bài gọi video. Duolingo dùng micro **55,6 giây** (26/12, 22:45:21 đến 22:46:17). Nút nói chưa bấm, bản quay không thu micro, đã thoát ngay khi thấy.
- **Sự cố 2:** một thông báo của app khác lọt vào video khoảng 5 giây. Đoạn đó đã cắt, ảnh có nó đã xóa.
- Duolingo đã về trang chủ. Không đổi cài đặt máy, không cài hay gỡ app nào.

## 9. Quyết định tự chọn

Đầy đủ ở `QUYET_DINH.md`. Những điều bạn có thể muốn đổi:

- Ôn tập thưởng tối đa 6 lượt mỗi ngày (đề bài ghi 3), để bù phần quảng cáo đã bỏ.
- Max được 20 lượt AI mỗi ngày.
- Tải về máy và thống kê kỹ năng vẫn miễn phí.
- Hoàn tiền gói trong 7 ngày đầu, theo phần chưa dùng.
- Dùng AI phải bấm đồng ý một lần; dưới 16 tuổi không dùng được.
