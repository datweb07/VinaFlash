"use client";

import Image from "next/image";
import { useEffect } from "react";
import { useTranslations } from "next-intl";
import { thick } from "@/components/site/button";
import { reportError } from "@/lib/report-error";

export default function ErrorPage({ error, reset }: { error: Error; reset: () => void }) {
  const t = useTranslations("site.lost");
  useEffect(() => void reportError(error, `client ${window.location.pathname}`), [error]);
  return (
    <main className="mx-auto flex min-h-dvh max-w-xl flex-col items-center justify-center px-5 py-16 text-center">
      <Image src="/flashy/sleepy.svg" alt="" width={160} height={160} unoptimized />
      <h1 className="mt-6 text-3xl font-black leading-tight">{t("errorTitle")}</h1>
      <p className="mt-2 text-[var(--web-soft)]">{t("errorText")}</p>
      <div className="mt-7 flex flex-wrap justify-center gap-3">
        <button type="button" onClick={reset} className={thick()}>{t("errorRetry")}</button>
        {/* Tải lại hẳn, vì phần mã đang chạy vừa hỏng */}
        <a href="/" className={thick("plain")}>{t("home")}</a>
      </div>
    </main>
  );
}
