# Tài nguyên và giấy phép

Mọi hình, âm thanh, hoạt họa và thư viện đi kèm app hoặc dùng để tạo ra chúng. Không rõ giấy phép thì không dùng.

## Tự làm trong dự án

| Tài nguyên | File trong app | Nguồn dựng |
|---|---|---|
| 65 hiệu ứng âm thanh | `src/VinaFlash.Mobile/Resources/Raw/sfx/*.ogg`; bản cho iPhone và Mac: `Resources/RawApple/sfx/*.caf` | Tổng hợp bằng `tools/audio/build.py` (bản `.caf` đổi từ `.ogg` bằng `--apple`), không dùng mẫu thu sẵn của ai |
| Hoạt họa rương | `src/VinaFlash.Mobile/Resources/Raw/anim/chest.json` | Hình `tools/animation/rigs/chest.svg`, chuyển động `tools/animation/motions/chest.py` |
| Hoạt họa Flashy | `src/VinaFlash.Mobile/Resources/Raw/anim/flashy.json`, `flashy_more.json` | Hình `tools/animation/rigs/flashy.svg` (dáng A), chuyển động `tools/animation/motions/flashy.py`, `flashy_more.py` |
| Dáng Flashy có đồ vật (sách, tai nghe, quà, cúp, túi mua sắm, dây cắm) | `src/VinaFlash.Mobile/Resources/Raw/anim/flashy_props.json`, `flashy_outing.json` | Hình `tools/animation/rigs/flashy_props.svg`, chuyển động `tools/animation/motions/flashy_props.py`, `flashy_outing.py` |
| Hoạt họa ngọn lửa chuỗi ngày | `src/VinaFlash.Mobile/Resources/Raw/anim/flame.json` | Hình `tools/animation/rigs/flame.svg`, chuyển động `tools/animation/motions/flame.py` |
| Hoạt họa cúp giải đấu | `src/VinaFlash.Mobile/Resources/Raw/anim/cup.json` | Hình `tools/animation/rigs/cup.svg`, chuyển động `tools/animation/motions/cup.py` |
| Hoạt họa huy hiệu | `src/VinaFlash.Mobile/Resources/Raw/anim/medal.json` | Hình `tools/animation/rigs/medal.svg`, chuyển động `tools/animation/motions/medal.py` |
| Hoạt họa hộp quà | `src/VinaFlash.Mobile/Resources/Raw/anim/gift.json` | Hình `tools/animation/rigs/gift.svg`, chuyển động `tools/animation/motions/gift.py` |
| Ba chiếc mũ của Flashy (Noel, khăn đóng, nón lá) | Nằm trong `flashy.json`, `flashy_more.json` | Hình `tools/animation/rigs/flashy.svg` |
| Xu, kim cương, khiên, điểm XP | `src/VinaFlash.Mobile/Resources/Images/{coin,gem,shield,xp}.svg` | Vẽ tay bằng mã SVG trong dự án |
| Ảnh tĩnh Flashy, rương, lửa, cúp, huy hiệu, hộp quà | `src/VinaFlash.Mobile/Resources/Images/{flashy_*,chest_*,flame,flame_off,cup_*,medal_*,ev_gift}.svg` | Xuất từ các bộ xương trên bằng `tools/animation/still.py` |
| Tranh thẻ từ và cúp | `src/VinaFlash.Mobile/Resources/Images/art_flashcards.svg`, `art_trophy.svg` | Chuyển từ tranh vẽ bằng mã có sẵn của dự án |
| Ba phương án vẽ Flashy | Chưa đưa vào app | `tools/animation/rigs/flashy/*.svg` |

## Thư viện thêm ở GĐ1

