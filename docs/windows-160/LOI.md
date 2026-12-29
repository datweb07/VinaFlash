# Lỗi đã gặp

Mức: Chặn, Nặng, Vừa, Nhẹ. "Trước" là bản 1.5.0, "Sau" là bản 1.6.0 đang dựng.

## 1. Mã `0xC00000FD` khi mở (Nặng nhất theo báo cáo cũ; thực tế chỉ có ở bản phòng thử)

- **Gặp lại:** bản dựng có `VfLab`, đặt `VF_LOG`, khóa tệp log lúc app ghi. Văng 1/1, cùng mã và trùng cả 8 dòng gọi hàm với vết bắt được ở đợt trước. Không khóa tệp thì không văng.
- **Nguyên nhân:** `LabScript.Mark` ghi log ngoài `try` trong một `async void`. Tệp đang bị chương trình khác giữ thì ném lỗi. Hàm `UnhandledException` lại ghi vào đúng tệp đó và ném tiếp. Lỗi ném ra từ trong hàm xử lý lỗi làm Windows tràn ngăn xếp.
- **Bản Store không có đoạn mã này** (`VF_LAB`), nên người dùng không gặp đúng lỗi này.
- **Sửa:** `LabMemory.Write` không bao giờ ném lỗi; `CrashReports.Save` bắt thêm lỗi không có quyền ghi, cùng lý do.

## 2. Mở app hai lần gần nhau thì một bản tự tắt (Chặn)

- **Gặp lại:** chạy hai tiến trình cùng lúc, 5 lượt. 1.5.0 văng 3 lượt, mã `0xC000027B`. Người dùng gặp khi bấm đúp hai lần vào biểu tượng vì app chưa hiện.
- **Nguyên nhân:** hai bản cùng mở `preferences.dat`: "being used by another process". Không văng thì hai bản cùng chạy, cùng ghi một tệp SQLite và tranh phím Ctrl+Alt+V.
- **Sửa:** `Platforms/Windows/MainWindow.cs`: chỉ một bản chạy, lần mở sau đưa bản đang chạy lên trước. Tắt ngang thì Windows tự nhả khóa.
- **Thử lại:** 0/5 văng, luôn còn đúng một bản; mở thêm 3 bản cùng lúc còn 1; tắt ngang rồi mở lại được.

## 3. Lỗi bất kỳ trong một số nút làm app tắt ngay (Nặng)

- **Nguyên nhân:** lambda `async` đưa vào tham số kiểu `Action` bị biên dịch thành `async void`, không đi qua `Safely`. Có ở màn chào mừng (5 nút), Cài đặt (2), sự kiện, chọn ngân hàng, giải đấu. Thử cố ý: lỗi lọt ra là app tắt trong 1 giây, mã `0xC000027B`.
- **Sửa:** thêm bản nhận `Func<Task>` cho `Touchable`, `Primary`, `Choice`, `Toggle`.
- **Test canh:** `AsyncLambdas_NeverBecomeAsyncVoid`.

## 4. Cửa sổ co nhỏ tới mức không còn nút (Vừa)

- **Trước:** co được tới 300×200, chỉ còn chỏm tóc Flashy. **Sau:** nhỏ nhất 420×440.

## 5. Nút và chữ kéo dài hết màn hình (Vừa)

- **Trước:** ở 1920 px nút "Bắt đầu" dài gần hết màn hình. **Sau:** gom giữa, rộng 760.

## 6. Mũi tên "Back" ở màn chào mừng bấm không có gì xảy ra (Vừa)

- **Sửa:** ẩn ở bước đầu, chỉ hiện khi lùi được.

## 7. Nút X trong bài học không bấm được bằng chuột (Nặng)

- **Gặp lại:** cả 1.5.0 và 1.6.0 đang dựng. Bấm vào giữa nút X: không có gì xảy ra. Chỉ mép trên và mép dưới nút là ăn. Phím Esc vẫn được.
- **Nguyên nhân:** phần màu của thanh tiến độ rộng bằng cả thanh rồi trượt sang trái. Phần thừa bị cắt nên không thấy, nhưng Windows vẫn cho nó nhận chuột và nó nằm đè lên nút X.
- **Sửa:** `VfProgressBar`, `DualProgressBar`, `SkeletonBox` không nhận chuột. **Thử lại:** bấm 4 điểm trong nút, cả 4 hiện bảng hỏi.

