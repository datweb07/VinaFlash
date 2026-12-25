import { reportError } from "@/lib/report-error";

let sent = 0; // Một trang hỏng có thể ném lỗi liên tục: gửi vài lỗi đầu là đủ
function report(error: unknown) {
  if (sent++ < 5) void reportError(error, `client ${window.location.pathname}`);
}
window.addEventListener("error", (e) => report(e.error ?? e.message));
window.addEventListener("unhandledrejection", (e) => report(e.reason));
