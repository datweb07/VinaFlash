# Windows 2.0.0: báo cáo

**Nộp được chưa:** được. Bạn đã duyệt ngày 31/12/2026, gói dựng lại cùng ngày, bộ kiểm của Microsoft (WACK) chạy trên đúng tệp này: **PASS**.
**Còn chặn:** không còn gì ở phía app. Gói này không đặt `SENTRY_DSN` theo quyết định của bạn, nên lỗi của bản Store xem ở Partner Center → Health.
**Triển khai trước khi nộp:** API (có một migration chỉ thêm), rồi web. Người duyệt cần nút "Báo câu này" gửi được tới máy chủ. Thứ tự ở [mục 7](#7-thứ-tự-phát-hành).

Tệp nộp: `dist\store\VinaFlash-store-2.0.0.msix`, 195 MB, SHA-256 `ddb535a8a7b58ca0b0e36d94f14217e4055238f170e85adf78aa2621d87fa4bb`. Chưa commit gì.

## 1. Đã thử những gì

Bản T là bản Release nối máy chủ thử trên máy này. Bản G là đúng nội dung gói sẽ nộp, định danh thử, làm khách trên máy chủ thật.

| Loại | Mục | Đã thử đạt | Không áp dụng | Chưa thử |
|---|---|---|---|---|
| Trang và tab | 58 | 58 | | |
| Bảng, hộp, thông báo | 112 | 107 | 3 | 2 |
| Dạng bài | 11 | 11 | | |
| Giọng đọc | 1.040 | 1.040 | | |
| Hiệu ứng và tệp tiếng | 115 | 115 | | |
| Hoạt họa, hình 3D | 67 | 67 | | |
| Công tắc, phím tắt, cài đặt, câu báo lỗi | 58 | 54 | 4 | |
| **Cộng** | **1.461** | **1.452** | **7** | **2** |

Có 735 dòng ca trong [MA_TRAN.csv](MA_TRAN.csv): 710 đạt, 9 đã sửa, 7 không áp dụng, 9 chưa thử, 0 đỏ. **468 dòng trong số đạt (mã `THAY-`) là bằng chứng nhẹ hơn**: mục đó đã hiện ra hoặc phát ra, có ghi trong nhật ký app khi chạy ca khác, chứ không có ca riêng. Giọng đọc được máy giải mã, đo độ to và nghe lại cả 1.040 tệp; chưa có tai người.

Trên đúng gói sẽ nộp: mở 20/20 lần; học trọn 3 bài, có tiếng, lưu được; mất mạng vẫn học; Windows cấm micro thì app nói đúng lý do; nâng cấp từ 1.4.1, 1.6.0 và 1.7.0 còn đủ dữ liệu, "Có gì mới" hiện đúng một lần. Bản EXE 1.9.0 tự tải và cài 2.0.0 rồi mở lại sau 14 giây, còn đủ dữ liệu.

Test tự động: 1.116 test chính (lúc đầu 1.084), 12 test giọng nói, 18 test web, xanh hết. Android, macOS, iOS biên dịch được.

## 2. Lỗi

Đã sửa 49 lỗi: 1 chặn, 4 nặng, 23 vừa, 21 nhẹ. Đủ cách gặp lại và nguyên nhân ở [LOI.md](LOI.md). Đáng biết nhất:

| Mã | Mức | Lỗi |
|---|---|---|
| V01 | Chặn Store | Câu do AI viết chưa có nút báo cáo |
| M13 | Nặng | App tự đóng mà không báo cáo nào tới Sentry. Mọi bản Windows trước đều vậy |
| M14 | Nặng | Câu thu sẵn im lặng, bấm nghe lại cũng im. Có từ 1.9.0 |
| V06 | Nặng | Máy thiếu bộ đọc của Windows thì giọng thu sẵn cũng im |
| N04 | Nặng | Xóa tài khoản xong, dữ liệu vẫn còn trên máy |
| M36 | Vừa | Dùng 2 giờ, bộ nhớ từ 524 lên 1.093 MB và còn tăng. Bản cũ cũng vậy. Nay dừng quanh 510 MB |

Không còn lỗi nào tôi biết mà chưa sửa. Hai điều tôi **không** đổi: khóa 48 bài chưa nối vào app (M08, cần bạn quyết), và phần điện thoại của M23 (ghi trong [NGHI_DAI.md](NGHI_DAI.md)).

## 3. Tốc độ

Đo trên bản T, trung vị của hai lượt, mỗi lượt 10 lần.

| Số đo | Mức | 1.7.0 | 1.9.0 | 2.0.0 | |
|---|---|---|---|---|---|
| Mở tới khi bấm được | < 2 s, không quá 5 s | 2,38 s | 2,39 s | 2,41 s | **Không đạt** mức 2 s |
| Chuyển trang, trung vị | < 0,3 s | 0,11–0,13 s | 0,11–0,13 s | 0,11–0,13 s | Đạt |
| Chuyển trang, lâu nhất | | 0,27 s | 0,38 s | 0,36 s | Vài lần quá 0,3 s |
| Đứng yên sau 30 s | < 3% một nhân | chưa đo riêng | chưa đo riêng | ≤ 1,1% ở 14 trang | Đạt |
| Thu nhỏ | < 1% | chưa đo riêng | chưa đo riêng | 0,3–0,5% | Đạt |
| Mở, đóng 40 trang | ≤ +80 MB | chưa đo | chưa đo | +24 MB | Đạt |
| Chạy liền 2 giờ | không đóng, bộ nhớ đi ngang | chưa đo đủ 2 giờ | 75 vòng: 322 → 411 MB | 439 vòng: bốn mốc cuối 512, 504, 504, 509 MB | Đạt |
| Khung hình đứng | ≤ 100 ms | chưa đo | chưa đo | chỉ rương 3D đầu tiên sau khi mở app | **Không đạt** ở một chỗ |

- Gói thật: cửa sổ hiện sau 1,73 s, bấm được sau khoảng 3 s, lâu nhất 3,44 s. Số 3 s gồm cả thời gian công cụ đo hỏi màn hình. Phần lớn là thời gian .NET và WinUI khởi động, ba bản như nhau; tôi không rút được xuống dưới 2 s mà không đổi kiến trúc.
- Trong gói thật có một mẫu 10 giây lên 3,75% lúc vừa đứng yên; các mẫu sau từ 0 tới 2,2%.
- Bộ nhớ lúc đứng yên ở gói thật khoảng 190 MB. Trang Bông 472 MB (trước khi sửa là 595).

## 4. Năm điều kiện dừng

| Điều kiện | |
|---|---|
| Mục nào cũng có ca | Còn 2 câu báo chưa dựng được: "Chưa mở được rương", "Đã đặt mật khẩu mới" (cần thư thật). Bạn đã chấp nhận |
| Hai lượt liền không có lỗi mới mức Vừa | **Chưa đủ, bạn đã chấp nhận.** Sau lỗi Vừa cuối (M36) tôi chạy lại một lượt các bộ kịch bản, gồm mười ca cốt lõi và toàn bộ ca nạp tiền, không ra lỗi mới. Không chạy lượt thứ hai, và không chạy lại 48 bài học, năm hành trình, 20 lô bấm ngẫu nhiên |
| Test xanh, không ít hơn lúc đầu | Đạt |
| Lượt cuối trên đúng tệp MSIX sẽ nộp | Đạt cho phần khách. Gói nộp là bản dựng lại từ đúng mã đã thử: 2.506 trong 2.508 tệp giống hệt gói đã thử trọn; hai tệp còn lại (`VinaFlash.Mobile.dll` và bảng mã băm) khác vì được biên dịch lại. Trên bản dựng lại tôi chạy lại 3 bài học, tiếng, mất mạng, nâng cấp từ 1.7.0 và WACK; không chạy lại 20 lần mở, micro bị cấm, nâng cấp từ 1.4.1 và 1.6.0 |
| Không sửa mã sau lượt cuối | Sau lượt cuối trên bản T chỉ bỏ một dòng chữ trong "Có gì mới", rồi chạy lại mười ca cốt lõi và trọn phần G |

## 5. Phần chưa thử, bạn đã chấp nhận

Ngày 31/12/2026 bạn duyệt kết quả thử và quyết định nộp. Các mục dưới đây vẫn là **chưa thử**, giữ lại để khi có người báo lỗi thì biết tìm ở đâu trước.

- **Lý do những lần app tự đóng trước đây.** Tôi tìm được hai thủ phạm có thể (M13, M36) nhưng không dựng lại được đúng lần nào bạn gặp. Bản Store này không gửi báo cáo tới Sentry, nên nếu app còn tự đóng thì xem ở Partner Center → VinaFlash → **Health**.
- Đổi tai nghe thật, micro với giọng người, ngủ rồi thức, qua nửa đêm: mới thử bằng tín hiệu giả và đồng hồ giả.
- Gemini thật: máy không có khóa, mọi ca Bông dùng máy chủ giả.
- Tiền thật: chỉ thử webhook trên máy chủ thử.
- Máy sạch chưa từng cài gì; Store báo có bản mới (chỉ có khi Store đã phát bản mới hơn).
- Năm hành trình người dùng dài 1,5 tới 3,5 phút mỗi hành trình, ngắn hơn 30 phút bạn yêu cầu.
- Máy chủ thử tắt một lần với mã 139 lúc không ai dùng, không lặp lại. Chưa rõ nguyên nhân.

## 6. Việc của bạn

**Trước khi nộp**

1. Triển khai API và web theo mục 7.
2. Tạo một tài khoản thử trên máy chủ thật, khai đủ 18 tuổi, rồi điền vào hai chỗ `[...]` ở mục 6 của [cua-hang.md](../phat-hanh/v2.0.0/cua-hang.md). Bằng tài khoản đó, nói với Bông một câu và bấm **Báo câu này**: người duyệt của Microsoft sẽ thử đúng chỗ này.

**Nên làm, không bắt buộc** (10 phút, sau khi cài từ Store): nói 10 câu vào micro thật; bật tai nghe Bluetooth lúc đang nghe; cho máy ngủ rồi mở lại; mua gói kim cương rẻ nhất nếu chưa từng thử tiền thật.

**16 tệp giọng** mà máy nghe ra từ khác, trong `src\VinaFlash.Mobile\Resources\Raw\voice` (tên tệp có thêm sáu ký tự ở cuối): beautiful-s, corner-s, dress-s, great-s, medicine-s, meeting-s, minute-s, old-n, soup-n, straight-n, straight-s, tea-n, tea-s, team-n, uncle-n, weekend-s. Phần lớn là từ ngắn dễ nghe nhầm, chưa chắc là lỗi.

**Xóa đồ thử còn lại (1 phút, chừng 6,5 GB).** Tôi đã gỡ bản G, bản EXE thử, container và ảnh Docker của đợt này. Lệnh xóa thư mục bị bộ kiểm an toàn của Claude Code chặn, vì phải có người duyệt. Mọi thứ dưới đây do tôi tạo từ 22:13 ngày 30/12, không có dữ liệu của bạn. Đã tắt micro và xóa các bản thu thử.

```powershell
Start-Process 'D:\vf200\inno\unins000.exe' '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait
Remove-Item -Recurse -Force 'D:\vf200', "$env:LOCALAPPDATA\VinaFlashDev", "$env:LOCALAPPDATA\VinaFlashKh2", "$env:LOCALAPPDATA\VinaFlashKh3", "$env:LOCALAPPDATA\VinaFlashKh4"
Remove-Item -Recurse -Force "$env:LOCALAPPDATA\Temp\vinaflash-da-hoc*", "$env:LOCALAPPDATA\Temp\vinaflash-e2e.json", "$env:LOCALAPPDATA\CrashDumps\VinaFlash.Mobile.exe.*.dmp"
Remove-Item -Recurse -Force (Join-Path ([Environment]::GetFolderPath('MyPictures')) 'VinaFlash')
```

Dòng cuối xóa một ảnh mã QR thử trong thư mục Ảnh; không có thư mục đó thì bỏ qua lỗi.

## 7. Thứ tự phát hành

1. **Đẩy mã lên `main`**, chờ VinaFlash CI xanh. Deploy API tự chạy migration `20261230153011_AddAiReportsAndLockReason` (thêm bảng `ai_reports` và cột `LockReason`, không sửa cột cũ) rồi mới triển khai. App 1.7.0 và 1.9.0 đã chạy với máy chủ mới; app 2.0.0 đã chạy với máy chủ 1.9.0.
2. **Web** triển khai xong: trang quyền riêng tư nói về báo cáo câu AI, trang quản trị có hàng chờ báo cáo.
3. Tạo tài khoản thử, rồi nộp Store. Chữ và ảnh ở [cua-hang.md](../phat-hanh/v2.0.0/cua-hang.md).
4. Store duyệt xong: cài từ Store, mở app, học một bài. Một tuần sau xem trang **Health** trong Partner Center.
5. **Bản EXE**: chạy `release-clients.yml` với lựa chọn **Chỉ Windows**. Đã thử bằng dữ liệu giả: Android, macOS, iOS giữ bản cũ và không bị báo có bản mới.

Trước khi nghỉ dài, đọc [NGHI_DAI.md](NGHI_DAI.md).
