import type { Metadata } from "next";
import { ContactLine, PublicPage, Section } from "@/components/public-page";
import { contactEmail } from "@/lib/public-config";

export const metadata: Metadata = { title: "Chính sách hoàn tiền - VinaFlash", description: "Khi nào được hoàn tiền kim cương hoặc gói học, và cách yêu cầu." };
export const dynamic = "force-dynamic";

export default function RefundPage() {
  return (
    <PublicPage title="Chính sách hoàn tiền" updated="27/12/2026">
      <Section title="Khi nào được hoàn">
        <ul className="list-disc space-y-1 pl-5">
          <li>Đã chuyển tiền nhưng kim cương không được cộng và chúng tôi không cộng bù được.</li>
          <li>Chuyển nhầm, chuyển hai lần, hoặc chuyển thiếu mà bạn không muốn chuyển nốt.</li>
          <li>Đổi ý trong vòng 7 ngày từ lúc nạp và số kim cương của đơn đó chưa dùng.</li>
        </ul>
        <p>
          <b>Gói Pro và Max:</b> đổi ý trong 7 ngày đầu thì hoàn phần thời gian chưa dùng, tính theo ngày. Gói Max không dùng được vì AI ngừng lâu cũng được hoàn phần còn lại.
          Khi hoàn, gói dừng ngay; tiến độ học không mất. Gói không tự gia hạn nên không có khoản nào tự trừ thêm.
        </p>
        <p>Kim cương đã dùng thì phần đó không hoàn được. Kim cương của đơn được hoàn sẽ bị thu lại.</p>
      </Section>
      <Section title="Cách yêu cầu">
        <ol className="list-decimal space-y-1 pl-5">
          <li>Mở <b>Cửa hàng → Nạp kim cương → Lịch sử nạp</b> và chép mã đơn (bắt đầu bằng VF).</li>
          <li>Gửi mã đơn, số tiền và thời điểm chuyển tới địa chỉ dưới đây, từ email của tài khoản.</li>
          <li>Chúng tôi trả lời trong 3 ngày làm việc và chuyển lại vào đúng tài khoản ngân hàng đã gửi tiền.</li>
        </ol>
        <p>Chúng tôi không bao giờ hỏi mật khẩu, mã OTP hay ảnh thẻ ngân hàng.</p>
      </Section>
      <Section title="Liên hệ"><ContactLine email={contactEmail()} subject="Hoàn tiền VinaFlash" /></Section>
    </PublicPage>
  );
}
