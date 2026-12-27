"use client";

import * as React from "react";
import { useTranslations } from "next-intl";
import { thick } from "@/components/site/button";
import { Turnstile } from "@/components/turnstile";
import { ErrorNote, Field, Input, Textarea } from "@/components/ui/primitives";
import { postPublic, usePublicError } from "@/lib/public-api";

export function FeedbackForm({ apiUrl, siteKey }: { apiUrl: string; siteKey: string }) {
  const t = useTranslations("site.feedback");
  const errorText = usePublicError();
  const [message, setMessage] = React.useState("");
  const [replyTo, setReplyTo] = React.useState("");
  const [token, setToken] = React.useState("");
  const [round, setRound] = React.useState(0);
  const [busy, setBusy] = React.useState(false);
  const [error, setError] = React.useState("");
  const [done, setDone] = React.useState(false);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      await postPublic(`${apiUrl}/api/feedback`, { message, replyTo }, { "X-Turnstile-Token": token });
      setDone(true);
    } catch (e) {
      setError(errorText(e));
      setRound((r) => r + 1);
    } finally {
      setBusy(false);
    }
  }

  if (done) return <p role="status" className="rounded-xl bg-[var(--semantic-success-soft)] px-4 py-3 text-lg font-bold">{t("done")}</p>;
  return (
    <form className="space-y-4 rounded-3xl border-2 border-[var(--border-subtle)] p-5 sm:p-6" onSubmit={submit}>
      <Field label={t("message")} hint={t("messageHint")}><Textarea required minLength={10} maxLength={2000} rows={6} value={message} onChange={(e) => setMessage(e.target.value)} /></Field>
      <Field label={t("replyTo")}><Input type="email" autoComplete="email" maxLength={200} value={replyTo} onChange={(e) => setReplyTo(e.target.value)} /></Field>
      <Turnstile siteKey={siteKey} round={round} onToken={setToken} />
      {error && <ErrorNote>{error}</ErrorNote>}
      <button type="submit" className={thick()} disabled={busy || !token}>{t(busy ? "sending" : "send")}</button>
    </form>
  );
}