## 8. Ảnh đại diện bị cắt gần hết (Nặng)

- **Trước:** giải đấu, bạn bè chỉ thấy một góc nhỏ của ảnh. Hũ năng lượng và cảnh lễ hội dùng cùng cách vẽ.
- **Nguyên nhân:** trên Windows `ClipPath` gọi sau `Scale` cắt thêm theo cỡ khung nhìn chưa co giãn.
- **Sửa:** `Components/ScaledClip.cs`: cắt trước khi co giãn. **Test canh:** `ScaledDrawings_ClipBeforeScaling`.

## 9. Mở khung bài học ở mép dưới thì nút "Bắt đầu" nằm dưới thanh tab (Vừa)

- **Nguyên nhân:** `CollectionView.ScrollTo` trên Windows không tính thanh tab nổi, và lần cuộn không hoạt họa để lại bộ xử lý kéo ngược danh sách ở lần sau.
- **Sửa:** `Platforms/Windows/ListScroll.cs`. **Thử lại:** nút "Bắt đầu" nằm trọn trên thanh tab ở 1366×768.

## 10. Trình đọc màn hình đọc tên lớp .NET ở mỗi dòng danh sách (Vừa)

- **Trước:** đọc "Microsoft.Maui.Controls.Platform.ItemTemplateContext". **Sửa:** `QuietListItems.cs`, dòng danh sách không còn là chỗ dừng riêng.

## 11. Bấm đúp "Bắt đầu" ở màn chào mừng thì nhảy qua một câu hỏi (Vừa)

- **Sửa:** bước mới chỉ nhận bấm sau 0,5 giây.

## 12. Ô nhập chữ có hai khung lồng nhau (Nhẹ)

- **Sửa:** `PlainTextBox.cs` bỏ khung riêng của Windows khi ô đã có khung của app.

## 13. Khách mở Giải đấu, Bạn bè ở cửa sổ thấp không cuộn tới được nút "Đăng nhập" (Vừa)

- **Sửa:** `GuestGate` cuộn được.

## 14. Lỗi do chính đợt này gây ra: đóng app thoát với mã `0xC000027B` (Chặn, chưa từng phát hành)

- **Nguyên nhân:** ẩn cửa sổ lúc MAUI đang gỡ nó, cửa sổ báo mất tiêu điểm hai lần, MAUI ném lỗi. 1.5.0 không bị.
- **Sửa:** ẩn ở sự kiện `AppWindow.Closing`, trước khi gỡ. **Thử lại:** 6/6 lần thoát mã 0. Từ đây mọi phép thử đóng app đều kiểm mã thoát.

## 15. Đăng ký để trống báo "Có chút trục trặc", Enter không gửi (Vừa)

- **Trước:** ô trống hoặc sai định dạng thì gửi lên máy chủ rồi hiện câu chung; máy chủ lỗi khi đăng nhập lại báo như sai mật khẩu.
- **Sửa:** `AuthPage.cs`, `PasswordPage.cs`, `VinaFlashApiClient.cs`: kiểm ngay trên máy, báo đúng ô sai, Enter sang ô kế rồi gửi.

## 16. Làm đầy bình năng lượng xong, số xu và kim cương trên thanh không trừ (Vừa)

- **Sửa:** `EnergySheet.cs` lấy lại số dư sau khi mua. **Thử lại:** 60 còn 52 kim cương, khớp database.

## 17. Nút ở màn mở rương, ăn mừng kéo hết bề ngang cửa sổ (Nhẹ)

- **Sửa:** `ChestOpeningPage.cs`, `RewardCeremonyPage.cs` giới hạn cùng bề rộng nội dung.

## 18. Cửa sổ Bắt chữ có tên "B?t ch?" trên thanh tác vụ, rê chuột vào đâu cũng hiện bong bóng "Esc" (Vừa)

