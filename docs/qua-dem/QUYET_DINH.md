# Quyết định đã tự chọn

| Chọn gì | Vì sao | Đổi lại thế nào |
|---|---|---|
| Hình trên nút bài theo **chủ đề** (đồ ăn, giờ giấc, du lịch…) | Bài nào cũng trộn cùng các dạng câu hỏi, nên hình theo dạng bài sẽ giống hệt nhau | `LessonTopics.Of` |
| Không có vòng tiến độ quanh nút | App không lưu tiến độ dở của từng bài, vẽ ra là số giả | Cần lưu tiến độ trước |
| Nút viết hoa chữ đầu, không IN HOA | Chữ Việt in hoa có dấu khó đọc hơn; luật nằm ở một chỗ | `ButtonCase` |
| Ảnh đại diện mặc định khác nhau chỉ cho người **chưa có** ảnh | Không đổi mặt của người đã chọn | `AvatarDefaults` |
| 56 món đồ mới đều miễn phí | Không đổi giá hay phần thưởng | `AvatarSeeder` |
| Loa đọc đáp án thì hoãn tới sau khi kiểm tra | Nghe là biết đáp án thì câu hỏi mất nghĩa | `MultipleChoicePayload.AudioRevealsAnswer` |
| Giữ hồ sơ mặc định là riêng tư | Máy chủ cố ý trả lời giống nhau để không lộ ai đang ẩn hay chặn; tôi chỉ sửa câu chữ | Cài đặt, "Ai xem được hồ sơ" |
| Xếp lớp không báo đúng sai từng câu | Đây là bài đo, không phải bài học | `PlacementTestPage` |
| Nhạc ăn mừng và rương vẫn dùng hoạt họa có sẵn | Prompt yêu cầu dùng tiếp nền cũ | |
| Sáu dáng Flashy mới tách thành hai tệp | Mỗi tệp hoạt họa tối đa 60 KB | `flashy_props.py`, `flashy_outing.py` |
| Tiếng chạm 45%, tiếng thường 70%, tiếng khen 100%; tiếng sai 70% | Tiếng nghe nhiều nhất thì nhỏ nhất; trả lời sai không nên to hơn trả lời đúng | `SoundInfo.Level` trong `SoundEffects.cs` |
| Xếp từ trong luyện tập chấm giống bài học | Đã chạm từ có sẵn thì không còn lỗi gõ để châm chước | `PracticeCenterViewModel` |
| Giữ thời gian chờ mạng 90 giây, chỉ thêm dòng nhắc | Máy chủ ngủ cần thời gian thức dậy, cắt sớm là báo lỗi oan | `VfDataPage.ExplainSlowAsync` |
| Không kèm APK | Bạn từng dặn compile và test là đủ | `run-android.ps1` |

## Cách kiểm tra đã dùng

- Máy chủ và database chạy bằng Docker trên máy bạn, có 4 tài khoản thử, không đụng máy chủ thật. Đã dừng, dữ liệu còn trong ổ `vinaflash_pgdata`.
- Bản thử cho phép HTTP tới máy tại chỗ bằng một manifest tạm, đã xóa. Manifest của app không đổi.
- Dữ liệu app trên máy ảo đã trả về như trước khi thử, và đã cài lại bản dùng địa chỉ trong `.env`.
