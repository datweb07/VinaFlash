# Tiến độ

| Giờ | Việc |
|---|---|
| 30/12 22:13 | Bắt đầu. `git status` lúc đầu ở `git-status-luc-dau.txt`: nhánh `main`, commit `6c9cabf`, cây sạch |
| 30/12 23:00 | Test lúc đầu: 1.084 test chính và 12 test giọng nói, xanh hết. Dựng ảnh API mới và API 1.9.0 để thử tương thích |

## 30/12, 22:30: viết xong 3.1, 3.2, 3.3, 3.6

- 3.1: bảng `ai_reports`, API nhận báo cáo, hàng chờ quản trị, nút "Báo câu này" ở Bông, nhập vai, bảng giải thích; máy chủ cũ thì mở trang góp ý kèm mã câu.
- 3.2: `DefaultDevices` nghe Windows báo đổi loa, micro; luồng đang phát mở lại và đi tiếp.
- 3.3: hoạt họa chờ trên Windows nghỉ sau 20 giây; Bông nghỉ sau 28 giây.
- 3.6: tệp thu sẵn không còn cần bộ đọc của Windows; câu lẻ tự phát qua WASAPI.
- Test mới đạt. Chưa đo, chưa thử trên app.

## 30/12, 22:50

- Xong nợ cũ mục 4 (xem LOI.md). Test chính 1.111 đạt, test giọng nói 12 đạt, test web 18 đạt.
- Đọc hết `Platforms/Windows`, rà 1.800 dòng chữ, thêm "Chỉ Windows" vào `release-clients.yml`.
- Phiên bản đã đổi thành 2.0.0. Bản T dựng lại, đang chạy kịch bản tự động.
- Lệnh: `D:/vf200/dungT.sh` dựng bản T; `D:/vf200/muoichay.py <ca>` chạy ca; `D:/vf200/cpu.py` đo CPU.

## 31/12, 04:15

- Xong thử bản T: mọi mục trong danh mục có ca. Lỗi tìm ra trong lúc thử: M09 tới M31 (LOI.md), đều đã sửa và thử lại.
- 20 lô bấm ngẫu nhiên, năm hành trình người học, 90 ngày không ai trông coi, mạng chậm, treo, mất: đạt.
- App 2.0.0 với máy chủ 1.9.0, app 1.7.0 và 1.9.0 với máy chủ 2.0.0: đạt.
- Đang đo tốc độ ba bản cạnh nhau. Sau đó: đóng gói, nâng cấp 1.7.0 lên 2.0.0, bản G, ảnh cửa hàng, báo cáo.
- Lệnh: `D:/vf200/nam.py <m|h|g|p|y>`, `D:/vf200/ba_ban.sh`, `D:/vf200/g200.py <gói>`, `D:/vf200/gnang.py <bản cũ> <gói>`.

## 31/12, 10:20

- Sửa thêm M33 tới M36. M36 là lỗi rò bộ nhớ của mọi bản trước.
- Chạy liền 2 giờ trên bản đã sửa: đạt. Test 1.116 và 12, xanh hết.
- Mã đóng băng từ 09:10. Gói cuối dựng 09:14, SHA-256 `851bf126fdda40222c596ec9125857b0192ef1048764c774361c07a4906bc21a`. Bản G chạy lại trọn trên đúng tệp này: đạt.
- Bản EXE: 1.9.0 tự tải, tự cài 2.0.0 và mở lại sau 14 giây, còn đủ dữ liệu.
- Còn lại: báo cáo, dọn dẹp.

## 31/12, 10:55

- Bạn duyệt kết quả và quyết định nộp, không đặt `SENTRY_DSN`.
- WACK trên gói 09:14: PASS, 22 mục đạt. Hai mục tùy chọn không đạt đều đã có từ 1.7.0 và không chặn nộp.
- Dựng lại gói từ mã không đổi, SHA-256 `ddb535a8a7b58ca0b0e36d94f14217e4055238f170e85adf78aa2621d87fa4bb`.
- WACK chạy lại trên gói mới: PASS. Báo cáo ở `dist\kiem-2.0.0.xml`. Bản thử đã gỡ.
