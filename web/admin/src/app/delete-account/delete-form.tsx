"use client";

import * as React from "react";
import { Turnstile } from "@/components/turnstile";
import { Button, ErrorBanner, Input, SurfaceCard } from "@/components/ui/primitives";

/** Phải khớp cụm từ máy chủ yêu cầu (PrivacyAndModerationPolicy.RequiredDeletionConfirmPhrase). */
const PHRASE = "XOA TAI KHOAN";

/**
 * Gọi thẳng API từ trình duyệt (không qua máy chủ web) để mật khẩu chỉ đi tới API,
 * và giới hạn số lần thử tính theo địa chỉ thật của người dùng.
 */
export function DeleteAccountForm({ apiUrl, siteKey }: { apiUrl: string; siteKey: string | null }) {
  const [email, setEmail] = React.useState("");
  const [password, setPassword] = React.useState("");
  const [phrase, setPhrase] = React.useState("");
  const [busy, setBusy] = React.useState(false);
  const [error, setError] = React.useState("");
  const [done, setDone] = React.useState("");
  const [human, setHuman] = React.useState("");
  const [round, setRound] = React.useState(0);

  async function call(path: string, body: unknown, token?: string) {
    const response = await fetch(`${apiUrl}${path}`, {
      method: "POST",
      headers: { "Content-Type": "application/json", ...(siteKey ? { "X-Turnstile-Token": human } : {}), ...(token ? { Authorization: `Bearer ${token}` } : {}) },
      body: JSON.stringify(body),
    });
    if (!response.ok) {
      if (response.status === 429) throw new Error("Bạn thử hơi nhiều lần. Đợi một phút rồi thử lại.");
      const problem = await response.json().catch(() => null);
      throw new Error(problem?.detail ?? "Chưa thực hiện được. Vui lòng thử lại.");
    }
    return response.status === 204 ? null : response.json();
  }

  async function submit(cancel: boolean) {
    setError("");
    setDone("");
    setBusy(true);
    try {
      const auth = await call("/api/auth/login", { email: email.trim(), password });
      const status = cancel
        ? await call("/api/privacy/delete-cancel", {}, auth.accessToken)
        : await call("/api/privacy/delete-request", { confirmPhrase: phrase, reason: null }, auth.accessToken);
      await call("/api/auth/logout", { refreshToken: auth.refreshToken }, auth.accessToken).catch(() => null);
      setPassword("");
      setPhrase("");
      setDone(
        cancel
          ? "Đã hủy yêu cầu xóa. Tài khoản của bạn được giữ nguyên."
          : `Đã nhận yêu cầu. Tài khoản sẽ bị xóa vào ngày ${new Date(status.scheduledAnonymizationAtUtc).toLocaleDateString("vi-VN")}.`
      );
    } catch (e) {
      setError(e instanceof TypeError ? "Không kết nối được máy chủ. Máy chủ có thể đang khởi động, đợi một phút rồi thử lại." : (e as Error).message);
    } finally {
      setRound((r) => r + 1);
      setBusy(false);
    }
  }

  const ready = email.trim().length > 0 && password.length > 0 && (!siteKey || human.length > 0);

  return (
    <SurfaceCard className="space-y-3">
      <form className="space-y-3" onSubmit={(e) => e.preventDefault()}>
        <label className="block space-y-1 text-sm font-bold">
          <span>Email đăng ký</span>
          <Input type="email" autoComplete="username" value={email} onChange={(e) => setEmail(e.target.value)} />
        </label>
        <label className="block space-y-1 text-sm font-bold">
          <span>Mật khẩu</span>
          <Input type="password" autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} />
        </label>
        <label className="block space-y-1 text-sm font-bold">
          <span>Gõ “{PHRASE}” để xác nhận xóa</span>
          <Input value={phrase} onChange={(e) => setPhrase(e.target.value)} />
        </label>
      </form>
      {siteKey && <Turnstile siteKey={siteKey} round={round} onToken={setHuman} />}
      {error && <ErrorBanner message={error} />}
      {done && <p role="status" className="font-bold">{done}</p>}
      <div className="flex flex-wrap gap-3">
        <Button variant="danger" disabled={busy || !ready || phrase.trim().toUpperCase() !== PHRASE} onClick={() => submit(false)}>
          Yêu cầu xóa tài khoản
        </Button>
        <Button variant="outlined" disabled={busy || !ready} onClick={() => submit(true)}>
          Hủy yêu cầu đã gửi
        </Button>
      </div>
    </SurfaceCard>
  );
}
