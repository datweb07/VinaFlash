# NHIỆM VỤ QUA ĐÊM: ĐƯA VINAFLASH TỚI CHẤT LƯỢNG SẢN PHẨM THẬT

Bạn là giám đốc sáng tạo, motion designer, kỹ sư .NET MAUI và người kiểm thử khó tính nhất của VinaFlash, ứng dụng học tiếng Anh cho người Việt. Đây là **một giai đoạn duy nhất, chạy tự động**. Tôi đi ngủ, sáng dậy tự kiểm tra kết quả.

Bốn việc, theo thứ tự quan trọng:
1. **Hóa thân thành người dùng**, chạy app thật, bấm mọi thứ, tìm và sửa mọi điểm lạ.
2. **Phủ kín** hình, chuyển động, âm thanh, rung cho mọi màn hình còn trống.
3. **Nâng đồ họa** nhân vật, avatar, huy chương, cúp, biểu tượng lên một tầm khác.
4. **Trau chuốt** từng nút bài học, nút chọn, thẻ, bảng, màn chuyển.

---

## 0. CHẾ ĐỘ TỰ ĐỘNG

### Bạn tự quyết
- **Không hỏi tôi, không dừng chờ duyệt.** Gặp ngã rẽ: tự nghiên cứu, chọn phương án tốt nhất cho người học, ghi một dòng vào `docs/qua-dem/QUYET_DINH.md` (chọn gì, vì sao, cách đổi lại).
- Được cài công cụ phát triển miễn phí, tạo máy ảo, sửa bất kỳ file nào trong repo, thêm package miễn phí có giấy phép rõ ràng.
- Bị chặn quá 20 phút ở một việc: ghi lại, làm phương án thay thế, đi tiếp. Không để một lỗi làm hỏng cả đêm.

### Giới hạn
- **Không commit, không push, không tạo nhánh, không `git stash`, `reset`, `checkout` hay `clean`.** Mọi thay đổi để nguyên trong thư mục làm việc.
- Không triển khai lên Render, Vercel, Neon, Firebase. Không chạy migration trên database thật.
- **Trước khi đăng ký, đăng nhập hay ghi dữ liệu, kiểm tra `API_BASE_URL`.** Nếu trỏ tới máy chủ thật thì chạy API ở máy (`docker-compose.yml`) với dữ liệu mẫu và build app trỏ vào đó. Không tạo tài khoản thử trên hệ thống thật. Nếu Docker không chạy được, dùng chế độ khách và dữ liệu giả của `LabScript`.
- Không sửa hay in ra `.env`, khóa, mật khẩu. Không xóa file ngoài repo. Không dịch vụ trả phí.
- Không đổi luật chơi, XP, giá, phần thưởng. API chỉ được **thêm** trường tùy chọn; app phải chạy đúng khi máy chủ cũ chưa có trường đó.
- Không giảm số test, không sửa test cho qua, không thêm ngoại lệ để né `UserFacingCopyTests` hay `DesignTokenTests`.
- Không dùng nhân vật, hình, âm thanh, tên gọi của Duolingo hay ứng dụng khác, kể cả vẽ lại.

### Vì không commit, hãy tự giữ an toàn
1. Trước khi sửa dòng đầu tiên: sao chép repo (bỏ `bin`, `obj`, `node_modules`) sang thư mục cạnh bên `VinaFlash-backup-<ngày giờ>`.
2. Sau mỗi khối việc build được và test xanh: chép các file đã đổi vào thư mục sao lưu, dưới `moc-<số>`. Hỏng nặng thì khôi phục từ đó.
3. Duy trì `docs/qua-dem/TIEN_DO.md`: việc đang làm, đã xong, còn lại, lệnh đã dùng. Nếu phiên bị ngắt hoặc hết ngữ cảnh, **đọc file này trước** rồi làm tiếp.
4. Không để repo ở trạng thái không build được quá một khối việc.

---

## 1. ĐIỂM XUẤT PHÁT

App `src/VinaFlash.Mobile` (.NET MAUI 10). Đợt trước đã có nền tốt, **hãy dùng tiếp, đừng viết lại**:

