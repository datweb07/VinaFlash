# Tài nguyên và giấy phép

Mọi hình, âm thanh, hoạt họa và thư viện đi kèm app hoặc dùng để tạo ra chúng. Không rõ giấy phép thì không dùng.

## Tự làm trong dự án

| Tài nguyên | File trong app | Nguồn dựng |
|---|---|---|
| 53 hiệu ứng âm thanh | `src/VinaFlash.Mobile/Resources/Raw/sfx/*.ogg` | Tổng hợp bằng `tools/audio/build.py`, không dùng mẫu thu sẵn của ai |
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
| Biểu tượng `ic_*`, huy chương `badge_*`, vật phẩm sự kiện | `src/VinaFlash.Mobile/Resources/Images/` | Vẽ bằng mã SVG trong dự án |
| Các lớp ảnh đại diện | `src/VinaFlash.Application/Avatar/AvatarArt.cs` | Vẽ bằng mã trong dự án |

Không thêm thư viện nào vào app.
