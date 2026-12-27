# Linux: dừng ở đây, chưa phát hành

**Kết luận ngày 27/12/2026:** chưa làm bản Linux. Bảy bước kiểm **chưa được chạy**, vì muốn chạy phải tải thêm gói và một bản Ubuntu. Quyết định dừng dựa trên tài liệu, không phải trên một lần chạy thử bị lỗi.

## Vì sao chưa nên làm

.NET MAUI không hỗ trợ Linux chính thức. Hai lựa chọn hiện có:

| | Tình trạng khi tra | Vướng gì |
|---|---|---|
| [Avalonia.Controls.Maui](https://github.com/AvaloniaUI/Avalonia.Controls.Maui) | 11.0.0-rc.3, bản thử | Chỉ chạy với .NET 11, trong khi Android và Windows phải ở .NET 10. Lưu trữ bảo mật, cài đặt máy và giọng đọc còn ghi "chưa làm" (cần cho đăng nhập, cài đặt, nghe). Không nói gì về trang phủ và CommunityToolkit, hai thứ app dùng khắp nơi |
| [open-maui/maui-linux](https://github.com/open-maui/maui-linux) | 1.0.0-preview.3 | Dự án nhỏ, bản xem trước, chưa có gì bảo đảm được duy trì |

Không viết lại giao diện và không bọc bản Windows bằng Wine, đúng yêu cầu.

## Chờ gì

Thử lại khi **Avalonia.Controls.Maui ra bản chính thức** (không còn `rc`) và bảng tính năng của họ có đủ: lưu trữ bảo mật, cài đặt máy, giọng đọc, trang phủ.

## Cách thử lại

Cần tải: `Avalonia.Controls.Maui.Desktop`, `Avalonia.Controls.Maui.Essentials`, `Avalonia.Controls.Maui.SkiaSharp.Views` (kéo theo Avalonia 12) từ nuget.org, và Ubuntu cho WSL. .NET SDK 11 đã có trên máy này.

1. Tạo một dự án thử **ngoài** `VinaFlash.sln`, nhắm `net11.0`, tham chiếu mã của app. Không đổi `VinaFlash.Mobile.csproj`.
2. Chạy bảy bước trong mục 5 của [tệp yêu cầu](../../PROMPT_VINAFLASH_DA_NEN_TANG.md). Trượt một bước không sửa được thì dừng.
3. Đạt đủ bảy bước: thêm việc `build-linux` vào `release-clients.yml`, xuất `VinaFlash-linux-x64-X.Y.Z.AppImage`. Trang tải, API và mục báo bản mới **đã nhận** đuôi `.AppImage`, không phải sửa.

## Phần đã sẵn cho Linux

Phím tắt bài học, nhận diện nền tảng khi báo bản mới, nút và hướng dẫn ở trang tải. Trang tải đang nói "Chưa có bản cho Linux" với người dùng Linux.
