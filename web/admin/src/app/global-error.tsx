"use client";

import { broken } from "@/content/broken";
import { splitLocale } from "@/lib/paths";

/** Hiện khi chính khung ngoài cùng bị lỗi, nên không dùng được bộ dịch hay CSS của trang. */
export default function GlobalError({ reset }: { reset: () => void }) {
  const { locale } = splitLocale(typeof window === "undefined" ? "/" : window.location.pathname);
  const t = broken[locale];
  return (
    <html lang={locale}>
      <body style={{ fontFamily: "system-ui, sans-serif", maxWidth: 480, margin: "20vh auto", padding: 20, textAlign: "center" }}>
        <h1>{t.title}</h1>
        <p>{t.text}</p>
        <button type="button" onClick={reset} style={{ font: "inherit", padding: "12px 24px" }}>{t.retry}</button>
      </body>
    </html>
  );
}
