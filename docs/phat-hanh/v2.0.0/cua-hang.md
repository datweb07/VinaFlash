# Microsoft Store, bản 2.0.0

Mỗi khối dưới đây là một ô trong Partner Center. Bấm nút chép ở góc khối rồi dán. Tệp nộp: `VinaFlash-store-2.0.0.msix` trong `dist\store`.

**Triển khai API rồi web trước khi nộp**, để người duyệt thấy đúng trang quyền riêng tư và nút báo cáo gửi được tới máy chủ. Thứ tự đầy đủ nằm trong [báo cáo](../../windows-200/BAO_CAO.md).

Máy này không cài bản Store nào nên không hỏi được Windows bản đang bán là số mấy. Phần dưới viết so với **1.7.0**, gói Windows gần nhất đã nộp. Nếu Store còn giữ bản cũ hơn, chữ dưới đây vẫn đúng.

## 0. Tiêu đề

```text
VinaFlash
```

## 1. Có gì mới trong bản này

Tiếng Việt, 950 trên 1.500 ký tự:

```text
Phiên bản 2.0.0

Bông, bạn robot nói tiếng Anh
- Gõ hoặc bấm micro để nói, Bông đáp bằng chữ, giọng nói và nét mặt. Bí từ thì chen tiếng Việt.
- Lời của Bông và phần "Vì sao mình sai?" do AI viết nên có thể sai. Thấy câu không ổn, bạn bấm Báo câu này.
- Cần đăng nhập, có mạng và đủ 18 tuổi.

Dễ nghe, dễ nhớ hơn
- Câu và từ trong bài học có giọng đọc tự nhiên, nghe được cả khi mất mạng. Muốn dùng giọng của máy thì đổi trong Cài đặt.
- 100 từ vựng và 12 truyện có tranh minh họa.
- Câu làm sai trong bài học vào Sổ lỗi sai để bạn ôn lại.
- Mở rương, lên hạng và mốc chuỗi ngày có hình nổi và tiếng mới.

Hợp với máy tính hơn
- Bấm Esc để quay lại trang trước. Gõ nhanh rồi Enter không còn mất chữ cuối.
- Trình đọc màn hình đọc đúng tên ô nhập và không đọc trang nằm dưới bảng đang mở.
- App nghỉ hẳn khi bạn để yên nên nhẹ máy hơn.

Đã sửa
- Máy thiếu bộ đọc của Windows vẫn nghe được giọng thu sẵn trong bài học.
- Tìm bạn được bằng tên hiển thị.
```

Tiếng Anh, 1.116 trên 1.500 ký tự:

```text
Version 2.0.0

Meet Bông, a robot friend who speaks English
- Type or press the microphone. Bông answers with text, voice and facial expressions. Stuck on a word? Use Vietnamese.
- Bông's replies and the "Why was I wrong?" explanations are written by AI and can be wrong. Press "Báo câu này" (Report) on any reply that is not right.
- Needs an account, a connection and age 18 or over.

Easier to hear and remember
- Lesson sentences and words have a natural voice that also works offline. You can switch back to your computer's voice in Settings.
- 100 words and 12 stories now have pictures.
- Mistakes made in lessons go to your mistake notebook for review.
- Chests, league promotions and streak milestones have 3D art and new sounds.

Better on a computer
- Press Esc to go back. Fast typing followed by Enter no longer loses the last letter.
- Screen readers read the name of every input box and skip the page behind an open sheet.
- The app rests when you leave it alone, so it uses less power.

Fixed
- Recorded lesson voices still play when Windows speech is missing.
- You can find friends by display name.
```

## 2. Mô tả đầy đủ

Tiếng Việt, 2.256 ký tự:

