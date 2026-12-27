import type { Metadata } from "next";
import Link from "next/link";
import { PublicPage, Section } from "@/components/public-page";

export const metadata: Metadata = {
  title: "Chính sách quyền riêng tư - VinaFlash",
  description: "VinaFlash thu thập dữ liệu gì, dùng làm gì và cách xóa.",
};

/** Đọc biến môi trường lúc có người mở trang, không đóng cứng lúc build. */
export const dynamic = "force-dynamic";

const UPDATED = "27/12/2026";

export default function PrivacyPage() {
  const contact = process.env.CONTACT_EMAIL?.trim();

  return (
    <PublicPage title="Chính sách quyền riêng tư của VinaFlash" updated={UPDATED}>
      <p>VinaFlash là ứng dụng học tiếng Anh.</p>

      <Section title="1. Dữ liệu chúng tôi thu thập">
        <ul className="list-disc space-y-1 pl-5">
          <li><b>Tài khoản:</b> email, tên hiển thị, tên người dùng, mật khẩu (chỉ lưu dạng băm), năm sinh nếu bạn khai.</li>
          <li><b>Học tập:</b> bài đã làm, câu sai, thẻ ôn, điểm XP, chuỗi ngày, mục tiêu, múi giờ.</li>
          <li><b>Trong ứng dụng:</b> xu, kim cương, vật phẩm, nhân vật, sự kiện, giải đấu.</li>
          <li><b>Xã hội (nếu bạn dùng):</b> bạn bè, theo dõi, quà, cảm xúc, báo cáo vi phạm.</li>
          <li><b>Thiết bị và thông báo:</b> mã nhận thông báo đẩy, tên thiết bị, tùy chọn và lịch sử thông báo.</li>
          <li><b>Kỹ thuật:</b> địa chỉ IP trong nhật ký máy chủ và nhật ký bảo mật.</li>
          <li><b>Năng lượng và gói học:</b> số năng lượng đã dùng, đã cộng, và gói đang dùng (loại, ngày bắt đầu, ngày hết hạn).</li>
          <li><b>Mua kim cương hoặc gói học (nếu bạn dùng):</b> gói đã chọn, số tiền, mã đơn, thời điểm, mã giao dịch và nội dung chuyển khoản do ngân hàng báo. Chúng tôi không nhận mật khẩu ngân hàng hay số thẻ.</li>
          <li>
            <b>AI (nếu được bật và bạn đồng ý):</b> câu bạn nhắn hoặc nói thành chữ, câu trả lời làm sai mà bạn hỏi vì sao, và lời đáp của AI.
            Lời giải thích cho một câu bài tập được lưu dùng chung cho người khác, không kèm thông tin về người hỏi.
          </li>
        </ul>
        <p>Chưa đăng nhập thì tiến độ chỉ nằm trên máy của bạn.</p>
      </Section>

      <Section title="2. Micro và giọng nói">
        <p>
          Micro chỉ dùng cho bài luyện nói, nói với AI và gọi thoại với nhân vật, khi bạn cho phép. Việc nhận dạng giọng nói do dịch vụ có sẵn trên máy thực hiện
          (trên Android thường là của Google; trên iPhone, iPad và máy Mac là của Apple; cả hai có thể gửi âm thanh về hệ thống của họ). VinaFlash không lưu bản ghi âm;
          máy chủ có thể nhận phần chữ đã nhận dạng để chấm điểm.
        </p>
      </Section>

      <Section title="3. Mục đích sử dụng">
        <p>Để bạn đăng nhập, đồng bộ tiến độ giữa các máy, tính thưởng và xếp hạng, gửi thông báo bạn chọn, chống gian lận và sửa lỗi.</p>
        <p>Chúng tôi không bán dữ liệu, không hiển thị quảng cáo và không theo dõi bạn qua ứng dụng khác.</p>
      </Section>

      <Section title="4. Người khác nhìn thấy gì">
        <p>
          Tên, nhân vật và thành tích có thể hiện với người dùng khác tùy chế độ hồ sơ bạn chọn. Email không hiển thị.
          Tài khoản khai dưới 16 tuổi được đặt Riêng tư, tắt tính năng xã hội và AI Gia sư.
        </p>
      </Section>

      <Section title="5. Bên cung cấp dịch vụ xử lý dữ liệu thay chúng tôi">
        <ul className="list-disc space-y-1 pl-5">
          <li>Render (máy chủ), Neon (cơ sở dữ liệu), Vercel (trang web này), Cloudflare R2 (ảnh, âm thanh của bài học).</li>
          <li>Cloudinary: ảnh minh họa của bài học.</li>
          <li>Brevo: gửi email mã đặt lại mật khẩu, biên nhận nạp tiền và góp ý bạn gửi từ trang web.</li>
          <li>SePay và ngân hàng nhận tiền: báo cho chúng tôi biết khoản chuyển đã tới. VietQR: danh sách ngân hàng và việc mở ứng dụng ngân hàng bạn chọn.</li>
          <li>Sentry: báo lỗi kỹ thuật (loại lỗi, phiên bản, tên hàm). Đã lọc bỏ email, mã đăng nhập, nội dung học và thông tin nạp tiền.</li>
          <li>Cloudflare Turnstile: phân biệt người thật với bot ở các trang web có form.</li>
          <li>Cloudflare Web Analytics: đếm lượt xem trang web, không dùng cookie.</li>
          <li>Google Firebase Cloud Messaging: chuyển thông báo đẩy tới điện thoại.</li>
          <li>
            Nhà cung cấp AI (ví dụ Google Gemini): xử lý các câu nói ở mục 1, chỉ khi tính năng được bật và bạn đồng ý. Không gửi kèm tên, email hay mã tài khoản.
            Tùy gói dịch vụ chúng tôi dùng, nhà cung cấp có thể dùng nội dung đó để cải thiện sản phẩm của họ, nên đừng kể thông tin riêng.
          </li>
        </ul>
        <p>Máy chủ của các bên này có thể đặt ngoài Việt Nam.</p>
      </Section>

      <Section title="6. Lưu giữ và xóa">
        <ul className="list-disc space-y-1 pl-5">
          <li>Thông báo: 60 ngày. Bảng tin hoạt động: 90 ngày. Mã đặt lại mật khẩu: dùng được 15 phút, xóa sau khoảng 1 ngày.</li>
          <li>Đơn nạp tiền: giữ để đối soát và xử lý khiếu nại. Khi tài khoản bị xóa, đơn không còn gắn với bạn và nội dung chuyển khoản bị xóa.</li>
          <li>Dữ liệu tài khoản: giữ tới khi bạn yêu cầu xóa.</li>
          <li>
            Yêu cầu xóa: chờ 14 ngày để bạn đổi ý, sau đó xóa email, tên, mật khẩu, thiết bị, thông báo, bạn bè và nội dung bạn tự viết.
            Sổ giao dịch xu, điểm và lịch sử làm bài được giữ ở dạng không còn gắn với bạn.
          </li>
        </ul>
        <p>
          <Link className="font-bold underline" href="/delete-account">Yêu cầu xóa tài khoản tại đây</Link>.
        </p>
      </Section>

      <Section title="7. Quyền của bạn">
        <p>
          Trong ứng dụng, mục <b>Cài đặt → Quyền riêng tư</b>: xem chính sách, bật hoặc tắt đồng ý (micro, AI Gia sư, phân tích),
          xuất bản sao dữ liệu và yêu cầu xóa tài khoản. Bạn cũng có thể đổi mật khẩu và đăng xuất mọi thiết bị.
        </p>
      </Section>

      <Section title="8. Bảo mật">
        <p>Dữ liệu truyền qua HTTPS. Mật khẩu và mã xác nhận chỉ lưu dạng băm. Không hệ thống nào an toàn tuyệt đối.</p>
      </Section>

      <Section title="9. Liên hệ">
        {contact ? (
          <p>
            Gửi thắc mắc hoặc yêu cầu tới <a className="font-bold underline" href={`mailto:${contact}`}>{contact}</a>.
          </p>
        ) : (
          <p>Địa chỉ liên hệ đang được cập nhật.</p>
        )}
        <p>Khi chính sách thay đổi, ngày cập nhật ở đầu trang sẽ đổi theo.</p>
      </Section>
    </PublicPage>
  );
}
