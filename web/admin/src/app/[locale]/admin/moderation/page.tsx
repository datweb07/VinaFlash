"use client";

import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable } from "@/components/ui/data-table";
import { useAsk } from "@/components/ui/dialog";
import { Badge, Button, Card, Select } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { Link } from "@/i18n/navigation";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useUrlState } from "@/lib/use-url-state";

interface Report { id: string; reporterName: string; reportedUserId: string; reportedName: string; reportedLocked: boolean; reason: string; details?: string | null; status: string; createdAt: string }
interface AiReport { id: string; userId: string; reporterName: string; source: string; reason: string; aiText: string; askedText?: string | null; status: string; createdAt: string }
interface UnusualXp { flagId: string; userId: string; displayName: string; username: string; weekKey: string; xpInWindow: number; thresholdXpPerHour: number; status: number; createdAtUtc: string }
interface Season { weekKey: string; startsAtUtc: string; endsAtUtc: string; isFinalized: boolean; finalizedAtUtc?: string | null; hasEnded: boolean; members: number }

const REASONS = ["InappropriateName", "Harassment", "Spam", "Cheating", "Other"] as const;
const STATUSES = ["Open", "Reviewed", "Dismissed", "ActionTaken"] as const;
const AI_REASONS = ["Offensive", "Harmful", "Wrong", "Other"] as const;
const AI_SOURCES = ["Bong", "Roleplay", "Explanation"] as const;
const XP_STATUSES = ["waiting", "fine", "removed"] as const;
const known = <T extends string>(list: readonly T[], value: string, fallback: T) => list.find((x) => x === value) ?? fallback;

export default function ModerationPage() {
  const t = useTranslations("admin.moderation");
  return (
    <>
      <PageHead title={t("title")} />
      <Reports />
      <AiReports />
      <Xp />
      <League />
    </>
  );
}

function Reports() {
  const t = useTranslations("admin.moderation");
  const fmt = useFmt();
  const ask = useAsk();
  const { values, set } = useUrlState({ status: "Open" });
  const query = useQuery({ queryKey: ["reports"], queryFn: () => apiFetch<Report[]>("api/admin/moderation/reports") });
  const rows = query.data?.filter((r) => values.status === "all" || r.status === values.status);
  const refresh = ["reports", "todo", "users"];
  const resolve = (r: Report, lock: boolean) => ask({
    title: t(lock ? "lockTitle" : "dismissTitle", { name: r.reportedName }), text: t(lock ? "lockText" : "dismissText", { name: r.reportedName }), confirm: t(lock ? "lock" : "dismiss"), danger: lock, reason: true,
    done: t(lock ? "lockDone" : "dismissDone", { name: r.reportedName }), refresh,
    run: (note) => sendJson(`api/admin/moderation/reports/${r.id}/resolve`, "POST", { resolutionStatus: lock ? 3 : 2, actionNote: note, lockReportedUser: lock, lockDays: 7 }),
  });
  const rename = (r: Report) => ask({
    title: t("renameTitle", { name: r.reportedName }), text: t("renameText"), confirm: t("rename"), danger: true, reason: true, done: t("renameDone"), refresh,
    run: (reason) => sendJson(`api/admin/moderation/users/${r.reportedUserId}/sanitize-display-name`, "POST", { reason }),
  });
  return (
    <Card title={t("reports")} action={
      <Select aria-label={t("status")} value={values.status} onChange={(e) => set({ status: e.target.value })} className="h-9 w-auto">
        {STATUSES.map((s) => <option key={s} value={s}>{t(`statuses.${s}`)}</option>)}
        <option value="all">{t("all")}</option>
      </Select>
    }>
      <DataTable label={t("reports")} query={query} rows={rows} rowKey={(r) => r.id} empty={values.status === "Open" ? { title: t("noReports"), hint: t("noReportsHint") } : { title: t("noneInStatus") }}
        columns={[
          { key: "who", header: t("reported"), sort: (r) => r.reportedName, cell: (r) => <><Link href={`/admin/users/${r.reportedUserId}`} className="font-bold text-[var(--web-link)] hover:underline">{r.reportedName}</Link> {r.reportedLocked && <Badge tone="error">{t("lockedNow")}</Badge>}</> },
          { key: "reason", header: t("reason"), cell: (r) => <><p>{t(`reasons.${known(REASONS, r.reason, "Other")}`)}</p>{r.details && <p className="max-w-md break-words text-[13px] text-[var(--web-soft)]">{r.details}</p>}</> },
          { key: "by", header: t("reporter"), cell: (r) => r.reporterName },
          { key: "status", header: t("status"), cell: (r) => <Badge tone={r.status === "Open" ? "warning" : "neutral"}>{t(`statuses.${known(STATUSES, r.status, "Reviewed")}`)}</Badge> },
          { key: "at", header: t("when"), sort: (r) => r.createdAt, cell: (r) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(r.createdAt)}</span> },
        ]}
        actions={(r) => r.status === "Open" && (
          <>
            <Button size="sm" variant="outline" onClick={() => resolve(r, false)}>{t("dismiss")}</Button>
            <RowMenu name={r.reportedName} items={[{ label: t("rename"), danger: true, onSelect: () => rename(r) }, { label: t("lock"), danger: true, onSelect: () => resolve(r, true) }]} />
          </>
        )} />
    </Card>
  );
}

