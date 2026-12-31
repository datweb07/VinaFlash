# Lỗi tìm thấy và đã sửa, đợt Windows 2.0.0

Mức: **Chặn** không dùng được, **Nặng** mất dữ liệu hoặc hỏng một phần lớn, **Vừa** làm sai một việc, **Nhẹ** khó chịu.

## Phần được giao sẵn (mục 3)

| Mã | Mức | Gặp lại | Nguyên nhân | Đã sửa |
|---|---|---|---|---|
| V01 | Chặn (Store) | Câu do AI viết không có chỗ báo cáo | Chưa có tính năng | Nút "Báo câu này" ở Bông, nhập vai, bảng giải thích; có hàng chờ ở trang quản trị. Máy chủ cũ thì mở trang góp ý |
| V02 | Vừa | Cắm tai nghe lúc đang nghe, tiếng vẫn ra loa cũ | App chỉ hỏi loa mặc định lúc mở luồng tiếng | `DefaultDevices` nghe Windows báo, mở lại luồng và đi tiếp chỗ dở |
| V03 | Vừa | Để yên trang có nhân vật, CPU không về nghỉ | Hoạt họa chờ lặp mãi | Trên Windows nghỉ sau 20 giây, Bông sau 28 giây; động vào là chạy lại |
| V06 | Nặng | Máy Windows thiếu bộ đọc thì giọng thu sẵn cũng im | Phát tệp thu sẵn đi nhờ đối tượng của bộ đọc | Tệp thu sẵn phát thẳng, thiếu bộ giải mã AAC thì về giọng máy |

## Nợ cũ (mục 4)

| Mã | Mức | Gặp lại | Nguyên nhân | Đã sửa |
|---|---|---|---|---|
| N01 | Vừa | Người bị khóa không biết vì sao | Lý do chỉ nằm trong nhật ký quản trị | Thêm cột `LockReason`; chỉ hiện khi mật khẩu đúng |
| N02 | Vừa | Tìm bạn theo tên hiển thị không ra | Chỉ tìm theo tên người dùng | Tìm cả tên hiển thị, trừ hồ sơ Riêng tư |
| N03 | Vừa | Tải lên tệp đổi đuôi vẫn nhận | Chỉ tin loại tệp do trình duyệt khai | Đọc những byte đầu của tệp, sai thì `MEDIA_WRONG_KIND` |
| N04 | Nặng (riêng tư) | Xóa tài khoản xong, dữ liệu còn trên máy | Không có bước dọn ở máy | Hết hạn chờ thì hỏi máy chủ rồi xóa dòng dữ liệu, ảnh, tệp giữ lại |
| N05 | Vừa | Bấm Esc ở trang thường không quay lại | Chỉ bài học nghe phím Esc | Mọi trang. Đang gõ thì lần đầu thoát ô nhập, lần sau mới quay lại |
| N06 | Vừa | Gõ nhanh rồi Enter, mất chữ cuối | Enter tới trước khi ô nhập báo chữ mới | Chép chữ trong ô trước khi xử lý Enter |
| N07 | Vừa | Có bảng trượt, trình đọc màn hình vẫn đọc trang bên dưới, Tab chạy ra ngoài | Trang bị che vẫn nằm trong cây trợ năng | `QuietPage` ẩn phần bị che và giữ Tab trong bảng |
| N08 | Nhẹ | Ô nhập không có tên | Nhãn nằm rời ô | Đặt tên ô ở Sửa thẻ, Nhân vật, Quyền riêng tư |
| N09 | Vừa | Đăng nhập lúc đang ở Hồ sơ, trang vẫn ghi "Khách" | Trang không biết tài khoản vừa đổi | Hiện khung chờ rồi tải lại, năm lượt gọi chạy cùng lúc |

## Tìm thêm trong đợt này