- **Nguyên nhân:** MAUI đặt tên cửa sổ qua bảng mã cũ của máy; phím tắt gắn vào khung nền thì Windows tự hiện bong bóng cho cả khung.
- **Sửa:** `CaptureHotkey.cs`: tên cửa sổ "VinaFlash", tắt bong bóng.

## 19. Bấm Ctrl+Alt+V khi chưa chép gì thì báo "không thấy từ trong đoạn này" (Nhẹ)

- **Sửa:** `CaptureView.cs` nói rõ là chưa có chữ và phải làm gì.

## 20. Bấm "Lời mời kết bạn" lại mở tab danh sách bạn (Nhẹ)

- **Sửa:** `SocialPage.cs`, `FriendsPage.cs` mở thẳng tab lời mời.

## 21. Ôn thẻ: bấm phím cách để lật thì bị đưa về trang trước, không có phím chấm điểm (Nặng với người dùng bàn phím)

- **Nguyên nhân:** Windows luôn trao bàn phím cho mũi tên quay lại trên thanh tiêu đề ở mỗi trang mới mở.
- **Sửa:** `WindowsKeys.cs` (mũi tên không còn là chỗ dừng, tên đọc là "Quay lại"), `StudyPage.xaml.cs` (cách hoặc Enter lật, 1 đến 4 chấm). **Thử lại:** 5 thẻ, lịch ôn trên máy và máy chủ khớp từng thẻ.

## 22. Đi bằng phím Tab không thấy đang ở nút nào (Nặng với người dùng bàn phím)

- **Nguyên nhân:** lớp bấm phủ trên nút có độ mờ 1%, khung của Windows mờ theo.
- **Sửa:** `WindowsKeys.cs`: đang ở nút nào thì lớp đó hiện rõ; nút nằm dưới thanh tab thì trang cuộn lên.

## 23. Trang Học: phím Tab chỉ vào được một bài rồi nhảy ra, kéo trang về chương 2 (Nặng với người dùng bàn phím)

- **Nguyên nhân:** danh sách của Windows mặc định chỉ dừng một lần, và dừng ở một khung "danh sách trống" vô hình.
- **Sửa:** `QuietListItems.cs`, `ListScroll.cs`: Tab đi qua từng bài; nút "Về bài đang học" đưa bàn phím tới đúng bài.
- **Còn lại:** Tab vào lộ trình luôn bắt đầu từ bài 1.

## 24. Đăng xuất rồi đăng nhập tài khoản khác thì thấy bộ thẻ, bài học của người trước (Nặng, mọi nền tảng)

- **Tái hiện:** máy dùng chung, A đăng xuất, B đăng nhập: bộ thẻ của A nằm trong danh sách của B, bài A chưa kịp đồng bộ được cộng cho B. Bản 1.5.0 cũng bị.
- **Nguyên nhân:** dữ liệu trên máy không ghi là của ai, lần đồng bộ đầu gửi hết lên tài khoản đang đăng nhập.
- **Sửa:** `LocalDbContext.ClaimAsync`, `LocalSyncService.cs`: đổi người thì cất dữ liệu người cũ vào `Data/accounts/<mã>.db3`, lấy lại khi họ đăng nhập, kể cả phần chưa đồng bộ. Dữ liệu của khách vẫn nhập vào tài khoản đầu tiên. **Test canh:** `SecondAccountOnSameDevice_NeverMixesWithTheFirst`.

## 25. Hộp thoại nhập chữ: Enter không có tác dụng; tên riêng, tiếng Việt bị gạch đỏ (Vừa)

- **Sửa:** `VfDialogPage.cs`, `AiTutorPage.xaml` (Enter gửi), `PlainTextBox.cs` (tắt soát lỗi của Windows).

## 26. Các lượt luyện ngắn in số 1 đến 4 nhưng bấm số không ăn; Enter lại quay về trang trước (Nặng với người dùng bàn phím)

- **Nguyên nhân:** chỉ trang bài học có xử lý phím; nút vừa bấm biến mất thì Windows trao bàn phím cho "Quay lại".
- **Sửa:** `Keyboarding.cs`, `WindowsKeys.cs`: mọi trang trắc nghiệm nhận số và Enter; nút người dùng không tự chọn thì không được bấm hộ. **Thử lại:** dạy Nghé 6 lượt, chuyến bay 10 bước, chỉ bằng phím.