| Tên | Phiên bản | Giấy phép | Dùng để | Có trong APK |
|---|---|---|---|---|
| [SkiaSharp.Extended.UI.Maui](https://github.com/mono/SkiaSharp.Extended) | 3.0.0 | MIT | Phát file Lottie | Có |
| [SkiaSharp](https://github.com/mono/SkiaSharp), kèm Skottie | theo gói trên | MIT (Skia: BSD 3 điều khoản) | Vẽ hoạt họa | Có, là phần lớn mức tăng dung lượng |
| [lottie-web](https://github.com/airbnb/lottie-web) | xem `tools/animation/package.json` | MIT | Xuất ảnh khung hình để duyệt | Không, chỉ dùng khi dựng |

`Microsoft.Maui.Controls.Compatibility` có tên trong file dự án chỉ để **chặn** bản .NET 9 mà gói phát Lottie kéo theo; không đóng gói vào app.

GĐ2 và GĐ3 không thêm thư viện nào.

## Tùy chọn, chưa dùng

Kenney chặn tải tự động nên chưa lấy được file nào. Muốn thay âm tự dựng thì tải ở đây (CC0, dùng thương mại được), đổi tên theo đúng danh sách trong `SoundCatalog` rồi đặt vào `src/VinaFlash.Mobile/Resources/Raw/sfx/`, dạng `.ogg` đơn âm 44,1 kHz:

- Interface Sounds: https://kenney.nl/assets/interface-sounds
- Music Jingles: https://kenney.nl/assets/music-jingles

## Thêm ở đợt đánh bóng cuối

| Tên | Tệp | Nguồn và giấy phép |
|---|---|---|
| Hình chủ đề trên nút bài học | `src/VinaFlash.Mobile/Components/VfGlyphs.cs` | Đường vẽ từ [Material Design Icons](https://github.com/Templarian/MaterialDesign), gói `@mdi/js` 7.4.47, giấy phép Apache 2.0; đổi màu và cỡ theo app |
| Biểu tượng `ic_*` (trừ các hình ở mục cuối trang), huy chương `badge_*`, vật phẩm sự kiện | `src/VinaFlash.Mobile/Resources/Images/` | Vẽ bằng mã SVG trong dự án |
| Các lớp ảnh đại diện | `src/VinaFlash.Application/Avatar/AvatarArt.cs` | Vẽ bằng mã trong dự án |

Không thêm thư viện nào vào app.

## Thêm ở đợt cuối (25/12/2026): thanh tab và biểu tượng

Lấy từ gói `@iconify/json` 2.2.573. Mọi hình được đưa về khung 64×64, căn lại cỡ cho cùng độ nặng; năm hình tab thẳng hàng đáy. Không hình nào dùng `<filter>`, `<mask>`, CSS hay ảnh nhúng (có test canh).

| Tệp trong `Resources/Images/` | Hình gốc | Giấy phép | Đã sửa gì |
|---|---|---|---|
| `tab_practice.svg` | `withicons-suite:dumbbell` ([with icons](https://github.com/withevergrow/withicons), Evergrow) | MIT | Đổi sang xanh của app, bỏ lớp bóng |
| `tab_quests.svg` | `fluent-emoji-flat:bullseye` ([Fluent Emoji](https://github.com/microsoft/fluentui-emoji), Microsoft) | MIT | Căn cỡ |
| `tab_learn.svg` | `fluent-emoji-flat:house` | MIT | Căn cỡ |
| `tab_league.svg` | `noto:trophy` ([Noto Emoji](https://github.com/googlefonts/noto-emoji), Google) | Apache 2.0 | Căn cỡ |
| `tab_social.svg` | `noto:busts-in-silhouette` | Apache 2.0 | Đổi sang hai sắc xanh của app |
| `ic_add_friend.svg` | `noto:bust-in-silhouette` | Apache 2.0 | Đổi màu, vẽ thêm dấu cộng |
| `ic_bell.svg` | `noto:bell` | Apache 2.0 | Căn cỡ |
| `ic_settings.svg` | `noto:gear` | Apache 2.0 | Căn cỡ |
| `ic_license.svg` | `noto:scroll` | Apache 2.0 | Căn cỡ |
| `react_clap.svg` | `fluent-emoji-flat:clapping-hands` | MIT | Căn cỡ |
| `react_celebrate.svg` | `noto:party-popper` | Apache 2.0 | Căn cỡ |
| `ev_snowflake.svg` | `fluent-emoji-flat:snowflake` | MIT | Đổi sang xanh của app |

Ghi công trong app: Cài đặt → Giấy phép nguồn mở (`Views/Shell/LicensesPage.cs`).

## Thêm ở đợt phát hành (25/12/2026)

| Tên | Dùng ở | Giấy phép |
|---|---|---|
| [Nunito](https://github.com/googlefonts/nunito) | Phông chữ của app (`Resources/Fonts/`) và web (tải qua `next/font`) | SIL OFL 1.1, được đóng gói kèm app |
| [QRCoder](https://github.com/codebude/QRCoder) 1.6.0 | Mã VietQR, mã mời bạn trong app | MIT |
| [qrcode](https://github.com/soldair/node-qrcode) 1.5.4 | Mã QR ở trang tải | MIT |
| [Plugin.Maui.Audio](https://github.com/jfversluis/Plugin.Maui.Audio) 5.0.0, [CommunityToolkit](https://github.com/CommunityToolkit/Maui) | App | MIT |
| Danh sách và biểu trưng ngân hàng | `Resources/Raw/bank-apps.json` giữ tên và địa chỉ ảnh; ảnh tải từ VietQR lúc hiện, không đóng gói | Biểu trưng thuộc về từng ngân hàng, chỉ dùng để người mua nhận ra ngân hàng của mình |

Thư viện web (Next.js, React, TanStack Query, Recharts, lucide-react, sonner, zod) đều là MIT hoặc ISC. Repo chưa có tệp `LICENSE`: mặc định người khác được xem nhưng không được dùng lại mã.

## Thêm ở đợt nâng cấp (27/12/2026)

| Tên | Tệp | Nguồn |
|---|---|---|
| Ba bạn đồng hành Nghé, Cốm, Bác Cò | `src/VinaFlash.Mobile/Components/Cast/CastArt.cs` | Tự nghĩ và vẽ bằng mã, không dựa trên nhân vật của ứng dụng nào |
| Bình năng lượng, giọt nắng | `src/VinaFlash.Mobile/Components/Energy/JarArt.cs` | Vẽ bằng mã trong dự án |
| Biểu tượng gói học | `src/VinaFlash.Mobile/Resources/Images/ic_plan.svg` | Vẽ bằng mã SVG trong dự án |
| Hai bộ áo Sen hồng, Ngọc bích của Flashy | `tools/animation/outfits.py`, nằm trong các tệp `flashy*.json` | Đổi màu hình Flashy của dự án |
| Âm trừ năng lượng, rót đầy bình, làm lại câu sai | `Resources/Raw/sfx/energy_spend.ogg`, `energy_fill.ogg`, `redo.ogg` | Tổng hợp bằng `tools/audio/build.py` |

Đợt này không thêm thư viện, phông chữ hay hình lấy từ ngoài. Không tệp nào của Duolingo nằm trong kho mã.

## Thêm ở bản 1.5.0 (28/12/2026)

| Tên | Tệp | Nguồn và giấy phép |
|---|---|---|
| Từ điển Anh Việt 10.008 từ | `src/VinaFlash.Infrastructure.Local/Dictionary/en-vi.tsv.gz` | Rút gọn từ [Wiktionary tiếng Việt](https://vi.wiktionary.org) qua [kaikki.org](https://kaikki.org/viwiktionary/). CC BY-SA 4.0 và GFDL. Nhiều mục có gốc từ điển của Hồ Ngọc Đức. Khoảng 2.700 nghĩa được viết tay lại ở `tools/dictionary/sua-nghia.txt`. Tệp rút gọn này giữ nguyên giấy phép CC BY-SA 4.0 |
| Danh sách từ hay gặp | Dùng để chọn từ cho tệp trên | [FrequencyWords](https://github.com/hermitdave/FrequencyWords) của Hermit Dave, CC BY-SA 4.0 |
| Cách đọc | Cột phiên âm của tệp trên | [CMU Pronouncing Dictionary](https://github.com/cmusphinx/cmudict), © 1993-2015 Carnegie Mellon University, giấy phép kiểu BSD hai điều khoản, phải giữ dòng bản quyền |
| Nội dung các phần học mới | `src/VinaFlash.Application/Content/*.txt` | Tự viết cho dự án |
| Tiếng ồn quán trong Tai thật | `Learner/Ear/RealEar.cs` | Tạo bằng mã lúc chạy, không có tệp thu |
| Tranh của Hai người một máy | `Views/Learner/PairPicture.cs` | Vẽ bằng mã trong dự án |
| 16 biểu tượng mới | `Resources/Images/ic_*.svg`, liệt kê ở `docs/qua-dem/BIEU_TUONG.md` | Vẽ bằng mã SVG trong dự án |

Bản này không thêm thư viện nào. Ba nguồn đầu được ghi công trong app: Cài đặt, Giấy phép nguồn mở.

## Thêm ở bản 1.7.0 (29/12/2026)

| Tên | Tệp | Nguồn và giấy phép |
|---|---|---|
| Vosk 0.3.38 | Gói NuGet `Vosk`, chỉ vào bản Windows: `Vosk.dll`, `libvosk.dll` | [Vosk API](https://github.com/alphacep/vosk-api) của Alpha Cephei, Apache 2.0 |
| Thư viện chạy của MinGW đi kèm Vosk | `libstdc++-6.dll`, `libgcc_s_seh-1.dll`, `libwinpthread-1.dll` | GCC: GPL 3 kèm GCC Runtime Library Exception; winpthreads: MIT |
| Mô hình tiếng Anh `vosk-model-small-en-us-0.15` | Thư mục `speech-en` trong bản Windows, không nằm trong kho mã | [Trang mô hình của Vosk](https://alphacephei.com/vosk/models), Apache 2.0. Máy dựng tự tải và đối chiếu SHA-256 trong `VinaFlash.Mobile.csproj` |

Ghi công trong app: Cài đặt, Giấy phép nguồn mở.

## Thêm ở bản 1.8.0 (30/12/2026)

| Tên | Tệp | Nguồn |
|---|---|---|
| Bông, 22 nét mặt và thân | `src/VinaFlash.Mobile/Components/Bong/BongArt.cs` | Vẽ lại bằng mã theo hình `robot/khuon_mat.py` của dự án |
| Chín biểu tượng: Bông, gửi, tiếng, trí nhớ… | `Resources/Images/ic_bong.svg`, `ic_send_light.svg`, `ic_voice_on.svg`, `ic_voice_off.svg`, `ic_more.svg`, `ic_memory.svg`, `ic_new_chat.svg`, `ic_hands_free.svg`, `ic_hear_vi.svg` | Vẽ bằng mã SVG trong dự án |
| Giọng của Bông | Không có tệp | Bộ đọc có sẵn của Android và Windows |

Bản này không thêm thư viện, phông chữ hay hình lấy từ ngoài. Không tệp nào trong thư mục `robot/` nằm trong bản cài hay ảnh Docker.

## Công cụ nối qua MCP (30/12/2026)

Chỉ dùng lúc làm app. Không thứ nào nằm trong app.

| Tên | Giấy phép | Ghi chú |
|---|---|---|
| Blender 5.3.1 | GPL-3.0-or-later | Giấy phép áp cho phần mềm, không áp cho ảnh kết xuất ra |

## Giọng đọc, tranh và hình mới (30/12/2026, chưa phát hành)

| Tên | Tệp | Nguồn, giấy phép, đã sửa gì |
|---|---|---|
| Giọng đọc tiếng Anh, 1.040 bản đọc | `Resources/Raw/voice/*.aac`, `index.json` | Đọc bằng [Kokoro-82M](https://huggingface.co/hexgrad/Kokoro-82M), © hexgrad, Apache 2.0. Dựng bằng `tools/voice/build.py`: cắt khoảng lặng, chỉnh độ to, nén AAC 28 kbps |
| 112 tranh minh họa từ và bìa truyện | `Resources/Raw/pictures/*.png`, `pictures.json` | [Fluent Emoji](https://github.com/microsoft/fluentui-emoji) bản phẳng, © Microsoft, MIT. Dựng bằng `tools/pictures/build.py`: đổi SVG sang PNG, ghép vài hình trên nền màu cho bìa truyện |
| Hình 3D: rương ba màu (16 khung mở nắp mỗi màu), cúp năm hạng, kim cương, ngọn lửa | `Resources/Raw/clay/*.webp`; rương mở và ngọn lửa bản trước: `web/admin/public/clay/*.webp` | Dựng bằng mã của dự án, `tools/3d/build.py`, kết xuất bằng Blender, nén bằng `tools/3d/pack.py`. Ảnh kết xuất thuộc dự án |
| Ba hoạt ảnh: ví nhận kim cương, khiên giữ chuỗi, sách truyện mở | `Resources/Raw/anim/wallet.json`, `shield.json`, `storybook.json` | Tự vẽ trong dự án, `tools/animation` |
| Bốn tiếng lớn bản mới: mở rương, lên hạng, mốc chuỗi, bài hoàn hảo | `Resources/Raw/sfx/chest_open.ogg`, `league_up.ogg`, `streak_milestone.ogg`, `lesson_perfect.ogg` | Tạo bằng mã của dự án, phần `BIG` trong `tools/audio/build.py` |
| Chữ G bốn màu trên nút đăng nhập Google | `Resources/Images/google_g.svg` | Biểu trưng của Google, dùng đúng [hướng dẫn nút đăng nhập](https://developers.google.com/identity/branding-guidelines): giữ nguyên màu, hình và khoảng trống, chỉ đặt trên nút đăng nhập Google. Là nhãn hiệu của Google, không phải tài nguyên mở |
| Video giới thiệu trên trang chủ web, bản ngang và bản dọc | `web/admin/public/video/*.mp4`, ảnh bìa `*.webp` | Dựng trong dự án bằng `tools/video/build.py` từ ảnh chụp app, hình Flashy và tiếng của app |

Công cụ chỉ dùng lúc dựng, không nằm trong app: `kokoro-onnx` 0.7.0 (MIT), espeak-ng (GPL 3, chỉ đổi chữ sang âm), mô hình Vosk `small-en-us-0.15` để nghe kiểm (Apache 2.0), `resvg_py` 0.6.0 (MIT), FFmpeg.

Ghi công trong app: Cài đặt, Giấy phép nguồn mở (Kokoro-82M, Fluent Emoji).