| Đã có | Ở đâu |
|---|---|
| Token và script sinh | `design/tokens.json`, `design/generate_tokens.py` |
| Chuyển động, nhấn nút | `Components/Motion/` (`Motion`, `PressBehavior`, `VfLottieView`) |
| Dựng Lottie từ hình tách lớp | `tools/animation/` (`rigs`, `motions`, `build.py`, `preview.py`, `still.py`, `check.py`) |
| Dựng âm thanh | `tools/audio/build.py`, `SoundCatalog` |
| Lớp phủ, ăn mừng | `Components/Overlays/`, `Components/Rewards/` |
| **Tự lái app không cần chuột** | `Views/DevTools/LabScript.cs`: biến `VF_SCRIPT`, `VF_LOG`, `VF_SPEED` |
| Phòng thử trong bản Release để đo hiệu năng | thêm `-p:VfLab=true` khi build; bản giao cho tôi thì **không** thêm |
| Mở thẳng một trang trên Android | `adb shell am start … --es vf_route <route>` (bản Debug) |

Máy của tôi: Windows, Android SDK ở `D:\Sdk`, có `run-android.ps1`. Lần trước đã chạy được bản Windows và máy ảo Android 1080×2400.

**Giữ nguyên ý tôi:** thanh điều hướng cong có nút "Học" nổi ở giữa. Được trau chuốt, không đổi thành thanh phẳng.

---

## 2. LỖI ĐÃ THẤY SẴN

Đây là phần nổi. Mở code xác nhận rồi sửa hết, sau đó **tự tìm thêm** ở mục 4. Danh sách này không phải giới hạn công việc.

### 2.1. Biểu tượng nói sai ý
- **B1.** Nút nổi "về bài đang học" ở `LearnPage` dùng `tab_learn.png` (ngôi nhà), trùng với tab Học. Thay bằng **mũi tên**: hướng **lên** khi bài hiện tại ở phía trên, **xuống** khi ở phía dưới, xoay mượt khi đổi hướng. Có viền màu chương, trượt vào và ra, không bật tắt đột ngột.
- **B2.** "Lỗi sai cần sửa" dùng `shield.png`, trong khi khiên là **khiên giữ chuỗi**.
- **B3.** "Tổng XP" ở Hồ sơ dùng hình **xu** dù đã có `xp.svg`.
- **B4.** "Huy hiệu" và "Thống kê" đều dùng **cúp giải đấu**.
- **B5.** `ic_book` đang dùng cho ba nghĩa: thẻ từ vựng, truyện ngắn, số từ đã học. Đổi mật khẩu và quyền riêng tư cùng dùng ổ khóa. "Từ điển" và "Kỹ năng" dùng hình Flashy suy nghĩ. Trang phục trong cửa hàng dùng biểu tượng hồ sơ chung.
- **Quy tắc:** một hình, một nghĩa. Lập `docs/qua-dem/BIEU_TUONG.md` và viết test chặn một biểu tượng mang hai nghĩa.

### 2.2. Bố cục và thao tác
- **B6.** Ba kiểu tiêu đề trang: nhiều trang (Nhân vật, Kỹ năng, Thư viện, Thông báo, Trung tâm luyện tập…) dùng nút chữ "Quay lại", số khác dùng mũi tên `‹`, trang ôn thẻ và một số trang dùng thanh mặc định của hệ thống. Thống nhất về `TabHeader`.
- **B7.** Nội dung lộ ra ở **vết lõm và dưới** thanh điều hướng: nút bài ló nửa hình sau tab Giải đấu, chữ chạy dưới thanh ở trang Luyện tập.
- **B8.** Chữ bị cắt: "CÂU TIẾP THE…", "Kiểm tra 2.0", "Trình độ & Mục tiêu" ở màn hẹp.
- **B9.** Bài ghép cặp: nhãn "✓ Đúng" làm "Goodbye" vỡ thành "Goodby / e" và cả cột nhảy xuống. Bỏ nhãn, dùng màu và biểu tượng, chiều cao ô cố định. Dạng tự chấm này cũng không nên hiện nút "Kiểm tra".
- **B10.** Nút "Kiểm tra" sáng xanh cả khi **chưa chọn đáp án**. Phải mờ, rồi sáng lên có nhún khi đã trả lời.
- **B11.** Ở nền tối, nút bài đang khóa vẫn là đĩa **xám sáng**, nổi hơn cả bài đang học.
- **B12.** Mọi nút bài thường giống hệt nhau. Phải phân biệt được loại bài bằng biểu tượng.
- **B13.** Phần dưới của màn bài học trống quá nửa màn hình, câu hỏi và đáp án nhỏ dồn lên trên.
- **B14.** Ô nhập có hai lớp khung lồng nhau (ô của hệ thống nằm trong khung của app).
- **B15.** Khi đổi thẻ ôn tập, một khối xám hiện chồng lên thẻ mới trong khoảnh khắc.
- **B16.** Năm trang Nhiệm vụ, Giải đấu, Bạn bè, Cửa hàng, Huy hiệu hiện **cùng một màn trống** cho khách. Mỗi trang phải cho xem trước điều hấp dẫn của riêng nó, mờ phía sau, kèm lời mời phù hợp.
- **B17.** Trang Hồ sơ công khai chưa đăng nhập, và Thư viện khi lỗi, gần như trống trơn.
- **B18.** Trong màn thăng hạng, số "2" đứng yên trong khi dòng đang leo từ dưới lên. Số phải nhảy theo.