## 27. Hỏi "Hủy đơn này?" mà nút mặc định lại là hủy; mua gói Pro nhưng chữ nói "kim cương" (Nhẹ)

- **Sửa:** `PaymentPage.cs` (nút chính là "Giữ lại"), năm câu trong `AppStrings.resx` dùng chung cho kim cương và gói. **Thử lại:** bấm Enter ở hộp thoại, đơn vẫn còn trong cơ sở dữ liệu.

## 28. Đổi tab thật nhanh thì cửa sổ trống trơn, phải mở lại app (Nặng)

- **Tái hiện:** bấm qua lại các tab khoảng 8 lần mỗi giây. Trang rỗng, thanh tab cũng mất, tiến trình vẫn sống.
- **Nguyên nhân:** mỗi cú bấm gọi chuyển trang ngay, lần sau chồng lên lần trước chưa xong nên khung trang của Windows rỗng.
- **Sửa:** `AppTabBar.SwitchAsync` trong `Components/Vf/Navigation.cs`: đổi lần lượt, chỉ tới tab bấm cuối. **Thử lại:** 60 lần đổi trong 7,5 giây, trang vẫn đủ.

## 29. Bấm đúp vào một dòng thì trang mở hai lần, phải lui hai lần (Vừa)

- **Sửa:** `AppShell.xaml.cs`, bỏ lần mở trùng trang trong 0,7 giây.

## 30. Tệp dữ liệu trên máy bị hỏng thì mọi trang báo lỗi, không tự hồi phục (Nặng, hiếm gặp)

- **Sửa:** `LocalDbContext.OpenAsync`: để tệp hỏng sang bên cạnh (`vinaflash.db3.hong-<giờ>`), mở tệp mới, lần đồng bộ tới tải đủ từ máy chủ. **Test canh:** `DamagedFile_IsSetAside_AndAppStillOpens`.

## 31. Mất mạng thì đóng app rồi tiến trình còn chạy hơn 3 giây (Nhẹ)

- **Sửa:** `App.xaml.cs`: trên Windows chỉ chờ gửi dữ liệu 0,7 giây; phần chưa gửi nằm trong máy và đi ở lần mở sau. **Đo lại:** 0,35 giây khi mất mạng, máy chủ treo hay có mạng.

## 32. Bảng "Có gì mới" chưa từng hiện trên Windows (Vừa)

- **Tái hiện:** nâng MSIX 1.4.1 lên 1.6.0, mở app: không có bảng nào.
- **Nguyên nhân:** Windows trả số phiên bản bốn phần ("1.6.0.0" ở MSIX, "1.6.0.1" ở EXE), app so nguyên chữ với "1.6.0".
- **Sửa:** `AppVersion.Short`, `AppUpdates.Current`; Cài đặt cũng hiện "1.6.0". **Test canh:** `ShortVersion_IsTheSameOnEveryPlatform`. **Thử lại:** nâng từ 1.5.0, bảng hiện một lần, mở lần hai không còn.

## 33. Câu gõ chữ hiện ra mà con trỏ không nằm trong ô (Vừa)

- **Tái hiện:** làm bài bằng bàn phím, tới câu "Dịch sang tiếng Việt", gõ luôn: không chữ nào vào, phải bấm chuột hoặc Tab.
- **Nguyên nhân:** không ai trao con trỏ cho ô; Windows để nó ở nút "Thoát bài học?".
- **Sửa:** `Keyboarding.StartTypingAsync`, gọi khi hiện câu ở bài học và luyện tập, chỉ trên Windows. **Thử lại:** một bài 8 câu chỉ dùng phím, ba câu gõ đều có con trỏ sẵn, kèm 225 lần đổi cỡ cửa sổ.

## 34. Một lần đổi trang kẹt thì khóa luôn thanh tab (Vừa, thấy một lần)

