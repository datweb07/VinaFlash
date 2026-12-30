# Quyết định 1.8.0

Chỗ đề bài chưa rõ hoặc khác thực tế, và mình đã chọn gì.

## Khác với đề bài

| Đề bài ghi | Thực tế | Mình làm |
|---|---|---|
| `com.vinaflash.mobile` đang cài, có tài khoản thật | Điện thoại không có app này | Bản A cài mới, chạy với tư cách khách. Không tạo tài khoản trên máy chủ thật, nên phần cần đăng nhập ở bản A là `CHƯA THỬ` |
| `versionCode` bằng đúng bản đang cài | Không có bản nào để đọc | Đặt thấp hơn số của bản phát hành thật, để bản chính thức cài đè được |
| Chuỗi mô hình `gemini-helium` | Tài khoản gọi được, có lúc Google báo quá tải (503) | Giữ đầu danh sách, có dự phòng |
| Lời nhớ cũ của bạn: không dựng APK, không thử trên máy | Lần này bạn nói đã cắm điện thoại và bảo làm theo đề | Dựng và thử trên máy |

## Máy chủ

| Việc | Chọn | Vì sao |
|---|---|---|
| Cách gọi Gemini | Interactions API | Đo 13 lượt thật (bảng dưới): hai cách ngang nhau, nhưng Interactions chạy được cả ba mô hình và trả từng mẩu nhỏ hơn |
| Mức nghĩ của Flash Lite | `minimal` cho cả hai | Tài liệu và lượt gọi thật đều nhận |
| Cấu hình mô hình | Một dòng `AiTutor__Models` | Đổi thứ tự hay hạn mức không phải sửa mã. `AiTutor__Model` cũ không còn tác dụng với Gemini |
| Mô hình cuối cùng trong danh sách | Chờ tới 20 giây thay vì 4 | Hết chỗ lùi, chờ thêm còn hơn báo lỗi |
| Bảng mới | `ai_model_days`, `ai_model_calls`, `ai_memories`, hai cột mới ở `user_privacy_compliances` | Chỉ thêm, app và API cũ không đọc tới |
| Chi phí | Giá để trong cấu hình, mặc định 0 | Trần 5 USD không chặn nhầm gói miễn phí |
| Bông trong danh sách tình huống | Không đưa vào | App 1.5.0 đến 1.7.0 sẽ không hiện một mục nó chưa vẽ được |
| Mở lại màn Bông | Nói tiếp cuộc cũ trong 2 giờ; người chỉ có cuộc thử thì cả ngày là một cuộc | Lỡ thoát ra không mất cuộc thử của tuần |
| Đủ 18 tuổi | Năm nay trừ năm sinh phải **lớn hơn** 18 | Chỉ biết năm sinh, sinh cuối năm thì chưa chắc đủ. Người sinh 2008 phải đợi sang 2027 |
| Gói Max | Không bán cho người chưa đủ tuổi dùng AI | Họ mua xong không dùng được quyền lợi chính |
| Đồng ý cũ | Hỏi lại tất cả | Lời xin phép đã đổi: nói rõ Google, gói miễn phí, có thể có người đọc |
| Người học nói về tự hại | Trả lời viết sẵn, không gọi Google, không trừ lượt | Không để mô hình ứng biến ở chỗ này |
| Tắt trí nhớ | Xóa luôn những gì đã nhớ | "Tắt hẳn" đúng nghĩa |
| Người học rời đi giữa câu | Vẫn trừ một lượt, giữ phần đã đọc | Đã nhận lời đáp. Lỗi do AI thì không trừ |

### Lượt đo chọn cách gọi (chữ đầu tiên, giây)

| Mô hình | generateContent | Interactions |
|---|---|---|
| 3.5 Flash Lite | 6,38; 6,50; 3,17; 0,83 | 0,98; 4,66; 1,07 |
| 3.1 Flash Lite | 1,33; 1,26 | 1,71; 1,33 |
| Helium | Google báo quá tải (503) | 2,81 |

## App

