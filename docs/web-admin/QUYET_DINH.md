# Quyết định và những chỗ khác với bản yêu cầu

## Kiểm lại bảng ở mục 3 của yêu cầu

Các dòng đều đúng với mã, bổ sung:

- Trang quản trị cũ có lỗi hydration ở mọi trang (React 418) do nút sáng tối đọc giao diện ngay khi vẽ. Bản mới sửa luôn.
- Trang Khóa học cũ tràn ngang 160 px ở màn 390 px.
- `AdminUsersController` lọc "bị khóa" chỉ theo `IsLocked`.
- Trang Duyệt bài chỉ nhận mã người soạn, máy chủ chưa trả tên hay email.

## Đã quyết định

| Việc | Chọn | Vì sao |
|---|---|---|
| Ảnh app trên web | Không dùng `anh-7-giai-dau` | Có tên người chơi mà repo không ghi là tài khoản thử hay thật. Giải đấu nói bằng chữ và hình cúp |
| Màu nút trên web | Biến riêng của web, ngoài khối TOKENS | Tương phản đạt 4,5 mà tệp của app không đổi |
| Nhớ tiếng Anh ở `/admin`, `/login` | Cookie `vf_lang`, chỉ ghi khi bấm nút đổi ngôn ngữ | Mở nhầm một link `/en` không đổi lựa chọn |
| Lời của web | `CAU_CHU.csv` và hai tệp `messages/*.json` cùng sinh từ một nguồn lúc làm | Bảng và mã không lệch nhau. Từ nay sửa thẳng `messages/*.json` |
| Mã lỗi khi bị công tắc chặn | 403 `FEATURE_OFF`. Riêng AI và luyện nói giữ 503 như cũ nếu công tắc chưa từng được đổi ở trang Tính năng | Test cũ kiểm 503, và app cũ quen với mã đó |
| Câu tiếng Việt của máy chủ | Giữ nguyên. Web dịch theo mã lỗi. Ghi chú của việc định kỳ vẫn là tiếng Việt cả ở bản tiếng Anh | App đang hiện các câu này |
| Lần đầu lấy bản từ GitHub | Mọi bản đã có vào trạng thái đang báo | Giống hệt trước khi có trang Phiên bản |
| Nội dung có gì mới | Một nội dung cho mọi hệ máy của một phiên bản | GitHub cũng chỉ có một bản mô tả |
| Trang Cài đặt | Không có `dailyGoalOptions` | Không phần nào của app hay máy chủ đọc khóa này |
| Hỏi khi đang sửa dở | Bắt link, đóng tab, tải lại. Không bắt nút Quay lại của trình duyệt | Next.js không cho chặn an toàn |
| Trang công khai | Vẽ lúc mở, dữ liệu giữ một phút. Máy chủ quá 3 giây thì lấy GitHub, và một phút sau mới hỏi lại máy chủ | Máy chủ ngủ thì trang vẫn mở nhanh |
| Thẻ mô tả trang | `htmlLimitedBots: /.*/` | Mặc định Next gửi thẻ này sau phần thân, Lighthouse và nhiều ô xem trước link không đọc được |
| `robots.txt` | Không chặn `/admin` | Chặn thì máy tìm kiếm không đọc được thẻ `noindex` ở đó |
| Trang pháp lý | Chữ tiếng Việt giữ nguyên ý và ngày, chỉ đổi mũi tên và dấu "&" thành chữ. Tiếng Anh là bản dịch mới | Không đổi nội dung chính sách |
| Test của web | `node --test`, không thêm thư viện | Node 22 trên CI chạy thẳng tệp `.ts` |
| Bảng trên điện thoại | Mỗi dòng thành một thẻ | Không phải cuộn ngang |
