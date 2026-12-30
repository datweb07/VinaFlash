# Bản 1.8.0, chỉ Android

Windows giữ 1.7.0, máy Windows không bị báo có bản mới. Mỗi khối dưới đây chép rồi dán thẳng.

**Triển khai API trước, web sau, app cuối cùng.** Các bước nằm trong [báo cáo](../../android-180/BAO_CAO.md).

## Tiêu đề

```text
VinaFlash 1.8.0: Bông, bạn robot nói tiếng Anh (Android)
```

## Có gì mới, bản ngắn

Tiếng Việt, 391 trên 500 ký tự:

```text
Bông, bạn robot nói tiếng Anh, đã vào app
- Gõ hoặc bấm micro để nói, Bông đáp bằng chữ, giọng nói và nét mặt.
- Bí từ thì chen tiếng Việt, Bông chỉ lại cách nói.
- Cần đăng nhập, có mạng và đủ 18 tuổi.

Sửa và nhanh hơn
- Mở app xong là nghe được câu đầu tiên ngay, không phải đợi vài giây.
- Bấm dừng lúc luyện nói, app vẫn chấm phần vừa đọc.
- Bảng gợi ý mật khẩu không còn che ô trả lời.
```

Tiếng Anh, 461 trên 500 ký tự:

```text
Meet Bông, a robot friend who speaks English
- Type or tap the mic. Bông answers with text, voice and facial expressions.
- Stuck on a word? Say it in Vietnamese and Bông shows you the English.
- Needs an account, a connection and age 18 or over.

Fixes and speed
- The first sentence is read aloud right after opening, with no long wait.
- Stop a speaking exercise early and it still checks what you read.
- Password suggestions no longer cover the answer box.
```

## Có gì mới, bản dài

Tiếng Việt, 1162 trên 1.500 ký tự:

```text
Phiên bản 1.8.0

Bông, bạn robot nói chuyện tiếng Anh
- Mở Luyện tập, chạm "Nói chuyện với Bông". Gõ, hoặc bấm micro, nói rồi bấm Gửi.
- Bông đáp bằng chữ, giọng nói và nét mặt. Từ đang đọc được tô sáng, miệng nhép theo tiếng.
- Bí từ thì chen tiếng Việt vào câu, Bông chỉ lại cách nói trọn câu bằng tiếng Anh.
- Nói sai thì Bông sửa nhẹ nhàng và giải thích ngắn. Có nghĩa tiếng Việt, câu gợi ý và từ mới.
- Rảnh tay: Bông nói xong là nghe bạn luôn. Chạm vào Bông để ngắt lời.
- Bông nhớ vài điều nhỏ bạn kể. Bạn xem, xóa hoặc tắt lúc nào cũng được.
- Cần đăng nhập, có mạng và đủ 18 tuổi. Mỗi ngày có số lượt giới hạn.
- Phần chữ bạn viết hoặc nói được gửi tới Google để tạo câu trả lời. Đừng kể chuyện riêng.

Nhanh hơn
- Mở app xong là nghe được câu đầu tiên ngay, không phải đợi vài giây.
- App không còn chạy ngầm khi màn hình đứng yên.

Đã sửa
- Bấm dừng lúc luyện nói thì app chấm phần bạn vừa đọc, không bỏ cả câu.
- Gõ email khi bàn phím đang để Telex không còn bị bỏ dấu.
- Bảng gợi ý mật khẩu của máy không còn che ô trả lời.
- Hộp thoại mở ra không còn nháy màu ở mép trên và mép dưới.
- Câu như "I like hotpot" không còn bị chặn nhầm khi trò chuyện.
```

Tiếng Anh, 1345 trên 1.500 ký tự:

```text
Version 1.8.0

Bông, a robot friend to speak English with
- Open Luyện tập (Practice) and tap "Nói chuyện với Bông". Type, or tap the mic, speak and send.
- Bông answers with text, voice and facial expressions. The word being read lights up and the mouth moves with the sound.
- Stuck on a word? Mix in Vietnamese and Bông shows you the whole sentence in English.
- Bông corrects mistakes gently with a short reason, and gives the Vietnamese meaning, reply ideas and new words.
- Hands-free: Bông listens as soon as it stops talking. Tap Bông to interrupt.
- Bông remembers small things you share. See, delete or turn this off at any time.
- Needs an account, a connection and age 18 or over. Turns per day are limited.
- What you write or say is sent to Google as text to create the reply. Please do not share private matters.

Faster
- The first sentence is read aloud right after opening, with no long wait.
- The app no longer keeps working while a screen sits still.

Fixed
- Stopping a speaking exercise early now checks what you read instead of dropping it.
- Vietnamese keyboards no longer add accents while you type your email.
- The phone's password suggestions no longer cover the answer box.
- Dialogs no longer flash a colour at the top and bottom edges.
- Sentences such as "I like hotpot" are no longer blocked by mistake in chat.
```

## Ảnh

Giao diện 1.8.0, câu trả lời của Gemini thật. Chụp từ cửa sổ Windows cỡ điện thoại vì điện thoại đã rút cáp; muốn ảnh từ điện thoại thì chụp lại ba cảnh này.

| Tệp | Cảnh |
|---|---|
| `anh/1-tro-chuyen.png` | Bông đang nói, từ đang đọc tô sáng |
| `anh/2-nghe.png` | Bông đang nghe |
| `anh/3-sua-loi.png` | Bông sửa câu và gợi ý trả lời |

## Tệp tải về

Hai tệp dựng sẵn ở máy nằm trong `dist\android\`.

| Thiết bị | Tệp |
|---|---|
| Android, hầu hết điện thoại | `VinaFlash-android-arm64-1.8.0.apk` |
| Android, máy cũ 32 bit | `VinaFlash-android-universal-1.8.0.apk` |

Đang dùng bản cũ thì cài đè lên, không cần gỡ. Bài học, thẻ và chuỗi ngày còn nguyên.
