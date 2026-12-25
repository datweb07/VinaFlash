import type { Metadata } from "next";
import { ContactLine, PublicPage } from "@/components/public-page";
import { contactEmail, publicApiUrl, turnstileSiteKey } from "@/lib/public-config";
import { FeedbackForm } from "./feedback-form";

export const metadata: Metadata = { title: "Góp ý - VinaFlash", description: "Gửi góp ý hoặc báo lỗi cho VinaFlash." };
export const dynamic = "force-dynamic";

export default function FeedbackPage() {
  const siteKey = turnstileSiteKey();
  return (
    <PublicPage title="Góp ý cho VinaFlash">
      <p>Bạn gặp lỗi, thấy câu nào dịch sai hay muốn thêm tính năng? Ghi tên bài học và điều bạn thấy trên màn hình để chúng tôi sửa nhanh hơn. Đừng gửi mật khẩu.</p>
      {siteKey && <FeedbackForm apiUrl={publicApiUrl()} siteKey={siteKey} />}
      <ContactLine email={contactEmail()} subject="Góp ý VinaFlash" />
    </PublicPage>
  );
}