```text
VinaFlash giúp người Việt học tiếng Anh bằng những bài ngắn, vài phút mỗi ngày. Mở app là học được ngay, chưa cần tài khoản.

HỌC
- Lộ trình 8 chương, từ chào hỏi, gia đình, ăn uống tới du lịch, công việc và sức khỏe.
- Chín dạng câu hỏi: chọn nghĩa, dịch hai chiều, xếp câu, điền từ, nghe chọn, nghe gõ, ghép cặp, đọc to.
- Giọng đọc tự nhiên nằm sẵn trong app, nghe được khi mất mạng.
- Đã biết một ít? Làm bài kiểm tra ngắn rồi tự chọn học từ đâu.

LUYỆN NÓI
- Đọc câu mẫu vào micro, app hiện ra chữ máy nghe được và từ còn thiếu.
- Giọng nói được xử lý ngay trên máy, không gửi đi đâu, dùng được khi mất mạng.
- Không có micro? Gõ câu thay, hoặc bỏ qua.

TRÒ CHUYỆN VỚI AI
- Bông là một bạn robot nói chuyện tiếng Anh với bạn, bằng chữ hoặc bằng giọng nói.
- Lời của Bông và phần giải thích vì sao sai do AI tạo ra và có thể sai. Mỗi câu đều có nút báo cáo.
- Phần chữ bạn viết hoặc nói được gửi tới Google để soạn câu trả lời, sau khi bạn đồng ý. Chỉ dành cho người đủ 18 tuổi, cần đăng nhập, mỗi ngày có số lượt giới hạn.

NHỚ LÂU
- Thẻ từ vựng nhắc lại đúng lúc sắp quên.
- Câu làm sai được gom lại để sửa.
- Học được khi mất mạng, có mạng thì tự đồng bộ.

HỢP VỚI MÁY TÍNH
- Chép chữ ở app khác rồi bấm Ctrl + Alt + V, nghĩa hiện ở góc màn hình. Phím tắt chạy khi VinaFlash đang mở hoặc thu nhỏ, và đổi được.
- Phím 1 đến 4 chọn đáp án, Enter đi tiếp, phím cách lật thẻ, Esc quay lại.
- Từ điển Anh - Việt 10.000 từ, dùng được khi mất mạng.

HỌC THEO CÁCH KHÁC
- Dạy Nghé: tìm chỗ sai trong câu của Nghé và giảng lại cho Nghé.
- Truyện lớn dần: truyện tiếng Việt đổi sang tiếng Anh theo số từ bạn nhớ.
- Chuyện thật sắp tới: chuẩn bị cho phỏng vấn, đi khám, ra sân bay.
- Tai thật: nghe câu nói nhanh, nói nối và nói giữa quán ồn.

VUI HƠN MỖI NGÀY
- Chuỗi ngày học, nhiệm vụ, giải đấu tuần.
- Kết bạn, giữ chuỗi chung, tặng quà.

GIÁ
Toàn bộ bài học, ôn tập và giải đấu miễn phí, không quảng cáo. Mỗi bài mới dùng một phần năng lượng, bình đầy lại mỗi sáng; ôn tập không tốn. App có bán kim cương để đổi trang phục và tiện ích, từ 19.000 đ đến 99.000 đ, và khi được mở bán có gói Pro, Max từ 49.000 đ đến 799.000 đ. Trả một lần bằng chuyển khoản VietQR, không gói nào tự gia hạn.

Bản Windows chưa tự nhắc giờ học. Cần Windows 10 bản 1809 trở lên.
```

Tiếng Anh, 2.514 ký tự:

```text
VinaFlash helps Vietnamese speakers learn English with short lessons, a few minutes a day. The interface is in Vietnamese. You can start right away without an account.

LEARN
- An 8-chapter path, from greetings, family and food to travel, work and health.
- Nine question types: meaning, translation both ways, word order, fill in the blank, listen and choose, listen and type, matching, reading aloud.
- A natural voice is built into the app and works offline.
- Already know some English? Take a short test and choose where to start.

SPEAK
- Read a sentence into the microphone and see the words the computer heard and the ones it missed.
- Speech is processed on your computer, is not sent anywhere and works offline.
- No microphone? Type the sentence instead, or skip.

TALK WITH AI
- Bông is a robot friend who chats with you in English, by text or voice.
- Bông's replies and the explanations of your mistakes are generated by AI and can be wrong. Every reply has a report button.
- With your consent, the text you write or say is sent to Google to prepare the reply. For people aged 18 or over, with an account and a daily limit.

REMEMBER
- Flashcards return just before you forget.
- Mistakes are collected so you can fix them.
- Lessons work offline and sync when you are back online.

MADE FOR COMPUTERS
- Copy text in any app and press Ctrl + Alt + V to see its meaning in the corner of the screen. The shortcut works while VinaFlash is open or minimized, and can be changed.
- Keys 1 to 4 choose an answer, Enter continues, Space flips a card, Esc goes back.
- A 10,000-word English-Vietnamese dictionary that works offline.

OTHER WAYS TO LEARN
- Teach Nghé: find the mistake in Nghé's sentence and explain it.
- Growing stories: Vietnamese stories turn into English as you remember more words.
- Real events: prepare for an interview, a doctor's visit or the airport.
- Real ear: fast speech, linked speech and speech in a noisy cafe.

MORE FUN EVERY DAY
- Streaks, quests and weekly leagues.
- Add friends, keep a shared streak and send gifts.

PRICE
All lessons, reviews and leagues are free, with no ads. Each new lesson uses some energy, which refills every morning; reviews cost nothing. The app sells gems for outfits and extras, from 19,000 to 99,000 VND, and, when available, Pro and Max passes from 49,000 to 799,000 VND. You pay once by VietQR bank transfer. Nothing renews automatically.

The Windows version does not send study reminders yet. Requires Windows 10 version 1809 or later.
```

## 3. Mô tả ngắn

