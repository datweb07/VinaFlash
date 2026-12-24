import type { Metadata } from "next";
import Link from "next/link";
import { DeleteAccountForm } from "./delete-form";

export const metadata: Metadata = {
  title: "Xóa tài khoản - VinaFlash",
  description: "Yêu cầu xóa tài khoản VinaFlash và dữ liệu đi kèm.",
};

export const dynamic = "force-dynamic";

export default function DeleteAccountPage() {
  const apiUrl = (process.env.VINAFLASH_API_URL ?? "http://localhost:8080").replace(/\/+$/, "");
  const contact = process.env.CONTACT_EMAIL?.trim();

  return (
    <main className="mx-auto max-w-xl space-y-6 px-5 py-10 text-[15px] leading-relaxed">
      <header className="space-y-2">
        <h1 className="text-2xl font-extrabold">Xóa tài khoản VinaFlash</h1>
        <p>
          Gửi yêu cầu ở đây hoặc trong ứng dụng (<b>Cài đặt → Quyền riêng tư</b>). Sau <b>14 ngày</b>, email, tên, mật khẩu, thiết bị,
          thông báo, bạn bè và nội dung bạn tự viết bị xóa vĩnh viễn. Lịch sử giao dịch và làm bài được giữ ở dạng không còn gắn với bạn.
          Trong 14 ngày đó bạn vẫn hủy được.
        </p>
      </header>

      <DeleteAccountForm apiUrl={apiUrl} />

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
    </main>
  );
}
