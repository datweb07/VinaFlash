"use client";

import { Moon, Sun } from "lucide-react";
import { useTranslations } from "next-intl";
import { useTheme } from "next-themes";
import { cn } from "@/lib/utils";

/** Cả hai biểu tượng đều được vẽ, CSS chọn cái hiện ra: máy chủ và trình duyệt vẽ giống nhau nên không bị giật. */
export function ThemeButton({ className }: { className?: string }) {
  const t = useTranslations("common");
  const { resolvedTheme, setTheme } = useTheme();
  return (
    <button type="button" aria-label={t("theme")} title={t("theme")} onClick={() => setTheme(resolvedTheme === "dark" ? "light" : "dark")}
      className={cn("grid h-9 w-9 shrink-0 place-items-center rounded-xl text-[var(--web-soft)] hover:bg-[var(--bg-surface-hover)] hover:text-[var(--text-primary)]", className)}>
      <Sun className="hidden h-5 w-5 dark:block" aria-hidden />
      <Moon className="h-5 w-5 dark:hidden" aria-hidden />
    </button>
  );
}
