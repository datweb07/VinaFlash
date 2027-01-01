"use client";

import * as React from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { Dialog, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, Checkbox, ErrorNote, Field, Input, Textarea } from "@/components/ui/primitives";
import { apiFetch, sendJson, useErrorText } from "@/lib/api-client";
import type { PagedResult } from "@/lib/types";

type UserPick = { id: string; displayName: string; email: string };
type RecipientOutcome = {
  userId: string; displayName: string; email: string; inboxDelivered: boolean;
  pushStatus: string; suppressedReason: string | null; activeDeviceTokens: number;
};
type DirectSendResult = {
  targetCount: number; inboxDeliveredCount: number; pushAcceptedCount: number;
  pushNotSentCount: number; inboxOnly: boolean; recipients: RecipientOutcome[];
};

export function DirectNotificationDialog({
  open,
  onClose,
  fixedUser,
}: {
  open: boolean;
  onClose: () => void;
  fixedUser?: UserPick;
}) {
  const t = useTranslations("admin.directNotification");
  const common = useTranslations("common");
  const errorText = useErrorText();
  const qc = useQueryClient();

  const [selected, setSelected] = React.useState<UserPick[]>(fixedUser ? [fixedUser] : []);
  const [search, setSearch] = React.useState("");
  const [title, setTitle] = React.useState("");
  const [body, setBody] = React.useState("");
  const [inboxOnly, setInboxOnly] = React.useState(false);
  const [reason, setReason] = React.useState("");
  const [sending, setSending] = React.useState(false);
  const [error, setError] = React.useState("");
  const [result, setResult] = React.useState<DirectSendResult | null>(null);

  const userQuery = useQuery({
    queryKey: ["users", "direct-pick", search.trim()],
    enabled: open && !fixedUser && search.trim().length >= 2,
    queryFn: ({ signal }) => apiFetch<PagedResult<UserPick>>(
      `api/admin/users?${new URLSearchParams({ page: "1", pageSize: "10", search: search.trim() })}`,
      { signal },
    ),
  });

  const recipients = fixedUser ? [fixedUser] : selected;
  const userIds = recipients.map((u) => u.id).sort();
  const cleanTitle = title.trim();
  const cleanBody = body.trim();
  const cleanReason = reason.trim();
  const ready = userIds.length >= 1 && userIds.length <= 50 &&
    cleanTitle.length >= 2 && cleanTitle.length <= 200 &&
    cleanBody.length >= 2 && cleanBody.length <= 600 &&
    cleanReason.length >= 5 && cleanReason.length <= 300;
  const key = useOnceKey(userIds.join(","), cleanTitle, cleanBody, inboxOnly, cleanReason);

  async function submit() {
    if (!ready || sending) return;
    setSending(true);
    setError("");
    try {
      const res = await sendJson<DirectSendResult>("api/admin/notifications/direct", "POST", {
        userIds, title: cleanTitle, body: cleanBody, inboxOnly, reason: cleanReason, idempotencyKey: key,
      });
      setResult(res);
      void qc.invalidateQueries({ queryKey: ["user"] });
      void qc.invalidateQueries({ queryKey: ["audit"] });
    } catch (e) {
      setError(errorText(e));
    } finally {
      setSending(false);
    }
  }

  return (
    <Dialog open={open} onClose={onClose} title={t("title")} wide>
      {result ? (
        <div className="space-y-4">
          <p className="font-bold">{t("summary", { total: result.targetCount, inbox: result.inboxDeliveredCount, push: result.pushAcceptedCount })}</p>
          <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t("pushNote")}</p>
          <ul className="max-h-64 space-y-2 overflow-y-auto rounded-xl border border-[var(--border-subtle)] p-3 text-sm">
            {result.recipients.map((r) => (
              <li key={r.userId} className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--border-subtle)] pb-2 last:border-b-0 last:pb-0">
                <div className="min-w-0">
                  <p className="font-bold break-words">{r.displayName || r.email}</p>
                  {r.displayName && r.email && <p className="text-xs text-[var(--web-soft)]">{r.email}</p>}
                </div>
                <div className="flex flex-wrap gap-1.5">
                  <Badge tone={r.inboxDelivered ? "success" : "neutral"}>{t(r.inboxDelivered ? "inboxOk" : "inboxMissing")}</Badge>
                  <Badge tone={r.pushStatus === "push_accepted" ? "success" : "neutral"}>{t(`pushStatus.${r.pushStatus}` as "pushStatus.inbox_only")}</Badge>
                </div>
              </li>
            ))}
          </ul>
          <div className="flex justify-end">
            <Button onClick={onClose}>{common("close")}</Button>
          </div>
        </div>
      ) : (
        <div className="space-y-4">
          <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t("hint")}</p>
          {!fixedUser && (
            <div className="space-y-2">
              <Field label={t("findUsers")} hint={t("findHint")}>
                <Input type="search" maxLength={100} value={search} onChange={(e) => setSearch(e.target.value)} />
              </Field>
              {userQuery.data && userQuery.data.items.length > 0 && (
                <div className="flex flex-wrap gap-2 rounded-xl border border-[var(--border-subtle)] p-2">
                  {userQuery.data.items
                    .filter((u) => !selected.some((s) => s.id === u.id))
                    .map((u) => (
                      <Button key={u.id} size="sm" variant="outline" disabled={selected.length >= 50}
                        onClick={() => setSelected([...selected, u])}>
                        + {u.displayName || u.email}
                      </Button>
                    ))}
                </div>
              )}
              <div className="flex flex-wrap gap-2">
                {selected.map((u) => (
                  <Badge key={u.id} tone="accent">
                    <span className="mr-1.5">{u.displayName || u.email}</span>
                    <button type="button" className="font-bold hover:underline" onClick={() => setSelected(selected.filter((x) => x.id !== u.id))}>x</button>
                  </Badge>
                ))}
                {selected.length === 0 && <p className="text-xs text-[var(--web-soft)]">{t("noUsersSelected")}</p>}
              </div>
            </div>
          )}
          <Field label={t("titleField")} hint={common("learnerText")}>
            <Input maxLength={200} value={title} onChange={(e) => setTitle(e.target.value)} />
          </Field>
          <Field label={t("body")} hint={common("learnerText")}>
            <Textarea maxLength={600} value={body} onChange={(e) => setBody(e.target.value)} />
          </Field>
          <Checkbox label={t("inboxOnly")} hint={t("inboxOnlyHint")} checked={inboxOnly} onChange={(e) => setInboxOnly(e.target.checked)} />
          <Field label={common("reason")} hint={t("reasonHint")}>
            <Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} />
          </Field>
          {error && <ErrorNote>{error}</ErrorNote>}
          <div className="flex justify-end gap-2">
            <Button variant="outline" onClick={onClose}>{common("cancel")}</Button>
            <Button disabled={!ready || sending} onClick={() => void submit()}>{t(sending ? "sending" : "send")}</Button>
          </div>
        </div>
      )}
    </Dialog>
  );
}
