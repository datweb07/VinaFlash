"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { FormDialog, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, ErrorNote, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { Stat } from "@/components/ui/stat";
import { apiFetch, sendJson, useErrorText } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import type { PagedResult } from "@/lib/types";
import { useUrlState } from "@/lib/use-url-state";
import { Link } from "@/i18n/navigation";

type Session = { id: string; kind: "lesson" | "practice"; name: string; correctCount: number; totalQuestions: number; xpAwarded: number;
  isPassed: boolean; durationSeconds: number; completedAtUtc: string; receivedAtUtc: string; isDeleted: boolean };
type Day = { date: string; storedXp: number; expectedXp: number; storedLessons: number; expectedLessons: number; cardsReviewed: number };
type Week = { id: string; weekKey: string; tier: number; groupNumber: number; storedXp: number; expectedXp: number; storedRank: number | null;
  expectedRank: number | null; storedOutcome: string; expectedOutcome: string; storedCoins: number; expectedCoins: number; storedGems: number;
  expectedGems: number; rewardClaimed: boolean; isDisqualified: boolean; isFinalized: boolean; canRepair: boolean };
type Snapshot = { version: string; timeZoneId: string; storedTotalXp: number; expectedTotalXp: number; lessonXp: number; practiceXp: number;
  today: string; todayXp: number; expectedTodayXp: number; sessionCount: number; currentStreak: number; longestStreak: number; days: Day[]; weeks: Week[] };
type Preview = { before: Snapshot; after: Snapshot; beforeSession: Session | null; afterSession: Session | null; hasChanges: boolean };
type Editing = { snapshot: Snapshot; session?: Session };
const base = (id: string) => `api/admin/users/${id}/profile/progress`;

