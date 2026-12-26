# Đường học

## 1. Mục đích

Mở app là thấy ngay bài kế tiếp. Mời làm nhất: chạm nút bài đang có vòng xung.

## 2. Sơ đồ khung (dp)

```
y 45-100   [avatar 45] [cờ + điểm 101] [chuỗi 41] [nhãn gói]      4 ô, không nền
y 108-182  [ Phần, cửa / tên chương            | sổ tay ]        375x74, bo 13
y 196-900  nút bài 70x64, tâm lượn: x 211 → 166 → 141 → 166 → 211, bước 90
           nhân vật 75x140 ở phía trống của khúc lượn, 3 sao dưới chân
y 670      đường kẻ + tên cửa kế tiếp, nút "học vượt" có bong bóng
y 818-890  thanh tab 6 mục
```

## 3. Nút

Nút bài 70×64 dp, chạm mở thẻ ngay dưới nút. Sổ tay ở mép phải biểu ngữ. Ô sự kiện 60 dp ở mép trái, dưới biểu ngữ. Khi cuộn xa có nút tròn góc phải dưới để về bài hiện tại. Bài hiện tại rơi đúng tầm ngón cái.

## 4. Màu và ánh sáng

Mỗi chương một màu, nhuộm cả biểu ngữ, nút, thẻ. Nút: mặt sáng, đế tối hơn dày 8 dp, hai vệt bóng chéo. Bài khóa: xám, vẫn có đế. Sáng từ trên trái. Bài hiện tại có vòng ngoài cùng màu.

## 5. Biểu tượng

Trắng đặc trên nút màu, 1 màu, cỡ 34 dp. Tab nhiều màu, tab đang chọn chỉ thêm khung viền, biểu tượng không đổi.

## 6. Chuyển động, tiếng, rung

D31–D36, D40. Hoàn toàn im (I01, I02). Lúc không chạm: vòng xung, tuyết, nhân vật diễn cảnh nhỏ khoảng 8 s.

## 7. Câu chữ

Tên chương là việc làm được sau khi học, không phải tên ngữ pháp.

## 8. Hay nhất và dở

Hay: nhân vật có đời sống riêng, đường không bao giờ chết. Dở: tuyết phủ lên cả chữ và tốn 42 khung mỗi giây khi máy đứng yên; tab không chữ, người mới phải đoán.

## 9. Áp dụng vào VinaFlash

`LearnPage`, `RoadView`: cho Flashy và bạn đồng hành cảnh chờ ngắn, vòng xung ở bài hiện tại, nút về bài hiện tại. Giữ chữ dưới tab. Dừng hoạt họa sau vài vòng để đỡ pin.