| Mã | Mức | Gặp lại | Nguyên nhân | Đã sửa |
|---|---|---|---|---|
| M01 | Vừa (riêng tư) | Lỗi mang đường dẫn tệp, ví dụ `C:\Users\<tên>\...`, thì báo cáo Sentry có tên người dùng Windows | Bộ làm sạch chỉ bỏ email, khóa, dãy số, chữ trong nháy | Bỏ cả đường dẫn; có test |
| M02 | Nhẹ | Trên máy tính, app bảo "chạm" | Chữ dùng chung với điện thoại | Bản Windows đổi thành "bấm" |
| M03 | Nhẹ | Lưu mã QR, app báo đã vào "thư viện ảnh" mà Windows không có | Chữ dùng chung | "Đã lưu mã QR vào Ảnh, thư mục VinaFlash" |
| M04 | Nhẹ | Trang quyền riêng tư ghi "Kiếm tiền / Mua hàng" | Thuật ngữ nội bộ | "Mua hàng trong app" |
| M05 | Nhẹ | Trang quản trị thiếu lời cho lỗi N03 | Quên thêm, test web bắt được | Đã thêm tiếng Việt và tiếng Anh |
| M06 | Nhẹ | Bộ kiểm của Microsoft cảnh báo app không khai chế độ DPI | WinUI tự bật lúc chạy, tệp khai báo không ghi | Thêm `Platforms/Windows/app.manifest` khai PerMonitorV2 |
| M07 | Nhẹ | Bộ kiểm của Microsoft báo ảnh biểu tượng quá 200 KB | Ảnh ô lớn ở độ phóng 400% nặng 507 KB | Không đưa cỡ đó vào gói; Windows tự lấy cỡ dưới |
| M08 | Vừa (tài liệu) | `BAN_GIAO.md` ghi "khóa 48 bài xuất bản là màn Học chuyển sang nó" nhưng app không làm vậy | App chỉ hỏi máy chủ đúng khóa đang có trên máy | Chưa đổi app: đổi khóa làm lộ trình của người đang học thay hẳn, cần bạn quyết. Đã sửa câu trong tài liệu và không nhắc "48 bài" ở chữ cho Store |
| M09 | Vừa | Google gỡ cả ba mô hình thì Bông cứ mời "gửi lại nhé" mãi | Máy chủ coi "mô hình không còn" như vấp tạm | Máy chủ phân biệt: mô hình bị gỡ hoặc khóa hỏng thì báo Bông đang nghỉ. App cũ cũng hiểu. Có test |
| M10 | Vừa | Trang có nhiều ô nhập phải bấm Esc nhiều lần mới quay lại | Rời ô nhập thì Windows trao bàn phím cho ô kế tiếp | Trao cho khung trang, bấm Esc hai lần là về |
| M11 | Vừa | Trình giữ mật khẩu gõ hộ rồi Enter liền thì báo "Mật khẩu không được để trống" | Windows báo chữ mới trễ một nhịp | Chờ 80 ms rồi mới nộp ở trang Đăng nhập và Mật khẩu |
| M12 | Nhẹ | Bảng chỉ có chữ đang mở, Enter mở chồng thêm bảng | Bàn phím còn ở nút bên dưới | Enter và dấu cách không bấm nút nằm dưới lớp đang mở |
| M13 | Nặng | App "tự đóng" mà Sentry không nhận được gì | Lỗi ném ra trong hàng đợi giao diện, kể cả sau `await`, làm WinUI tắt app ngay, không gọi hai chỗ ghi lỗi đang có. Mọi bản Windows trước đều vậy | `CrashWatch` bọc hàng đợi và bộ hẹn giờ, ghi lỗi rồi để app tắt như cũ. Đã làm văng sáu kiểu, cả sáu đều có báo cáo ở lần mở sau, không lộ dữ liệu riêng |
| M14 | Nặng | Câu thu sẵn im lặng, bấm nghe lại bao nhiêu lần cũng im | Loa mở sẵn ở tần số của câu trước hoặc mặc định 16 kHz; câu mới 24 kHz phải đợi loa rút hết, nhưng app cứ rót im lặng vào nên loa không bao giờ cạn. Có từ 1.9.0, gặp khi loa mở nhanh hơn lúc giải nén câu đầu | Đang đợi thì ngừng rót; loa cho câu thu sẵn mở đúng 24 kHz ngay từ đầu. Đo mức âm thật của app: 8/8 lần nghe được, trước khi sửa 0/12 |
| M15 | Vừa | Từ 0 giờ tới 7 giờ sáng, biểu đồ thống kê và số thẻ mới mỗi ngày vẫn tính là hôm qua | Hai chỗ này cắt ngày theo giờ quốc tế, còn chuỗi ngày và nhiệm vụ theo giờ Việt Nam | Cắt ngày theo giờ Việt Nam ở cả app lẫn API. Có test lúc 0 giờ 10 |
| M16 | Nhẹ | Mở rương lần thứ hai và chạm liền để xem nhanh thì hình đồng xu biến mất, chỉ còn chữ "+50" | Lúc bỏ qua hoạt cảnh, app thêm rồi gỡ ngay năm hình đồng xu bay. Windows bỏ vẽ luôn đồng xu cùng tệp đang nằm trên màn hình | Đã chạm để xem nhanh thì không thả hình bay nữa. Thử 6 lần mở liền đều đủ hình |
| M17 | Nhẹ | Cửa sổ thấp (911×512, 420×440, cả 1366×768): đồng xu và kim cương bay lên đè vào dòng "Bạn nhận được…", rương quà che tên người gửi | Vị trí tính theo giữa màn hình, chưa tính chiều cao cửa sổ | Dời rương xuống khoảng trống giữa chữ và nút, hết chỗ thì thu nhỏ. Chỉ đổi trên Windows |
| M18 | Nhẹ | Trang Quà và chuỗi chung ở cửa sổ rộng 420: nút "Nhiệm vụ" bị cụt chữ cuối | Lề trong nút quá rộng khi có bốn nút | Bớt lề khi hàng có từ bốn nút |
| M19 | Nhẹ | Trình đọc màn hình không nói ô đáp án nào đang được chọn | Nhãn trợ năng của ô chỉ có chữ, thiếu trạng thái | Thêm ", đang chọn" vào nhãn trên Windows |
| M20 | Vừa | Mất mạng thì trang Bạn bè quay hơn 14 giây mới báo; Quà, Nhiệm vụ, Bảng tin, Cửa hàng cũng chờ lâu gấp nhiều lần | Trang hỏi máy chủ lần lượt từng câu, mỗi câu chờ hết giờ rồi mới tới câu sau | Hỏi các phần phụ cùng lúc (FriendsPage, FriendEngagementPage, QuestsPage, SocialPage, ShopPage). Làm mới phiên vốn đã gộp một lượt nên chạy song song an toàn |
| M21 | Nhẹ | Trang Máy nghe bạn thành gì: đã hiện kết quả mà nút vẫn ghi "Máy đang nghe" | Nút không được cập nhật khi lượt nghe xong | Ẩn nút nghe, thanh âm lượng và nút Nói xong khi có kết quả (chỉ Windows) |
| M22 | Vừa | Người chưa mua gói nói với Bông một câu, bấm quay lại (hoặc tắt app) rồi mở lại thì bị khóa "Hẹn bạn tuần sau", mất phần còn lại của cuộc thử | App thấy "đã hết cuộc thử của tuần" là đóng cửa ngay, không hỏi máy chủ xem còn cuộc đang dở trong ngày không | App hỏi máy chủ trước; máy chủ vốn đã cho nói tiếp cuộc đang dở trong ngày, nên sửa phía app là đủ, máy chủ cũ cũng chạy |
| M23 | Vừa | Hộp giọng nói: thu xong chưa bấm Giữ mà rời trang, hoặc app bị tắt giữa lúc thu, thì bản thu nằm lại trên máy, người học không thấy để xóa | Trang chỉ xóa bản dở khi rời lúc đang thu; không có chỗ nào dọn tệp mồ côi | Rời trang là xóa bản chưa giữ; mở trang thì dọn tệp không thuộc bản thu nào (chỉ Windows, điện thoại ghi ở NGHI_DAI) |
| M24 | Nhẹ | Thoát bài khi chưa trả lời câu nào: năng lượng được trả lại nhưng dòng "Đã trả lại 15 năng lượng" không bao giờ hiện | Dòng báo gắn vào trang bài học, mà trang đó đóng ngay sau đó | Về trang Học rồi mới báo |
| M25 | Nhẹ | Việc sắp tới đã qua: chọn câu đã dùng rồi Lưu, dòng "Đã ghi … câu bạn dùng thật" không hiện | Như M24: báo rồi rời trang ngay | Về trang danh sách rồi mới báo. Đã rà cả app, không còn chỗ nào báo trước khi rời trang |
| M26 | Vừa | Cửa sổ Bắt chữ đang ở trên cùng: bấm Lưu từ thì lưu được nhưng không hẹn đồng bộ, vì câu báo cho trình đọc màn hình ném lỗi giữa chừng. Dòng báo của cửa sổ chính hiện đúng lúc ấy cũng ném lỗi | Hàm đọc của MAUI tìm cửa sổ đang ở trên, gặp cửa sổ không phải trang của app thì ném lỗi | `Announcer.Say` tự tìm chỗ để báo ở đúng cửa sổ, không ném lỗi. Điện thoại vẫn dùng hàm cũ |
| M27 | Vừa | Cũng lúc đó, mọi việc chạy ngầm của cửa sổ chính (chuyển trang, hỏi cập nhật, hiện phần thưởng, đọc trang cho trình đọc màn hình) ném lỗi "Unable to determine the current Shell" | `Shell.Current` của MAUI chỉ dùng được khi cửa sổ chính ở trên | `AppShell.Main` thay cho `Shell.Current` ở mọi nơi. Máy một cửa sổ chạy như cũ |
| M28 | Nhẹ | Bắt chữ: lưu xong, trình đọc màn hình vẫn đọc nút là "Lưu từ …" | Tên đọc không đổi theo chữ trên nút | Đổi tên đọc thành "Đã lưu: …" |
| M29 | Vừa | Sự kiện đã hết: trang Sự kiện hiện trống mà nút "Học nhận Bông Tuyết" vẫn nằm ở đáy, mời kiếm thứ không còn nhận được | Nút vẽ từ bản lưu cũ, khi trang chuyển sang trống thì không ai gỡ | `Undecorate` gỡ lớp phủ mỗi khi trang trống, lỗi hay thành trang khách. Hàng ghim của mình ở Giải đấu cũng gỡ theo cách này |
| M30 | Nhẹ | Máy chủ trả lời chậm: câu "chờ thêm chút" không thấy ở trang có khung chờ dài (Giải đấu) | Câu nằm cuối khung chờ, khuất dưới đáy cửa sổ | Đưa lên đầu khung chờ và để trong khung chờ dùng chung, nên Hồ sơ, Thông báo và các trang khác cũng có |
| M31 | Nhẹ | Hộp giới thiệu sự kiện có thể bật lên khi người học đã rời trang Học (dữ liệu về muộn) | Hộp hiện ngay khi có dữ liệu, không xem đang ở trang nào | Chỉ hiện khi còn ở trang Học và không có hộp khác. Tìm thấy khi đọc mã, chưa gặp lúc chạy |
| M32 | Vừa | Mở trang Bông là bộ nhớ nhảy từ 212 lên 595 MB, kể cả khi chưa đăng nhập hay chưa khai tuổi. 270 MB trong đó giữ tới lúc tắt app | Mô hình nghe được nạp ngay khi mở trang; thư viện toán bên trong giữ một vùng nhớ cho mỗi nhân CPU | Chỉ nạp khi vào được hẳn; thư viện toán chạy một luồng. Ở cửa: 214 MB. Vào hẳn: 472 MB. Ba câu nói thử vẫn nghe đúng. Chỉ đổi trên Windows |
| M33 | Nhẹ | Người dùng thử bấm "Trò chuyện mới" trong bảng của Bông: bảng đóng, không có gì xảy ra | Gói thử có một cuộc mỗi ngày, máy chủ trả lại cuộc đang dở, app không nói gì | Nói "Gói thử có một cuộc trò chuyện mỗi ngày, nên mình nói tiếp cuộc này nhé." Gói Max mở cuộc mới như cũ. Ca `AI-cuoc-moi` |
| M34 | Nhẹ | Trình đọc màn hình và phím Tab gặp ảnh đại diện là "nút" nhưng bấm không làm gì (30 nút như vậy ở Giải đấu) | Ảnh nào cũng được bọc trong nút, kể cả khi không có việc để làm | Ảnh không có việc thì là hình (chỉ Windows). Ca `A11Y-anh-khong-phai-nut` |
| M35 | Nhẹ | Năm trang có hàng nút chọn: trình đọc màn hình không nói mục nào đang chọn | Chỉ đổi màu | `OutlinedButton.IsChoice` thêm ", đang chọn" (chỉ Windows). Ca `A11Y-dang-chon` |
| M36 | Vừa | Dùng càng lâu app càng phình: 2 giờ từ 524 lên 1.093 MB và còn tăng. Bản 1.9.0 cũng vậy (75 vòng: 322 lên 411 MB). Có thể là lý do của những lần app tự đóng sau khi mở lâu, nhưng chưa chứng minh được | Mỗi ảnh đại diện, thanh tiến độ, đường kẻ vẽ bằng Win2D giữ lại mặt vẽ sau khi rời trang, vì MAUI không gọi `RemoveFromVisualTree` (đếm trong bộ nhớ: 484 lên 2.952 cái sau 75 vòng) | `CanvasSweep` dọn mặt vẽ khi hình rời trang (chỉ Windows). Sau khi sửa: 95 cái, không tăng. Chạy lại 2 giờ, 439 vòng: bốn mốc cuối 512, 504, 504, 509 MB. Mười trang mở lại vẽ giống hệt. Ca `BN-2-gio` |
| M37 | Nhẹ | Máy chậm, bấm nghe liên tiếp ngay lần đầu: hai giọng có thể chồng nhau một thoáng. CI bắt được (`HammeringTheButton_NeverPlaysTwoAtOnce`), chưa nghe thấy trong app | Câu chờ câu trước quá 300 ms thì đi tiếp mà không giữ chỗ ở loa, nên câu kế không biết để chờ nó. Lần đầu mở danh sách giọng cũng bị tính vào 300 ms này | Mỗi câu chờ mọi câu trước còn chưa rời loa; mở danh sách xong mới tính giờ. Hai test mới. Gói Store dựng 10:46 ngày 31/12 chưa có phần sửa này |
