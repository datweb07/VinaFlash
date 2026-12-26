# Phản hồi đúng, sai, chuỗi đúng

## 1. Mục đích

Báo kết quả tức thì rồi cho đi tiếp.

## 2. Sơ đồ khung (dp)

```
bảng đúng: y 771-948, nền #213829, dòng khen 19sp + dấu tích 21, chia sẻ, báo lỗi
bảng sai:  y 707-948, nền #202F36, tiêu đề đỏ, "Đáp án:", câu đúng, chỗ khác đậm
nút đáy cùng chỗ, cùng cỡ với nút Kiểm tra
COMBO xN đứng trên đầu phần đầy của thanh
```

## 3. Nút

Ngón tay không phải di chuyển: nút Kiểm tra thành Tiếp tục tại chỗ, bấm được trước khi hoạt họa xong.

## 4. Màu và ánh sáng

Đúng: xanh lục. Sai: chữ đỏ trên nền trung tính, không nhuộm đỏ cả màn. Gần đúng, thử lại: vàng.

## 5. Biểu tượng

Dấu tích và X trong hình tròn đặc.

## 6. Chuyển động, tiếng, rung

**Dòng thời gian đúng** (0 = thanh nhúc nhích): −180 nút đổi xanh · 0 thanh dài ra, COMBO hiện · +115 từ thứ nhất nhún, cứ 50 ms một từ · +137 tiếng · +270 bảng trượt lên cùng mây và hạt · +300 nhân vật giơ tay · +420 bảng yên · +1360 tiếng tắt.
**Dòng thời gian sai**: 0 thanh nhích, từ sai đỏ · +20 tiếng nhỏ · +110 bảng trượt lên · +280 bảng yên · +330 tiếng tắt.
**Chuỗi**: đuôi tiếng đúng đổi cao độ theo chuỗi 185 → 368 → 740 → 934/1480 → 1108 Hz (A03–A07), sai thì về 185. Từ câu thứ 5 thanh thành vàng. Cảnh khen riêng chỉ thấy 1 trong 2 lần đạt chuỗi 5.

## 7. Câu chữ

Lời khen đổi luôn, 2–4 từ, có câu đùa hợp ngữ cảnh. Sai: nói thẳng là chưa đúng, không trách.

## 8. Hay nhất và dở

Hay: tiếng sai nhỏ hơn tiếng đúng 15 dB và chỉ dài một phần tư; sai là chuyện nhỏ. Tiếng đúng lên bậc khiến chuỗi nghe được. Dở: nhiều thứ cử động cùng lúc khi đúng: từ, mây, hạt, nhân vật, bảng.

## 9. Áp dụng vào VinaFlash

`ComboLayer`, bảng kết quả, bộ âm: lên bậc theo chuỗi, sai nhỏ và ngắn. Bỏ mây và hạt ở câu thường, chỉ dùng khi lập chuỗi.
