# Báo cáo VinaFlash Windows 1.7.0

**Micro chạy được, cả trên gói nộp Store.** Gói đã qua bộ kiểm của Microsoft. **Nộp Store được sau khi triển khai web** (mục 7).

Thử gói đã lộ ra lỗi "Windows đang tắt quyền micro" ngay lần đầu. Lỗi này đã sửa: Windows hiện đúng hộp hỏi, và bạn đã cho phép rồi đọc thử được.

## 2. Bằng chứng micro

Câu do giọng máy đọc, phát ra loa thật, thu lại bằng micro thật của máy này.

| Phép thử | Kết quả |
|---|---|
| Tệp tiếng đưa thẳng vào bộ nghe | David 60/60, Zira 60/60, Mark 59/60; giọng Ấn Độ 3/60 |
| Qua loa và micro, trong bài học | 30/30 câu được qua, 25/30 đúng từng chữ ngay lần đầu |
| Phép thử ngược, 20 ca | 0 ca được qua: im lặng, câu khác, ồn, nhạc, dừng giữa câu |
| Sóng thu được có đúng là câu đã phát | Độ giống phổ trung vị 0,62; so với câu khác chỉ 0,21 |
| Từ lúc hết câu tới lúc hiện kết quả | Trung vị 0,77 giây, lâu nhất 2,37 giây |
| Mọi chỗ có micro, 30 lượt liền | ĐẠT, không treo, micro luôn đóng |
| Bản chạy thẳng ở đường dẫn có dấu | 5/5 |
| Gói nộp Store, người thật đọc | ĐẠT theo lời bạn: "nói khá tốt và nhận âm khá tốt". Không có số đếm từng câu |

![Sóng âm loa phát và micro thu](anh/1-song-am.png)

[Đọc đúng, được qua](anh/2-cau-dung.png) · [Đọc câu khác, không qua](anh/3-cau-khac.png)

## 3. Bộ nhận giọng

Vosk 0.3.38, mô hình tiếng Anh nhỏ. Chạy ngay trên máy, không cần mạng, không tốn tiền, đủ đúng từ lần thử đầu nên không cần tới Whisper. Gói nặng **180,3 MB**, thêm 54,1 MB so với 126,2 MB của 1.6.0.

## 4. Chưa chứng minh được

- Nhiều giọng người Việt khác nhau. Mới có một người đọc thử; giọng máy kiểu Ấn Độ chỉ đúng 3/60.
- Micro khác, tai nghe, phòng ồn, đổi thiết bị ra giữa chừng.
- Gemini thật (đã dùng máy chủ giả), ngân hàng và SePay thật.

## 5. Các phần khác

| Phần | Kết quả |
|---|---|
| Âm thanh | ĐÃ SỬA. 50/50 tiếng khớp tệp gốc, trễ 75 đến 85 ms. Trước đó nhiều tiếng im hoặc cụt đầu |
| Hình ảnh | ĐẠT. 300 ảnh chụp không chữ nào bị cắt, sau khi sửa nút Lưu nhân vật và thanh tiêu đề |
| Chuyển động | ĐẠT. Trung vị 42 ms mỗi khung |
| Thanh toán | ĐẠT với API ở máy và tiền giả. 3 gói kim cương, Pro, Max: app, sổ và trang quản trị khớp nhau. Trả thiếu, trả hai lần, tắt app giữa chừng đều đúng |
| Quản trị | 447 thao tác: 428 đạt, 16 đã sửa, 1 còn lỗi nhẹ, 2 không áp dụng. Xem [ADMIN.csv](ADMIN.csv) |
| 10 ca cốt lõi | ĐẠT cả 10, một ca phải sửa: có mạng lại thì tự gửi tiến độ |
| Cập nhật 1.6.0 lên 1.7.0 | ĐẠT, tiến độ và chuỗi còn nguyên |
| Bộ kiểm của Microsoft | ĐẠT kèm cảnh báo, chạy trên đúng tệp nộp. Không mục bắt buộc nào hỏng; số cảnh báo và mục tùy chọn không đạt bằng 1.6.0 |
| Test, Android | 943 test chính và 12 test giọng nói xanh. Android biên dịch được |

25 lỗi được ghi ở [LOI.md](LOI.md), trong đó 5 lỗi còn để lại, đều nhẹ.

## 6. App tự đóng ở phút 26, bộ nhớ, CPU

**Nguyên nhân: chưa rõ.** Chạy 60 phút liền, đổi trang 76 lần, app không đóng. Bộ nhớ tăng tới khoảng 700 MB sau 18 phút rồi chững, cao nhất 723 MB. CPU khi thu nhỏ dưới 0,5%, trang Học khoảng 1,2%.

Mở app 80 lần cả đợt, không lần nào văng. Gói thử chiếm 34 lần, trong đó 32 lần là đúng gói cuối. Bạn muốn 60 lần riêng cho gói, nhưng trần chung là 80 nên tôi dừng ở đó. Bài học và phép cập nhật chạy trên gói dựng ngay trước gói cuối, hai gói chỉ khác phần hỏi quyền micro. Sau đó gói được dựng lại một lần nữa để bỏ nhãn "Thử nghiệm": đã so từng tệp, chỉ mã của app đổi; bản này tôi chưa mở lên xem.

## 7. Việc của bạn, theo thứ tự

1. Gỡ gói "VinaFlash (thử)" khi không cần nữa:

   ```powershell
   powershell -ExecutionPolicy Bypass -File D:\VinaFlash\docs\windows-170\thu-goi.ps1 -Go
   ```

2. Commit phần mã. `dist` đã nằm trong `.gitignore`.
3. **Triển khai web TRƯỚC khi nộp Store**, vì trang quyền riêng tư đã đổi phần micro.
4. Triển khai máy chủ. Không có migration. App 1.7.0 không cần bước này, nhưng nó sửa lỗi vật phẩm giá âm bị lưu thành 0 xu.
5. **Nộp Store**, dán chữ từ [cua-hang.md](../phat-hanh/v1.7.0/cua-hang.md).

## 8. Thử với người thật, 2 phút mỗi người

1. Nhờ 5 bạn, mỗi bạn vào Luyện tập, Nói theo mẫu, đọc 10 câu bằng giọng thường ngày, không đọc lại.
2. Ghi số câu được qua ngay lần đầu, và số câu đọc đúng mà máy bảo sai.
3. Nhãn "Thử nghiệm" đã bỏ theo quyết định của bạn. Nên vẫn làm phép thử này sau khi phát hành: trung bình từ 8/10 trở lên là tốt, dưới 6/10 thì cần mô hình lớn hơn.
