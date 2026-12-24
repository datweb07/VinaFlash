import type { Metadata } from "next";
import Link from "next/link";

export const metadata: Metadata = {
  title: "Góp ý - VinaFlash",
  description: "Gửi góp ý hoặc báo lỗi cho VinaFlash.",
};

export const dynamic = "force-dynamic";

export default function FeedbackPage() {
  const contact = process.env.CONTACT_EMAIL?.trim();

  return (
    <main className="mx-auto max-w-xl space-y-6 px-5 py-10 text-[15px] leading-relaxed">
      <header className="space-y-2">
        <h1 className="text-2xl font-extrabold">Góp ý cho VinaFlash</h1>
        <p>Bạn gặp lỗi, thấy câu nào dịch sai hay muốn thêm tính năng? Hãy kể cho chúng tôi.</p>
      </header>

      {contact ? (
        <p>
          Gửi email tới{" "}
          <a className="font-bold underline" href={`mailto:${contact}?subject=Gop%20y%20VinaFlash`}>{contact}</a>. Ghi tên bài học và
          điều bạn thấy trên màn hình để chúng tôi sửa nhanh hơn. Đừng gửi mật khẩu.
        </p>
      ) : (
        <p>Kênh góp ý đang được chuẩn bị. Bạn quay lại sau nhé.</p>
      )}

      <p className="text-sm">
        <Link className="underline" href="/privacy">Chính sách quyền riêng tư</Link>
      </p>
    </main>
  );
}
