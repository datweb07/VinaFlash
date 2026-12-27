import { cn } from "@/lib/utils";

/** Nút dày kiểu app, bấm thì lún xuống. Chỉ dùng ở trang công khai. */
export const thick = (tone: "green" | "plain" = "green", className?: string) => cn(
  "inline-flex items-center justify-center gap-2 rounded-2xl px-6 py-3.5 text-center text-base font-extrabold transition-[transform,box-shadow] active:translate-y-1 active:shadow-none disabled:translate-y-0 disabled:cursor-not-allowed disabled:border-transparent disabled:bg-[var(--bg-surface-hover)] disabled:text-[var(--web-soft)] disabled:shadow-none",
  tone === "green"
    ? "bg-[var(--web-primary)] text-white shadow-[0_4px_0_var(--web-primary-shadow)] hover:bg-[var(--web-primary-hover)]"
    : "border-2 border-[var(--border-subtle)] bg-[var(--bg-surface)] text-[var(--text-primary)] shadow-[0_4px_0_var(--border-subtle)] hover:bg-[var(--bg-surface-hover)]",
  className);

export const textLink = "font-bold text-[var(--web-link)] underline underline-offset-4 hover:no-underline";
