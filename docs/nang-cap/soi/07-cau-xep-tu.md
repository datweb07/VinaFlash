# Câu xếp từ: dịch, nghe rồi xếp

## 1. Mục đích

Dựng câu bằng cách chạm từ. Dễ vào, khó sai chính tả.

## 2. Sơ đồ khung (dp)

```
3 dòng kẻ cách nhau 55dp
từ: cao 46, rộng theo chữ + 24, cách 8, bo 11, viền 2 + đế 3
kho từ canh giữa, 2-3 hàng, cách hàng 55
câu nghe: hai nút [loa 60] [rùa đọc chậm 60]
```

## 3. Nút

Chạm từ thì bay lên, chạm lại thì về đúng ô cũ. Chỗ cũ thành khối xám nên kho không xô lệch.

## 4. Màu và ánh sáng

Từ thường: viền xám, chữ trắng. Đúng: viền và chữ xanh lục. Sai: chỉ từ sai đỏ, từ khác giữ nguyên.

## 5. Biểu tượng

Loa, rùa xanh dương đậm.

## 6. Chuyển động, tiếng, rung

D07–D09, D15, D17–D19. A01, A02 rất nhỏ (−31 dB). Lúc từ đáp xuống im (I05).

## 7. Câu chữ

Kho từ có từ gây nhiễu gần nghĩa.

## 8. Hay nhất và dở

Hay: từ kêu lúc nhấc, không kêu lúc đáp, nên gõ nhanh không ồn; đỏ đúng một từ. Dở: từ nhiễu đôi khi vô lý.

## 9. Áp dụng vào VinaFlash

`WordFlight`, ô từ: 155 ms giảm tốc bậc ba, ô trống xám, nhún lần lượt cách 50 ms khi đúng, chỉ tô đỏ từ sai.
