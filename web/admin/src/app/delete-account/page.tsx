import type { Metadata } from "next";
import Link from "next/link";
import { PublicPage } from "@/components/public-page";
import { contactEmail, publicApiUrl, turnstileSiteKey } from "@/lib/public-config";
import { DeleteAccountForm } from "./delete-form";

export const metadata: Metadata = {
  title: "Xóa tài khoản - VinaFlash",
  description: "Yêu cầu xóa tài khoản VinaFlash và dữ liệu đi kèm.",
};

export const dynamic = "force-dynamic";

export default function DeleteAccountPage() {
  const contact = contactEmail();

  return (
    <PublicPage title="Xóa tài khoản VinaFlash">
        <p>
          Gửi yêu cầu ở đây hoặc trong ứng dụng (<b>Cài đặt → Quyền riêng tư</b>). Sau <b>14 ngày</b>, email, tên, mật khẩu, thiết bị,
          thông báo, bạn bè và nội dung bạn tự viết bị xóa vĩnh viễn. Lịch sử giao dịch và làm bài được giữ ở dạng không còn gắn với bạn.
          Trong 14 ngày đó bạn vẫn hủy được.
        </p>

      <DeleteAccountForm apiUrl={publicApiUrl()} siteKey={turnstileSiteKey()} />

      <p className="text-sm text-[var(--text-secondary)]">
        Quên mật khẩu? Đặt lại bằng nút “Quên mật khẩu?” ở màn đăng nhập của ứng dụng rồi quay lại đây.
        {contact && (
          <>
            {" "}
            Không đăng nhập được, gửi yêu cầu từ email đã đăng ký tới{" "}
            <a className="font-bold underline" href={`mailto:${contact}?subject=Xoa%20tai%20khoan%20VinaFlash`}>{contact}</a>.
          </>
        )}
      </p>
      <p className="text-sm">
        <Link className="underline" href="/privacy">Chính sách quyền riêng tư</Link>
      </p>
    </PublicPage>
  );
}
