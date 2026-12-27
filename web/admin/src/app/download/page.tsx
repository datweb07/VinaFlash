import type { Metadata } from "next";
import { headers } from "next/headers";
import QRCode from "qrcode";
import { DownloadFiles } from "@/components/download-files";
import { PublicPage, Section } from "@/components/public-page";
import { GITHUB_REPO } from "@/lib/public-config";
import { getReleases, platformOf } from "@/lib/releases";

export const metadata: Metadata = { title: "Tải VinaFlash", description: "Tải VinaFlash cho điện thoại và máy tính, kèm mã kiểm tra tệp và hướng dẫn cài." };
export const dynamic = "force-dynamic";

const MAC_STEPS = [
  ["mac-1", "Kéo VinaFlash vào thư mục Applications"],
  ["mac-2", "Máy chặn lần mở đầu: bấm Done"],
  ["mac-3", "Trong System Settings, mục Privacy & Security, bấm Open Anyway"],
  ["mac-4", "Bấm Open Anyway lần nữa rồi nhập mật khẩu máy"],
] as const;

export default async function DownloadPage() {
  const request = await headers();
  const agent = request.get("user-agent") ?? "";
  const platform = platformOf(agent);
  const host = request.get("x-forwarded-host") ?? request.get("host") ?? "";
  const releases = await getReleases();
  const latest = releases?.[0];
  const files = latest?.files ?? [];
  const has = (kind: string) => files.some((f) => f.kind === kind);
  const qr = platform === "android" || platform === "ios" || !host ? null : await QRCode.toString(`https://${host}/download`, { type: "svg", margin: 2 });

  return (
    <PublicPage title="Tải VinaFlash">
      {latest ? (
        <>
          <p>Bản mới nhất: <b>{latest.version}</b>, ngày {new Date(latest.date).toLocaleDateString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" })}.</p>
          <DownloadFiles files={files} platform={platform} />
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
      {has("macos") && (
        <Section title="Cách cài trên máy Mac">
          <p>Cần macOS 12 trở lên. Chạy được trên cả máy chip Apple và máy chip Intel.</p>
          <ol className="list-decimal space-y-1 pl-5">
            <li>Mở tệp vừa tải, kéo biểu tượng VinaFlash vào thư mục <b>Applications</b>.</li>
            <li>Mở VinaFlash trong Applications. Lần đầu máy sẽ chặn vì ứng dụng chưa được Apple xác nhận (việc này cần tài khoản trả phí hằng năm). Bấm <b>Done</b>, đừng bấm <b>Move to Trash</b>.</li>
            <li>Vào <b>System Settings → Privacy &amp; Security</b>, kéo xuống mục <b>Security</b>, bấm <b>Open Anyway</b> ở dòng có tên VinaFlash.</li>
            <li>Bấm <b>Open Anyway</b> lần nữa rồi nhập mật khẩu máy hoặc Touch ID. Các lần sau mở bình thường.</li>
          </ol>
          <div className="grid gap-3 sm:grid-cols-2">
            {MAC_STEPS.map(([file, text]) => <img key={file} src={`/install/${file}.svg`} alt={text} className="w-full rounded-2xl" loading="lazy" />)}
          </div>
          <p className="text-sm text-[var(--text-secondary)]">Hình vẽ minh họa, giao diện thật có thể khác một chút tùy phiên bản macOS.</p>
          <p>Trên macOS 14 trở về trước, bạn cũng có thể giữ phím Control, bấm vào ứng dụng rồi chọn <b>Open</b>. Không cần và không nên tắt lớp bảo vệ của máy.</p>
        </Section>
      )}
      {has("ios") && (
        <Section title="Cách cài trên iPhone và iPad">
          <p><b>Bản thử nghiệm, dành cho người biết tự cài.</b> VinaFlash chưa có trên App Store, nên bạn phải tự ký tệp bằng Apple ID của mình qua AltStore, SideStore hoặc Sideloadly.</p>
          <ul className="list-disc space-y-1 pl-5">
            <li>Cần iOS hoặc iPadOS 15 trở lên, và một máy tính để cài lần đầu.</li>
            <li>Với Apple ID miễn phí, ứng dụng hết hạn sau 7 ngày. Bạn phải làm mới trước khi hết hạn, nếu không ứng dụng sẽ không mở được. Dữ liệu vẫn còn khi làm mới đúng hạn.</li>
            <li>Mỗi máy chỉ giữ được tối đa 3 ứng dụng tự cài cùng lúc.</li>
            <li>Bản này chưa nhận thông báo từ máy chủ. Nhắc học hằng ngày vẫn có vì máy tự nhắc.</li>
            <li>Các công cụ trên không phải của chúng tôi. Nếu ngại đưa Apple ID chính, bạn nên dùng một Apple ID phụ.</li>
          </ul>
        </Section>
      )}
      {has("linux") && (
        <Section title="Cách cài trên Linux">
          <p>Bấm chuột phải vào tệp vừa tải, mở <b>Properties</b>, cho phép chạy như chương trình, rồi bấm đúp để mở.</p>
        </Section>
      )}
      <Section title="Kiểm tra tệp đã tải">
        <p>Trên Windows, mở PowerShell trong thư mục tải về và chạy lệnh dưới. Dãy hiện ra phải trùng với dãy SHA-256 ở trên. Nếu khác, đừng cài.</p>
        <pre className="overflow-x-auto rounded-xl bg-[var(--bg-surface-hover)] p-3 text-sm">Get-FileHash .\{files.find((f) => f.kind === "windows")?.name ?? "ten-tep.exe"}</pre>
        {has("macos") && (
          <>
            <p>Trên máy Mac, mở Terminal và chạy:</p>
            <pre className="overflow-x-auto rounded-xl bg-[var(--bg-surface-hover)] p-3 text-sm">shasum -a 256 ~/Downloads/{files.find((f) => f.kind === "macos")?.name}</pre>
          </>
        )}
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
