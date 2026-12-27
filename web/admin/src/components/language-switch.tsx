"use client";

import { Suspense } from "react";
import { useLocale } from "next-intl";
import { usePathname } from "next/navigation";
import { LANGUAGE_COOKIE, splitLocale, withLocale } from "@/lib/paths";
import { cn } from "@/lib/utils";

/**
 * Đổi ngôn ngữ mà vẫn ở đúng trang, giữ bộ lọc trên địa chỉ. Ghi nhớ lựa chọn cho lần sau mở trang quản trị.
 * Tải lại cả trang vì thẻ html đổi thuộc tính lang.
 */
export function LanguageSwitch({ className }: { className?: string }) {
  const locale = useLocale();
  const { path } = splitLocale(usePathname());
  return (
    <Suspense>
      <span className={cn("inline-flex rounded-xl border-2 border-[var(--border-subtle)] p-0.5 text-[13px] font-bold", className)}>
        {([["vi", "Tiếng Việt"], ["en", "English"]] as const).map(([to, name]) => (
          <a
            key={to} href={withLocale(to, path)} hrefLang={to} lang={to} aria-current={to === locale ? "true" : undefined}
            onClick={(e) => {
              document.cookie = `${LANGUAGE_COOKIE}=${to}; path=/; max-age=31536000; samesite=lax`;
              e.currentTarget.href = withLocale(to, path) + window.location.search + window.location.hash;
            }}
            className={cn("whitespace-nowrap rounded-lg px-2 py-1", to === locale ? "bg-[var(--accent-soft)] text-[var(--accent-secondary-text)]" : "text-[var(--web-soft)] hover:text-[var(--text-primary)]")}
          >
            {name}
          </a>
        ))}
      </span>
    </Suspense>
  );
}
