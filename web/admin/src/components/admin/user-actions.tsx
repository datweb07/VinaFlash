"use client";

import * as React from "react";
import { useTranslations } from "next-intl";
import { FormDialog, useAsk, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import type { AdminUserProfile } from "@/lib/types";

type Person = { id: string; displayName: string; email: string };
const REFRESH = ["users", "user", "todo"];

/** Các việc với một tài khoản, dùng ở danh sách và ở trang chi tiết. */
export function useUserActions() {
  const t = useTranslations("admin.users");
  const ask = useAsk();
  const post = (u: Person, what: string, reason?: string) => sendJson(`api/admin/users/${u.id}/${what}`, "POST", { reason });
  const name = (u: Person) => ({ name: u.displayName, email: u.email });
  return {
    lock: (u: Person) => ask({ title: t("lockTitle", name(u)), text: t("lockText", name(u)), confirm: t("lock"), danger: true, reason: true, done: t("locked", name(u)), refresh: REFRESH, run: (reason) => post(u, "lock", reason) }),
    unlock: (u: Person) => ask({ title: t("unlockTitle", name(u)), text: t("unlockText", name(u)), confirm: t("unlock"), done: t("unlocked", name(u)), refresh: REFRESH, run: () => post(u, "unlock") }),
    signOut: (u: Person) => ask({ title: t("signOutTitle", name(u)), text: t("signOutText"), confirm: t("signOut"), done: t("signedOut", name(u)), refresh: REFRESH, run: () => post(u, "revoke-tokens") }),
    promote: (u: Person) => ask({ title: t("promoteTitle", name(u)), text: t("promoteText", name(u)), confirm: t("promote"), danger: true, reason: true, word: t("promoteWord"), done: t("promoted", name(u)), refresh: REFRESH, run: (reason) => sendJson(`api/admin/users/${u.id}/role`, "PUT", { role: "Admin", reason }) }),
    demote: (u: Person) => ask({ title: t("demoteTitle", name(u)), text: t("demoteText", name(u)), confirm: t("demote"), danger: true, reason: true, done: t("demoted", name(u)), refresh: REFRESH, run: (reason) => sendJson(`api/admin/users/${u.id}/role`, "PUT", { role: "User", reason }) }),
  };
}

export function AccountLock({ id, data }: { id: string; data: AdminUserProfile }) {
  const t = useTranslations("admin.accountLock");
  const fmt = useFmt();
  const [dialog, setDialog] = React.useState<"lock" | "unlock" | null>(null);
  return (
    <section className="mt-6 border-t border-[var(--border-subtle)] pt-5" aria-label={t("title")}>
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="min-w-0 flex-1">
          <h3 className="font-bold">{t("title")}</h3>
          <p className="mt-2 flex flex-wrap items-center gap-2 text-sm">
            <Badge tone={data.isLocked ? "error" : "success"}>{t(data.isPermanentlyLocked ? "permanent" : data.isLocked ? "timed" : "active")}</Badge>
            {data.lockoutEnd && <span>{t("until", { date: fmt.dateTime(data.lockoutEnd) })}</span>}
          </p>
          {data.lockReason && <p className="mt-2 whitespace-pre-wrap break-words text-sm text-[var(--web-soft)]">{t("reason", { reason: data.lockReason })}</p>}
          <p className="mt-2 max-w-3xl text-sm leading-relaxed text-[var(--web-soft)]">{t("hint")}</p>
        </div>
        {!data.isPermanentlyLocked && <div className="flex flex-wrap gap-2">
          {data.isLocked && <Button size="sm" variant="outline" onClick={() => setDialog("unlock")}>{t("unlock")}</Button>}
          <Button size="sm" variant="outline" onClick={() => setDialog("lock")}>{t(data.isLocked ? "extend" : "add")}</Button>
        </div>}
      </div>
      <AccountLockDialog key={`${id}-${dialog}`} id={id} dialog={dialog} onClose={() => setDialog(null)} />
    </section>
  );
}

function AccountLockDialog({ id, dialog, onClose }: { id: string; dialog: "lock" | "unlock" | null; onClose: () => void }) {
  const t = useTranslations("admin.accountLock");
  const common = useTranslations("common");
  const [duration, setDuration] = React.useState("7");
  const [customEnd, setCustomEnd] = React.useState("");
  const [reason, setReason] = React.useState("");
  const locking = dialog === "lock";
  const end = new Date(customEnd);
  const expiry = Number.isFinite(end.getTime()) ? end.toISOString() : "";
  const badEnd = locking && duration === "custom" && (!expiry || end.getTime() <= Date.now());
  const key = useOnceKey(id, dialog, duration, customEnd, reason.trim());
  return (
    <FormDialog open={dialog !== null} onClose={onClose} title={t(locking ? "add" : "unlock")} submit={t(locking ? "confirm" : "unlock")} danger={locking}
      disabled={reason.trim().length < 5 || reason.trim().length > 300 || badEnd} refresh={REFRESH} done={t(locking ? "added" : "removed")}
      run={() => sendJson(`api/admin/users/${id}/lock-until${locking ? "" : "/revoke"}`, "POST", {
        reason: reason.trim(), idempotencyKey: key, ...(locking ? duration === "custom" ? { endsAtUtc: expiry } : { lockDays: Number(duration) } : {}),
      })}>
      <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t(locking ? "lockHint" : "unlockHint")}</p>
      {locking && <>
        <Field label={t("duration")}><Select value={duration} onChange={(e) => setDuration(e.target.value)}>
          {["1", "7", "30"].map((days) => <option key={days} value={days}>{t("days", { count: Number(days) })}</option>)}
          <option value="custom">{t("custom")}</option>
        </Select></Field>
        {duration === "custom" && <Field label={t("endTime")} hint={t("localTime")} error={badEnd && t("badExpiry")}>
          <Input type="datetime-local" value={customEnd} onChange={(e) => setCustomEnd(e.target.value)} />
        </Field>}
      </>}
      <Field label={common("reason")} hint={t(locking ? "reasonHint" : "revokeReasonHint")}><Textarea value={reason} maxLength={300} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}
