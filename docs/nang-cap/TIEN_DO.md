# Tiến độ nâng cấp

Bắt đầu 26/12/2026. Phiên bị ngắt thì đọc file này trước.

| Phần | Trạng thái |
|---|---|
| Mốc test | 631 đạt, 0 hỏng (26/12/2026) |
| Công cụ soi: `%USERPROFILE%\.vinaflash\soi-duolingo\cong-cu\` (`dt.sh` thao tác, `do.py` đo) | Xong |
| Soi Duolingo: 28 phiếu trong `soi/`, 68 chuyển động, 33 dòng âm thanh, `QUY_LUAT.md` | Xong |
| Đọc mã VinaFlash, `KHOANG_CACH.md` 60 dòng | Xong |
| Nhịp, nút, bài học, sau bài, đường học | Xong |
| Năng lượng: máy chủ | Xong, có test |
| Năng lượng: app | Xong |
| Pro, Max: máy chủ | Xong, có test, tắt bán |
| Pro, Max: app, trang quản trị | Xong |
| AI hội thoại, gọi thoại | Xong phần mã; chưa gọi AI thật |
| Sửa lời hứa cũ | Xong |
| Test, biên dịch Release (không thử trên máy, theo yêu cầu) | 680 đạt, 0 hỏng; app Windows, mã Android, API, web dựng được (27/12/2026) |
| Báo cáo | Xong, `BAO_CAO.md` |
| Quảng cáo | Bỏ, xem `QUYET_DINH.md` |

## Bài đã học trong Duolingo (tối đa 15)

1. Ghép cặp tính giờ, cửa 16: chơi tới hết giờ, không dùng vật phẩm.
2. Radio: tới màn kết quả.
3. Luyện kỹ năng yếu: xong, 83%.
4. Phát âm: 2 câu rồi thoát.
5. Thẻ từ: 6 thẻ rồi thoát.
6. Luyện nghe: xong, 76%.
7. Truyện: xong.
8. Ôn lại bài 3: xong, 77%, cố ý sai 4 câu.

Tổng 8 trên 15. Không tiêu đá quý, không mua, không nhắn hay theo dõi ai. Duolingo đã về trang chủ, dung lượng máy vẫn còn 20 GB như trước khi soi.

## Sự cố khi soi

- **26/12/2026 22:45, mở nhầm micro.** Một chuỗi chạm tự động trên đường học bấm trúng nút bắt đầu của bài "gọi video" trong Duolingo. Nhật ký quyền của Android ghi Duolingo dùng micro **55,6 giây** (22:45:21 đến 22:46:17). Nút nói chưa được bấm; bản quay chỉ thu tiếng máy phát ra, không thu micro. Đã thoát ngay khi thấy. Từ đó script tự dừng khi gặp màn dùng micro và không chạm mù trên đường học.
- **26/12/2026 22:23, thông báo lọt vào video.** Một thông báo của app khác hiện đè lên Duolingo khoảng 5 giây trong lúc quay. Đoạn đó bị cắt khỏi video, ảnh ghép có nó đã xóa.