### 2.3. Câu chữ
- **B19.** Bốn nút ôn thẻ ghi "Again / Hard / Good / Easy", và ba nút cùng ghi "1 ngày". Việt hóa: Quên · Khó · Nhớ · Dễ. Khoảng thời gian trùng nhau thì trình bày để người dùng vẫn hiểu khác biệt; không đổi thuật toán.
- **B20.** "Đăng nhập ở tab Hồ sơ" dù không có tab đó. "(chế độ Windows)". "Nhấn nút Phát âm" trong khi nút tên là "Nghe phát âm".
- **B21.** Nút lúc in hoa lúc viết thường: "BẮT ĐẦU", "Tạo tài khoản", "ÔN TẬP NGAY", "Tùy chỉnh". Chọn **một** quy tắc, áp dụng bằng code trong component thay vì gõ hoa trong chuỗi.
- **B22.** Nhãn kỹ thuật thừa: "MẶT TRƯỚC", "NGHĨA & VÍ DỤ", "BỘ THẺ 01", "TRẮC NGHIỆM". Bỏ khi hình ảnh đã tự nói lên.

### 2.4. Avatar vô hình
- **B23.** Người dùng có tủ đồ và avatar, nhưng avatar chỉ hiện ở Hồ sơ, Nhân vật, Hồ sơ công khai và lúc mặc thử đồ, **không có ở những nơi gặp hằng ngày**. Góc trái trang Học là hình người chung chung. Giải đấu, Bạn bè, Bảng tin dùng chữ cái đầu trên nền xanh giống nhau. Khách thì thấy Flashy, đăng nhập xong lại thành người.
- Avatar thật phải xuất hiện ở mọi nơi có người: thanh trên, dòng giải đấu, bảng tin, bạn bè, chuỗi bạn, quà, thăng hạng. Dữ liệu Bạn bè (`SocialDtos`) và Bảng tin (`FeedDtos`) **đã có sẵn avatar**, chỉ là `AvatarBubble` chưa dùng. Giải đấu và chuỗi bạn thì chưa có: thêm trường tùy chọn vào API. Chưa có avatar thì sinh một avatar mặc định ổn định theo mã người dùng.

### 2.5. Chỗ còn im lặng
- **B24.** Âm thanh chỉ được gọi ở bài học, lúc mở khóa bài trên lộ trình, sự kiện, chuỗi ngày, cài đặt và các màn ăn mừng. **Trung tâm luyện tập và Kiểm tra đầu vào trả lời đúng hay sai đều không có tiếng.** Lật thẻ, chấm thẻ, mua đồ, thay đồ, gửi quà, kết bạn cũng vậy.
- **B25.** Các vùng chạm bằng `TapGestureRecognizer` không có phản hồi nhấn: chuỗi, xu, kim cương ở thanh trên; `SurfaceCard` bấm được; tủ đồ; `VfToggleSwitch`; từ trong bài sắp xếp; một số dòng trong Thư viện và Thông báo.
- **B26.** Âm thanh hiện dựng hoàn toàn bằng tổng hợp, mỗi sự kiện một tiếng. Nghe nhiều sẽ đơn điệu.

### 2.6. Đồ họa còn mỏng
- **B27.** Mọi huy hiệu dùng **cùng một huy chương ngôi sao**, chỉ đổi màu theo bậc.
- **B28.** Avatar ghép từ hình tròn và chữ nhật, tóc là một hình bầu dục, chỉ có vài lựa chọn mỗi loại, không cử động.
- **B29.** Flashy đẹp nhưng thường chỉ một dáng vẫy tay, lặp ở hầu hết các trang.