| Việc | Chọn | Vì sao |
|---|---|---|
| Chỗ của Bông | Trang riêng, mở từ tab Luyện tập bằng một chạm. "Nhập vai" với Nghé, Cốm, Bác Cò nằm trong nút ba chấm của trang Bông | Bông là lối chính, không mất phần cũ |
| Tiếng Anh trong app | App vẫn chỉ có tiếng Việt | App chưa từng có bản tiếng Anh. Web, ghi chú phát hành có đủ hai thứ tiếng |
| Rảnh tay | Nâng thẳng trên trang Bông, không sửa `CallView` | Một màn, một cách nghe. `CallView` vẫn dùng cho nhập vai |
| Giọng của Bông trên Windows | Bộ đọc của Windows tạo tiếng, app tự phát | Biết độ to để mở miệng, câu nối câu không hở |
| Đang nghe thì không sửa chữ được | Khóa ô nhập lúc micro mở | Chữ đang nghe sẽ ghi đè chữ đang gõ |
| Im 8 giây (Windows), hai lượt im liền (Android) | Đóng micro, giữ chữ, chờ bấm Gửi | Không để micro mở mãi, không bíp liên tục |
| Khách chưa đăng nhập | Vẫn thấy Bông trong Luyện tập, vào thì được mời đăng nhập | Trước đây khách không biết có mục này |
| Phát hành riêng Android | Thêm ô "Chỉ Android" khi chạy tay workflow. Gắn thẻ vẫn dựng đủ | Windows giữ 1.7.0: máy chủ báo bản mới theo từng hệ máy nên người dùng Windows không bị báo nhầm (có test) |
| Nói liền nhiều câu trên Android | Tự mở lại bộ nghe rồi nối chữ, không dùng "phiên chia đoạn" của Android | Đã thử, máy OPPO bỏ qua tùy chọn đó |
| Chờ chữ sau khi bấm Gửi | 0,15 tới 4 giây, tùy câu đang nói đã ra được bao nhiêu chữ | Đề ghi 0,6 giây, nhưng máy này trả chữ chậm hơn thế và làm mất câu. Không mất câu vừa nói quan trọng hơn |
| Trò chuyện dài | Lúc mở bày 10 lời cuối, giữ nhiều nhất 24, còn lại sau nút "Xem lời cũ" | Bày hết một lúc làm máy yếu đứng (L14) |
| Khởi động nhanh hơn | Đưa hồ sơ khởi động riêng vào APK (`Platforms/Android/startup.aotprofile`) | Xem cách ghi lại bên dưới |
| Lượt nói trên Windows | Thêm hai nguồn thu chỉ có ở bản thử: `VF_MIC=raw` và `VF_MIC=loop` | Micro Realtek tự khử tiếng loa của chính laptop nên không thể vừa phát vừa thu |

### Ghi lại hồ sơ khởi động

Nên làm khi màn đầu tiên đổi nhiều. Hồ sơ cũ vẫn chạy đúng, chỉ bớt tác dụng.

1. Dựng bản Android Release cho máy ảo với `-p:VfGhiKhoiDong=true`. Gói ghi chỉ có mặt ở lần dựng này.
2. Trên máy ảo: `adb shell setprop debug.mono.profile aot:port=9999`, `adb forward tcp:9999 tcp:9999`.
3. Mở app, đi qua các màn chính, rồi `aprofutil -s -v -p 9999 -o src/VinaFlash.Mobile/Platforms/Android/startup.aotprofile`.
4. Dựng lại như thường.

## Máy chủ AI khi Google chập chờn

Mô hình hỏng liên tiếp thì nghỉ 2, 8 rồi 30 phút. Khi tất cả đều đang nghỉ, app vẫn hỏi lại một mô hình chỉ bị hỏng, chờ lâu hơn, thay vì báo lỗi ngay. Mô hình đã hết lượt trong ngày thì không hỏi lại.

## Bỏ máy ảo giữa chừng (30/12, sáng)

Chủ dự án nhắn: chỉ thử trên điện thoại thật. Máy ảo đã tắt. Các ca phải đổi cài đặt máy mà chưa kịp chạy (cuộc gọi đến, dữ liệu di động, hết dung lượng, khóa màn hình lúc Bông đang nói) để `CHƯA THỬ`, vì trên điện thoại thật không được đổi cài đặt. Những ca đã chạy trên máy ảo trước đó vẫn ghi rõ là máy ảo.

## Kết thúc sớm (30/12, trưa)

Chủ dự án nhắn dừng thử trên điện thoại, kiểm Windows rồi kết thúc. Bản A chưa được cài lên máy, mười ca cốt lõi trên bản A để `CHƯA THỬ`.

## Số của APK dựng ở máy

`versionCode` là 10, bằng bản 1.7.0 đang phát hành, nên cài đè được cả hai chiều. Bản do GitHub dựng lấy theo số lần chạy, từ 11 trở lên, nên cài đè được lên APK này.

## Ảnh giới thiệu

Điện thoại đã rút cáp nên ba ảnh chụp từ cửa sổ Windows cỡ điện thoại, trả lời của Gemini thật.
