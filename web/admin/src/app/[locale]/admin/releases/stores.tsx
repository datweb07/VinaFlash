"use client";

import * as React from "react";
import { useTranslations } from "next-intl";
import { DataTable } from "@/components/ui/data-table";
import { FormDialog, useAsk } from "@/components/ui/dialog";
import { Badge, Button, Card, Field, Input, Select, Textarea, type Tone } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import { PLATFORMS, type StoreRow } from "@/lib/types";

/** Thứ tự khớp với StoreListingState ở máy chủ. */
const STATES = ["preparing", "inreview", "rejected", "open", "removed"] as const;
const TONES: Tone[] = ["neutral", "warning", "error", "success", "neutral"];
const OPEN = 3;
const BASE = "api/admin/releases/stores";
const isHttps = (link: string) => { try { const u = new URL(link.trim()); return u.protocol === "https:" && u.hostname.includes("."); } catch { return false; } };

export function Stores({ stores }: { stores: StoreRow[] }) {
  const t = useTranslations("admin.releases.stores");
  const fmt = useFmt();
  const labels = useLabels();
  const ask = useAsk();
  const [edit, setEdit] = React.useState<StoreRow | null>(null);
  const add = () => setEdit({ id: "", name: "", platform: "windows", version: null, submittedOn: null, state: 0, link: null, note: null, updatedAtUtc: "" });
  const remove = (s: StoreRow) => ask({ title: t("deleteTitle", { name: s.name }), text: t("deleteText"), confirm: t("delete"), danger: true, done: t("deleted", { name: s.name }), refresh: ["releases"], run: () => sendJson(`${BASE}/${s.id}`, "DELETE") });
  return (
    <Card title={t("title")} hint={t("hint")} action={<Button size="sm" variant="outline" onClick={add}>{t("add")}</Button>}>
      <DataTable label={t("title")} query={{ data: stores, error: null, isFetching: false, refetch: () => Promise.resolve() as never }} rows={stores} rowKey={(s) => s.id} empty={{ title: t("empty"), hint: t("emptyHint") }}
        columns={[
          { key: "name", header: t("store"), sort: (s) => s.name, cell: (s) => <><p className="font-bold">{s.name}</p><p className="text-[13px] text-[var(--web-soft)]">{labels.find("platform", s.platform)}</p></> },
          { key: "state", header: t("state"), sort: (s) => s.state, cell: (s) => <Badge tone={TONES[s.state]}>{labels.find("storeState", STATES[s.state] ?? "")}</Badge> },
          { key: "version", header: t("version"), cell: (s) => <>{s.version ?? t("notSet")}{s.submittedOn && <p className="text-[13px] text-[var(--web-soft)]">{t("sentOn", { date: fmt.date(s.submittedOn) })}</p>}</> },
          { key: "note", header: t("note"), cell: (s) => <span className="block max-w-xs break-words text-[13px] text-[var(--web-soft)]">{s.note ?? t("noNote")}</span> },
        ]}
        actions={(s) => <><Button size="sm" variant="outline" aria-label={t("editOf", { name: s.name })} onClick={() => setEdit(s)}>{t("edit")}</Button><RowMenu name={s.name} items={[{ label: t("delete"), danger: true, onSelect: () => remove(s) }]} /></>} />
      {edit && <StoreDialog start={edit} onClose={() => setEdit(null)} />}
    </Card>
  );
}

function StoreDialog({ start, onClose }: { start: StoreRow; onClose: () => void }) {
  const t = useTranslations("admin.releases.stores");
  const labels = useLabels();
  const [d, setD] = React.useState({ name: start.name, platform: start.platform as string, version: start.version ?? "", submittedOn: start.submittedOn ?? "", state: start.state, link: start.link ?? "", note: start.note ?? "" });
  const text = (key: "name" | "version" | "submittedOn" | "link" | "note") => ({ value: d[key], onChange: (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => setD({ ...d, [key]: e.target.value }) });
  const badLink = d.link.trim() ? !isHttps(d.link) && t("badLink") : d.state === OPEN && t("needLink");
  return (
    <FormDialog open onClose={onClose} title={start.id ? t("editOf", { name: start.name }) : t("add")} submit={t("save")} disabled={!d.name.trim() || !!badLink} done={t("saved", { name: d.name })} refresh={["releases"]}
      run={() => sendJson(start.id ? `${BASE}/${start.id}` : BASE, start.id ? "PUT" : "POST", { ...d, submittedOn: d.submittedOn || null, updatedAtUtc: start.updatedAtUtc || null })}>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={t("name")}><Input maxLength={80} placeholder="Microsoft Store" {...text("name")} /></Field>
        <Field label={t("system")}><Select value={d.platform} onChange={(e) => setD({ ...d, platform: e.target.value })}>{PLATFORMS.map((p) => <option key={p} value={p}>{labels.find("platform", p)}</option>)}</Select></Field>
        <Field label={t("version")}><Input maxLength={32} {...text("version")} /></Field>
        <Field label={t("sent")}><Input type="date" {...text("submittedOn")} /></Field>
        <Field label={t("state")} hint={d.state === OPEN ? t("openHint") : undefined}><Select value={d.state} onChange={(e) => setD({ ...d, state: Number(e.target.value) })}>{STATES.map((s, i) => <option key={s} value={i}>{labels.find("storeState", s)}</option>)}</Select></Field>
        <Field label={t("link")} error={badLink}><Input type="url" inputMode="url" maxLength={500} {...text("link")} /></Field>
      </div>
      <Field label={t("note")} hint={t("noteHint")}><Textarea maxLength={500} {...text("note")} /></Field>
    </FormDialog>
  );
}
