# Quyết định đã tự chọn (bản 1.5.0)

Mỗi dòng: chọn gì, vì sao. Thấy sai thì sửa ở đây trước rồi sửa mã.

## Kiểm lại bảng 3.3

| Chỗ | Kết quả kiểm |
|---|---|
| Nội dung khóa chính | Đúng: 8 chương, 48 bài |
| Từ điển 16 từ | Đúng, nằm ở máy chủ nên khách mất mạng không tra được |
| `UserMistake` | Prompt nói "đang có", nhưng bảng này **chỉ có ở máy chủ**. Trên máy không có. Dạy Nghé vì vậy dùng thẻ ôn SM-2 trên máy và tự nhớ câu làm sai |
| Trang không có đường vào | Không có trang nào. Mọi route trong `AppShell.xaml.cs` đều có ít nhất một nơi mở |

## Cách thử

- Quy ước đã có của dự án: biên dịch và một lượt test là đủ. Ca nào chưa bấm trên máy thì ghi `CHƯA THỬ` hoặc `ĐỌC MÃ`, không ghi `ĐẠT`.

## Cập nhật trong app

- Máy chủ trả thêm **hai** trường tùy chọn chứ không phải một: `files` (tệp cài) và `stores` (cửa hàng đang mở). Thiếu `stores` thì app cài từ cửa hàng không biết cửa hàng đã có bản mới hay chưa. Cả hai chỉ có khi app nói rõ hệ máy, nên app 1.4.1 nhận câu trả lời y như cũ.
- Mức `required` chỉ khóa khi máy chủ **vừa trả lời trong lần mở này** và đang có mạng. Câu trả lời nhớ từ lần trước chỉ hạ xuống mức nhắc mỗi ngày.
- Mức lạ hoặc máy chủ cũ không gửi `advice`: coi như `gentle`.
- Bản Windows không có tệp gỡ cài trong thư mục (chép tay cả thư mục) thì chỉ mở trang tải, vì bộ cài sẽ đặt app sang chỗ khác.
- Cờ `-p:VfSelfUpdate=true` bật quyền cài APK. Mặc định tắt: lỡ quên cờ thì bản web mất một tiện lợi, còn quên tắt thì bản cửa hàng bị từ chối.
- Quy trình phát hành dựng thêm một APK `store-android` không có quyền này. Tệp nằm ở mục Artifacts của lần chạy, không lên trang tải.
- "Có gì mới" chỉ hiện khi nội dung viết đúng cho phiên bản đang chạy (`CoGiMoiBan`), để bản sau quên sửa chữ thì không hiện lời cũ.

## Tính năng mới

- **Dạy Nghé**: từ đang học thì xếp từ mới nhất lên trước, để từ vừa bắt được gặp lại ngay trong ngày.
- **Truyện**: chạm vào từ chỉ hiện nghĩa. Từ vào thẻ khi bấm Lưu, vì tự lưu hết thì bộ thẻ đầy từ người học không chọn. Từ nền như "he", "is" chỉ thành tiếng Anh sau khi đã nhớ 10 từ.
- **Chuyện thật**: chưa làm phần AI soạn riêng cho một tình huống lạ. Thay vào đó người học tự gõ thêm câu của mình.
- **Máy nghe bạn thành gì**: không vẽ hình cho từng từ máy nghe nhầm. Dùng Flashy và nghĩa của từ. Trên Windows chỉ mở phần nghe, vì chưa kiểm được bộ nhận giọng của Windows bằng giọng người.
- **Tai thật**: tiếng ồn quán được tạo bằng mã. Chưa làm giọng qua điện thoại. Máy không có giọng Anh, Úc hay Ấn thì ẩn bậc đó.
- **Hộp giọng nói**: ẩn trên Windows vì thư viện thu âm không nạp được ở đó. Khi dùng chung máy, bản thu của người này được cất đi khi người khác đăng nhập.
- **Từ bạn đã biết**: bỏ các từ gốc Pháp như ga, sếp, búp bê.
- **Hai người một máy**: tranh ghép từ năm chi tiết, ba tranh sai mỗi tranh khác đúng một chi tiết. Không chấm điểm, không xếp hạng.
- **Chen tiếng Việt**: nhận ra bằng dấu tiếng Việt. Gõ không dấu thì không nhận ra, AI vẫn trả lời như trước. Lượt nói không áp dụng.

## Dữ liệu và riêng tư

- **Đếm lượt dùng chỉ khi người học đã bật "Đồng ý phân tích"**, mặc định là tắt. Số trên trang quản trị vì vậy thấp hơn thật. Muốn đếm mọi người thì phải đổi cả công tắc lẫn chính sách, đó là việc của bạn quyết.
- Bản thu giọng không nằm trong tệp tải dữ liệu về, vì máy chủ không có. Yêu cầu xóa tài khoản không tự xóa bản thu trên máy: xóa ngay thì người đổi ý trong 14 ngày sẽ mất. Chính sách đã ghi cách tự xóa.
- Từ điển là bản rút gọn từ Wiktionary nên phải giữ giấy phép CC BY-SA 4.0 và ghi công. Đã thêm vào trang Giấy phép trong app.

## Thử trên máy

- Bản Dev Windows giờ có thư mục dữ liệu riêng (`VinaFlashDev`). Trước đó tài liệu hướng dẫn dùng `Company`, cách này hết tác dụng từ bản 1.2.0.
- Không thử phím tắt Ctrl+Alt+V, vì phải ghi đè bộ nhớ tạm và gửi phím vào cửa sổ bạn đang mở.
- Cập nhật trong app trên điện thoại dừng ở hộp **Google Play Protect**, hộp này đòi gửi app cho Google quét. Tôi bấm "Không cài ứng dụng", vì gửi app đi hay tắt bảo vệ đều không nằm trong việc được giao.
- Chỉ thử được cập nhật từ 1.5.0 lên một bản 1.5.1 giả. Bản 1.4.1 chưa có phần tự cập nhật nên lên 1.5.0 vẫn phải cài tay.
- Ma trận cũ chạy lại bằng bộ kịch bản `tests/e2e`. Ba bước của kịch bản đã lạc hậu so với app nên tôi sửa kịch bản, không sửa app: màn Từ bạn đã biết, nút Vào chương 2, và thoát bài khi chưa trả lời câu nào.
- Bỏ các ca phải tắt mạng, đổi cỡ chữ, đổi nền, xoay màn hình, mở khay thông báo hay bấm loạn trên điện thoại, vì prompt cấm đổi cài đặt máy và đọc thông báo.

## Từ điển

- Nghĩa đầu tiên trong Wiktionary hay là nghĩa cổ ("bay: hồng", "wake: lằn tàu", "mail: áo giáp"). Tôi đã soát tay khoảng 6.500 từ hay gặp nhất và viết lại hơn 2.700 nghĩa ở `tools/dictionary/sua-nghia.txt`. Khoảng 3.500 từ hiếm hơn **chưa soát**.
- Từ viết hoa ở cả câu tiếng Anh lẫn tiếng Việt là tên riêng, không đưa ra để học.
