# Bảng hộp thoại trong app

Mọi lớp phủ đi qua `IVfOverlayService`. `IVfDialogService` là lớp vỏ để các trang cũ không phải sửa cùng lúc.
Quy tắc: phải quyết định ngay thì dùng hộp thoại, xem thêm hoặc chọn thì dùng bảng đáy, việc đã xong thì dùng toast.

## Đã đổi sang toast ở GĐ1

| Nơi | Nội dung |
|---|---|
| `InvitePage` | Đã sao chép mã mời |
| `PublicProfileViewModel` | Đã chặn người dùng |
| `FriendEngagementPage` | Đã gửi quà; đã nhắc bạn |
| `QuestsPage` | Đã nhắc bạn |
| `SocialPage` | Đã gửi lời mời kết bạn |
| `PasswordPage` | Đã đổi mật khẩu; đã đặt mật khẩu mới |
| `SeasonalEventsPage` | Đã đổi quà sự kiện |

## Đã đổi sang bảng đáy ở GĐ1

| Nơi | Nội dung |
|---|---|
| `LearnPage` | Chạm một nút lộ trình |
| `ShopPage`, `SeasonalEventsPage` | Mặc thử trang phục |
| `FriendEngagementPage` | Chọn người nhận quà |
| `SocialPage` | Chọn cảm xúc |
| `PublicProfileViewModel` | Chọn lý do báo cáo |

## Giữ là hộp thoại: phải quyết định

| Nơi | Nội dung |
|---|---|
| `DeckDetailViewModel`, `DecksViewModel`, `RichContentLibraryViewModel` | Xóa bộ thẻ, thẻ hoặc nội dung; nhập tên, mô tả, giới hạn |
| `LessonPlayerViewModel` | Thoát bài đang học dở |
| `PublicProfileViewModel`, `FriendsPage` | Chặn, thu hồi lời mời, hủy kết bạn |
| `SettingsPage` | Đăng xuất; đăng xuất mọi thiết bị |
| `ShopPage`, `SeasonalEventsPage`, `FriendEngagementPage` | Xác nhận mua, đổi quà, gửi quà |
| `LearnPage` | Đăng nhập để nhận thưởng |
| `EventEntry` | Giới thiệu sự kiện mới |
| `MauiSpeechRecognizer` | Giải thích trước khi xin quyền micro |

## Giữ là hộp thoại: báo lỗi, xem lại ở GĐ3

`BadgesPage`, `FriendEngagementPage`, `FriendsPage`, `LeaguePage`, `LearnPage`, `QuestsPage`, `SeasonalEventsPage`, `SettingsPage`, `ShopPage`, `SocialPage`, `VfDataPage`.
Lỗi mạng thoáng qua có thể thành toast; lỗi làm mất thao tác của người học thì vẫn cần hộp thoại.

## Để GĐ2

`LearnPage.OpenChestAsync` đang báo thưởng rương bằng hộp thoại. Sẽ thay bằng `ChestOpeningPage` sau khi mẫu được duyệt.