export function UserProgress({ id, onAudit }: { id: string; onAudit: () => void }) {
  const t = useTranslations("admin.progress");
  const fmt = useFmt();
  const { values, page, set } = useUrlState({ progressView: "sessions", progressKind: "all", progressStatus: "active", progressFrom: "", progressTo: "" });
  const view = values.progressView === "days" || values.progressView === "weeks" ? values.progressView : "sessions";
  const kind = values.progressKind === "lesson" || values.progressKind === "practice" ? values.progressKind : "all";
  const status = values.progressStatus === "all" || values.progressStatus === "deleted" ? values.progressStatus : "active";
  const [editing, setEditing] = React.useState<Editing | null>(null);
  const snapshot = useQuery({ queryKey: ["user", id, "progress"], queryFn: ({ signal }) => apiFetch<Snapshot>(base(id), { signal }), refetchInterval: 10_000 });
  const sessions = useQuery({ queryKey: ["user", id, "progress-sessions", page, kind, status, values.progressFrom, values.progressTo], enabled: view === "sessions",
    queryFn: ({ signal }) => apiFetch<PagedResult<Session>>(`${base(id)}/sessions?${new URLSearchParams({ page: String(page), pageSize: "20", kind, status,
      ...(values.progressFrom ? { from: values.progressFrom } : {}), ...(values.progressTo ? { to: values.progressTo } : {}) })}`, { signal }) });
  return <div className="space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <p className="max-w-3xl text-sm leading-relaxed text-[var(--web-soft)]">{t("hint")}</p>
      <div className="flex flex-wrap gap-2">
        <Button size="sm" variant="outline" onClick={onAudit}>{t("history")}</Button>
        <Button size="sm" variant="outline" disabled={snapshot.isFetching || sessions.isFetching} onClick={() => { void snapshot.refetch(); if (view === "sessions") void sessions.refetch(); }}>{t("reload")}</Button>
        <Button size="sm" disabled={!snapshot.data || snapshot.isFetching} onClick={() => setEditing({ snapshot: snapshot.data! })}>{t("reconcile")}</Button>
      </div>
    </div>
    <QueryView query={snapshot}>{(s) => <>
      <dl className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Stat label={t("total")} value={fmt.num(s.storedTotalXp)} note={t("expected", { count: s.expectedTotalXp })} />
        <Stat label={t("today", { date: fmt.date(s.today) })} value={fmt.num(s.todayXp)} note={t("expected", { count: s.expectedTodayXp })} />
        <Stat label={t("lessonXp")} value={fmt.num(s.lessonXp)} note={t("practiceXp", { count: s.practiceXp })} />
        <Stat label={t("sessions")} value={fmt.num(s.sessionCount)} note={t("timezone", { zone: s.timeZoneId })} />
      </dl>
      <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t("rules")}</p>
      <Field label={t("view")}><Select value={view} onChange={(e) => set({ progressView: e.target.value })}>
        {(["sessions", "days", "weeks"] as const).map((v) => <option key={v} value={v}>{t(v)}</option>)}
      </Select></Field>
      {view === "days" && <DataTable label={t("days")} query={snapshot} rows={s.days.slice((page - 1) * 20, page * 20)} rowKey={(r) => r.date} empty={{ title: t("empty") }}
        paging={{ page, pages: Math.ceil(s.days.length / 20), total: s.days.length, onPage: (page) => set({ page }) }} columns={[
          { key: "date", header: t("date"), cell: (r) => fmt.date(r.date) },
          { key: "stored", header: t("storedXp"), right: true, cell: (r) => fmt.num(r.storedXp) },
          { key: "expected", header: t("expectedXp"), right: true, cell: (r) => fmt.num(r.expectedXp) },
          { key: "lessons", header: t("passedLessons"), cell: (r) => `${fmt.num(r.storedLessons)} / ${fmt.num(r.expectedLessons)}` },
          { key: "cards", header: t("cards"), right: true, cell: (r) => fmt.num(r.cardsReviewed) },
          { key: "status", header: t("status"), cell: (r) => <Badge tone={r.storedXp === r.expectedXp && r.storedLessons === r.expectedLessons ? "success" : "warning"}>{t(r.storedXp === r.expectedXp && r.storedLessons === r.expectedLessons ? "matched" : "mismatch")}</Badge> },
        ]} />}
      {view === "weeks" && <>
        <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t("leagueHint")}</p>
        <Link href="/admin/league" className="inline-block text-sm font-bold text-[var(--web-link)] hover:underline">{t("leaguePage")}</Link>
        <DataTable label={t("weeks")} query={snapshot} rows={s.weeks.slice((page - 1) * 20, page * 20)} rowKey={(r) => r.id} empty={{ title: t("empty") }}
          paging={{ page, pages: Math.ceil(s.weeks.length / 20), total: s.weeks.length, onPage: (page) => set({ page }) }} columns={[
            { key: "week", header: t("week"), cell: (r) => <><p className="font-bold">{r.weekKey}</p><p className="text-[13px] text-[var(--web-soft)]">{t("group", { count: r.groupNumber })}</p></> },
            { key: "xp", header: t("storedExpectedXp"), cell: (r) => `${fmt.num(r.storedXp)} / ${fmt.num(r.expectedXp)}` },
            { key: "rank", header: t("storedExpectedRank"), cell: (r) => `${r.storedRank ?? "—"} / ${r.expectedRank ?? "—"}` },
            { key: "outcome", header: t("outcome"), cell: (r) => <><p>{outcome(t, r.storedOutcome)}</p><p className="text-[13px] text-[var(--web-soft)]">{t("projected", { value: outcome(t, r.expectedOutcome) })}</p></> },
            { key: "reward", header: t("reward"), cell: (r) => <><p>{t("coinsGems", { coins: r.storedCoins, gems: r.storedGems })}</p><p className="text-[13px] text-[var(--web-soft)]">{t("projected", { value: t("coinsGems", { coins: r.expectedCoins, gems: r.expectedGems }) })}</p></> },
            { key: "status", header: t("status"), cell: (r) => <div className="flex flex-wrap gap-1"><Badge tone={r.isFinalized ? "neutral" : "accent"}>{t(r.isFinalized ? "finalized" : "open")}</Badge>{r.rewardClaimed && <Badge>{t("claimed")}</Badge>}{r.isDisqualified && <Badge tone="warning">{t("disqualified")}</Badge>}{(r.storedXp !== r.expectedXp || r.canRepair || (r.isFinalized && (r.storedRank !== r.expectedRank || r.storedOutcome !== r.expectedOutcome || r.storedCoins !== r.expectedCoins || r.storedGems !== r.expectedGems))) && <Badge tone="warning">{t("mismatch")}</Badge>}</div> },
          ]} />
      </>}
    </>}</QueryView>
    {view === "sessions" && <>
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <Field label={t("kind")}><Select value={kind} onChange={(e) => set({ progressKind: e.target.value })}>{(["all", "lesson", "practice"] as const).map((k) => <option key={k} value={k}>{t(k)}</option>)}</Select></Field>
        <Field label={t("status")}><Select value={status} onChange={(e) => set({ progressStatus: e.target.value })}>{(["active", "all", "deleted"] as const).map((k) => <option key={k} value={k}>{t(k)}</option>)}</Select></Field>
        <Field label={t("fromUtc")}><Input type="date" value={values.progressFrom} onChange={(e) => set({ progressFrom: e.target.value })} /></Field>
        <Field label={t("toUtc")}><Input type="date" value={values.progressTo} onChange={(e) => set({ progressTo: e.target.value })} /></Field>
      </div>
      <DataTable label={t("sessions")} query={sessions} rows={sessions.data?.items} rowKey={(r) => `${r.kind}-${r.id}`} empty={{ title: t("empty") }}
        paging={{ page, pages: sessions.data?.totalPages ?? 0, total: sessions.data?.totalCount ?? 0, onPage: (page) => set({ page }) }} columns={[
          { key: "name", header: t("source"), cell: (r) => <><p className="font-bold break-words">{r.name || t(r.kind === "lesson" ? "unavailableLesson" : "practice")}</p><p className="text-[13px] text-[var(--web-soft)]">{t(r.kind)} · {r.id}</p></> },
          { key: "result", header: t("result"), cell: (r) => <><p>{t("correct", { correct: r.correctCount, count: r.totalQuestions })}</p><Badge tone={r.isDeleted ? "neutral" : r.isPassed ? "success" : "warning"}>{t(r.isDeleted ? "deleted" : r.isPassed ? "passed" : "failed")}</Badge></> },
          { key: "xp", header: t("xp"), right: true, cell: (r) => fmt.num(r.xpAwarded) },
          { key: "duration", header: t("duration"), right: true, cell: (r) => t("seconds", { count: r.durationSeconds }) },
          { key: "at", header: t("completed"), cell: (r) => <><p>{fmt.dateTime(r.completedAtUtc)}</p><p className="text-[13px] text-[var(--web-soft)]">{t("received", { date: fmt.dateTime(r.receivedAtUtc) })}</p></> },
        ]} actions={(session) => <Button size="sm" variant="outline" disabled={session.isDeleted || !snapshot.data || snapshot.isFetching} onClick={() => setEditing({ snapshot: snapshot.data!, session })}>{t("correctXp")}</Button>} />
    </>}
    <ProgressDialog key={`${id}-${editing?.snapshot.version}-${editing?.session?.id}-${editing?.session?.kind}`} id={id} editing={editing} onClose={() => setEditing(null)} />
  </div>;
}

