import type { Metadata } from "next";
import Link from "next/link";
import { ContactLine, PublicPage } from "@/components/public-page";
import { contactEmail, GITHUB_REPO } from "@/lib/public-config";

export const metadata: Metadata = { title: "Liên hệ - VinaFlash", description: "Cách liên hệ VinaFlash." };
export const dynamic = "force-dynamic";

export default function ContactPage() {
  return (
    <PublicPage title="Liên hệ">
      <ContactLine email={contactEmail()} subject="Hỗ trợ VinaFlash" />
      <ul className="list-disc space-y-1 pl-5">
        <li>Lỗi nạp tiền: gửi kèm mã đơn bắt đầu bằng VF, số tiền và giờ chuyển.</li>
        <li>Câu dịch sai hoặc lỗi trong bài: ghi tên bài và câu gặp lỗi ở <Link className="font-bold underline" href="/feedback">trang góp ý</Link>.</li>
        <li>Xóa tài khoản: <Link className="font-bold underline" href="/delete-account">gửi yêu cầu tại đây</Link>.</li>
        <li>Mã nguồn: <a className="font-bold underline" href={`https://github.com/${GITHUB_REPO}`}>GitHub</a>.</li>
      </ul>
      <p>Đừng gửi mật khẩu, mã OTP hay thông tin thẻ. Chúng tôi không bao giờ hỏi những thứ đó.</p>
    </PublicPage>
  );
}
