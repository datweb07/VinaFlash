"use client";

import { useRef, useState } from "react";
import { useTranslations } from "next-intl";
import { Check, X } from "lucide-react";
import { Link } from "@/i18n/navigation";
import { cn } from "@/lib/utils";
import { thick } from "./button";

const BEFORE = "She", AFTER = "coffee every morning.", RIGHT = "drinks";
const WORDS = ["drink", RIGHT, "drinking"];

/** Một câu học thử, chấm ngay trên trình duyệt, không gọi máy chủ. */
export function Trial() {
  const t = useTranslations("site.home.try");
  const [picked, setPicked] = useState<string | null>(null);
  const first = useRef<HTMLButtonElement>(null);
  const right = picked === RIGHT;

  return (
    <div className="overflow-hidden rounded-3xl border-2 border-[var(--border-subtle)] bg-[var(--bg-surface)]">
      <div className="px-5 py-8 sm:px-10">
        <p className="text-xl font-extrabold">{t("task")}</p>
        <p className="mt-1 text-[var(--web-soft)]">{t("meaning")}</p>
        <p lang="en" className="mt-8 text-2xl font-bold leading-loose sm:text-3xl">
          {BEFORE}{" "}
          <span className={cn("inline-block min-w-[4.5em] border-b-4 text-center leading-snug", !picked ? "border-[var(--border-subtle)]" : right ? "border-[var(--accent-primary)]" : "border-[var(--semantic-error)]")}>
            {picked ?? <span className="sr-only">{t("blank")}</span>}{!picked && <span aria-hidden>&nbsp;</span>}
          </span>{" "}
          {AFTER}
        </p>
        <div role="group" aria-label={t("task")} className="mt-8 flex flex-wrap gap-3">
          {WORDS.map((word, i) => (
            <button key={word} ref={i === 0 ? first : undefined} type="button" lang="en" disabled={picked !== null} onClick={() => setPicked(word)}
              className={cn("rounded-2xl border-2 px-5 py-3 text-lg font-bold transition-[transform,box-shadow]",
                picked === null && "border-[var(--border-subtle)] shadow-[0_4px_0_var(--border-subtle)] hover:bg-[var(--bg-surface-hover)] active:translate-y-1 active:shadow-none",
                picked !== null && word !== picked && "border-[var(--border-subtle)] text-[var(--web-soft)]",
                picked === word && (right ? "border-[var(--accent-primary)] bg-[var(--semantic-success-soft)] text-[var(--web-link)]" : "border-[var(--semantic-error)] bg-[var(--semantic-error-soft)] text-[var(--web-danger-text)]"))}>
              {word}
            </button>
          ))}
        </div>
      </div>
      <div role="status">
        {picked && (
          <div className={cn("flex flex-wrap items-center gap-x-6 gap-y-4 px-5 py-5 sm:px-10", right ? "bg-[var(--semantic-success-soft)]" : "bg-[var(--semantic-error-soft)]")}>
            <div className="min-w-60 flex-1">
              <p className={cn("flex items-center gap-2 text-lg font-extrabold", right ? "text-[var(--web-link)]" : "text-[var(--web-danger-text)]")}>
                {right ? <Check className="h-6 w-6" strokeWidth={3} aria-hidden /> : <X className="h-6 w-6" strokeWidth={3} aria-hidden />}
                {t(right ? "right" : "wrong")}
              </p>
              <p className="mt-1">{t("why")}</p>
            </div>
            {right
              ? <Link href="/download" className={thick()}>{t("next")}</Link>
              : <button type="button" className={thick("plain")} onClick={() => { setPicked(null); requestAnimationFrame(() => first.current?.focus()); }}>{t("again")}</button>}
          </div>
        )}
      </div>
    </div>
  );
}