function outcome(t: ReturnType<typeof useTranslations<"admin.progress">>, value: string) {
  return value === "Pending" ? t("pending") : value === "Promoted" ? t("promoted") : value === "Demoted" ? t("demoted") : value === "Disqualified" ? t("disqualified") : t("stayed");
}

function ProgressDialog({ id, editing, onClose }: { id: string; editing: Editing | null; onClose: () => void }) {
  const t = useTranslations("admin.progress");
  const common = useTranslations("common");
  const fmt = useFmt();
  const errorText = useErrorText();
  const [xp, setXp] = React.useState(String(editing?.session?.xpAwarded ?? 0));
  const [reason, setReason] = React.useState("");
  const [preview, setPreview] = React.useState<Preview | null>(null);
  const [previewing, setPreviewing] = React.useState(false);
  const [error, setError] = React.useState("");
  const amount = Number(xp);
  const session = editing?.session;
  const badXp = !!session && (!xp || !Number.isSafeInteger(amount) || amount < 0 || amount > 10000);
  const ready = !badXp && reason.trim().length >= 5 && reason.trim().length <= 300;
  const key = useOnceKey(id, session?.kind, session?.id, editing?.snapshot.version, session ? amount : null, reason.trim());
  const request = { kind: session?.kind ?? "reconcile", sessionId: session?.id ?? null, xpAwarded: session ? amount : null,
    reason: reason.trim(), idempotencyKey: key, version: editing?.snapshot.version };
  async function inspect() {
    if (!ready || previewing) return;
    setPreviewing(true); setError(""); setPreview(null);
    try { setPreview(await sendJson<Preview>(`${base(id)}/preview`, "POST", request)); }
    catch (e) { setError(errorText(e)); }
    finally { setPreviewing(false); }
  }
  const days = preview?.after.days.filter((d) => d.storedXp !== d.expectedXp || d.storedLessons !== d.expectedLessons) ?? [];
  const weeks = preview?.after.weeks.filter((w) => w.canRepair || w.storedXp !== w.expectedXp || (w.isFinalized && (w.storedRank !== w.expectedRank || w.storedCoins !== w.expectedCoins || w.storedGems !== w.expectedGems || w.storedOutcome !== w.expectedOutcome))) ?? [];
  return <FormDialog open={editing !== null} onClose={onClose} title={t(session ? "correctXp" : "reconcile")} submit={t("confirm")} wide danger={!!session && amount < session.xpAwarded}
    disabled={!ready || previewing || !preview?.hasChanges} refresh={["user", "users", "audit", "league", "analytics", "support"]} done={t("saved")}
    run={() => sendJson(`${base(id)}/apply`, "POST", request)}>
    <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t("changeHint")}</p>
    {session && <><p className="break-words text-sm font-bold">{session.name || t(session.kind)} · {session.id}</p>
      <Field label={t("newXp")} hint={t("xpHint")} error={badXp && t("badXp")}><Input type="number" min={0} max={10000} step={1} disabled={previewing} value={xp} onChange={(e) => { setXp(e.target.value); setPreview(null); }} /></Field></>}
    <Field label={common("reason")} hint={t("reasonHint")}><Textarea maxLength={300} disabled={previewing} value={reason} onChange={(e) => { setReason(e.target.value); setPreview(null); }} /></Field>
    <Button variant="outline" disabled={!ready || previewing} onClick={() => void inspect()}>{t(previewing ? "previewing" : "preview")}</Button>
    {error && <ErrorNote>{error}</ErrorNote>}
    {preview && <section aria-label={t("preview")} aria-live="polite" className="space-y-3 rounded-xl border border-[var(--border-subtle)] p-4 text-sm">
      <p className="font-bold">{t("totalChange", { before: preview.before.storedTotalXp, after: preview.after.expectedTotalXp })}</p>
      {preview.beforeSession && <p>{t("sourceChange", { before: preview.beforeSession.xpAwarded, after: preview.afterSession!.xpAwarded })}</p>}
      {!preview.hasChanges && <p>{t("unchanged")}</p>}
      <div className="max-h-64 space-y-2 overflow-y-auto">
        {days.map((d) => <p key={d.date}>{fmt.date(d.date)}: {t("xpChange", { before: d.storedXp, after: d.expectedXp })}; {t("lessonChange", { before: d.storedLessons, after: d.expectedLessons })}</p>)}
        {weeks.map((w) => <div key={w.id}><p>{w.weekKey}: {t("xpChange", { before: w.storedXp, after: w.expectedXp })} — {t(w.canRepair ? "willRepair" : "frozen")}</p>{w.isFinalized && <p className="text-[var(--web-soft)]">{t("rankChange", { before: w.storedRank ?? "—", after: w.expectedRank ?? "—" })}; {t("rewardChange", { coins: w.expectedCoins - w.storedCoins, gems: w.expectedGems - w.storedGems })}</p>}</div>)}
      </div>
      <p className="leading-relaxed text-[var(--web-soft)]">{t("preserved")}</p>
    </section>}
  </FormDialog>;
}
