"use client";

import * as React from "react";
import { Turnstile } from "@/components/turnstile";
import { Button, ErrorBanner, Input, SurfaceCard, Textarea } from "@/components/ui/primitives";

export function FeedbackForm({ apiUrl, siteKey }: { apiUrl: string; siteKey: string }) {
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
      const res = await fetch(`${apiUrl}/api/feedback`, {
        method: "POST",
        headers: { "Content-Type": "application/json", "X-Turnstile-Token": token },
        body: JSON.stringify({ message, replyTo }),
      });
      if (!res.ok) throw new Error((await res.json().catch(() => null))?.detail ?? "Chưa gửi được. Bạn thử lại nhé.");
      setDone(true);
    } catch (e) {
      setError(e instanceof TypeError ? "Chưa kết nối được. Đợi một phút rồi thử lại." : (e as Error).message);
      setRound((r) => r + 1);
    } finally {
      setBusy(false);
    }
  }

  if (done) return <p role="status" className="font-bold">Đã nhận góp ý. Cảm ơn bạn!</p>;
  return (
    <SurfaceCard>
      <form className="space-y-3" onSubmit={submit}>
        <label className="block space-y-1 text-sm font-bold">Góp ý của bạn
          <Textarea required minLength={10} maxLength={2000} rows={5} value={message} onChange={(e) => setMessage(e.target.value)} />
        </label>
        <label className="block space-y-1 text-sm font-bold">Email để trả lời (không bắt buộc)
          <Input type="email" maxLength={200} value={replyTo} onChange={(e) => setReplyTo(e.target.value)} />
        </label>
        <Turnstile siteKey={siteKey} round={round} onToken={setToken} />
        {error && <ErrorBanner message={error} />}
        <Button type="submit" disabled={busy || !token}>{busy ? "Đang gửi" : "Gửi góp ý"}</Button>
      </form>
    </SurfaceCard>
  );
}