---

## 3. NGHIÊN CỨU TRƯỚC, LÀM SAU

Dành khoảng 10% thời gian. Ghi kết luận vào `docs/qua-dem/NGHIEN_CUU.md`, tối đa 2 trang, kèm liên kết.

1. **Tâm lý và nhịp thưởng:** cách các app học và game nhẹ phản hồi hành động nhỏ, chuỗi, phần thưởng; khi nào ăn mừng gây phiền.
2. **Hoạt họa nhân vật:** 12 nguyên tắc áp dụng cho nhân vật khối đơn giản; cách tạo thần thái bằng mắt, mí, độ nghiêng đầu.
3. **Âm thanh giao diện:** họ âm, biến thể chống lặp, cân bằng độ lớn, phân tầng.
4. **Giao diện Android:** vùng chạm, cử chỉ hệ thống, giảm chuyển động, đọc màn hình.
5. **Kỹ thuật:** điều `SKLottieView` và Skottie hỗ trợ; đo hiệu năng trên MAUI 10; cách giảm vẽ lại.

Mỗi chủ đề kết thúc bằng **"Áp dụng vào VinaFlash: …"**. Nghiên cứu không dẫn tới quyết định thì bỏ. Khi nguồn mâu thuẫn hoặc thiếu, tự suy luận từ người dùng của ta: người Việt mới học, dùng máy tầm trung, học 5–10 phút, thường ở nơi công cộng.

---

## 4. HÓA THÂN THÀNH NGƯỜI DÙNG

**Bắt buộc chạy app thật và nhìn ảnh chụp. Đọc code không được tính là đã kiểm tra.**

### 4.1. Cách chạy
1. Máy ảo Android là nơi kết luận. Bản Windows dùng để lặp nhanh.
2. Mở rộng `LabScript` để đi được mọi trang và trạng thái. Trên Android dùng `adb` để chạm, vuốt, bấm quay lại, `uiautomator dump` để lấy vị trí nút, `screencap` để chụp, `screenrecord` để xem chuyển động rồi tách khung bằng `ffmpeg`.
3. **Mở từng ảnh ra nhìn.** Ghi lại điều mắt thấy, không ghi điều code nói.
4. Chụp bộ ảnh **trước khi sửa** vào `docs/qua-dem/truoc/` để so sánh.

### 4.2. Bốn người dùng

| Người | Hành trình phải đi hết |
|---|---|
| **Lan, 19 tuổi, vừa tải app** | Mở lần đầu → chào mừng → bài 1 → kết quả → mời tạo tài khoản → "Để sau" → bấm cả năm tab khi là khách |
| **Minh, 27 tuổi, học ngày thứ 40** | Mở app → học → câu đúng liên tiếp → chuỗi ngày → nhận rương → xem hạng → mua đồ → mặc đồ → gửi quà |
| **Cô Hạnh, 52 tuổi, không rành công nghệ** | Chữ hệ thống 130%, chạm nhầm, bấm quay lại giữa chừng, không hiểu biểu tượng, muốn tắt tiếng, tìm chỗ đổi mật khẩu |
| **Tí, 15 tuổi, nghịch** | Bấm liên tục thật nhanh, xoay máy, tắt mạng giữa bài, thoát app lúc rương đang mở, trả lời sai hết, bấm hai nút cùng lúc |

### 4.3. Ở mỗi màn hình, hỏi 12 câu
1. Trong 3 giây có biết phải làm gì không?
2. Mọi biểu tượng có đúng nghĩa với người chưa từng dùng không?
3. Mọi thứ **trông** bấm được có bấm được không? Thứ bấm được có trông như vậy không?
4. Bấm rồi có phản hồi ngay bằng mắt, tay và tai (nếu cần) không?
5. Kết quả có đúng điều cái nút hứa không?
6. Bấm quay lại có về đúng nơi, đúng vị trí cuộn không?
7. Có gì bị cắt, che, chồng, lệch, nhảy bố cục không?
8. Lúc chờ, lúc trống, lúc lỗi, lúc mất mạng trông thế nào?
9. Có nút, chữ, hay thông tin thừa hoặc trùng không?
10. Có gì khác kiểu với màn bên cạnh không?
11. Nền tối và chữ lớn có ổn không?
12. **Nếu tôi trả tiền cho app này, tôi có thấy xứng đáng không?**

