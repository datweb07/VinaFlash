"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { type Column, DataTable, QueryView } from "@/components/ui/data-table";
import { Badge, Card, Select } from "@/components/ui/primitives";
import { Stat } from "@/components/ui/stat";
import { TabPanel, Tabs } from "@/components/ui/tabs";
import { Link } from "@/i18n/navigation";
import { apiFetch } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import type {
  AdminUserProfile, PagedResult, UserActivityEntry, UserAiReportEntry, UserAuditEntry, UserEnergyEntry,
  UserInventoryEntry, UserLearningEntry, UserNotificationEntry, UserPlanPeriod, UserReportEntry, UserWalletEntry,
} from "@/lib/types";
import { useUrlState } from "@/lib/use-url-state";
import { UserRestrictions } from "./user-restrictions";

const TABS = ["restrictions", "wallet", "plan", "energy", "inventory", "learning", "reports", "notifications", "audit"] as const;
type ProfileTab = Exclude<(typeof TABS)[number], "restrictions">;
type HistoryView = "attempts" | "activity" | "received" | "sent" | "aiReports";
const ENDPOINTS = { wallet: "wallet-transactions", plan: "plan-periods", energy: "energy-transactions", inventory: "inventory", learning: "learning", reports: "reports", notifications: "notifications", audit: "audit" } as const;
const base = (id: string) => `api/admin/users/${id}/profile`;
const textClass = "max-w-lg whitespace-pre-wrap break-words text-[13px] text-[var(--web-soft)]";

export function UserProfile({ id }: { id: string }) {
  const t = useTranslations("admin.userProfile");
  const { values, page, set } = useUrlState({ tab: "learning", view: "" });
  const tab = TABS.find((key) => key === values.tab) ?? "learning";
  const view: HistoryView = tab === "learning" ? (values.view === "activity" ? "activity" : "attempts") : values.view === "sent" || values.view === "aiReports" ? values.view : "received";
  const snapshot = useQuery({ queryKey: ["user", id, "profile"], queryFn: ({ signal }) => apiFetch<AdminUserProfile>(base(id), { signal }) });
  const props = { id, page, onPage: (next: number) => set({ page: next }) };
  return (
    <>
      <Card title={t("summary")} hint={t("serverOnly")}>
        <QueryView query={snapshot}>
          {(s) => <Summary data={s} />}
        </QueryView>
      </Card>
      <Tabs id="user-profile" label={t("title")} items={TABS.map((key) => ({ key, label: t(key) }))} value={tab} onChange={(key) => set({ tab: key, view: "" })} />
      <TabPanel id="user-profile" value={tab}>
        <Card title={t(tab)} hint={tab === "audit" ? t("auditHint") : tab === "notifications" ? t("pushHint") : undefined} action={
          tab === "learning" || tab === "reports" ? (
            <div className="flex flex-wrap items-center gap-3">
              {tab === "reports" && <Link href="/admin/moderation" className="text-sm font-bold text-[var(--web-link)] hover:underline">{t("moderation")}</Link>}
              <Select aria-label={t("view")} value={view} onChange={(e) => set({ view: e.target.value })} className="h-9 w-auto max-w-full">
                {(tab === "learning" ? (["attempts", "activity"] as const) : (["received", "sent", "aiReports"] as const)).map((key) => <option key={key} value={key}>{t(key)}</option>)}
              </Select>
            </div>
          ) : undefined
        }>
          {tab === "restrictions" ? <UserRestrictions {...props} /> : <History key={`${id}-${tab}-${view}`} {...props} tab={tab} view={view} now={snapshot.data?.serverUtc} />}
        </Card>
      </TabPanel>
    </>
  );
}

