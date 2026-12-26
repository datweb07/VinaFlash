import type { Metadata } from "next";
import Link from "next/link";
import { ContactLine, PublicPage, Section } from "@/components/public-page";
import { contactEmail } from "@/lib/public-config";

export const metadata: Metadata = { title: "Điều khoản sử dụng - VinaFlash", description: "Điều khoản khi dùng VinaFlash." };
export const dynamic = "force-dynamic";

export default function TermsPage() {
  return (
    <PublicPage title="Điều khoản sử dụng" updated="27/12/2026">
      <Section title="1. Dịch vụ">
        <p>VinaFlash là ứng dụng học tiếng Anh do một cá nhân tại Việt Nam phát triển. Khi dùng ứng dụng, bạn đồng ý với các điều dưới đây.</p>
      </Section>
      <Section title="2. Tài khoản">
        <p>Bạn giữ kín mật khẩu và chịu trách nhiệm về hoạt động trong tài khoản của mình. Người dưới 16 tuổi cần cha mẹ hoặc người giám hộ đồng ý trước khi nạp tiền.</p>
      </Section>
      <Section title="3. Xu và kim cương">
        <p>
          Xu và kim cương chỉ dùng trong VinaFlash, không đổi được thành tiền và không chuyển sang tài khoản khác ngoài tính năng tặng quà của ứng dụng.
          Kim cương được cộng sau khi ngân hàng báo đã nhận đủ tiền. Chuyển sai số tiền hoặc sai nội dung có thể làm việc cộng bị chậm.
          Xem <Link className="font-bold underline" href="/refund">chính sách hoàn tiền</Link>.
        </p>
      </Section>
      <Section title="4. Năng lượng và các gói Pro, Max">
        <p>
          Bắt đầu một bài học mới dùng một phần năng lượng. Bình tự đầy lại mỗi ngày; ôn tập không tốn năng lượng. Mức dùng và mức cộng có thể được điều chỉnh, con số hiện hành luôn hiện trong ứng dụng.
        </p>
        <p>
          Gói Pro và Max (khi được bán) mua theo thời hạn, trả một lần bằng chuyển khoản. Không tự gia hạn và không tự trừ tiền. Mua thêm khi gói còn hạn thì thời gian được nối tiếp;
          nâng từ Pro lên Max thì phần Pro còn lại được đổi thành ngày Max theo tỉ lệ hiện trước khi bạn trả tiền. Hết hạn, tài khoản trở lại bản miễn phí và giữ nguyên tiến độ.
          Quyền lợi của gói gắn với một tài khoản, không chuyển cho người khác.
        </p>
      </Section>
      <Section title="5. Tính năng AI">
        <p>
          Trò chuyện, gọi thoại và giải thích bằng AI do dịch vụ bên ngoài tạo ra câu trả lời nên có thể sai. Đừng dùng cho việc cần độ chính xác cao, và đừng nhập thông tin riêng.
          Mỗi ngày có giới hạn số lượt, hiện rõ trong ứng dụng. Tính năng có thể tạm ngừng khi dịch vụ gặp sự cố. Không dành cho người dưới 16 tuổi.
        </p>
      </Section>
      <Section title="6. Cách cư xử">
        <p>Không gian lận điểm, quấy rối người khác, phá hoạt động của ứng dụng hay dùng tên gây xúc phạm. Tài khoản vi phạm có thể bị giới hạn hoặc khóa, và bạn có thể gửi khiếu nại trong ứng dụng.</p>
      </Section>
      <Section title="7. Giới hạn">
        <p>Nội dung bài học để tham khảo, không thay cho chứng chỉ hay lớp học. Ứng dụng có thể tạm ngừng để sửa chữa. Chúng tôi cố giữ dữ liệu an toàn nhưng không bảo đảm dịch vụ chạy liên tục.</p>
      </Section>
      <Section title="8. Thay đổi và liên hệ">
        <p>Khi điều khoản đổi, ngày cập nhật ở đầu trang sẽ đổi theo. Điều khoản này theo pháp luật Việt Nam.</p>
        <ContactLine email={contactEmail()} subject="Điều khoản VinaFlash" />
      </Section>
    </PublicPage>
  );
}
