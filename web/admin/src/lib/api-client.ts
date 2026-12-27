import { useLocale, useTranslations } from "next-intl";
import { useCallback } from "react";

export class ApiError extends Error {
  constructor(
    /** Mã lỗi của máy chủ, ví dụ REASON_REQUIRED. Dùng để tìm lời dịch, không hiện cho người đọc. */
    public code: string,
    public status: number,
    /** Câu tiếng Việt máy chủ gửi kèm, đã bỏ câu kỹ thuật. */
    public detail?: string,
    /** true khi máy chủ không có địa chỉ này: web đã lên bản mới còn máy chủ chưa cập nhật. */
    public missingRoute = false
  ) {
    super(detail ?? code);
    this.name = "ApiError";
  }
}

export const isMissingRoute = (error: unknown) => error instanceof ApiError && error.missingRoute;
/** Máy chủ đang ngủ hoặc đang thay bản: đáng thử lại nhiều lần hơn lỗi thường. */
export const isStarting = (error: unknown) => error instanceof ApiError && [502, 503, 504].includes(error.status) && (error.code === "" || error.code === "SERVER_UNREACHABLE");

/** Chỉ giữ câu tiếng Việt viết cho người đọc; câu kỹ thuật thì bỏ. */
export function readable(message?: string) {
  if (!message || message.length > 240 || !/[^\x00-\x7F]/.test(message)) return undefined;
  return /https?:|\b(HTTP|JSON|SQL|token|exception|null|payload|slug|key)\b|__/i.test(message) ? undefined : message;
}

export function toApiError(status: number, payload: unknown): ApiError {
  const body = typeof payload === "object" && payload !== null ? (payload as { title?: string; detail?: string; errors?: unknown }) : null;
  const code = body?.errors ? "VALIDATION" : /^[A-Z][A-Z0-9_]+$/.test(body?.title ?? "") ? body!.title! : status === 403 ? "FORBIDDEN" : status === 429 ? "TOO_MANY_REQUESTS" : "";
  return new ApiError(code, status, readable(body?.detail), status === 404 && !body);
}

function expired() {
  const english = window.location.pathname.startsWith("/en/");
  window.location.href = `${english ? "/en" : ""}/login?next=${encodeURIComponent(window.location.pathname + window.location.search)}`;
}

export async function apiFetch<T>(path: string, options?: RequestInit): Promise<T> {
  const url = `/api/proxy/${path.replace(/^\/+/, "")}`;
  const headers = new Headers(options?.headers);
  if (typeof options?.body === "string" && !headers.has("Content-Type")) headers.set("Content-Type", "application/json");

  let res: Response;
  try {
    res = await fetch(url, { ...options, headers, cache: "no-store" });
  } catch {
    throw new ApiError("network", 0);
  }

  if (res.status === 401) {
    expired();
    throw new ApiError("INVALID_CREDENTIALS", 401);
  }
  if (res.status === 204) return undefined as T;

  const isJson = (res.headers.get("content-type") ?? "").includes("json");
  const payload = isJson ? await res.json().catch(() => null) : await res.text().catch(() => "");
  if (!res.ok) throw toApiError(res.status, payload);
  return payload as T;
}

export const sendJson = <T>(path: string, method: "POST" | "PUT" | "PATCH" | "DELETE", body?: unknown) =>
  apiFetch<T>(path, { method, ...(body === undefined ? {} : { body: JSON.stringify(body) }) });

/** Đổi lỗi thành câu người đọc hiểu: lời dịch theo mã, rồi câu tiếng Việt của máy chủ, cuối cùng là câu chung. */
export function useErrorText() {
  const t = useTranslations("errors");
  const common = useTranslations("common");
  const locale = useLocale();
  return useCallback(
    (error: unknown) => {
      if (!(error instanceof ApiError)) return t("generic");
      if (error.missingRoute) return common("updatingHint");
      if (error.code && t.has(error.code as "generic")) return t(error.code as "generic");
      return (locale === "vi" ? error.detail : undefined) ?? t("generic");
    },
    [t, common, locale]
  );
}