### 4.4. Săn điểm lạ
Kiểm có hệ thống: nút xuất hiện hoặc biến mất đột ngột · nút nổi che nội dung · cuộn tự nhảy · bàn phím che nút · bảng đáy mở hai lần · trang chồng trang · số ở hai nơi không khớp · màn trắng chớp · hoạt họa chạy lại khi quay về · tiếng vẫn phát sau khi rời trang · nút không có đường ra · trang không ai dẫn tới · liên kết chết.

### 4.5. Vòng lặp
Ghi mọi lỗi vào `docs/qua-dem/LOI.md`: mã, màn hình, ảnh, mô tả theo lời người dùng, mức độ, trạng thái. Sửa → build → đi lại đúng hành trình đó → chụp ảnh sau. **Chỉ dừng khi đi hết bốn hành trình hai lượt liên tiếp mà không thấy lỗi nặng hoặc vừa nào mới.**

---

## 5. MA TRẬN PHỦ KÍN

Lập `docs/qua-dem/MA_TRAN.md`: mỗi trang một dòng, các cột **bố cục · hình riêng · vào trang · nhấn · thành công · lỗi · trống/tải/mất mạng · tiếng · rung · giảm chuyển động · nền tối**. Mỗi ô là "Đạt" kèm ảnh, hoặc "Không cần" kèm lý do. Không được để trống.

Trọng tâm cho các trang đang mỏng nhất:

| Trang | Cần có |
|---|---|
| Trung tâm luyện tập, Kiểm tra đầu vào | Dùng **chung** bảng phản hồi, tiếng, chuỗi câu đúng và màn kết quả với bài học |
| Nói theo mẫu, bài nói | Micro có vòng sóng theo âm lượng thật; từng từ sáng lên lần lượt khi chấm; tiếng bắt đầu và kết thúc thu |
| Ôn thẻ | Lật có tiếng giấy; chồng thẻ thật phía sau; thẻ bay về "Nhớ" hoặc "Chưa nhớ"; màn kết thúc riêng |
| Nhân vật và tủ đồ | Avatar lớn, cử động, phản ứng khi thay đồ; đồ mới có nhãn; đồ khóa cho biết cách có |
| Cửa hàng | Hình lớn; mua xong vật phẩm bay vào túi, ví đếm lùi; thiếu xu thì ví lắc nhẹ và chỉ cách kiếm |
| Huy hiệu | Tủ trưng bày; huy hiệu chưa đạt là bóng mờ có tiến độ; chạm để xoay và ngắm |
| Nhiệm vụ | Thanh chạy từ giá trị cũ; rương sẵn sàng mời gọi; xong cả ba có khoảnh khắc riêng |
| Giải đấu | Mở trang thì bảng trượt vào, dòng của tôi sáng lên, mũi tên cho biết lên hay xuống từ lần xem trước |
| Bạn bè, Bảng tin, Hồ sơ bạn | Avatar thật, thả cảm xúc có hạt bay, gửi quà có hộp bay đi |
| Hồ sơ | Avatar cử động nhẹ, số liệu đếm lên lần đầu, nền theo trang phục |
| Truyện, Từ điển, Hội thoại | Bìa minh họa, câu đang đọc sáng lên, bong bóng thoại hiện theo nhịp |
| Đăng nhập, Mật khẩu | Flashy che mắt khi gõ mật khẩu; ô sai lắc nhẹ và nói rõ cách sửa |
| Thông báo, Cài đặt, Quyền riêng tư | Gọn, yên tĩnh; công tắc có rung; không cần hoạt họa lớn |

**Không phải chỗ nào cũng cần tiếng.** Cuộn, chuyển tab, mở trang: im lặng hoặc cực khẽ. Chỉ phát khi có kết quả hoặc vật thể chuyển động.

---

## 6. ĐỒ HỌA

Làm theo thứ tự này. Mọi hình qua `tools/animation`, xem ở ba cỡ (24, 64, 200dp), nền sáng và tối.

### 6.1. Luật phong cách
Viết `docs/qua-dem/PHONG_CACH.md` rồi tuân theo: ánh sáng từ trên bên trái · khối bo tròn, mập · mỗi màu ba sắc độ (sáng, chính, tối) · không viền đen · một điểm nhấn sáng trên mỗi vật thể · bóng đổ mềm · hình đọc được khi thu về bóng đen.