function Summary({ data: s }: { data: AdminUserProfile }) {
  const t = useTranslations("admin.userProfile");
  const fmt = useFmt();
  const welcome = s.energy?.welcomeUntilUtc && new Date(s.energy.welcomeUntilUtc).getTime() > new Date(s.serverUtc).getTime();
  const tier = s.plan.tier === 2 ? "2" : s.plan.tier === 1 ? "1" : "0";
  return (
    <>
      <dl className="grid gap-x-6 gap-y-5 sm:grid-cols-2 lg:grid-cols-4">
        <Stat label={t("coins")} value={s.wallet ? fmt.num(s.wallet.coins) : t("uninitialized")} note={!s.wallet ? t("noWallet") : undefined} />
        <Stat label={t("gems")} value={s.wallet ? fmt.num(s.wallet.gems) : t("uninitialized")} />
        <Stat label={t("plan")} value={t(`tiers.${tier}`)} note={s.plan.endsAtUtc ? t("ends", { date: fmt.dateTime(s.plan.endsAtUtc) }) : undefined} />
        <Stat label={t("energy")} value={!s.energyRules.enabled ? t("energyOff") : s.plan.unlimitedEnergy || welcome ? t("unlimited") : s.energy ? `${fmt.num(s.energy.balance)} / ${fmt.num(s.energyRules.max)}` : t("uninitialized")}
          note={s.energy ? t("storedEnergy", { balance: fmt.num(s.energy.balance), max: fmt.num(s.energyRules.max) }) : t("noEnergy")} />
      </dl>
      <div className="mt-4 flex flex-wrap gap-x-6 gap-y-2 text-sm text-[var(--web-soft)]">
        {s.username && <span>{t("username")}: <span className="font-semibold text-[var(--text-primary)]">{s.username}</span></span>}
        {s.plan.isTrial && <Badge tone="accent">{t("trial")}</Badge>}
        {welcome && <span>{t("welcome", { date: fmt.dateTime(s.energy!.welcomeUntilUtc) })}</span>}
        {s.energy && <span>{t("refilled", { date: fmt.date(s.energy.refilledOn) })}</span>}
        {s.lockReason && <span className="break-words">{t("lockReason")}: {s.lockReason}</span>}
        {s.lockoutEnd && new Date(s.lockoutEnd).getTime() > new Date(s.serverUtc).getTime() && <span>{t("lockedUntil", { date: fmt.dateTime(s.lockoutEnd) })}</span>}
      </div>
      <p className="mt-2 text-[13px] text-[var(--web-soft)]">{t("energyHint")}</p>
    </>
  );
}

function HistoryTable<T extends { id: string }>({ id, section, title, page, onPage, columns, direction, empty }: {
  id: string; section: string; title: string; page: number; onPage: (page: number) => void; columns: Column<T>[]; direction?: string; empty: string;
}) {
  const query = useQuery({
    queryKey: ["user", id, "profile", section, page, direction],
    queryFn: ({ signal }) => apiFetch<PagedResult<T>>(`${base(id)}/${section}?page=${page}&pageSize=20${direction ? `&direction=${direction}` : ""}`, { signal }),
  });
  return <DataTable label={title} query={query} rows={query.data?.items} rowKey={(r) => r.id} columns={columns} empty={{ title: empty }}
    paging={{ page, pages: query.data?.totalPages ?? 0, total: query.data?.totalCount ?? 0, onPage }} />;
}

