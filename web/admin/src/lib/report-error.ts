/** Gửi lỗi chưa bắt của trang web về Sentry. Chỉ loại lỗi, câu lỗi đã lọc và đường dẫn trang; không cookie, không nội dung form. */
export function cleanMessage(text: string) {
  return text
    .replace(/(["'“‘]).*?["'”’]/gs, "'…'")
    .replace(/[^\s@]+@[^\s@]+/g, "[email]")
    .replace(/[A-Za-z0-9_\-.+/=]{24,}/g, "[ẩn]")
    .replace(/\d{6,}/g, "[số]")
    .slice(0, 300);
}

export async function reportError(error: unknown, where: string) {
  const dsn = process.env.NEXT_PUBLIC_SENTRY_DSN?.trim();
  const match = dsn?.match(/^https:\/\/([^:@]+)@([^/]+)\/(.+)$/);
  if (!dsn || !match) return;
  const [, key, host, project] = match;
  const err = error instanceof Error ? error : new Error(String(error));
  const id = crypto.randomUUID().replace(/-/g, "");
  const event = {
    event_id: id,
    timestamp: new Date().toISOString(),
    platform: "javascript",
    level: "error",
    release: "vinaflash-web",
    environment: process.env.NODE_ENV,
    tags: { where: where.replace(/[0-9a-f-]{20,}/gi, ":id") },
    exception: { values: [{ type: err.name, value: cleanMessage(err.message) }] },
  };
  const auth = `sentry_version=7&sentry_client=vinaflash-web%2F1.0&sentry_key=${key}`;
  await fetch(`https://${host}/api/${project}/envelope/?${auth}`, {
    method: "POST",
    // Không đặt Content-Type JSON để trình duyệt khỏi phải hỏi trước (CORS preflight)
    body: `${JSON.stringify({ event_id: id, dsn })}\n{"type":"event"}\n${JSON.stringify(event)}\n`,
    referrerPolicy: "no-referrer",
    keepalive: true,
  }).catch(() => undefined);
}