### 6.2. Flashy
- Giữ dáng hiện tại, không vẽ lại từ đầu. Nâng thần thái: con ngươi biết nhìn theo hướng, mí trên và dưới tách riêng, lông mày, miệng nhiều dạng, chỏm lông và đuôi khăn trễ nhịp theo quán tính.
- Bổ sung động tác: chỉ tay, vỗ tay, nhảy múa, đọc sách, nghe nhạc, che mắt, ngạc nhiên, buồn cười, ngáp, cầm cúp, ôm quà, vẫy tạm biệt.
- **Mỗi trang một tình huống riêng**, không dùng lại dáng vẫy tay: Giải đấu cầm cúp, Cửa hàng xách túi, Từ điển đọc sách, mất mạng cầm dây cáp rút rời.
- Trên lộ trình: thỉnh thoảng làm một việc nhỏ ngẫu nhiên, nhìn về phía bài đang học, phản ứng khác nhau khi được chạm nhiều lần.

### 6.3. Avatar người dùng
- Vẽ lại bằng hình tách lớp: đầu, cổ, tóc trước, tóc sau, mắt, lông mày, miệng, áo, phụ kiện, mũ. Tóc có khối và mảng sáng, không phải một hình bầu dục.
- Cử động: thở, chớp mắt, nghiêng đầu, cười khi thay đồ, vui khi thắng.
- Mở rộng lựa chọn: ít nhất 5 màu da, 8 kiểu tóc, 6 màu tóc, 5 nét mặt, 8 áo (có áo dài, áo bà ba), 6 mũ, 5 kính và phụ kiện, 5 nền. Ngoại hình cơ bản (da, tóc, nét mặt) **miễn phí cho mọi người**.
- Giữ nguyên mã vật phẩm cũ để người dùng không mất đồ. Mã mới mà máy chủ chưa biết thì không cho lưu; ghi rõ cần seed gì.
- Bản nhỏ trong danh sách là ảnh tĩnh đã lưu tạm, không chạy hoạt họa cho 30 dòng.

### 6.4. Huy chương và cúp
- **Huy chương:** mỗi nhóm thành tích một biểu tượng riêng (lửa cho chuỗi, tai nghe cho nghe, micro cho nói, sách cho từ vựng, bạn bè, chính xác, tốc độ, sự kiện…). Bốn bậc khác nhau cả về **hình dáng**, không chỉ màu: đồng tròn đơn giản, bạc có cánh, vàng có vòng nguyệt quế, kim cương có tinh thể và ánh sáng chạy.
- Chạm thì nghiêng theo ngón tay, vệt sáng trượt trên mặt kim loại.
- **Cúp:** năm hạng có dáng riêng, càng cao càng cầu kỳ; hạng cao có đá quý và hạt sáng bay quanh.

### 6.5. Biểu tượng và minh họa
- Vẽ lại toàn bộ `ic_*`, `tab_*` và các hình còn sơ sài (`ev_banhchung`, `ev_token`, `empty_state`, `offline`, `react_*`) thành một họ. Bổ sung: mũi tên lên/xuống, lỗi sai, từ điển, truyện, thẻ từ, thống kê, kỹ năng, chìa khóa, loa, loa chậm, micro, áo, túi.
- Biểu tượng tab có hai trạng thái, trạng thái chọn có cử động nhỏ riêng: tạ nâng lên, rương hé, cúp lóe sáng.
- Mỗi chương lộ trình có **chủ đề màu và vài chi tiết trang trí** hai bên (quán cà phê, sân bay, chợ…), nhẹ, không tranh chú ý với nút bài.

---

## 7. TƯƠNG TÁC CHI TIẾT

### 7.1. Nút bài trên lộ trình
Đĩa dày có mặt, thành và vệt sáng. Biểu tượng theo loại bài: từ vựng, nghe, nói, đọc, ôn tập.

| Trạng thái | Hình | Cử động |
|---|---|---|
| Đang học | Màu chương, vòng tiến độ, bong bóng "BẮT ĐẦU" | Bong bóng nhún, vòng thở, vệt sáng quét mỗi 4 giây |
| Xong | Dấu tích, vàng nếu đúng 100% | Đứng yên, chạm thì nảy |
| Khóa | Chìm vào nền, **tối ở nền tối** | Chạm: ổ khóa lắc, tiếng khẽ, nhãn nhỏ nói cần xong bài nào. Không mở bảng chỉ để bấm "Đã hiểu" |
| Rương | Ba trạng thái | Sẵn sàng thì lắc nhẹ và hé sáng |

