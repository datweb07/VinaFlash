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

  const res = await fetch(url, {
    ...options,
    headers,
    cache: "no-store",
  });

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
    const detail =
      typeof payload === "object" && payload !== null
        ? (payload as { detail?: string; message?: string; title?: string }).detail ??
          (payload as { message?: string }).message ??
          (payload as { title?: string }).title ??
          `Yêu cầu thất bại (${res.status})`
        : `Yêu cầu thất bại (${res.status})`;

    throw new ApiError(detail, res.status, payload);
  }

  return payload as T;
}
