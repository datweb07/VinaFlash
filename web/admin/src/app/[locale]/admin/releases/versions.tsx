"use client";

import * as React from "react";
import { useTranslations } from "next-intl";
import { Notes } from "@/components/notes";
import { FormDialog, useAsk } from "@/components/ui/dialog";
import { Badge, Button, Card, EmptyState, Field, Input, Note, Textarea, type Tone } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import { onlyChanges } from "@/lib/notes";
import { fromVnInput, toVnInput } from "@/lib/text";
import type { ReleaseRow, ReleaseState } from "@/lib/types";

const TONE: Record<ReleaseState, Tone> = { new: "accent", announced: "success", scheduled: "accent", held: "warning", recalled: "error" };
/** Số khớp với AppReleaseState ở máy chủ. */
const STATE = { announced: 1, held: 2, recalled: 3 } as const;
const REFRESH = ["releases", "todo"];
const FIRST = 4;

export function Versions({ releases }: { releases: ReleaseRow[] }) {
  const t = useTranslations("admin.releases");
  const [all, setAll] = React.useState(false);
  const versions = [...new Set(releases.map((r) => r.version))];
  if (versions.length === 0) return <Card><EmptyState title={t("noVersions")} hint={t("noVersionsHint")} /></Card>;
  return (
    <>
      <Note>{t("truth")}</Note>
      {(all ? versions : versions.slice(0, FIRST)).map((v) => <VersionCard key={v} version={v} rows={releases.filter((r) => r.version === v)} />)}
      {!all && versions.length > FIRST && <Button variant="outline" onClick={() => setAll(true)}>{t("older", { count: versions.length - FIRST })}</Button>}
    </>
  );
}

function VersionCard({ version, rows }: { version: string; rows: ReleaseRow[] }) {
  const t = useTranslations("admin.releases");
  const fmt = useFmt();
  const labels = useLabels();
  const ask = useAsk();
  const [announce, setAnnounce] = React.useState<ReleaseRow | null>(null);
  const [notes, setNotes] = React.useState(false);
  const first = rows[0]!;
  const target = (r: ReleaseRow) => ({ version: r.version, system: labels.find("platform", r.platform)! });
  const change = (r: ReleaseRow, state: "held" | "recalled") => ask({
    title: t(`${state}.title`, target(r)), confirm: t(`${state}.button`), danger: state === "recalled", reason: true, done: t(`${state}.done`, target(r)), refresh: REFRESH,
    text: <><p>{t(`${state}.text`)}</p>{state === "recalled" && <p>{t("recalled.github")} <a href={r.pageUrl} target="_blank" rel="noreferrer" className="font-bold text-[var(--web-link)] underline">{t("openGitHub")}</a></p>}</>,
    run: (reason) => sendJson(`api/admin/releases/${r.id}/state`, "PUT", { state: STATE[state], reason, updatedAtUtc: r.updatedAtUtc }),
  });
  const revert = (r: ReleaseRow) => ask({
    title: t("revert.title", target(r)), text: <><p>{t("revert.text")}</p><p>{t("revert.limit")}</p></>, confirm: t("revert.button"), danger: true, reason: true, done: t("revert.done", target(r)), refresh: REFRESH,
    run: (reason) => sendJson(`api/admin/releases/${r.id}/revert`, "POST", { reason }),
  });
  return (
    <Card title={t("version", { version })} hint={t("releasedOn", { date: fmt.date(first.publishedAtUtc) })}
      action={<span className="flex flex-wrap gap-2">{first.pageUrl && <a href={first.pageUrl} target="_blank" rel="noreferrer" className="self-center px-2 text-sm font-bold text-[var(--web-link)] hover:underline">{t("openGitHub")}</a>}<Button size="sm" variant="outline" onClick={() => setNotes(true)}>{t("editNotes")}</Button></span>}>
      <ul className="divide-y-2 divide-[var(--border-subtle)]">
        {rows.map((r) => {
          const name = labels.find("platform", r.platform)!, live = r.state === "announced" || r.state === "scheduled";
          return (
            <li key={r.id} className="flex flex-wrap items-center gap-x-4 gap-y-2 py-3 first:pt-0 last:pb-0">
              <div className="min-w-0 flex-1 basis-56">
                <p className="flex flex-wrap items-center gap-2 text-sm font-bold">{name}<Badge tone={TONE[r.state]}>{labels.find("releaseState", r.state)}</Badge>{r.isCurrent && <Badge>{t("current")}</Badge>}</p>
                <p className="mt-0.5 text-[13px] text-[var(--web-soft)]">
                  {r.state === "scheduled" ? t("announceAt", { time: fmt.dateTime(r.announceAtUtc) }) : r.reason ? t("because", { reason: r.reason }) : r.files.length === 0 ? t("noFiles") : t("downloads", { count: r.files.reduce((n, f) => n + f.downloads, 0) })}
                </p>
              </div>
              <div className="flex items-center gap-2">
                {!live && <Button size="sm" variant="outline" disabled={r.files.length === 0} onClick={() => setAnnounce(r)}>{t("announce.button")}</Button>}
                <RowMenu name={`${name} ${version}`} items={[
                  live && { label: t("announce.reschedule"), onSelect: () => setAnnounce(r) },
                  r.state !== "held" && { label: t("held.button"), onSelect: () => change(r, "held") },
                  r.isCurrent && { label: t("revert.button"), onSelect: () => revert(r) },
                  r.state !== "recalled" && { label: t("recalled.button"), danger: true, onSelect: () => change(r, "recalled") },
                ]} />
              </div>
            </li>
          );
        })}
      </ul>
      {announce && <AnnounceDialog row={announce} onClose={() => setAnnounce(null)} />}
      {notes && <NotesDialog version={version} rows={rows} onClose={() => setNotes(false)} />}
    </Card>
  );
}