Chạm bài: bảng nhỏ bật ra **ngay cạnh nút**, có mũi tên trỏ vào nút.

### 7.2. Nút và ô đáp án
- Năm trạng thái rõ rệt: thường, nhấn, chọn, vô hiệu, đang tải. Mặt lún xuống tức thì, thả nảy lên có đàn hồi nhẹ.
- Ô đáp án cao tối thiểu 60dp, chữ 17–18sp. Chọn: viền sáng, nhún, tiếng khẽ. Đúng: xanh lan từ điểm chạm, tích vẽ nét. Sai: lắc, rồi đáp án đúng tự sáng lên.
- **Mọi** vùng chạm đi qua `PressBehavior`. Viết test quét XAML và C# để chặn `TapGestureRecognizer` trần, trừ danh sách ngoại lệ có lý do.

### 7.3. Bài học
- Câu hỏi có ngữ cảnh: nhân vật nói qua bong bóng thoại; bài nghe có **nút loa lớn** tỏa sóng khi phát, kèm nút phát chậm; tự phát khi vào câu.
- Phân bổ lại khoảng trống: đáp án nằm trong tầm ngón cái, nội dung giãn cân đối theo chiều cao màn hình.
- Chuyển câu: câu cũ trượt ra trái, câu mới vào từ phải, từng ô xuất hiện lệch 40ms, tổng dưới 300ms và không chặn thao tác.
- Từ trong bài sắp xếp **bay** từ kho lên dòng và ngược lại, các từ khác dạt ra.
- Ghép cặp: hai ô nối nhau bằng tia sáng rồi mờ đi; xong cả bài có đợt sóng nhỏ.
- Chuỗi câu đúng: thanh tiến độ "nóng" dần theo mức, tiếng cao dần, Flashy hưởng ứng khác nhau ở mỗi mốc.
- Lời khen và động viên luân phiên, ít nhất 8 câu mỗi loại, không lặp hai lần liên tiếp.

### 7.4. Màn kết quả
Không để màn trống quá 300ms trước khi Flashy xuất hiện. Kết quả lấp đầy màn hình hợp lý, không lơ lửng giữa khoảng trắng. Ba cấp: hoàn thành, tốt (từ 90%), hoàn hảo; mỗi cấp khác cả hình, tiếng và động tác.

### 7.5. Chuyển cảnh và trạng thái
Bài học mở ra từ chính nút bài. Khung xương đúng hình dạng nội dung thật. Kéo để làm mới có Flashy. Bàn phím không che nút. Số thay đổi thì đếm, không nhảy.

---

## 8. ÂM THANH VÀ RUNG

- Thử lấy bộ CC0 (Kenney hoặc nguồn tương đương) bằng trình duyệt nếu có công cụ. Bị chặn thì **không tìm cách vượt**; nâng cấp `tools/audio/build.py`: nhiều lớp (gõ, thân, đuôi vang), lệch cao độ nhẹ, vang ngắn, cùng một giọng điệu.
- **Biến thể:** các tiếng nghe nhiều (`tap_soft`, `correct`, `coin`, `word_snap`, `count_tick`) có 3–4 bản, phát luân phiên ngẫu nhiên, không lặp liền nhau.
- **Bổ sung:** lật thẻ, thẻ bay, mở và đóng bảng, công tắc, bắt đầu và kết thúc thu, mua đồ, thay đồ, gửi quà, nhận tin, chạm mục khóa, thả cảm xúc, tốt/hoàn hảo, hoàn thành cả ba nhiệm vụ.
- Mọi tiếng theo cùng một giọng nhạc, để các tiếng chồng nhau không chói. Tổng dung lượng dưới 1,2MB.
- Bạn **không nghe được**, nên phải đo: độ dài, đỉnh, độ lớn cảm nhận, khoảng lặng đầu, phổ tần. Tạo `docs/qua-dem/NGHE_THU.html` mở được ngay trên máy: danh sách mọi tiếng, nút phát, nơi dùng, để sáng tôi nghe duyệt.
- Rung theo ý nghĩa và khớp đỉnh chuyển động. Tôn trọng chế độ im lặng, công tắc trong app, và không phát khi đang đọc mẫu hay thu âm.