function AiReports() {
  const t = useTranslations("admin.moderation");
  const fmt = useFmt();
  const ask = useAsk();
  const query = useQuery({ queryKey: ["ai-reports"], queryFn: () => apiFetch<AiReport[]>("api/admin/moderation/ai-reports") });
  const resolve = (r: AiReport, remove: boolean) => ask({
    title: t(remove ? "aiRemoveTitle" : "aiCloseTitle"), text: t(remove ? "aiRemoveText" : "aiCloseText"), confirm: t(remove ? "aiRemove" : "aiClose"), danger: remove, reason: true,
    done: t(remove ? "aiRemoveDone" : "aiCloseDone"), refresh: ["ai-reports", "todo"],
    run: (note) => sendJson(`api/admin/moderation/ai-reports/${r.id}/resolve`, "POST", { actionNote: note, removeText: remove }),
  });
  return (
    <div id="ai" className="scroll-mt-4">
      <Card title={t("ai")} hint={t("aiHint")}>
        <DataTable label={t("ai")} query={query} rows={query.data} rowKey={(r) => r.id} empty={{ title: t("noAi"), hint: t("noReportsHint") }}
          columns={[
            { key: "text", header: t("aiText"), cell: (r) => <><p className="max-w-md whitespace-pre-wrap break-words">{r.aiText}</p>{r.askedText && <p className="max-w-md break-words text-[13px] text-[var(--web-soft)]">{t("aiAsked", { text: r.askedText })}</p>}</> },
            { key: "source", header: t("aiSource"), cell: (r) => t(`aiSources.${known(AI_SOURCES, r.source, "Bong")}`) },
            { key: "reason", header: t("reason"), cell: (r) => t(`aiReasons.${known(AI_REASONS, r.reason, "Other")}`) },
            { key: "by", header: t("reporter"), cell: (r) => <Link href={`/admin/users/${r.userId}`} className="font-bold text-[var(--web-link)] hover:underline">{r.reporterName}</Link> },
            { key: "status", header: t("status"), cell: (r) => <Badge tone={r.status === "Open" ? "warning" : "neutral"}>{t(r.status === "Open" ? "statuses.Open" : r.status === "ActionTaken" ? "aiRemoved" : "statuses.Reviewed")}</Badge> },
            { key: "at", header: t("when"), sort: (r) => r.createdAt, cell: (r) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(r.createdAt)}</span> },
          ]}
          actions={(r) => r.status === "Open" && (
            <>
              <Button size="sm" variant="outline" onClick={() => resolve(r, false)}>{t("aiClose")}</Button>
              {r.source === "Explanation" && <RowMenu name={t("ai")} items={[{ label: t("aiRemove"), danger: true, onSelect: () => resolve(r, true) }]} />}
            </>
          )} />
      </Card>
    </div>
  );
}