function AnnounceDialog({ row, onClose }: { row: ReleaseRow; onClose: () => void }) {
  const t = useTranslations("admin.releases");
  const labels = useLabels();
  const [later, setLater] = React.useState(row.state === "scheduled");
  const [at, setAt] = React.useState(toVnInput(row.announceAtUtc));
  const iso = fromVnInput(at), past = !!iso && new Date(iso).getTime() <= Date.now();
  const target = { version: row.version, system: labels.find("platform", row.platform)! };
  return (
    <FormDialog open onClose={onClose} title={t("announce.title", target)} submit={t(later ? "announce.schedule" : "announce.button")} disabled={later && (!iso || past)} done={t(later ? "announce.scheduled" : "announce.done", target)} refresh={REFRESH}
      run={() => sendJson(`api/admin/releases/${row.id}/state`, "PUT", { state: STATE.announced, announceAtUtc: later ? iso : null, updatedAtUtc: row.updatedAtUtc })}>
      <p className="text-sm">{t("announce.text")}</p>
      <fieldset className="space-y-2">
        <legend className="mb-2 text-sm font-bold">{t("announce.when")}</legend>
        {[false, true].map((v) => (
          <label key={String(v)} className="flex items-center gap-2.5 text-sm font-semibold"><input type="radio" name="when" checked={later === v} onChange={() => setLater(v)} className="h-[18px] w-[18px] accent-[var(--web-primary)]" />{t(v ? "announce.later" : "announce.now")}</label>
        ))}
      </fieldset>
      {later && <Field label={t("announce.time")} hint={t("vnTime")} error={past && t("announce.past")}><Input type="datetime-local" value={at} onChange={(e) => setAt(e.target.value)} /></Field>}
    </FormDialog>
  );
}

function NotesDialog({ version, rows, onClose }: { version: string; rows: ReleaseRow[]; onClose: () => void }) {
  const t = useTranslations("admin.releases");
  const first = rows[0]!, source = onlyChanges(first.sourceNotes ?? "");
  const [vi, setVi] = React.useState(first.notesVi ?? source);
  const [en, setEn] = React.useState(first.notesEn ?? "");
  // Máy chủ so với lần sửa mới nhất trong mọi hệ máy của bản này
  const updatedAtUtc = rows.reduce((max, r) => (r.updatedAtUtc > max ? r.updatedAtUtc : max), first.updatedAtUtc);
  const box = (label: string, value: string, change: (v: string) => void, hint: string) => (
    <div className="grid gap-4 md:grid-cols-2">
      <Field label={label} hint={hint}><Textarea className="min-h-56" maxLength={8000} value={value} onChange={(e) => change(e.target.value)} /></Field>
      <div className="min-w-0"><p className="mb-1 text-sm font-bold">{t("notes.preview")}</p><div className="max-h-64 overflow-y-auto rounded-xl bg-[var(--bg-surface-hover)] p-3">{value.trim() ? <Notes source={value} /> : <p className="text-sm text-[var(--web-soft)]">{t("notes.empty")}</p>}</div></div>
    </div>
  );
  return (
    <FormDialog open wide onClose={onClose} title={t("notes.title", { version })} submit={t("notes.save")} done={t("notes.done", { version })} refresh={["releases"]}
      run={() => sendJson(`api/admin/releases/versions/${encodeURIComponent(version)}/notes`, "PUT", { notesVi: vi.trim() === source ? null : vi, notesEn: en, updatedAtUtc })}>
      <p className="text-sm">{t("notes.text")}</p>
      {box(t("notes.vi"), vi, setVi, t("notes.viHint"))}
      {box(t("notes.en"), en, setEn, t("notes.enHint"))}
    </FormDialog>
  );
}
