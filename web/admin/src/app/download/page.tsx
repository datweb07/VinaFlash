import type { Metadata } from "next";
import { headers } from "next/headers";
import QRCode from "qrcode";
import { PublicPage, Section } from "@/components/public-page";
import { GITHUB_REPO } from "@/lib/public-config";
import { getReleases, type ReleaseFile } from "@/lib/releases";
import { formatBytes } from "@/lib/utils";

export const metadata: Metadata = { title: "Tải VinaFlash", description: "Tải VinaFlash cho Android và Windows, kèm mã kiểm tra tệp và hướng dẫn cài." };
export const dynamic = "force-dynamic";

const LABEL: Record<ReleaseFile["kind"], string> = {
  android: "Tải cho Android",
  windows: "Tải cho Windows",
  "android-universal": "Android máy cũ (mọi loại chip)",
};

function FileCard({ file, primary }: { file: ReleaseFile; primary: boolean }) {
  return (
    <div className="space-y-2 rounded-2xl border-2 border-[var(--border-subtle)] p-4">
      <a
        href={file.url}
        className={`inline-block rounded-2xl px-5 py-3 font-extrabold ${primary ? "bg-[var(--accent-primary-shadow)] text-[var(--accent-on-primary)]" : "border-2 border-[var(--border-subtle)]"}`}
      >
        {LABEL[file.kind]}
      </a>
      <p className="text-sm text-[var(--text-secondary)]">{file.name}, {formatBytes(file.size)}</p>
      {file.sha256 && <p className="break-all font-mono text-xs text-[var(--text-secondary)]">SHA-256: {file.sha256}</p>}
    </div>
  );
}

export default async function DownloadPage() {
  const request = await headers();
  const agent = request.get("user-agent") ?? "";
  const onAndroid = /Android/i.test(agent);
  const onWindows = /Windows/i.test(agent);
  const host = request.get("x-forwarded-host") ?? request.get("host") ?? "";
  const releases = await getReleases();
  const latest = releases?.[0];
  const order: ReleaseFile["kind"][] = onWindows ? ["windows", "android", "android-universal"] : ["android", "windows", "android-universal"];
  const files = latest ? order.flatMap((kind) => latest.files.filter((f) => f.kind === kind)) : [];
  const qr = onAndroid || !host ? null : await QRCode.toString(`https://${host}/download`, { type: "svg", margin: 2 });

  return (
    <PublicPage title="Tải VinaFlash">
      {latest ? (
        <>
          <p>Bản mới nhất: <b>{latest.version}</b>, ngày {new Date(latest.date).toLocaleDateString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" })}.</p>
          <div className="grid gap-3 sm:grid-cols-2">
            {files.map((f, i) => <FileCard key={f.name} file={f} primary={i === 0} />)}
          </div>
        </>
      ) : (
        <p>
          {releases ? "Chưa có bản phát hành nào." : "Chưa lấy được danh sách bản phát hành."} Bạn xem trực tiếp tại{" "}
          <a className="font-bold underline" href={`https://github.com/${GITHUB_REPO}/releases`}>trang phát hành trên GitHub</a>.
        </p>
      )}

      {qr && (
        <Section title="Cài trên điện thoại">
          <p>Đang xem bằng máy tính? Quét mã này bằng điện thoại Android để mở trang tải.</p>
          <div className="h-44 w-44 overflow-hidden rounded-2xl bg-white" role="img" aria-label="Mã QR mở trang tải" dangerouslySetInnerHTML={{ __html: qr }} />
        </Section>
      )}

      <Section title="Cách cài trên Android">
        <ol className="list-decimal space-y-1 pl-5">
          <li>Bấm nút tải, chờ tải xong rồi mở tệp.</li>
          <li>Máy hỏi quyền cài ứng dụng từ trình duyệt: chọn <b>Cài đặt</b>, bật cho đúng trình duyệt bạn đang dùng, rồi quay lại.</li>
          <li>Bấm <b>Cài đặt</b>. Nếu Play Protect muốn quét tệp thì cứ để máy quét.</li>
          <li>Cập nhật bản mới: cài đè lên bản cũ, bài học và tài khoản vẫn còn. Không cần gỡ.</li>
        </ol>
      </Section>
      <Section title="Cách cài trên Windows">
        <p>
          Mở tệp vừa tải và làm theo hướng dẫn. Windows có thể hiện bảng xanh <b>Windows protected your PC</b> vì tệp chưa có chứng thư số trả phí,
          không phải vì phát hiện mã độc. Nếu bạn tải đúng từ trang này, bấm <b>More info</b> rồi <b>Run anyway</b>.
        </p>
      </Section>
      <Section title="Kiểm tra tệp đã tải">
        <p>Trên Windows, mở PowerShell trong thư mục tải về và chạy lệnh dưới. Dãy hiện ra phải trùng với dãy SHA-256 ở trên. Nếu khác, đừng cài.</p>
        <pre className="overflow-x-auto rounded-xl bg-[var(--bg-surface-hover)] p-3 text-sm">Get-FileHash .\{files.find((f) => f.kind === "windows")?.name ?? "ten-tep.exe"}</pre>
      </Section>

      {releases && releases.length > 0 && (
        <Section title="Lịch sử phiên bản">
          <ul className="space-y-3">
            {releases.map((r) => (
              <li key={r.version}>
                <a className="font-bold underline" href={r.url}>{r.version}</a>{" "}
                <span className="text-sm text-[var(--text-secondary)]">{new Date(r.date).toLocaleDateString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" })}</span>
              </li>
            ))}
          </ul>
        </Section>
      )}
    </PublicPage>
  );
}
