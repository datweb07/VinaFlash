import { useLocale, useTranslations } from "next-intl";
import { useCallback } from "react";
import { ApiError, toApiError } from "./api-client";

/**
 * Gọi thẳng API từ trình duyệt, không qua máy chủ web: mật khẩu chỉ đi tới API,
 * và giới hạn số lần thử tính theo địa chỉ thật của người dùng.
 */
export async function postPublic<T>(url: string, body: unknown, headers: Record<string, string> = {}): Promise<T> {
  let res: Response;
  try {
    res = await fetch(url, { method: "POST", headers: { "Content-Type": "application/json", ...headers }, body: JSON.stringify(body) });
  } catch {
    throw new ApiError("network", 0);
  }
  if (!res.ok) throw toApiError(res.status, await res.json().catch(() => null));
  return (res.status === 204 ? undefined : await res.json().catch(() => undefined)) as T;
}

/** Lời dịch theo mã lỗi, rồi câu tiếng Việt của máy chủ nếu đang xem tiếng Việt, cuối cùng là câu chung. */
export function usePublicError() {
  const t = useTranslations("errors");
  const locale = useLocale();
  return useCallback((error: unknown) => {
    if (error instanceof ApiError && error.code && t.has(error.code as "generic")) return t(error.code as "generic");
    return (locale === "vi" && error instanceof ApiError ? error.detail : undefined) ?? t("generic");
  }, [t, locale]);
}