```text
Học tiếng Anh vài phút mỗi ngày: bài ngắn có giọng đọc, luyện nói ngay trên máy, trò chuyện với Bông. Bài học miễn phí, không quảng cáo.
```

```text
Learn English a few minutes a day: short lessons with a natural voice, speaking practice on your computer, chats with Bông. Lessons are free, with no ads.
```

## 4. Tính năng sản phẩm

```text
Bài học vài phút theo từng chương, học được khi mất mạng
Giọng đọc tự nhiên có sẵn trong app
Luyện nói xử lý ngay trên máy, dùng được khi mất mạng
Trò chuyện tiếng Anh với Bông (AI, từ 18 tuổi), có nút báo cáo
Thẻ từ vựng nhắc lại đúng lúc sắp quên
Chép chữ ở app bất kỳ, bấm Ctrl + Alt + V để xem nghĩa
Từ điển Anh - Việt 10.000 từ, dùng được khi mất mạng
Truyện đổi dần từ tiếng Việt sang tiếng Anh
Học trọn bài chỉ bằng bàn phím
Chuỗi ngày học, nhiệm vụ và giải đấu tuần
Không quảng cáo, không gói tự gia hạn
```

```text
Lessons of a few minutes, chapter by chapter, that work offline
A natural voice built into the app
Speaking practice processed on your computer, works offline
Chat in English with Bông (AI, 18+), with a report button
Flashcards that return just before you forget
Copy text in any app, press Ctrl + Alt + V to see the meaning
A 10,000-word English-Vietnamese dictionary that works offline
Stories that move from Vietnamese to English
Full lessons with the keyboard only
Daily streaks, quests and weekly leagues
No ads and no auto-renewing passes
```

## 5. Từ khóa

Tối đa 7 từ khóa, cộng lại không quá 21 từ, mỗi dòng một ô.

```text
học tiếng anh
từ vựng tiếng anh
luyện nghe
flashcard
tiếng anh giao tiếp
người mới bắt đầu
tra từ điển
```

```text
learn english
english vocabulary
flashcards
listening practice
english vietnamese
dictionary
vietnamese learners
```

## 6. Notes for certification

Bạn tự tạo một tài khoản thử trên máy chủ thật, khai năm sinh đủ 18 tuổi, rồi điền vào hai chỗ `[...]`. Đừng lưu mật khẩu đó vào repo.

```text
VinaFlash is an English-learning app, not a game. The interface is in Vietnamese.

TEST ACCOUNT (needed only for the AI chat, friends and shop)
Email: [test account email]
Password: [test account password]
Sign in: click the round profile picture at the top left, then "Đăng nhập" (Sign in).

START WITHOUT AN ACCOUNT: open the app, press "Bắt đầu" (Start), pick any option on the next three screens, press "Bỏ qua" (Skip) or "Xem kết quả" (See result) on the word page, and the first lesson opens. The bottom tabs are, from left to right: Practice, Quests, Learn, League, Friends. Lessons, reviews, flashcards and word capture work as a guest and offline. The server may be asleep: the first request can take up to a minute.

AI CONTENT (policy 11.16): the app has live generative AI in two places. (1) Bông, a chat partner: sign in, open Practice, press "Nói chuyện với Bông". (2) "Vì sao mình sai?" (Why was I wrong?) after a wrong answer in a lesson. Replies are generated by Google Gemini through our server. The app says that replies are written by AI and can be wrong, asks for consent first, and is limited to people who state that they are 18 or over. Every AI reply has a report button, "Báo câu này" (Report this reply); a reported reply is hidden at once and goes to our moderation queue.

runFullTrust: this is a packaged .NET MAUI (WinUI 3, Windows App SDK) desktop app, which needs runFullTrust to run. It installs no services or drivers, does not run at startup and does not ask for administrator rights.

WORD CAPTURE: when the user copies text and presses Ctrl + Alt + V, the app reads the clipboard once, at that moment only, and shows the meaning in a small window. The lookup happens on the device. The shortcut is active only while the app is running and can be changed or turned off from Practice > "Xem tất cả" > "Bắt chữ ở mọi nơi".

MICROPHONE: opens only after the user presses a microphone button, a "listening" state is shown the whole time, and it closes when the user stops speaking, after a time limit, or when the app is minimized. Speech recognition runs on the device (Vosk, included in the package). Audio is not uploaded. The only recordings kept are those made on purpose in "Hộp giọng nói" (Voice box); they stay on the device and can be deleted there. In the AI chat only the recognized text is sent. To test without an account: Practice > "Xem tất cả" > "Máy nghe bạn thành gì". Please choose Yes when Windows asks for microphone access.

PAYMENTS: all lessons are free and there are no ads. A signed-in user can optionally buy gems (19,000 to 99,000 VND) from Shop, and Pro or Max passes (49,000 to 799,000 VND) when they are on sale. The app shows a VietQR code and the user pays by transfer in their own banking app; VinaFlash never asks for card or bank credentials. Nothing renews automatically. You do not need to buy anything to review the app.
```

