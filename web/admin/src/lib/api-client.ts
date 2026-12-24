export class ApiError extends Error {
  constructor(
    message: string,
    public status: number,
    public details?: unknown
  ) {
    super(message);
    this.name = "ApiError";
  }
}

/** Chỉ giữ câu tiếng Việt viết cho người đọc; lỗi kỹ thuật thay bằng câu chung. */
function readable(message?: string) {
  if (!message || message.length > 240 || !/[^\x00-\x7F]/.test(message)) return undefined;
  return /https?:|\b(HTTP|JSON|SQL|token|exception|null|payload)\b/i.test(message) ? undefined : message;
}

export async function apiFetch<T>(
  path: string,
  options?: RequestInit
): Promise<T> {
  const normalized = path.replace(/^\/+/, "");
  const url = `/api/proxy/${normalized}`;

  const headers = new Headers(options?.headers);
  if (
    options?.body &&
    !(options.body instanceof FormData) &&
    !(options.body instanceof Blob) &&
    !(options.body instanceof ArrayBuffer) &&
    !headers.has("Content-Type")
  ) {
    headers.set("Content-Type", "application/json");
  }

  let res: Response;
  try {
    res = await fetch(url, { ...options, headers, cache: "no-store" });
  } catch (error) {
    console.error(error);
    throw new ApiError("Không có kết nối mạng. Kiểm tra rồi thử lại.", 0);
  }

  if (res.status === 401 && typeof window !== "undefined") {
    window.location.href = "/login";
    throw new ApiError("Phiên đăng nhập đã hết hạn.", 401);
  }

  if (res.status === 204) {
    return undefined as T;
  }

  const contentType = res.headers.get("content-type") ?? "";
  const isJson = contentType.includes("json");
  const payload = isJson ? await res.json().catch(() => null) : await res.text().catch(() => "");

  if (!res.ok) {
    const body = typeof payload === "object" && payload !== null ? (payload as { detail?: string; message?: string }) : null;
    console.error(res.status, url, payload);
    const detail = readable(body?.detail ?? body?.message) ?? "Có chút trục trặc. Bạn thử lại sau ít phút.";

    throw new ApiError(detail, res.status, payload);
  }

  return payload as T;
}
