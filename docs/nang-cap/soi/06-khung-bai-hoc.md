# Khung chung của bài học

## 1. Mục đích

Mỗi lúc một câu, một việc. Mời làm nhất: trả lời rồi bấm nút đáy.

## 2. Sơ đồ khung (dp)

```
y 58-80    [X 24] [thanh tiến độ 276x20, bo 10] [pin + vô hạn]
y 40-48    COMBO xN, 11sp, ngay trên phần đã đầy
y 103-126  yêu cầu 20sp đậm
y 160-360  nhân vật 115x190 trái, bong bóng lời bên phải, đuôi nhọn
y 370-560  vùng trả lời
y 840-888  nút Kiểm tra 392x48+4
```

## 3. Nút

X không nằm sát mép. Nút đáy có 3 trạng thái: xám tắt, xanh kiểm tra, xanh hoặc đỏ đi tiếp. Loa trong bong bóng 30 dp, chạm cả bong bóng cũng đọc.

## 4. Màu và ánh sáng

Thanh tiến độ có vệt sáng 4 dp ở nửa trên. Vàng khi chuỗi từ 5. Màn không có gì cạnh tranh với câu hỏi.

## 5. Biểu tượng

X nét mảnh xám. Pin nhỏ nhiều màu, chỉ có ở bài tốn năng lượng.

## 6. Chuyển động, tiếng, rung

D01–D05, D22, D23, D29, D30.

## 7. Câu chữ

Yêu cầu 2–4 từ, bắt đầu bằng động từ.

## 8. Hay nhất và dở

Hay: câu cũ và mới trượt cùng lúc như lật thẻ, 0,24 s; nhân vật nhìn theo người học. Dở: sai cũng làm thanh nhích, người học không hiểu vì sao.

## 9. Áp dụng vào VinaFlash

`LessonPlayerPage`: trượt đồng thời thay vì mờ rồi hiện, giữ thanh đầu đứng yên, chữ sáng theo tiếng đọc.
