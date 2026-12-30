# Báo cáo đợt MCP

30/12/2026. Chưa commit gì, chưa đổi số phiên bản, chưa đụng máy chủ thật.

## 1. Ba dòng đầu

- **Người học được gì:** Hơn 600 câu và từ trong khóa có giọng đọc tự nhiên (1.040 bản thu, tính cả bản đọc chậm), nghe được cả khi mất mạng. 100 trong 200 từ có tranh. Câu làm sai trong bài học giờ vào Sổ lỗi sai.
- **App nặng thêm:** 5,9 MB trên Android (35,3 → 41,2 MB, tức 17%), gần như toàn bộ là giọng đọc. Trong trần 6 MB của đề, nhưng vượt mốc 10% chung.
- **Chặn phát hành:** không có lỗi nào chặn trên Windows và web. Bản Android dựng được và sạch, nhưng **chưa chạy trên điện thoại**, theo ý bạn. Phải đưa API mới lên thì Sổ lỗi sai mới có tác dụng.

## 2. MCP

| MCP | Đã dùng làm gì | Kết quả | Giữ |
|---|---|---|---|
| `stitch` | Phác bố cục, chỉ gửi lời mô tả | 8 bản phác, thành 3 trang dựng lại | Giữ |
| `chrome-devtools` | Đo web | Điểm và số tốc độ ở mục 5 | Giữ |
| `vinaflash` | Mở, đọc màn và nhật ký app thử trên điện thoại thật | Chạy đúng. Lộ một lỗi: xin 15 dòng nhật ký trả hơn trăm dòng, đã sửa | Giữ |
| `playwright`, `blender`, `winapp`, `mobile-mcp`, `maestro`, `devflow`, `microsoft-learn` | Không cho ra gì mà lệnh thường không làm được | Không | Đã gỡ, lý do ở [CAI_DAT.md](CAI_DAT.md) |
| `sentry`, `lottiefiles` | Không dùng, theo ý bạn | Không | Đã gỡ |

Giọng đọc, tranh, hình 3D và hoạt ảnh làm bằng kịch bản trong `tools/`, không qua MCP.

## 3. Giọng đọc

- 1.040 tệp, 5,27 MB. Không tệp nào hỏng, rỗng hay vỡ tiếng.
- Máy nghe (Vosk) hiểu khác khoảng 39 tệp. Phần lớn là câu nuốt âm cố ý như "Whatcha doin'", và từ ngắn đọc chậm như *meat, hotel, tea, hot*.
- **Bạn cần nghe 40 tệp khó nhất:** mở [nghe-thu.html](nghe-thu.html) bằng trình duyệt. Máy không thay được tai người ở đây.
- Đo trên Windows: lần đọc đầu sau khi mở app 0,97 giây, các lần sau khoảng 0,2 giây. Trên Android chưa đo.
- Truyện và lời Bông vẫn dùng giọng của máy. Đổi lại giọng máy được trong Cài đặt.

## 4. Tranh

100 trên 200 từ, thêm 12 bìa truyện, 349 KB. Từ trừu tượng để trống vì tranh gượng dễ làm hiểu sai. Xem một lượt ở [tranh.png](tranh.png).

## 5. Kiểm thử

| Phần | Kết quả |
|---|---|
| Test .NET | 1.052/1.052 ĐẠT (lúc đầu 1.016) |
| Web | Kiểm kiểu sạch, 18/18 test, N01–N18 ĐẠT |
| Chín kịch bản chính trên app Windows | ĐẠT, mỗi cái ba lần liền. [Bảng](MUOI_KICH_BAN.csv). Kịch bản thứ mười, đổi ngôn ngữ, KHÔNG ÁP DỤNG vì app chỉ có tiếng Việt |
| 65 ca "CHƯA THỬ" của đợt trước | **42 ĐẠT**, 23 còn CHƯA THỬ. [Bảng](MA_TRAN.csv) |
| Bố cục 46 trang: sáng, tối, chữ to 1,3 lần, màn 360×640 | Một lỗi, ĐÃ SỬA |

**So với 1.8.0:**

| | 1.8.0 | Bây giờ |
|---|---|---|
| Windows: mở app | 1,54 giây | 1,63 giây (+6%) |
| Windows: bộ nhớ | 194 MB | 194 MB |
| Windows: CPU khi đứng yên ở trang Học | 40,6% một nhân | 44,3% một nhân (+9%) |
| Windows: thư mục cài | 438 MB | 447 MB (+2%) |
| Android: tệp cài | 35,3 MB | 41,2 MB (+17%) |
| Web, điện thoại chậm: thấy nội dung chính | 0,97 giây | 0,85 giây |

Số Windows là trung vị 10 lần mở. Bản Release không mở cổng nào, không còn công cụ thử, không có địa chỉ `localhost`.

**Lỗi đã sửa:**
- Câu sai trong bài học không vào Sổ lỗi sai (L35).
- Chữ đang đọc có thể sáng mãi khi bấm loa liên tục.
- Trên màn thấp, Nghé đè lên Bác Cò ở trang Học. [Trước và sau](bo-cuc/man-nho-truoc-sau.png).
- Trình đọc màn hình không biết nút nào đang chọn ở mục tiêu ngày, giọng đọc và các thanh chuyển mục.
- Một test Bông hỏng theo giờ chạy trong ngày.

**Lỗi còn lại:** L33, mở 42 trang thì bộ nhớ lên 572 MB, chưa sửa. L40, thẻ ôn làm nóng CPU, **đã sửa trong mã nhưng chưa đo** trên điện thoại.

## 6. Ba điều bạn đã chọn

| Bạn chọn | Đã làm |
|---|---|
| 3D kết hợp | Rương đang mở, cúp lên hạng, kim cương nạp xong, lửa mốc chuỗi là 3D; còn lại giữ phẳng. Trước và sau: [rương](3d/ruong.jpg), [lên hạng](3d/len-hang.jpg), [nạp xong](3d/nap-xong.jpg), [mốc chuỗi](3d/moc-chuoi.jpg). Đổi về phẳng: `BigArt.Clay` trong `ClayView.cs` |
| Bốn tiếng mới | Đã thay trong app cho Android, Windows và Apple. Các tiếng khác giữ nguyên |
| Ba bố cục mới | Giữ cả ba. [Ảnh](bo-cuc/ba-man-sau.png) |

3D nặng thêm 0,7 MB. Trên Windows, CPU ngang hình phẳng và vẫn đủ 60 khung mỗi giây khi chỉ cho app một nhân. Chưa thử trên Android.

Hai video giới thiệu 25 giây, dọc và ngang, mỗi cái hơn 1 MB: `dist\video\`.

## 7. Chưa chứng minh được

- **Bản Android mới trên máy thật**, không thử theo ý bạn: giọng đọc có kêu không, thời gian mở, bộ nhớ, CPU, cài đè có giữ đăng nhập không. Giọng đọc trên Android đi qua trình phát khác với Windows, nên đây là chỗ rủi ro nhất.
- Luyện nói bằng giọng người thật. Mở micro thì giọng đọc im ngay: có test tự động, chưa nghe tận tai.
- 23 ca còn lại cần điện thoại, người thật, ngân hàng thật hoặc dữ liệu di động. Cột "thực tế" ghi rõ từng ca cần gì.

## 8. Việc của bạn, theo thứ tự

1. Xem thay đổi rồi tự commit.
2. Đưa API lên trước, app sau. App cũ vẫn chạy với API mới.
3. Trước khi phát hành bản Android, mở thử một bài trên điện thoại, bấm loa một lần và mở một rương.
