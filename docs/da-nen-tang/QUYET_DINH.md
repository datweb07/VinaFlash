# Quyết định khi đưa VinaFlash lên macOS, iOS, Linux

Ngày 27/12/2026. Mỗi dòng là một lựa chọn đã tự quyết, kèm lý do và khi nào nên xem lại.

## Cách làm việc

| Chọn | Lý do |
|---|---|
| Không tạo nhánh, không commit, không đẩy code, không tải gì | Yêu cầu của chủ dự án trong lời nhắn, đè lên phần cho phép đẩy nhánh trong tệp yêu cầu |
| Kiểm mã Apple bằng cách biên dịch C# trên Windows với gói giả thay cho gói thiếu | Bắt được lỗi cú pháp, sai tên hàm, sai kiểu. **Không** bắt được lỗi đóng gói, ký, cắt mã, và lỗi khi chạy |

## Dự án

| Chọn | Lý do |
|---|---|
| Mã chung của Apple ở `Platforms/Apple`, phần riêng ở `Platforms/iOS`, `Platforms/MacCatalyst` | Một chỗ sửa cho cả hai. Khai bằng `MauiPlatformSpecificFolder` có sẵn của MAUI |
| macOS và iOS chỉ dựng khi gọi đích danh bằng `MobileTargetFramework` | `dotnet build` trên Windows vẫn chỉ ra Android và Windows như cũ |
| Thấp nhất iOS 15, macOS 12 | Mức thấp nhất mà CommunityToolkit.Maui 13 nhận |
| macos-26, Xcode 26.6, bộ công cụ 10.0.401, ghi một chỗ ở `.github/actions/apple-setup` | Ba số phải khớp nhau. Cặp số này lấy từ [ghi chú phát hành của dotnet/macios](https://github.com/dotnet/macios/releases) và [danh sách phần mềm của máy macos-26](https://github.com/actions/runner-images/blob/main/images/macos/macos-26-arm64-Readme.md), đã dựng được trên GitHub ngày 27/12/2026 |
| Chưa khai `UIScene` | Xcode 26.6 chưa bắt buộc. **Lên Xcode 27 thì phải làm trước**, nếu không app sập lúc mở |
| Release: chỉ cắt mã của thư viện đã khai là cắt được, giữ nguyên mã của app, bật trình thông dịch dự phòng | D13: tránh lỗi "Debug chạy, Release văng". Đổi lại tệp to hơn |
| 65 tiếng đổi sang `.caf` (ALAC, 1,3 MB), chỉ vào bản Apple | D1. ALAC không mất chất và không có khoảng lặng đầu tiếng như AAC |

## Hành vi

| Chọn | Lý do |
|---|---|
| iPhone chỉ dọc, iPad xoay mọi hướng | Giống bản Android; iPad cần cho bàn phím rời |
| Nội dung rộng tối đa 760 điểm trên Mac và iPad | Dòng chữ quá dài khó đọc. Windows giữ nguyên để không đổi giao diện đang có |
| Đóng cửa sổ Mac thì thoát app | App một cửa sổ, tránh app chạy ngầm mà không có gì để bấm |
| Phím 1 đến 4, Enter, dấu cách, Esc cho Windows và Mac, cả iPad gắn bàn phím | Một bảng quy tắc ở `LessonKeys`. Esc luôn hỏi trước khi thoát |
| Hẹn sẵn 14 ngày nhắc học trên Apple | Apple không cho app tự chạy lại mỗi ngày để hẹn tiếp. Mở app thì hẹn lại từ đầu |
| Nhận dạng giọng nói ngay trên máy nếu máy hỗ trợ, không thì qua máy chủ Apple | Riêng tư hơn, và không cần mạng |
| Thông báo đẩy vẫn chỉ có Android | iOS cần tài khoản Apple Developer 99 USD mỗi năm |
| Ẩn công tắc Rung và mục tiện ích màn hình chính ở máy không có, kể cả Windows | Trước đây Windows vẫn hiện hai mục này mà bấm vào không có gì |
| Khóa đăng nhập: Keychain trước, hỏng thì tệp mã hóa AES-GCM | Bản Mac ký tạm có thể không dùng được Keychain. Chìa của tệp nằm cùng máy, nên cách này chặn được việc lộ tệp khi chép hay sao lưu, **không** chặn được phần mềm độc hại chạy dưới chính tài khoản đó |
| API trả thêm `platforms` là danh sách nền tảng có tệp | App 1.3.0 đọc bình thường vì bỏ qua trường lạ. Không có trường này thì chỉ báo cho Android và Windows |

## Phát hành

| Chọn | Lý do |
|---|---|
| Trình phát hiệu ứng trên Apple chỉ được hủy ở lượt sau, không hủy ngay trong lời báo "phát xong" | Lần chạy đầu trên máy ảo iOS sập ngay sau câu trả lời thứ hai; sửa xong thì lần chạy sau học trọn bài trên cả bốn loại máy ảo. Không có báo cáo sập nên đây là suy luận từ kết quả |
| Bản Mac ký tạm, không bật App Sandbox | Ký tạm đổi dấu nhận dạng mỗi phiên bản, bật sandbox thì macOS chặn dữ liệu của bản trước. Mac App Store thì phải bật |
| macOS hoặc iOS hỏng thì Android và Windows vẫn phát hành | Yêu cầu. Trang tải tự ẩn nút không có tệp, `SHA256SUMS.txt` chỉ liệt kê tệp thật có |
| Sửa ô "pre-release" khi chạy tay workflow phát hành | Ô tên `version` nhưng chỗ đọc tên `prerelease`, nên trước đây tích vào không có tác dụng |
| Bản App Store ẩn hết nạp tiền và gói học (`-p:VfAppStore=true`) | [Quy định 3.1.1 của Apple](https://developer.apple.com/app-store/review/guidelines/#in-app-purchase): tiền ảo và gói thuê bao phải mua qua Apple |
| Workflow gửi tới TestFlight, không tự nộp duyệt | Nộp duyệt là quyết định của chủ app |
| Không làm bản Linux đợt này | Xem [LINUX.md](LINUX.md) |

## Ngoài phạm vi

- Mở `vinaflash://` trên Windows: trước giờ chưa có, tệp yêu cầu không đòi.
