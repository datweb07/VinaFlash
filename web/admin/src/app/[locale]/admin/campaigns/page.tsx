"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { DirectNotificationDialog } from "@/components/admin/direct-notification-dialog";
import { DataTable } from "@/components/ui/data-table";
import { FormDialog, useAsk } from "@/components/ui/dialog";
import { RowMenu } from "@/components/ui/row-menu";
import { Badge, Button, Card, Checkbox, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import { fromVnInput } from "@/lib/text";

interface Campaign {
  id: string; title: string; body: string; audienceSegment: string; status: string; targetCount: number; openedCount: number; pushedCount: number; blockedCount: number; failedCount: number;
  scheduledAtUtc?: string | null; createdAt: string;
}
const SEGMENTS = ["All", "StreakAtRisk", "Active7Days", "Inactive3Days"];
const TONE = { Sent: "success", Sending: "warning", Scheduled: "accent" } as const;

export default function CampaignsPage() {
  const t = useTranslations("admin.campaigns");
  const fmt = useFmt();
  const labels = useLabels();
  const ask = useAsk();
  const [writing, setWriting] = React.useState(false);
  const [directOpen, setDirectOpen] = React.useState(false);
  const query = useQuery({ queryKey: ["campaigns"], queryFn: () => apiFetch<Campaign[]>("api/admin/campaigns") });
  const send = (c: Campaign) => ask({
    title: t("sendTitle", { title: c.title }), text: t("sendText", { group: labels.segment(c.audienceSegment) }), confirm: t(c.status === "Sending" ? "resume" : "send"), danger: true,
    done: t("sent"), refresh: ["campaigns"], run: () => sendJson(`api/admin/campaigns/${c.id}/send`, "POST"),
  });
  const cancel = (c: Campaign) => ask({
    title: t("cancelTitle", { title: c.title }), text: t("cancelText"), confirm: t("cancel"), danger: true, done: t("cancelled"), refresh: ["campaigns"], run: () => sendJson(`api/admin/campaigns/${c.id}/cancel`, "POST"),
  });
  return (
    <>
      <PageHead title={t("title")} hint={t("hint")} action={
        <div className="flex flex-wrap gap-2">
          <Button size="sm" variant="outline" onClick={() => setDirectOpen(true)}>{t("sendDirect")}</Button>
          <Button size="sm" onClick={() => setWriting(true)}>{t("write")}</Button>
        </div>
      } />
      <Card>
        <DataTable label={t("title")} query={query} rows={query.data} rowKey={(c) => c.id} empty={{ title: t("empty"), hint: t("emptyHint"), action: <Button variant="outline" onClick={() => setWriting(true)}>{t("write")}</Button> }}
          columns={[
            { key: "title", header: t("message"), sort: (c) => c.title, cell: (c) => <><p className="font-bold">{c.title}</p><p className="max-w-md break-words text-[13px] text-[var(--web-soft)]">{c.body}</p></> },
            { key: "group", header: t("group"), cell: (c) => labels.segment(c.audienceSegment) },
            { key: "status", header: t("status"), cell: (c) => <><Badge tone={TONE[c.status as "Sent"] ?? "neutral"}>{labels.campaignStatus(c.status)}</Badge>{c.status === "Scheduled" && <p className="mt-1 text-[13px] text-[var(--web-soft)]">{fmt.dateTime(c.scheduledAtUtc)}</p>}</> },
            { key: "result", header: t("result"), cell: (c) => ["Draft", "Scheduled", "Cancelled"].includes(c.status) ? t("notSent") : (
              <span className="text-[13px]">{t("inbox", { count: c.targetCount })}<br />{t("pushed", { count: c.pushedCount })}{c.blockedCount > 0 && <><br />{t("blocked", { count: c.blockedCount })}</>}{c.failedCount > 0 && <><br />{t("failed", { count: c.failedCount })}</>}</span>
            ) },
            { key: "at", header: t("created"), sort: (c) => c.createdAt, cell: (c) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(c.createdAt)}</span> },
          ]}
          actions={(c) => c.status !== "Sent" && c.status !== "Cancelled" && (
            <>
              <Button size="sm" variant="outline" onClick={() => send(c)}>{t(c.status === "Sending" ? "resume" : "send")}</Button>
              {c.status !== "Sending" && <RowMenu name={c.title} items={[{ label: t("cancel"), danger: true, onSelect: () => cancel(c) }]} />}
            </>
          )} />
      </Card>
      <WriteDialog key={String(writing)} open={writing} onClose={() => setWriting(false)} />
      <DirectNotificationDialog key={`direct-${directOpen}`} open={directOpen} onClose={() => setDirectOpen(false)} />
    </>
  );
}

function WriteDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const t = useTranslations("admin.campaigns");
  const common = useTranslations("common");
  const labels = useLabels();
  const [title, setTitle] = React.useState("");
  const [body, setBody] = React.useState("");
  const [segment, setSegment] = React.useState("All");
  const [later, setLater] = React.useState(false);
  const [at, setAt] = React.useState("");
  const past = at !== "" && new Date(fromVnInput(at)!).getTime() <= Date.now();
  return (
    <FormDialog open={open} onClose={onClose} title={t("write")} submit={t(later ? "schedule" : "saveDraft")} disabled={!title.trim() || !body.trim() || (later && (!at || past))} done={t(later ? "scheduled" : "saved")} refresh={["campaigns"]}
      run={() => sendJson("api/admin/campaigns", "POST", { title: title.trim(), body: body.trim(), audienceSegment: segment, scheduledAtUtc: later ? fromVnInput(at) : null })}>
      <Field label={t("titleField")} hint={common("learnerText")}><Input maxLength={120} value={title} onChange={(e) => setTitle(e.target.value)} /></Field>
      <Field label={t("body")} hint={`${t("bodyHint")} ${common("learnerText")}`}><Textarea maxLength={500} value={body} onChange={(e) => setBody(e.target.value)} /></Field>
      <Field label={t("group")}><Select value={segment} onChange={(e) => setSegment(e.target.value)}>{SEGMENTS.map((s) => <option key={s} value={s}>{labels.segment(s)}</option>)}</Select></Field>
      <Checkbox label={t("later")} hint={t("laterHint")} checked={later} onChange={(e) => setLater(e.target.checked)} />
      {later && <Field label={t("sendAt")} error={past && t("sendAtPast")}><Input type="datetime-local" value={at} onChange={(e) => setAt(e.target.value)} /></Field>}
    </FormDialog>
  );
}
