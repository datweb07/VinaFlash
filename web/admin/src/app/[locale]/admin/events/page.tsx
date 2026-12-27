"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { useAct, useAsk } from "@/components/ui/dialog";
import { Badge, Button, Card } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { EventEditor } from "./event-editor";
import { emptyForm, type EventConfig, type EventForm, type EventSummary, type HolidayTemplate } from "./event-types";

type Editing = { eventId: string | null; form: EventForm; running: boolean };
const STATUSES = ["draft", "scheduled", "running", "ended", "stopped"] as const;

export default function EventsPage() {
  const t = useTranslations("admin.events");
  const fmt = useFmt();
  const ask = useAsk();
  const { act, busy } = useAct();
  const [editing, setEditing] = React.useState<Editing | null>(null);
  const events = useQuery({ queryKey: ["events", "list"], queryFn: () => apiFetch<EventSummary[]>("api/admin/events") });
  const templates = useQuery({ queryKey: ["events", "templates"], queryFn: () => apiFetch<HolidayTemplate[]>("api/admin/events/templates") });

  const open = (e: EventSummary, copy: boolean) => act("open", async () => {
    const d = await apiFetch<EventConfig>(`api/admin/events/${e.eventId}`);
    setEditing(copy ? { eventId: null, running: false, form: { ...d.config, code: `${d.config.code}_copy`, name: t("copyName", { name: d.config.name }), status: 0 } } : { eventId: e.eventId, running: d.isRunning, form: d.config });
  });
  const stop = (e: EventSummary) => ask({
    title: t("stopTitle", { name: e.name }), text: t("stopText"), confirm: t("stop"), danger: true, done: t("stopped", { name: e.name }), refresh: ["events"], run: () => sendJson(`api/admin/events/${e.eventId}/emergency-toggle`, "POST", { disabled: true }),
  });
  const reopen = (e: EventSummary) => ask({
    title: t("reopenTitle", { name: e.name }), text: t("reopenText"), confirm: t("reopen"), done: t("reopened", { name: e.name }), refresh: ["events"], run: () => sendJson(`api/admin/events/${e.eventId}/emergency-toggle`, "POST", { disabled: false }),
  });
  const statusOf = (e: EventSummary) => (e.isEmergencyDisabled ? "stopped" : STATUSES[e.status] ?? "draft");

  if (editing) return <EventEditor eventId={editing.eventId} initial={editing.form} running={editing.running} onClose={() => setEditing(null)} />;
  return (
    <>
      <PageHead title={t("title")} hint={t("hint")} action={<Button size="sm" onClick={() => setEditing({ eventId: null, running: false, form: emptyForm() })}>{t("create")}</Button>} />
      <Card>
        <DataTable label={t("title")} query={events} rows={events.data} rowKey={(e) => e.eventId} empty={{ title: t("empty"), hint: t("emptyHint") }}
          columns={[
            { key: "name", header: t("event"), sort: (e) => e.name, cell: (e) => <><p className="font-bold">{e.name}</p><p className="text-[13px] text-[var(--web-soft)]">{t("collects", { name: e.currencyName })}</p></> },
            { key: "from", header: t("startsAtUtc"), sort: (e) => e.startsAtUtc, cell: (e) => fmt.dateTime(e.startsAtUtc) },
            { key: "to", header: t("endsAtUtc"), sort: (e) => e.endsAtUtc, cell: (e) => fmt.dateTime(e.endsAtUtc) },
            { key: "status", header: t("status"), sort: (e) => e.status, cell: (e) => <Badge tone={({ draft: "neutral", scheduled: "accent", running: "success", ended: "neutral", stopped: "error" } as const)[statusOf(e)]}>{t(`statuses.${statusOf(e)}`)}</Badge> },
          ]}
          actions={(e) => (
            <>
              <Button size="sm" variant="outline" disabled={busy !== null} onClick={() => void open(e, false)}>{t("edit")}</Button>
              <RowMenu name={e.name} items={[{ label: t("copy"), onSelect: () => void open(e, true) }, e.isEmergencyDisabled ? { label: t("reopen"), onSelect: () => reopen(e) } : { label: t("stop"), danger: true, onSelect: () => stop(e) }]} />
            </>
          )} />
      </Card>
      <Card title={t("templates")} hint={t("templatesHint")}>
        <QueryView query={templates}>
          {(rows) => (
            <ul className="grid gap-x-8 sm:grid-cols-2">
              {rows.map((x) => (
                <li key={x.suggestedCode} className="flex items-center gap-3 border-b-2 border-[var(--border-subtle)] py-2.5">
                  <span aria-hidden className="h-6 w-6 shrink-0 rounded-full" style={{ backgroundColor: x.theme.accentHexLight }} />
                  <div className="min-w-0 flex-1"><p className="text-sm font-bold">{x.name}</p><p className="text-[13px] text-[var(--web-soft)]">{x.suggestedDateNote}</p></div>
                  <Button size="sm" variant="outline" aria-label={t("useOf", { name: x.name })} onClick={() => setEditing({ eventId: null, running: false, form: emptyForm(x) })}>{t("use")}</Button>
                </li>
              ))}
            </ul>
          )}
        </QueryView>
      </Card>
    </>
  );
}
