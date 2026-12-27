import type { Metadata } from "next";
import Link from "next/link";
import { PublicPage, Section } from "@/components/public-page";

export const metadata: Metadata = { title: "VinaFlash - Học tiếng Anh mỗi ngày", description: "Ứng dụng học tiếng Anh cho người Việt: bài ngắn, thẻ ôn, học được cả khi mất mạng." };
export const dynamic = "force-dynamic";

export default function AboutPage() {
  return (
    <PublicPage title="Học tiếng Anh vài phút mỗi ngày">
      <p>VinaFlash là ứng dụng học tiếng Anh cho người Việt, từ những câu đầu tiên. Bài ngắn, câu ví dụ gần với đời sống, có giải thích bằng tiếng Việt.</p>
      <p>
        <Link href="/download" className="inline-block rounded-2xl bg-[var(--accent-primary-shadow)] px-6 py-3 font-extrabold text-[var(--accent-on-primary)]">Tải VinaFlash</Link>
      </p>
      <Section title="Trong ứng dụng có gì">
        <ul className="list-disc space-y-1 pl-5">
          <li>Lộ trình bài học với nhiều dạng câu: ghép câu, điền từ, nghe, nói, ghép cặp.</li>
          <li>Thẻ ôn nhắc lại đúng lúc bạn sắp quên.</li>
          <li>Bài đã tải học được khi mất mạng, có mạng lại thì tự lưu lên tài khoản.</li>
          <li>Chuỗi ngày học, giải đấu tuần, bạn bè và nhân vật để giữ thói quen.</li>
        </ul>
      </Section>
      <Section title="Chi phí">
        <p>
          Toàn bộ nội dung bài học miễn phí, không quảng cáo. Mỗi bài mới dùng một phần năng lượng, bình đầy lại mỗi sáng và ôn tập thì không tốn,
          còn được cộng thêm. Kim cương dùng cho vật phẩm trong cửa hàng, có thể kiếm khi học hoặc nạp thêm.
        </p>
        <p>Nếu trong ứng dụng có bán gói Pro hoặc Max, đó là phần thêm cho ai muốn học không giới hạn năng lượng hay luyện nói cùng AI. Gói trả một lần theo thời hạn, hết hạn tự dừng.</p>
      </Section>
      <Section title="Nền tảng">
        <p>Android 5.0 trở lên, Windows 10 và 11. Bản cho máy Mac (macOS 12 trở lên) và bản thử nghiệm cho iPhone, iPad (iOS 15 trở lên) hiện ở trang tải khi có tệp.</p>
      </Section>
    </PublicPage>
  );
}