function Xp() {
  const t = useTranslations("admin.moderation");
  const fmt = useFmt();
  const ask = useAsk();
  const query = useQuery({ queryKey: ["unusual-xp"], queryFn: () => apiFetch<UnusualXp[]>("api/admin/league/anomalies") });
  const review = (r: UnusualXp, remove: boolean) => ask({
    title: t(remove ? "removeTitle" : "fineTitle", { name: r.displayName }), text: t(remove ? "removeText" : "fineText", { week: r.weekKey }), confirm: t(remove ? "remove" : "fine"), danger: remove,
    done: t(remove ? "removeDone" : "fineDone", { name: r.displayName }), refresh: ["unusual-xp", "todo"],
    run: () => sendJson(`api/admin/league/anomalies/${r.flagId}/review`, "POST", { confirmDisqualify: remove }),
  });
  return (
    <div id="xp" className="scroll-mt-4">
      <Card title={t("xp")} hint={t("xpHint")}>
        <DataTable label={t("xp")} query={query} rows={query.data} rowKey={(r) => r.flagId} empty={{ title: t("noXp") }}
          columns={[
            { key: "who", header: t("learner"), sort: (r) => r.displayName, cell: (r) => <><Link href={`/admin/users/${r.userId}`} className="font-bold text-[var(--web-link)] hover:underline">{r.displayName}</Link><p className="text-[13px] text-[var(--web-soft)]">{r.username}</p></> },
            { key: "xp", header: t("xpPerHour"), right: true, sort: (r) => r.xpInWindow, cell: (r) => <>{fmt.num(r.xpInWindow)}<p className="text-[13px] text-[var(--web-soft)]">{t("limit", { count: fmt.num(r.thresholdXpPerHour) })}</p></> },
            { key: "week", header: t("week"), sort: (r) => r.weekKey, cell: (r) => r.weekKey },
            { key: "status", header: t("status"), cell: (r) => <Badge tone={r.status === 0 ? "warning" : "neutral"}>{t(`xpStatuses.${XP_STATUSES[r.status] ?? "waiting"}`)}</Badge> },
            { key: "at", header: t("when"), sort: (r) => r.createdAtUtc, cell: (r) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(r.createdAtUtc)}</span> },
          ]}
          actions={(r) => r.status === 0 && (
            <>
              <Button size="sm" variant="outline" onClick={() => review(r, false)}>{t("fine")}</Button>
              <RowMenu name={r.displayName} items={[{ label: t("remove"), danger: true, onSelect: () => review(r, true) }]} />
            </>
          )} />
      </Card>
    </div>
  );
}

function League() {
  const t = useTranslations("admin.moderation");
  const fmt = useFmt();
  const ask = useAsk();
  const query = useQuery({ queryKey: ["league-seasons"], queryFn: () => apiFetch<Season[]>("api/admin/league/seasons"), retry: false });
  const settle = (s: Season) => ask({
    title: t("settleTitle", { week: s.weekKey }), text: t("settleText", { count: s.members }), confirm: t("settle"), danger: true, word: t("settleWord"),
    done: t("settleDone", { week: s.weekKey }), refresh: ["league-seasons"], run: () => sendJson(`api/admin/league/settle/${encodeURIComponent(s.weekKey)}`, "POST"),
  });
  return (
    <Card title={t("league")} hint={t("leagueHint")}>
      <DataTable label={t("league")} query={query} rows={query.data} rowKey={(s) => s.weekKey} empty={{ title: t("noLeague") }}
        columns={[
          { key: "week", header: t("week"), sort: (s) => s.weekKey, cell: (s) => <><p className="font-bold">{s.weekKey}</p><p className="text-[13px] text-[var(--web-soft)]">{t("weekRange", { from: fmt.date(s.startsAtUtc), to: fmt.date(s.endsAtUtc) })}</p></> },
          { key: "members", header: t("members"), right: true, sort: (s) => s.members, cell: (s) => fmt.num(s.members) },
          { key: "status", header: t("status"), cell: (s) => <Badge tone={s.isFinalized ? "success" : s.hasEnded ? "warning" : "neutral"}>{t(s.isFinalized ? "closed" : s.hasEnded ? "waitingClose" : "running")}</Badge> },
          { key: "closed", header: t("closedAt"), cell: (s) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(s.finalizedAtUtc)}</span> },
        ]}
        actions={(s) => !s.isFinalized && s.hasEnded && <Button size="sm" variant="outline" onClick={() => settle(s)}>{t("settle")}</Button>} />
    </Card>
  );
}
