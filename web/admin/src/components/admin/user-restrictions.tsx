"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { DataTable } from "@/components/ui/data-table";
import { FormDialog, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { Link } from "@/i18n/navigation";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import type { PagedResult, UserRestriction } from "@/lib/types";

const BEHAVIORS = ["GiftSending", "Friendships", "Nudges", "Reactions", "Purchases", "Ai"] as const;
const base = (id: string) => `api/admin/users/${id}/restrictions`;

export function UserRestrictions({ id, page, onPage }: { id: string; page: number; onPage: (page: number) => void }) {
  const t = useTranslations("admin.userRestrictions");
  const common = useTranslations("common");
  const fmt = useFmt();
  const [dialog, setDialog] = React.useState<"create" | UserRestriction | null>(null);
  const query = useQuery({
    queryKey: ["user", id, "restrictions", page],
    queryFn: ({ signal }) => apiFetch<PagedResult<UserRestriction>>(`${base(id)}?page=${page}&pageSize=20`, { signal }),
    refetchInterval: 30_000,
  });
  const behaviorName = (value: string) => {
    const key = BEHAVIORS.find((b) => b === value);
    return key ? t(`behaviors.${key}`) : t("unknown");
  };
  const person = (userId: string, name?: string | null) => name ? <Link href={`/admin/users/${userId}`} className="font-bold text-[var(--web-link)] hover:underline">{name}</Link> : t("unknownAdmin");
  return (
    <>
      <div className="mb-4 flex flex-wrap items-start justify-between gap-3">
        <p className="max-w-3xl text-sm leading-relaxed text-[var(--web-soft)]">{t("hint")}</p>
        <Button size="sm" variant="outline" onClick={() => setDialog("create")}>{t("add")}</Button>
      </div>
      <DataTable label={t("title")} query={query} rows={query.data?.items} rowKey={(r) => r.id} empty={{ title: t("empty") }} columns={[
        { key: "behavior", header: t("behavior"), cell: (r) => <><p className="font-bold">{behaviorName(r.behavior)}</p><p className="max-w-lg whitespace-pre-wrap break-words text-sm text-[var(--web-soft)]">{r.reason}</p></> },
        { key: "time", header: t("period"), cell: (r) => <><p>{fmt.dateTime(r.startsAtUtc)}</p><p className="text-[var(--web-soft)]">{r.endsAtUtc ? t("until", { date: fmt.dateTime(r.endsAtUtc) }) : t("indefinite")}</p></> },
        { key: "status", header: t("status"), cell: (r) => <Badge tone={r.status === "active" ? "warning" : "neutral"}>{t(r.status === "active" ? "active" : r.status === "revoked" ? "revoked" : "expired")}</Badge> },
        { key: "actor", header: t("addedBy"), cell: (r) => person(r.createdByAdminId, r.createdByName) },
        { key: "revocation", header: t("revocation"), cell: (r) => r.revokedAtUtc ? <><p>{fmt.dateTime(r.revokedAtUtc)}</p>{r.revokedByAdminId && person(r.revokedByAdminId, r.revokedByName)}<p className="max-w-lg whitespace-pre-wrap break-words text-sm text-[var(--web-soft)]">{r.revokeReason}</p></> : common("none") },
      ]} actions={(r) => r.status === "active" ? <Button size="sm" variant="outline" aria-label={t("revokeNamed", { behavior: behaviorName(r.behavior) })} onClick={() => setDialog(r)}>{t("revoke")}</Button> : null}
        paging={{ page, pages: query.data?.totalPages ?? 0, total: query.data?.totalCount ?? 0, onPage }} />
      <RestrictionDialog key={typeof dialog === "object" ? dialog?.id ?? "closed" : dialog} id={id} dialog={dialog} onDone={() => onPage(1)} onClose={() => setDialog(null)} />
    </>
  );
}

function RestrictionDialog({ id, dialog, onDone, onClose }: { id: string; dialog: "create" | UserRestriction | null; onDone: () => void; onClose: () => void }) {
  const t = useTranslations("admin.userRestrictions");
  const common = useTranslations("common");
  const [behavior, setBehavior] = React.useState<(typeof BEHAVIORS)[number]>("GiftSending");
  const [duration, setDuration] = React.useState("7");
  const [customEnd, setCustomEnd] = React.useState("");
  const [reason, setReason] = React.useState("");
  const creating = dialog === "create";
  const date = new Date(customEnd);
  const customExpiry = Number.isFinite(date.getTime()) ? date.toISOString() : "";
  const key = useOnceKey(id, dialog, behavior, duration, customEnd, reason.trim());
  const submission = React.useRef<{ key: string; end: string | null } | null>(null);
  const badEnd = creating && duration === "custom" && (!customExpiry || new Date(customExpiry).getTime() <= Date.now());
  const row = typeof dialog === "object" ? dialog : null;
  return (
    <FormDialog open={dialog !== null} onClose={onClose} title={t(creating ? "add" : "revoke")} submit={t(creating ? "add" : "revoke")} danger={creating}
      disabled={reason.trim().length < 5 || reason.trim().length > 300 || badEnd} done={t(creating ? "added" : "removed")} refresh={["user"]}
      run={async () => {
        if (submission.current?.key !== key) submission.current = { key, end: duration === "forever" ? null : duration === "custom" ? customExpiry : new Date(Date.now() + Number(duration) * 86_400_000).toISOString() };
        await sendJson(creating ? base(id) : `${base(id)}/${row!.id}/revoke`, "POST", { ...(creating ? { behavior, endsAtUtc: submission.current.end } : {}), reason: reason.trim(), idempotencyKey: key });
        onDone();
      }}>
      {creating ? <>
        <Field label={t("behavior")}><Select value={behavior} onChange={(e) => setBehavior(e.target.value as typeof behavior)}>{BEHAVIORS.map((b) => <option key={b} value={b}>{t(`behaviors.${b}`)}</option>)}</Select></Field>
        <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t(`scope.${behavior}`)}</p>
        <Field label={t("duration")}><Select value={duration} onChange={(e) => setDuration(e.target.value)}>{["1", "7", "30"].map((d) => <option key={d} value={d}>{t("days", { count: Number(d) })}</option>)}<option value="custom">{t("custom")}</option><option value="forever">{t("indefinite")}</option></Select></Field>
        {duration === "custom" && <Field label={t("endTime")} hint={t("localTime")} error={badEnd && t("badExpiry")}><Input type="datetime-local" value={customEnd} onChange={(e) => setCustomEnd(e.target.value)} /></Field>}
      </> : <p className="text-sm leading-relaxed">{t("revokeHint")}</p>}
      <Field label={common("reason")} hint={t("reasonHint")}><Textarea value={reason} maxLength={300} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}