## 7. Ảnh chụp

Mười ảnh mới, chụp từ bản 2.0.0 trên máy chủ thử, 1384 × 841, giao diện sáng. Tên người trong ảnh là tên mẫu. Bỏ hết ảnh cũ rồi tải theo thứ tự:

| Ảnh | Chú thích tiếng Việt | Chú thích tiếng Anh |
|---|---|---|
| [1-lo-trinh.png](anh-store/1-lo-trinh.png) | Lộ trình bài ngắn, mở app là học được | A path of short lessons, ready when you open the app |
| [2-bai-hoc.png](anh-store/2-bai-hoc.png) | Bài học vài phút, có giọng đọc | Lessons of a few minutes, with a natural voice |
| [3-bong.png](anh-store/3-bong.png) | Trò chuyện tiếng Anh với Bông (AI, từ 18 tuổi) | Chat in English with Bông (AI, 18+) |
| [4-the.png](anh-store/4-the.png) | Thẻ từ vựng nhắc lại đúng lúc sắp quên | Flashcards that return just before you forget |
| [5-luyen-noi.png](anh-store/5-luyen-noi.png) | Đọc câu mẫu, xem máy nghe ra chữ gì | Read a sentence aloud and see what the computer heard |
| [6-day-nghe.png](anh-store/6-day-nghe.png) | Dạy Nghé: tìm chỗ sai và giảng lại | Teach Nghé: find the mistake and explain it |
| [7-truyen.png](anh-store/7-truyen.png) | Truyện đổi dần sang tiếng Anh theo từ bạn nhớ | Stories that turn into English as you learn |
| [8-giai-dau.png](anh-store/8-giai-dau.png) | Giải đấu tuần | Weekly leagues |
| [9-chuoi.png](anh-store/9-chuoi.png) | Chuỗi ngày học | Daily streaks |
| [10-tu-vung.png](anh-store/10-tu-vung.png) | Từ vựng có tranh | Words with pictures |

Ảnh Bông: câu trả lời trong ảnh do tôi soạn sẵn trên máy chủ thử, không phải Gemini viết, vì máy này không có khóa Gemini. Muốn chắc chắn, chụp lại ảnh này bằng tài khoản thật sau khi triển khai.

## 8. Khai báo lúc nộp

| Mục trong Partner Center | Trả lời cho 2.0.0 |
|---|---|
| Quyền (Capabilities) | `internetClient`, `runFullTrust`, `microphone`. Giống 1.7.0 |
| App có tạo nội dung bằng AI không (11.16) | **Có**, tạo trực tiếp khi người dùng đang mở app. Trò chuyện và giải thích lỗi sai, qua Google Gemini. Có nút báo cáo trên từng câu |
| Nội dung AI tạo sẵn | **Có**: tranh minh họa, hình nhân vật và giọng đọc bài học được làm bằng công cụ AI rồi mới đưa vào app |
| Giá app | Miễn phí |
| Mua hàng trong app | **Có**, qua chuyển khoản ngoài Store (VietQR). Từ 19.000 đ đến 99.000 đ cho kim cương; tới 799.000 đ nếu đang mở bán gói Pro, Max. Xem giá đang bán ở trang quản trị trước khi điền |
| Thu thập dữ liệu cá nhân | Có. Địa chỉ trang quyền riêng tư giữ như cũ |
| Bản ghi âm | Không thu thập. Nhận dạng trên máy, chỉ gửi phần chữ khi trò chuyện với AI |

## 9. Bảng xếp hạng tuổi

| Câu hỏi | Trả lời |
|---|---|
| Loại sản phẩm | Giáo dục, không phải trò chơi |
| Người dùng tương tác với nhau | Có: kết bạn, tặng quà, thả cảm xúc có sẵn. **Không** nhắn tin tự do giữa người dùng |
| Trò chuyện với AI | Có: câu trả lời được tạo trực tiếp, có bộ lọc, có báo cáo, chỉ cho người khai đủ 18 tuổi |
| Chia sẻ thông tin cá nhân cho người khác | Tên hiển thị và thành tích, tùy chế độ hồ sơ. Không chia sẻ email |
| Chia sẻ vị trí | Không |
| Mua hàng bằng tiền thật | Có |
| Vật phẩm ngẫu nhiên phải trả tiền | Không. Rương quà chỉ nhận nhờ học |
| Bạo lực, tình dục, cờ bạc, chất cấm, ngôn từ thô tục | Không |

Bảng dữ liệu đầy đủ: [khai-bao-du-lieu.md](../cua-hang/khai-bao-du-lieu.md).
