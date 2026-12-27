"use client";

import { useSearchParams } from "next/navigation";
import { useCallback } from "react";

/** Bộ lọc nằm trên địa chỉ để gửi link được. Đổi bộ lọc thì trở về trang 1, không thêm bước vào nút Quay lại. */
export function useUrlState<K extends string>(defaults: Record<K, string>) {
  const params = useSearchParams();
  const values = Object.fromEntries(Object.entries<string>(defaults).map(([k, v]) => [k, params.get(k) ?? v])) as Record<K, string>;
  const page = Math.max(1, Number(params.get("page")) || 1);

  const set = useCallback((patch: Partial<Record<K | "page", string | number>>) => {
    const next = new URLSearchParams(window.location.search);
    if (!("page" in patch)) next.delete("page");
    for (const [key, value] of Object.entries(patch) as [K | "page", string | number][]) {
      const fallback = key === "page" ? "1" : defaults[key as K];
      if (String(value) === fallback || value === "") next.delete(key);
      else next.set(key, String(value));
    }
    const query = next.toString();
    window.history.replaceState(null, "", window.location.pathname + (query ? `?${query}` : "") + window.location.hash);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  return { values, page, set, filtered: Object.entries<string>(defaults).some(([k, v]) => (params.get(k) ?? v) !== v) };
}
