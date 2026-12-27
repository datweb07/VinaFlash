"use client";

import * as React from "react";
import { Eye, EyeOff } from "lucide-react";
import { useTranslations } from "next-intl";
import { LanguageSwitch } from "@/components/language-switch";
import { ThemeButton } from "@/components/theme-button";
import { Turnstile } from "@/components/turnstile";
import { Button, ErrorNote, Field, Input } from "@/components/ui/primitives";
import { Link } from "@/i18n/navigation";
import { ApiError, toApiError, useErrorText } from "@/lib/api-client";

export function LoginForm({ siteKey, next }: { siteKey: string | null; next: string }) {
  const t = useTranslations("login");
  const common = useTranslations("common");
  const errorText = useErrorText();
  const [email, setEmail] = React.useState("");
  const [password, setPassword] = React.useState("");
  const [shown, setShown] = React.useState(false);
  const [checked, setChecked] = React.useState(false);
  const [busy, setBusy] = React.useState(false);
  const [slow, setSlow] = React.useState(false);
  const [error, setError] = React.useState("");
  const [humanToken, setHumanToken] = React.useState("");
  const [round, setRound] = React.useState(0);

  const badEmail = !/^\S+@\S+\.\S+$/.test(email.trim()), badPassword = password.length < 8;

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setChecked(true);
    setError("");
    if (badEmail || badPassword || busy) return;
    setBusy(true);
    const timer = setTimeout(() => setSlow(true), 4000);
    try {
      const res = await fetch("/api/auth/login", {
        method: "POST", headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ email: email.trim(), password, humanToken }),
      }).catch(() => { throw new ApiError("network", 0); });
      if (!res.ok) throw toApiError(res.status, await res.json().catch(() => null) ?? {});
      // Tải lại cả trang để bộ nhớ tạm của phiên trước không còn
      window.location.assign(next);
    } catch (e) {
      setError(errorText(e));
      setRound((r) => r + 1);
      setBusy(false);
    } finally {
      clearTimeout(timer);
      setSlow(false);
    }
  }

  return (
    <main className="flex min-h-dvh flex-col items-center justify-center gap-6 p-4">
      <div className="w-full max-w-sm space-y-5">
        <div className="text-center">
          <img src="/logo.png" alt="" width={64} height={64} className="mx-auto h-16 w-16 object-contain" />
          <h1 className="mt-3 text-2xl font-extrabold">{t("title")}</h1>
          <p className="mt-1 text-sm text-[var(--web-soft)]">{t("subtitle")}</p>
        </div>
        <form onSubmit={submit} noValidate className="space-y-4 rounded-2xl border-2 border-[var(--border-subtle)] p-5">
          {error && <ErrorNote>{error}</ErrorNote>}
          <Field label={t("email")} error={checked && badEmail && t("emailInvalid")}>
            <Input type="email" autoComplete="username" value={email} onChange={(e) => setEmail(e.target.value)} />
          </Field>
          <div className="relative">
            <Field label={t("password")} error={checked && badPassword && t("passwordShort")}>
              <Input type={shown ? "text" : "password"} autoComplete="current-password" className="pr-11" value={password} onChange={(e) => setPassword(e.target.value)} />
            </Field>
            <button type="button" aria-label={t(shown ? "hidePassword" : "showPassword")} onClick={() => setShown(!shown)}
              className="absolute right-1 top-[26px] grid h-8 w-9 place-items-center rounded-lg text-[var(--web-soft)] hover:text-[var(--text-primary)]">
              {shown ? <EyeOff className="h-4 w-4" aria-hidden /> : <Eye className="h-4 w-4" aria-hidden />}
            </button>
          </div>
          {siteKey && <Turnstile siteKey={siteKey} round={round} onToken={setHumanToken} />}
          <Button type="submit" className="w-full" disabled={busy || (siteKey !== null && !humanToken)}>{busy ? t("submitting") : t("submit")}</Button>
          <p role="status" className="text-center text-[13px] text-[var(--web-soft)] empty:hidden">{slow && common("starting")}</p>
        </form>
        <div className="flex items-center justify-between gap-2">
          <Link href="/" className="text-sm font-bold underline">{t("home")}</Link>
          <span className="flex items-center gap-1"><LanguageSwitch /><ThemeButton /></span>
        </div>
      </div>
    </main>
  );
}
