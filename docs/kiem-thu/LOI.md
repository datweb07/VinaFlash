# Lỗi

## Đã sửa

| Mã | Lỗi | Sửa |
|---|---|---|
| K1 | Câu "sửa lỗi sai" và "dịch có gợi ý" không có ô trả lời hoặc bị chấm sai | `ExerciseInput`, `AnswerGradingService.GradeErrorCorrection`, hai màn học |
| K2 | Loại câu lạ được tính là đúng | Lọc khi tải bài; nếu vẫn gặp thì bỏ qua, không tính điểm |
| K3 | Câu hỏng dữ liệu làm kẹt bài | `ExerciseInput.IsPlayable`; test chạy qua toàn bộ câu mẫu |
| K4 | XP trên máy lệch máy chủ | XP = số của máy chủ + bài chưa đồng bộ |
| K5 | `async void` làm sập app khi có lỗi | `Safely`; có test chặn viết lại |
| K6 | Vạch chương đè lên huy hiệu sự kiện | `RoadCell`, `EventBadge.Span` |
| K7 | Lộ trình lộ sau thanh điều hướng | Lớp mờ ở đáy `LearnPage` |
| K8 | Chữ huy hiệu bị cắt, nhãn mơ hồ | Nhãn và độ rộng mới |
| M1 | Bàn phím che nút "Kiểm tra" | `WindowSoftInputModeAdjust="Resize"` trong `App.xaml`, `SafeAreaEdges` ở các trang có ô nhập |
| M2 | Đăng ký xong vẫn đứng ở biểu mẫu nếu hộp thoại sự kiện hiện đúng lúc đó: `GoToAsync("..")` đóng hộp thoại chứ không đóng trang | `VfPage.CloseAsync()` |
| M3 | Bàn phím còn mở sau khi đăng nhập | Bỏ focus khi gửi |

M1–M3 phát hiện khi thử trên máy ảo, chưa có test tự động.

### Đợt thử toàn bộ (25/12/2026)

| Mã | Mức | Lỗi và cách gặp lại | Nguyên nhân gốc | Sửa | Test canh |
|---|---|---|---|---|---|
| M4 | Vừa | Khách chọn 30 XP mỗi ngày, đăng ký xong thành 20 XP | Mục tiêu chọn trên máy chưa bao giờ gửi lên, lần kéo về đầu tiên ghi đè | Đánh dấu "chờ gửi", đồng bộ đẩy lên trước khi kéo về. Đăng nhập tài khoản cũ thì mục tiêu của tài khoản thắng | `GuestDailyGoal_AfterSignIn` |
| M5 | Vừa | Ô chọn chủ đề có hai "Chương 1" và nút "Cancel" | API trả cả chương của khóa chưa duyệt; `Picker` của hệ thống dùng chữ tiếng Anh | API chỉ trả khóa đang xuất bản, theo thứ tự chương; thay bằng bảng chọn của app | `Topics_ListOnlyTheCourseShownInTheApp_InUnitOrder` |
| M6 | Nặng | Khách làm bài xếp lớp rồi được cộng XP, xu và chuỗi ngày dù chưa học; đăng ký thì số đó lên máy chủ | Ba bài mở khóa được ghi như ba bài đã học | `UnlockByPlacementAsync`: mở khóa 0 XP như máy chủ, kết quả gửi riêng khi có tài khoản | `GuestPlacement_UnlocksLessons_WithoutXpOrStreak` |
| M7 | Nặng | Mọi câu chọn đáp án của khóa mẫu đều có đáp án đúng ở ô A | Dữ liệu để đáp án đúng ở đầu, app không trộn | `Shuffled()` cho câu chọn và câu nghe, dùng ở bài học, luyện tập, xếp lớp, truyện | `Choices_AreMixed_AndTheRightAnswerFollows` |
| M8 | Nặng | Sửa thẻ, tạo hay xóa bộ thẻ, đổi mục tiêu, có mạng trở lại: không đồng bộ cho tới khi ẩn hoặc mở lại app | `ScheduleSync` truyền token của lần hẹn vào hàm đồng bộ, hàm đó lại hủy chính token ấy | Tách `DebouncedRunner`: lần đã bắt đầu chạy thì không bị hủy | `DebouncedRunnerTests` (3 test) |
| M9 | Vừa | Bấm "Xóa" ở danh sách bộ thẻ lại mở bộ thẻ, không xóa được | `SurfaceCard` có lệnh thì phủ nút trong suốt lên mọi thứ bên trong | Đưa nút Xóa ra cạnh thẻ | `TappableCards_HoldNoOtherButton` |
| M10 | Nhẹ | App Windows: ô từ ở câu sắp xếp không phải nút, bàn phím và trình đọc màn hình không chọn được | Chỉ có cử chỉ chạm | Ô trong kho là nút thật trên Windows. Ô đã đặt lên dòng trả lời vẫn chỉ dùng chuột để còn kéo được | Ca W02 |
| M11 | Nhẹ | Dư dấu cách trước dấu chấm ở câu "không lưu file ghi âm ." | Chuỗi gõ sai | Sửa trong `AppStrings.resx` | |
| M12 | Vừa | Xóa bộ thẻ: database đã đổi nhưng danh sách vẫn như cũ tới khi mở lại trang | Hộp thoại đóng làm trang tự tải lại bằng dữ liệu cũ; lần tải sau khi xóa bị bỏ vì trang đang bận | `ReloadGate`: đang tải mà có yêu cầu mới thì tải thêm một lượt. Dùng ở hai trang thẻ từ và ở `VfDataPage`, trang nền của Cửa hàng, Bạn bè, Nhiệm vụ… vì có cùng cách viết; ở các màn này chưa bắt gặp lỗi khi thử | `ReloadGateTests` (2 test) |
| M13 | Vừa | Trình đọc màn hình không biết công tắc nào đang bật; công tắc ở trang thông báo và trang đồng ý dữ liệu còn không có tên | `VfToggleSwitch` không báo tên và trạng thái | Thuộc tính `Label` bắt buộc, component tự đọc "đang bật", "đang tắt" | `EverySwitch_HasANameForScreenReaders` |

## Còn lại, chưa sửa

- `docker compose up` không đặt `JWT_SECRET_KEY` thì API tự dừng, vì khóa mặc định trong `docker-compose.yml` bị bộ kiểm tra cấu hình từ chối. Cách chạy ghi trong `docs/PHAT_HANH.md`.
- App Windows: gỡ một từ khỏi dòng trả lời vẫn cần chuột (xem M10).
