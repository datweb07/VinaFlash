"use client";

import { useFormatter, useTranslations } from "next-intl";
import { useMemo } from "react";

/** Định dạng số, tiền, ngày giờ theo ngôn ngữ của trang và giờ Việt Nam. */
export function useFmt() {
  const f = useFormatter();
  const t = useTranslations("common");
  return useMemo(() => {
    const at = (iso: string | null | undefined, style: "date" | "dateTime" | "shortDay" | "time") => (iso ? f.dateTime(new Date(iso), style) : t("never"));
    return {
      date: (iso?: string | null) => at(iso, "date"),
      dateTime: (iso?: string | null) => at(iso, "dateTime"),
      day: (iso?: string | null) => at(iso, "shortDay"),
      num: (n: number) => f.number(n),
      vnd: (n: number) => f.number(n, "vnd"),
      usd: (n: number) => f.number(n, "usd"),
      /** Nhận 0 đến 100. */
      percent: (n: number) => f.number(n / 100, "percent"),
      bytes: (n: number) => (n < 1024 * 1024 ? `${f.number(Math.max(1, Math.round(n / 1024)))} KB` : `${f.number(n / 1024 / 1024, { maximumFractionDigits: 1 })} MB`),
    };
  }, [f, t]);
}
