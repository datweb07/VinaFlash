# Thẻ bật ra khi chạm bài

## 1. Mục đích

Xác nhận bài và số điểm trước khi vào. Mời làm nhất: nút bắt đầu trắng.

## 2. Sơ đồ khung (dp)

```
mũi nhọn chỉ vào tâm nút bài
thẻ 358 x 145 (bài mới), 358 x 247 (bài đã xong), bo 13, lề 32
 tên bài 15sp đậm · mô tả 13sp
 [ BẮT ĐẦU +35 ]  328x56  trắng, chữ màu chương
 [ HUYỀN THOẠI +40 ] 328x56  vàng, chỉ khi bài đã xong
```

## 3. Nút

Bài mới: 1 nút. Bài đã xong: ôn tập (ít điểm) và cấp huyền thoại (nhiều điểm). Bài nói: nút chính và lối thoát "tạm thời không nói được". Bài khóa: thẻ xám một câu, không nút. Chạm ra ngoài thì đóng.

## 4. Màu và ánh sáng

Thẻ cùng màu chương. Nút trắng nổi nhất màn. Nút vàng có sọc chéo sáng.

## 5. Biểu tượng

Không có, chỉ chữ. Nhãn gói nhỏ khi bài thuộc gói.

## 6. Chuyển động, tiếng, rung

D31 mở 84 ms, D32 đóng, D33 vệt sáng quét nút mỗi 1,98 s. Im lặng.

## 7. Câu chữ

Một động từ kèm số điểm. Bài khóa nói cần làm gì, không nói "không được".

## 8. Hay nhất và dở

Hay: số điểm nằm ngay trên nút. Dở: vệt sáng lặp mãi khi người học đang đọc.

## 9. Áp dụng vào VinaFlash

Thẻ bài ở `LearnPage`: thêm giá năng lượng cạnh điểm. Vệt sáng chỉ chạy 2 lần rồi nghỉ.