- **Thấy:** ngay sau khi mở app trong lúc máy đang dựng gói, bấm Luyện tập xong thì ba tab sau không ăn. Mở Hồ sơ vẫn được. Lặp lại 11 lần, có ép 14 luồng CPU, không gặp lại.
- **Nguyên nhân:** chưa tái hiện được nên chỉ suy ra: `AppTabBar` chờ lần đổi trang trước xong mới nhận lần sau, lần trước không bao giờ báo xong.
- **Sửa:** chờ tối đa 2,5 giây rồi nhận bấm tiếp.

## 35. Nút micro chết trên Windows (Nặng khi khóa "Tiếng Anh nền tảng" được công bố; hiện là Vừa)

> **Ghi lại cho đúng (29/12, đợt 1.7.0):** ở 1.6.0 phần nghe giọng nói trên Windows **chưa được viết** và **chưa thử micro thật lần nào**. Bản 1.6.0 chỉ ẩn nút. Phần nghe thật có từ 1.7.0, xem [LOI.md của đợt 1.7.0](../windows-170/LOI.md).

- **Thấy:** "Nói theo mẫu" có nút lớn "Nhấn để lặp lại" bấm chỉ báo không hỗ trợ. Trong mã, câu luyện nói ở 48 bài của khóa chưa công bố và nút "Micro" ở Gia sư AI cũng vậy.
- **Nguyên nhân:** Windows không có bộ nghe giọng nói, từ 1.6.0 cũng không còn quyền micro, nhưng các nút vẫn hiện.
- **Sửa:** ẩn nút và sóng âm ở "Nói theo mẫu", chỉ còn ô gõ câu; ẩn "Micro" ở Gia sư; bài học trên Windows bỏ câu luyện nói ngay khi mở. **Thử lại:** chèn một câu nói vào bài 2 ở database thử, đồng bộ về, bài vẫn 8 câu, đạt 100%, lưu lên máy chủ.

## 36. Tìm bạn bằng chuỗi quá dài báo "trục trặc" (Nhẹ)

- **Sửa:** ô tìm giới hạn 40 ký tự, bằng độ dài tối đa của tên người dùng.

## 37. Trang Từ điển tra từ nào cũng "Chưa có mục từ điển" (Vừa)

- **Tái hiện:** Luyện tập, Từ điển, gõ "went" hoặc hầu hết từ thường gặp.
- **Nguyên nhân:** trang này chỉ hỏi kho vài chục từ trên máy chủ, không dùng kho 10.000 từ đóng kèm app.
- **Sửa:** `RichContentLibraryViewModel.TapWordAsync` tra cả hai, máy chủ chậm quá 1,5 giây thì hiện nghĩa trong máy. **Thử lại:** "went" ra "go, đi"; "coffee" vẫn có câu ví dụ; chữ bịa vẫn báo chưa có.

## 38. Biểu tượng có nền trắng vuông trên thanh tác vụ tối (Vừa)

- **Thấy khi soi gói:** mọi cỡ biểu tượng là ô vuông trắng với hình nhỏ ở giữa.
- **Nguyên nhân:** ảnh gốc chừa lề rộng cho Android và được tô nền trắng cho mọi nền tảng.
- **Sửa:** Windows dùng `Resources/AppIcon/Windows/appicon.png`: cùng hình đó cắt sát, nền trong suốt. Android, iOS, macOS giữ nguyên. **Thử lại:** đặt 7 cỡ lên nền trắng và nền tối, đều rõ.

## Bộ nhớ khi chạy dài (chưa kết luận)

- Chạy bằng công cụ UI Automation, bộ nhớ riêng tăng chừng 3,5 MB mỗi lần mở trang. Soi vùng nhớ: phần tăng chủ yếu là đối tượng của UI Automation do công cụ thử giữ.
- Chạy bằng chuột thật 17 vòng: đứng quanh 255 đến 265 MB. Chạy 136 vòng trong 25 phút: 228 lên 339 MB, tức vẫn tăng chậm, khoảng 0,5 MB mỗi vòng ở cuối.
- App đóng ở vòng 143, Windows không ghi lỗi văng. Chưa rõ nguyên nhân, cần chạy lại hai giờ.
- Người dùng trình đọc màn hình nhiều giờ liền có thể thấy bộ nhớ tăng nhanh hơn, đóng mở lại app là hết.
