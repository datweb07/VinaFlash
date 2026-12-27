"use client";

import * as React from "react";
import { useParams } from "next/navigation";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { useUserActions } from "@/components/admin/user-actions";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { FormDialog, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, Card, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { Stat } from "@/components/ui/stat";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import type { AdminUserDetail } from "@/lib/types";

export default function UserDetailPage() {
  const { id } = useParams<{ id: string }>();
  const t = useTranslations("admin.users");
  const fmt = useFmt();
  const labels = useLabels();
  const act = useUserActions();
  const [giving, setGiving] = React.useState<"plan" | "energy" | null>(null);
  const query = useQuery({ queryKey: ["user", id], queryFn: () => apiFetch<AdminUserDetail>(`api/admin/users/${id}`) });

  return (
    <QueryView query={query} rows={8}>
      {(u) => {
        const admin = u.roles.includes("Admin");
        return (
          <>
            <PageHead
              title={u.displayName} hint={u.email}
              action={
                <>
                  <Button size="sm" variant="outline" onClick={() => setGiving("plan")}>{t("givePlan")}</Button>
                  <RowMenu name={u.displayName} items={[
                    { label: t("adjustEnergy"), onSelect: () => setGiving("energy") },
                    { label: t("signOut"), onSelect: () => act.signOut(u) },
                    admin ? { label: t("demote"), danger: true, onSelect: () => act.demote(u) } : { label: t("promote"), danger: true, onSelect: () => act.promote(u) },
                    u.isLocked ? { label: t("unlock"), onSelect: () => act.unlock(u) } : { label: t("lock"), danger: true, onSelect: () => act.lock(u) },
                  ]} />
                </>
              }
            />
            <div className="flex flex-wrap gap-2">
              <Badge tone={u.isLocked ? "error" : "success"}>{u.isLocked ? t("lockedNow") : t("active")}</Badge>
              {admin && <Badge tone="accent">{labels.role("Admin")}</Badge>}
            </div>
            <Card>
              <dl className="grid gap-x-6 gap-y-5 sm:grid-cols-2 lg:grid-cols-4">
                <Stat label={t("totalXp")} value={fmt.num(u.totalXp)} note={t("dailyGoal", { xp: fmt.num(u.dailyGoalXp) })} />
                <Stat label={t("streak")} value={t("days", { count: u.currentStreak })} note={t("longest", { count: u.longestStreak })} />
                <Stat label={t("lessonsDone")} value={fmt.num(u.completedLessonsCount)} note={t("joined", { date: fmt.date(u.createdAt) })} />
                <Stat label={t("cards")} value={fmt.num(u.totalCardsCount)} note={t("cardsNote", { decks: u.totalDecksCount, reviews: u.totalReviewsCount })} />
              </dl>
            </Card>
            <Card title={t("recent")}>
              <DataTable label={t("recent")} query={query} rows={u.recentAttempts} rowKey={(a) => a.id} empty={{ title: t("noAttempts") }} columns={[
                { key: "lesson", header: t("lesson"), cell: (a) => <span className="font-bold">{a.lessonTitle}</span> },
                { key: "result", header: t("result"), cell: (a) => <Badge tone={a.isPassed ? "success" : "warning"}>{a.isPassed ? t("passed") : t("notPassed")}</Badge> },
                { key: "correct", header: t("correct"), right: true, sort: (a) => a.correctCount / Math.max(1, a.totalQuestions), cell: (a) => t("correctOf", { correct: a.correctCount, total: a.totalQuestions }) },
                { key: "xp", header: t("xpGot"), right: true, sort: (a) => a.xpAwarded, cell: (a) => fmt.num(a.xpAwarded) },
                { key: "at", header: t("when"), sort: (a) => a.completedAt, cell: (a) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(a.completedAt)}</span> },
              ]} />
            </Card>
            <GiveDialog key={giving ?? ""} kind={giving} user={u} onClose={() => setGiving(null)} />
          </>
        );
      }}
    </QueryView>
  );
}

function GiveDialog({ kind, user, onClose }: { kind: "plan" | "energy" | null; user: AdminUserDetail; onClose: () => void }) {
  const t = useTranslations("admin.users");
  const common = useTranslations("common");
  const [tier, setTier] = React.useState("1");
  const [days, setDays] = React.useState("30");
  const [energy, setEnergy] = React.useState("15");
  const [reason, setReason] = React.useState("");
  const key = useOnceKey(kind, tier, days, energy, reason);
  const plan = kind === "plan";
  const amount = Number(plan ? days : energy);
  const bad = !Number.isInteger(amount) || amount === 0 || (plan ? amount < 1 || amount > 3650 : Math.abs(amount) > 1000);
  return (
    <FormDialog
      open={kind !== null} onClose={onClose} title={t(plan ? "givePlanTitle" : "adjustEnergyTitle", { name: user.displayName })} submit={t(plan ? "givePlan" : "adjustEnergy")}
      disabled={bad || reason.trim().length < 5} refresh={["user"]} done={plan ? t("planGiven", { plan: tier === "2" ? "Max" : "Pro", name: user.displayName, count: amount }) : t("energyAdjusted", { name: user.displayName })}
      run={() => sendJson(`api/admin/plans/users/${user.id}/${plan ? "grant" : "energy"}`, "POST", { ...(plan ? { tier: Number(tier), days: amount } : { amount }), reason: reason.trim(), idempotencyKey: key })}
    >
      {plan ? (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label={t("plan")}><Select value={tier} onChange={(e) => setTier(e.target.value)}><option value="1">Pro</option><option value="2">Max</option></Select></Field>
          <Field label={t("dayCount")} error={bad && t("dayRange")}><Input type="number" min={1} max={3650} value={days} onChange={(e) => setDays(e.target.value)} /></Field>
        </div>
      ) : (
        <Field label={t("energyAmount")} hint={t("energyHint")} error={bad && t("energyRange")}><Input type="number" min={-1000} max={1000} value={energy} onChange={(e) => setEnergy(e.target.value)} /></Field>
      )}
      <Field label={common("reason")} hint={common("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}
