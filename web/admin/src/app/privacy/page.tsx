import type { Metadata } from "next";
import Link from "next/link";

export const metadata: Metadata = {
  title: "Chính sách quyền riêng tư - VinaFlash",
  description: "VinaFlash thu thập dữ liệu gì, dùng làm gì và cách xóa.",
};

/** Đọc biến môi trường lúc có người mở trang, không đóng cứng lúc build. */
export const dynamic = "force-dynamic";

const UPDATED = "24/12/2026";

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="space-y-2">
      <h2 className="text-lg font-bold">{title}</h2>
      {children}
    </section>
  );
}

export default function PrivacyPage() {
  const contact = process.env.CONTACT_EMAIL?.trim();

  return (
    <main className="mx-auto max-w-2xl space-y-6 px-5 py-10 text-[15px] leading-relaxed">
      <header className="space-y-1">
        <h1 className="text-2xl font-extrabold">Chính sách quyền riêng tư của VinaFlash</h1>
        <p className="text-sm text-[var(--text-secondary)]">Cập nhật ngày {UPDATED}. VinaFlash là ứng dụng học tiếng Anh.</p>
      </header>

      <Section title="1. Dữ liệu chúng tôi thu thập">
        <ul className="list-disc space-y-1 pl-5">
          <li><b>Tài khoản:</b> email, tên hiển thị, tên người dùng, mật khẩu (chỉ lưu dạng băm), năm sinh nếu bạn khai.</li>
          <li><b>Học tập:</b> bài đã làm, câu sai, thẻ ôn, điểm XP, chuỗi ngày, mục tiêu, múi giờ.</li>
          <li><b>Trong ứng dụng:</b> xu, kim cương, vật phẩm, nhân vật, sự kiện, giải đấu.</li>
          <li><b>Xã hội (nếu bạn dùng):</b> bạn bè, theo dõi, quà, cảm xúc, báo cáo vi phạm.</li>
          <li><b>Thiết bị và thông báo:</b> mã nhận thông báo đẩy, tên thiết bị, tùy chọn và lịch sử thông báo.</li>
          <li><b>Kỹ thuật:</b> địa chỉ IP trong nhật ký máy chủ và nhật ký bảo mật.</li>
          <li><b>AI Gia sư (nếu được bật và bạn đồng ý):</b> nội dung bạn nhắn và câu trả lời.</li>
        </ul>
        <p>Chưa đăng nhập thì tiến độ chỉ nằm trên máy của bạn.</p>
      </Section>

      <Section title="2. Micro và giọng nói">
        <p>
          Micro chỉ dùng cho bài luyện nói khi bạn cho phép. Việc nhận dạng giọng nói do dịch vụ có sẵn trên điện thoại thực hiện
          (trên Android thường là của Google, có thể gửi âm thanh tới máy chủ của họ). VinaFlash không lưu bản ghi âm trên máy chủ;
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
          <li>Brevo: gửi email mã đặt lại mật khẩu.</li>
          <li>Google Firebase Cloud Messaging: chuyển thông báo đẩy tới điện thoại.</li>
          <li>Nhà cung cấp AI (ví dụ Google Gemini): xử lý tin nhắn AI Gia sư, chỉ khi tính năng được bật và bạn đồng ý.</li>
        </ul>
        <p>Máy chủ của các bên này có thể đặt ngoài Việt Nam.</p>
      </Section>

      <Section title="6. Lưu giữ và xóa">
        <ul className="list-disc space-y-1 pl-5">
          <li>Thông báo: 60 ngày. Bảng tin hoạt động: 90 ngày. Mã đặt lại mật khẩu: dùng được 15 phút, xóa sau khoảng 1 ngày.</li>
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
    </main>
  );
}