function History({ id, tab, view, page, onPage, now }: { id: string; tab: ProfileTab; view: HistoryView; page: number; onPage: (page: number) => void; now?: string }) {
  const t = useTranslations("admin.userProfile");
  const users = useTranslations("admin.users");
  const mod = useTranslations("admin.moderation");
  const fmt = useFmt();
  const labels = useLabels();
  const label = (group: "tiers" | "sources" | "categories" | "walletReasons" | "energyReasons" | "notificationCategories", code: string | number) => {
    const key = `${group}.${code}` as Parameters<typeof t>[0];
    return t.has(key) ? t(key) : t("unknown");
  };
  const modLabel = (group: "statuses" | "reasons" | "aiReasons" | "aiSources", code: string) => {
    const key = `${group}.${code}` as Parameters<typeof mod>[0];
    return mod.has(key) ? mod(key) : t("unknown");
  };
  const at = (date: string) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(date)}</span>;
  const signed = (amount: number) => <span className={amount < 0 ? "text-[var(--web-danger-text)]" : "text-[var(--web-link)]"}>{amount > 0 ? "+" : ""}{fmt.num(amount)}</span>;
  const person = (userId: string, name: string) => name ? <Link href={`/admin/users/${userId}`} className="font-bold text-[var(--web-link)] hover:underline">{name}</Link> : t("unknownUser");
  const status = (value: string) => <Badge tone={value === "Open" ? "warning" : "neutral"}>{modLabel("statuses", value)}</Badge>;
  const common = { id, page, onPage, section: ENDPOINTS[tab], title: t(tab), empty: t("noHistory") };
  switch (tab) {
    case "wallet": return <HistoryTable<UserWalletEntry> {...common} title={t("walletHistory")} columns={[
      { key: "reason", header: t("reason"), cell: (r) => <><p>{label("walletReasons", r.reason)}</p>{r.note && <p className={textClass}>{r.note}</p>}</> },
      { key: "currency", header: t("category"), cell: (r) => t(r.currency === 1 ? "gems" : "coins") },
      { key: "amount", header: t("amount"), right: true, cell: (r) => signed(r.amount) },
      { key: "balance", header: t("balanceAfter"), right: true, cell: (r) => fmt.num(r.balanceAfter) },
      { key: "at", header: t("when"), cell: (r) => at(r.createdAt) },
    ]} />;
    case "energy": return <HistoryTable<UserEnergyEntry> {...common} title={t("energyHistory")} columns={[
      { key: "reason", header: t("reason"), cell: (r) => <><p>{label("energyReasons", r.reason)}</p>{r.note && <p className={textClass}>{r.note}</p>}</> },
      { key: "amount", header: t("amount"), right: true, cell: (r) => signed(r.amount) },
      { key: "balance", header: t("balanceAfter"), right: true, cell: (r) => fmt.num(r.balanceAfter) },
      { key: "at", header: t("when"), cell: (r) => at(r.createdAt) },
    ]} />;
    case "plan": return <HistoryTable<UserPlanPeriod> {...common} title={t("planHistory")} columns={[
      { key: "tier", header: t("plan"), cell: (r) => <><p className="font-bold">{label("tiers", r.tier)}</p>{r.note && <p className={textClass}>{r.note}</p>}</> },
      { key: "source", header: t("source"), cell: (r) => label("sources", r.source) },
      { key: "starts", header: t("starts"), cell: (r) => at(r.startsAtUtc) },
      { key: "ends", header: t("endDate"), cell: (r) => at(r.endsAtUtc) },
      { key: "status", header: t("status"), cell: (r) => {
        const state = r.revokedAtUtc ? "revoked" : new Date(r.startsAtUtc).getTime() > new Date(now ?? Date.now()).getTime() ? "scheduled" : new Date(r.endsAtUtc).getTime() <= new Date(now ?? Date.now()).getTime() ? "ended" : "active";
        return <><Badge tone={state === "active" ? "success" : "neutral"}>{t(state)}</Badge>{r.revokedAtUtc && <p className={textClass}>{t("revokedAt", { date: fmt.dateTime(r.revokedAtUtc) })}</p>}</>;
      } },
    ]} />;
    case "inventory": return <HistoryTable<UserInventoryEntry> {...common} empty={t("noInventory")} columns={[
      { key: "name", header: t("item"), cell: (r) => <><p className="font-bold break-words">{r.name || t("unavailableItem")}</p>{!r.shopItemActive && <span className={textClass}>{t("shopHidden")}</span>}</> },
      { key: "category", header: t("category"), cell: (r) => label("categories", r.category) },
      { key: "quantity", header: t("quantity"), right: true, cell: (r) => fmt.num(r.quantity) },
      { key: "expiry", header: t("expiry"), cell: (r) => r.expiresAtUtc ? at(r.expiresAtUtc) : t("noExpiry") },
      { key: "status", header: t("status"), cell: (r) => {
        const expired = r.expiresAtUtc && new Date(r.expiresAtUtc).getTime() <= new Date(now ?? Date.now()).getTime();
        return <Badge tone={expired ? "neutral" : "success"}>{t(expired ? "expired" : "available")}</Badge>;
      } },
    ]} />;
    case "learning": return view === "activity" ? <HistoryTable<UserActivityEntry> {...common} section="activity" title={t("activity")} columns={[
      { key: "day", header: t("day"), cell: (r) => fmt.date(r.date) },
      { key: "xp", header: t("xp"), right: true, cell: (r) => fmt.num(r.xpEarned) },
      { key: "lessons", header: t("lessons"), right: true, cell: (r) => fmt.num(r.lessonsCompleted) },
      { key: "cards", header: t("reviews"), right: true, cell: (r) => fmt.num(r.cardsReviewed) },
    ]} /> : <HistoryTable<UserLearningEntry> {...common} title={t("attempts")} columns={[
      { key: "lesson", header: t("lesson"), cell: (r) => <span className="font-bold break-words">{r.lessonTitle || t("unavailableLesson")}</span> },
      { key: "result", header: t("result"), cell: (r) => <Badge tone={r.isPassed ? "success" : "warning"}>{users(r.isPassed ? "passed" : "notPassed")}</Badge> },
      { key: "correct", header: t("correct"), right: true, cell: (r) => users("correctOf", { correct: r.correctCount, total: r.totalQuestions }) },
      { key: "xp", header: t("xp"), right: true, cell: (r) => fmt.num(r.xpAwarded) },
      { key: "duration", header: t("duration"), right: true, cell: (r) => t("seconds", { count: r.durationSeconds }) },
      { key: "at", header: t("when"), cell: (r) => at(r.completedAt) },
    ]} />;
    case "reports": return view === "aiReports" ? <HistoryTable<UserAiReportEntry> {...common} section="ai-reports" title={t("aiReports")} empty={t("noReports")} columns={[
      { key: "text", header: t("message"), cell: (r) => <><p className="max-w-lg whitespace-pre-wrap break-words">{r.aiText}</p>{r.askedText && <p className={textClass}>{mod("aiAsked", { text: r.askedText })}</p>}</> },
      { key: "source", header: t("source"), cell: (r) => modLabel("aiSources", r.source) },
      { key: "reason", header: t("reason"), cell: (r) => modLabel("aiReasons", r.reason) },
      { key: "status", header: t("status"), cell: (r) => <>{status(r.status)}{r.reviewedAtUtc && <p className={textClass}>{t("reviewed", { date: fmt.dateTime(r.reviewedAtUtc) })}</p>}</> },
      { key: "at", header: t("when"), cell: (r) => at(r.createdAt) },
    ]} /> : <HistoryTable<UserReportEntry> {...common} direction={view} title={t(view)} empty={t("noReports")} columns={[
      { key: "person", header: t("person"), cell: (r) => view === "sent" ? person(r.reportedUserId, r.reportedName) : person(r.reporterUserId, r.reporterName) },
      { key: "reason", header: t("reason"), cell: (r) => <><p>{modLabel("reasons", r.reason)}</p>{r.details && <p className={textClass}>{r.details}</p>}</> },
      { key: "status", header: t("status"), cell: (r) => <>{status(r.status)}{r.reviewedAtUtc && <p className={textClass}>{t("reviewed", { date: fmt.dateTime(r.reviewedAtUtc) })}</p>}</> },
      { key: "at", header: t("when"), cell: (r) => at(r.createdAt) },
    ]} />;
    case "notifications": return <HistoryTable<UserNotificationEntry> {...common} empty={t("noNotifications")} columns={[
      { key: "message", header: t("message"), cell: (r) => <><p className="max-w-lg break-words font-bold">{r.title}</p><p className={textClass}>{r.body}</p></> },
      { key: "category", header: t("category"), cell: (r) => label("notificationCategories", r.category) },
      { key: "read", header: t("inbox"), cell: (r) => <Badge tone={r.readAtUtc ? "neutral" : "accent"}>{r.readAtUtc ? t("read", { date: fmt.dateTime(r.readAtUtc) }) : t("unread")}</Badge> },
      { key: "push", header: t("push"), cell: (r) => <Badge tone={r.wasDeliveredPush ? "success" : "neutral"}>{t(r.wasDeliveredPush ? "pushAccepted" : "pushNotSent")}</Badge> },
      { key: "at", header: t("when"), cell: (r) => at(r.sentAtUtc) },
    ]} />;
    case "audit": return <HistoryTable<UserAuditEntry> {...common} empty={t("noAudit")} columns={[
      { key: "action", header: t("action"), cell: (r) => <><p className="font-bold">{labels.auditAction(r.action)}</p><p className={textClass}>{labels.entity(r.entityType)}</p></> },
      { key: "details", header: t("details"), cell: (r) => <dl className="max-w-lg space-y-1">{labels.details(r.metadataJson).map((d, i) => <div key={`${d.label}-${i}`} className="break-words text-[13px]"><dt className="inline text-[var(--web-soft)]">{d.label}: </dt><dd className="inline">{d.value}</dd></div>)}</dl> },
      { key: "actor", header: t("actor"), cell: (r) => person(r.actorUserId, r.actorName) },
      { key: "at", header: t("when"), cell: (r) => at(r.createdAt) },
    ]} />;
  }
}
