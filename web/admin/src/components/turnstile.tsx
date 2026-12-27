"use client";

import * as React from "react";
import Script from "next/script";
import { useLocale } from "next-intl";

interface TurnstileApi {
  render: (el: HTMLElement, options: Record<string, unknown>) => string;
  remove: (id: string) => void;
}

const api = () => (window as unknown as { turnstile?: TurnstileApi }).turnstile;

/** Ô kiểm tra người thật của Cloudflare. Mỗi mã dùng một lần: đổi `round` để lấy mã mới sau mỗi lần gửi. */
export function Turnstile({ siteKey, round, onToken }: { siteKey: string; round: number; onToken: (token: string) => void }) {
  const box = React.useRef<HTMLDivElement>(null);
  const [ready, setReady] = React.useState(false);
  const locale = useLocale();
  const report = React.useRef(onToken);
  report.current = onToken;

  React.useEffect(() => {
    const turnstile = api();
    if (!ready || !turnstile || !box.current) return;
    report.current("");
    const id = turnstile.render(box.current, {
      sitekey: siteKey,
      language: locale,
      callback: (token: string) => report.current(token),
      "expired-callback": () => report.current(""),
      "error-callback": () => report.current(""),
    });
    return () => turnstile.remove(id);
  }, [ready, siteKey, round, locale]);

  return (
    <>
      <Script src="https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit" onReady={() => setReady(true)} />
      <div ref={box} className="min-h-[65px]" />
    </>
  );
}