---

## 9. THƯỚC ĐO

### 9.1. Tự chấm từng màn hình
Năm tiêu chí, mỗi tiêu chí 1–5: **rõ ràng · đẹp · sống động · nhất quán · đáng tin**. Màn nào có tiêu chí dưới 4 thì sửa tiếp, tối đa 3 vòng. Chấm **từ ảnh chụp**, viết lý do một dòng. Không tự cho điểm cao khi chưa nhìn.

### 9.2. Giới hạn kỹ thuật
| Chỉ số | Giới hạn |
|---|---|
| Khung hình trong bài học và cuộn lộ trình, bản Release | Không kém hơn mốc đo đầu đêm; mục tiêu 90% dưới 16,7ms trên máy ảo |
| Mở app nguội | Chậm thêm không quá 150ms |
| APK arm64 | Tăng không quá 6MB |
| Mỗi file Lottie | Dưới 60KB; nhân vật được tách nhiều file, nạp khi cần |
| Hoạt họa lặp cùng lúc trên một màn | Tối đa 3; dừng khi khuất hoặc rời trang |
| Bộ nhớ | Đi hết mọi trang 5 vòng không tăng dần |

### 9.3. Tiết chế
Học 10 bài liên tiếp không được thấy phiền. Ăn mừng lớn chỉ dành cho việc lớn. Mọi màn ăn mừng bỏ qua được bằng một chạm. "Giảm chuyển động" trong app hoặc hệ thống phải có tác dụng ở **mọi** trang.

---

## 10. THỨ TỰ LÀM

Hết thời gian ở đâu thì app vẫn phải dùng được ở đó.

1. **Chuẩn bị:** sao lưu, build, chạy test, đo mốc, chụp bộ ảnh "trước", đi hành trình lượt một.
2. **Nghiên cứu** và chốt luật phong cách.
3. **Sửa điểm lạ:** B1–B22 và lỗi nặng tìm thấy ở lượt một.
4. **Vòng lặp chính:** lộ trình, bài học, kết quả, Luyện tập, Ôn thẻ (mục 7, B24, B25).
5. **Họ biểu tượng, âm thanh, rung.**
6. **Flashy, avatar (B23, B28), huy chương, cúp.**
7. **Phủ kín** các trang còn lại theo ma trận.
8. **Đi lại bốn hành trình** tới khi đạt điều kiện dừng ở 4.5. Đo hiệu năng. Dọn code thừa.
9. **Báo cáo.**

Sau mỗi bước: build Android, chạy toàn bộ test, cập nhật `TIEN_DO.md`, lưu mốc.

---

## 11. BÁO CÁO BUỔI SÁNG

Viết `docs/qua-dem/BAO_CAO.md`. Tôi đọc trong 5 phút, nên ngắn và thật:

```
1. TÓM TẮT: 5 dòng, người học sẽ thấy khác gì
2. ẢNH TRƯỚC / SAU: 10 cặp đáng xem nhất
3. HÃY THỬ 5 VIỆC NÀY TRƯỚC: thao tác cụ thể để cảm nhận nhanh nhất
4. ĐIỂM LẠ ĐÃ SỬA: bảng mã, trước, sau
5. CHƯA ĐẠT / CHƯA KIỂM CHỨNG: nói thẳng, kèm cách tôi tự thử
6. SỐ ĐO: test, APK, thời gian mở, khung hình; trước → sau
7. QUYẾT ĐỊNH TÔI ĐÃ TỰ CHỌN: những điều bạn có thể muốn đổi
8. VIỆC CẦN BẠN: nghe duyệt âm thanh, seed vật phẩm mới, thử máy thật
9. QUAY LUI: thư mục sao lưu và cách khôi phục từng mốc
```

Kèm APK bản Release để tôi cài thử, đặt trong thư mục sao lưu, không đặt trong repo. Ghi rõ APK đang trỏ tới máy chủ nào.

Điều gì chưa chạy được thì ghi chưa chạy được. Một báo cáo thật với ba lỗi còn lại có giá trị hơn một báo cáo hoàn hảo mà sáng mở app ra thấy sai.

**Bắt đầu ngay. Không cần xác nhận lại với tôi.**
