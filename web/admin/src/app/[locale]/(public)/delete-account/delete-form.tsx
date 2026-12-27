"use client";

import * as React from "react";
import { useFormatter, useTranslations } from "next-intl";
import { thick } from "@/components/site/button";
import { Turnstile } from "@/components/turnstile";
import { ErrorNote, Field, Input } from "@/components/ui/primitives";
import { ApiError } from "@/lib/api-client";
import { postPublic, usePublicError } from "@/lib/public-api";

/** Phải khớp cụm từ máy chủ yêu cầu (PrivacyAndModerationPolicy.RequiredDeletionConfirmPhrase). */
const PHRASE = "XOA TAI KHOAN";

export function DeleteAccountForm({ apiUrl, siteKey }: { apiUrl: string; siteKey: string | null }) {
  const t = useTranslations("site.remove");
  const format = useFormatter();
  const errorText = usePublicError();
  const [email, setEmail] = React.useState("");
  const [password, setPassword] = React.useState("");
  const [phrase, setPhrase] = React.useState("");
  const [busy, setBusy] = React.useState(false);
  const [error, setError] = React.useState("");
  const [done, setDone] = React.useState("");
  const [human, setHuman] = React.useState("");
  const [round, setRound] = React.useState(0);

  const call = <T,>(path: string, body: unknown, token?: string) =>
    postPublic<T>(`${apiUrl}${path}`, body, { ...(siteKey ? { "X-Turnstile-Token": human } : {}), ...(token ? { Authorization: `Bearer ${token}` } : {}) });

  async function submit(cancel: boolean) {
    setError("");
    setDone("");
    setBusy(true);
    try {
      const auth = await call<{ accessToken: string; refreshToken: string }>("/api/auth/login", { email: email.trim(), password });
      const status = cancel
        ? await call<null>("/api/privacy/delete-cancel", {}, auth.accessToken)
        : await call<{ scheduledAnonymizationAtUtc: string }>("/api/privacy/delete-request", { confirmPhrase: phrase, reason: null }, auth.accessToken);
      await call("/api/auth/logout", { refreshToken: auth.refreshToken }, auth.accessToken).catch(() => null);
      setPassword("");
      setPhrase("");
      setDone(cancel ? t("doneCancelled") : t("doneSent", { date: format.dateTime(new Date(status!.scheduledAnonymizationAtUtc), "date") }));
    } catch (e) {
      setError(e instanceof ApiError && e.code === "network" ? t("offline") : errorText(e));
    } finally {
      setRound((r) => r + 1);
      setBusy(false);
    }
  }

  const ready = email.trim().length > 0 && password.length > 0 && (!siteKey || human.length > 0);
  return (
    <form className="space-y-4 rounded-3xl border-2 border-[var(--border-subtle)] p-5 sm:p-6" onSubmit={(e) => e.preventDefault()}>
      <Field label={t("email")}><Input type="email" autoComplete="username" value={email} onChange={(e) => setEmail(e.target.value)} /></Field>
      <Field label={t("password")}><Input type="password" autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} /></Field>
      <Field label={t("phrase", { phrase: PHRASE })} hint={t("phraseHint")}><Input autoComplete="off" value={phrase} onChange={(e) => setPhrase(e.target.value)} /></Field>
      {siteKey && <Turnstile siteKey={siteKey} round={round} onToken={setHuman} />}
      {error && <ErrorNote>{error}</ErrorNote>}
      {done && <p role="status" className="rounded-xl bg-[var(--semantic-success-soft)] px-4 py-3 font-bold">{done}</p>}
      <div className="flex flex-wrap gap-4">
        <button type="button" disabled={busy || !ready || phrase.trim().toUpperCase() !== PHRASE} onClick={() => submit(false)}
          className={thick("green", "bg-[var(--web-danger)] shadow-[0_4px_0_#8e1b1b] hover:bg-[var(--web-danger-hover)]")}>{t("send")}</button>
        <button type="button" disabled={busy || !ready} onClick={() => submit(true)} className={thick("plain")}>{t("cancel")}</button>
      </div>
    </form>
  );
}
