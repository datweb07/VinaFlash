"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { ChevronRight } from "lucide-react";
import { useTranslations } from "next-intl";
import { Bar, BarChart, CartesianGrid, Legend, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { useTodo } from "@/components/admin/shell";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { Badge, Card, Select } from "@/components/ui/primitives";
import { Stat } from "@/components/ui/stat";
import { Link } from "@/i18n/navigation";
import { apiFetch } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import { codeKey, toVnInput } from "@/lib/text";
import type { AnalyticsOverview, FeatureUseRow, FirstSteps, HardLessonStat } from "@/lib/types";
import { useUrlState } from "@/lib/use-url-state";

const vnDay = (offset: number) => toVnInput(new Date(Date.now() - offset * 86_400_000).toISOString()).slice(0, 10);
const AXIS = { tick: { fontSize: 12, fill: "var(--web-soft)" }, stroke: "var(--border-subtle)", tickLine: false } as const;
const TOOLTIP = {
  contentStyle: { background: "var(--dialog-surface)", border: "2px solid var(--dialog-border)", borderRadius: 12, color: "var(--text-primary)", fontSize: 13 },
  itemStyle: { color: "var(--text-primary)" },
} as const;

export default function OverviewPage() {
  const t = useTranslations("admin.overview");
  const fmt = useFmt();
  const { values, set } = useUrlState({ days: "14", chart: "lessons" });
  const days = [7, 14, 30].includes(Number(values.days)) ? Number(values.days) : 14;
  const overview = useQuery({
    queryKey: ["overview", days], placeholderData: (old) => old,
    queryFn: () => apiFetch<AnalyticsOverview>(`api/admin/analytics/overview?from=${vnDay(days - 1)}&to=${vnDay(0)}`),
  });
  const hard = useQuery({ queryKey: ["hard-lessons"], queryFn: () => apiFetch<HardLessonStat[]>("api/admin/analytics/hard-lessons") });
  const first = useQuery({ queryKey: ["first-steps"], queryFn: () => apiFetch<{ funnel: FirstSteps }>("api/admin/analytics/funnel-and-costs") }).data?.funnel;
  const labels = useLabels();
  const uses = useQuery({ queryKey: ["feature-use", days], placeholderData: (old) => old, queryFn: () => apiFetch<FeatureUseRow[]>(`api/admin/analytics/features?days=${days}`) });
  const share = (part: number, all: number) => `${fmt.num(part)} (${fmt.percent(all ? (part * 100) / all : 0)})`;
  const xp = values.chart === "xp";

  return (
    <>
      <PageHead title={t("title")} action={
        <Select aria-label={t("range")} value={days} onChange={(e) => set({ days: e.target.value })} className="h-9 w-auto">
          {[7, 14, 30].map((d) => <option key={d} value={d}>{t("lastDays", { count: d })}</option>)}
        </Select>
      } />
      <TodoCard />
      <QueryView query={overview} rows={6}>
        {(data) => {
          const series = data.dailySeries.map((d) => ({ ...d, day: fmt.day(d.date) }));
          return (
            <>
              <Card title={t("learners")}>
                <dl className="grid grid-cols-2 gap-x-6 gap-y-5 lg:grid-cols-4">
                  <Stat label={t("activeToday")} value={fmt.num(data.dau)} />
                  <Stat label={t("active7")} value={fmt.num(data.wau)} />
                  <Stat label={t("active30")} value={fmt.num(data.mau)} />
                  <Stat label={t("allUsers")} value={fmt.num(data.totalUsers)} note={t("newInRange", { count: data.newUsersInRange, days })} />
                </dl>
              </Card>
              {first && (
                <Card title={t("firstSteps")} hint={t("firstStepsHint", { count: first.registeredUsers })}>
                  <dl className="grid grid-cols-1 gap-x-6 gap-y-5 sm:grid-cols-2">
                    <Stat label={t("firstLesson")} value={fmt.percent(first.firstLessonRatePercent)} note={t("people", { count: first.completedFirstLesson })} />
                    <Stat label={t("streak7")} value={fmt.percent(first.streak7RatePercent)} note={t("people", { count: first.reachedStreak7Days })} />
                  </dl>
                </Card>
              )}
              <div className="grid gap-5 xl:grid-cols-2">
                <Card title={t("activeChart")}>
                  <div className="h-64" role="img" aria-label={t("activeChartLabel", { active: data.dau, days, joined: data.newUsersInRange })}>
                    <ResponsiveContainer width="100%" height="100%" debounce={150}>
                      <LineChart data={series} margin={{ top: 8, right: 8, bottom: 0, left: -16 }}>
                        <CartesianGrid vertical={false} stroke="var(--border-subtle)" />
                        <XAxis dataKey="day" minTickGap={16} {...AXIS} />
                        <YAxis allowDecimals={false} {...AXIS} />
                        <Tooltip {...TOOLTIP} />
                        <Legend iconType="plainline" formatter={(name) => <span className="text-sm text-[var(--text-primary)]">{name}</span>} />
                        <Line type="linear" dataKey="activeUsers" name={t("studying")} stroke="var(--web-focus)" strokeWidth={2.5} dot={false} isAnimationActive={false} />
                        <Line type="linear" dataKey="newUsers" name={t("joined")} stroke="var(--web-warning-text)" strokeWidth={2.5} strokeDasharray="5 4" dot={false} isAnimationActive={false} />
                      </LineChart>
                    </ResponsiveContainer>
                  </div>
                </Card>
                <Card title={xp ? t("xpChart") : t("lessonChart")} hint={xp ? t("xpTotal", { count: data.totalXpInRange, days }) : t("lessonTotal", { count: data.totalLessonsCompletedInRange, days })}
                  action={<Select aria-label={t("chartOf")} value={values.chart} onChange={(e) => set({ chart: e.target.value })} className="h-9 w-auto"><option value="lessons">{t("lessons")}</option><option value="xp">XP</option></Select>}>
                  <div className="h-64" role="img" aria-label={xp ? t("xpTotal", { count: data.totalXpInRange, days }) : t("lessonTotal", { count: data.totalLessonsCompletedInRange, days })}>
                    <ResponsiveContainer width="100%" height="100%" debounce={150}>
                      <BarChart data={series} margin={{ top: 8, right: 8, bottom: 0, left: -8 }}>
                        <CartesianGrid vertical={false} stroke="var(--border-subtle)" />
                        <XAxis dataKey="day" minTickGap={16} {...AXIS} />
                        <YAxis allowDecimals={false} {...AXIS} />
                        <Tooltip {...TOOLTIP} cursor={{ fill: "var(--bg-surface-hover)" }} />
                        <Bar dataKey={xp ? "xpEarned" : "lessonsCompleted"} name={xp ? "XP" : t("lessons")} fill="var(--web-primary)" radius={[4, 4, 0, 0]} maxBarSize={28} isAnimationActive={false} />
                      </BarChart>
                    </ResponsiveContainer>
                  </div>
                </Card>
              </div>
              <div className="grid items-start gap-5 xl:grid-cols-2">
                <Card title={t("retention")}>
                  <DataTable label={t("retention")} query={overview} rows={data.weeklyRetention} rowKey={(r) => r.cohortWeekStart} empty={{ title: t("noRetention"), hint: t("noRetentionHint") }} columns={[
                    { key: "week", header: t("week"), sort: (r) => r.cohortWeekStart, cell: (r) => <span className="font-bold">{fmt.date(r.cohortWeekStart)}</span> },
                    { key: "joined", header: t("signUps"), right: true, sort: (r) => r.cohortSize, cell: (r) => fmt.num(r.cohortSize) },
                    { key: "back", header: t("cameBack"), right: true, sort: (r) => r.retainedWeek1Percent, cell: (r) => `${fmt.num(r.retainedWeek1Count)} (${fmt.percent(r.retainedWeek1Percent)})` },
                  ]} />
                </Card>
                <Card title={t("hard")}>
                  <DataTable label={t("hard")} query={hard} rows={hard.data?.slice(0, 6)} rowKey={(l) => l.lessonId} empty={{ title: t("noHard"), hint: t("noHardHint") }} columns={[
                    { key: "lesson", header: t("lesson"), cell: (l) => <><p className="font-bold">{l.lessonTitle}</p><p className="text-[13px] text-[var(--web-soft)]">{l.unitTitle}</p></> },
                    { key: "tries", header: t("tries"), right: true, sort: (l) => l.totalAttempts, cell: (l) => fmt.num(l.totalAttempts) },
                    { key: "right", header: t("rightAnswers"), right: true, sort: (l) => l.averageAccuracyPercent, cell: (l) => <Badge tone={l.averageAccuracyPercent < 60 ? "error" : "warning"}>{fmt.percent(l.averageAccuracyPercent)}</Badge> },
                  ]} />
                </Card>
              </div>
              <Card title={t("newFeatures")} hint={t("newFeaturesHint")}>
                <DataTable label={t("newFeatures")} query={uses} rows={uses.data?.filter((u) => u.people > 0)} rowKey={(u) => u.feature} empty={{ title: t("noFeatureUse"), hint: t("noFeatureUseHint") }} columns={[
                  { key: "feature", header: t("feature"), cell: (u) => <span className="font-bold">{labels.find("feature", codeKey(u.feature))}</span> },
                  { key: "people", header: t("openedBy"), right: true, sort: (u) => u.people, cell: (u) => fmt.num(u.people) },
                  { key: "finishers", header: t("finishedBy"), right: true, sort: (u) => u.finishers, cell: (u) => share(u.finishers, u.people) },
                  { key: "returning", header: t("backIn7"), right: true, sort: (u) => u.returning, cell: (u) => share(u.returning, u.people) },
                ]} />
              </Card>
            </>
          );
        }}
      </QueryView>
    </>
  );
}

/** Những việc đang chờ, mỗi dòng dẫn tới đúng nơi. Máy chủ bản cũ chưa có thì ẩn khung này. */
function TodoCard() {
  const t = useTranslations("admin.overview");
  const labels = useLabels();
  const { data } = useTodo();
  if (!data) return null;
  const names = (codes: string[]) => codes.flatMap((c) => labels.find("feature", codeKey(c)) ?? labels.find("service", codeKey(c)) ?? []).join(", ");
  const rows = [
    data.lessonsInReview > 0 && { href: "/admin/workflow", text: t("todo.lessons", { count: data.lessonsInReview }) },
    data.openReports > 0 && { href: "/admin/moderation", text: t("todo.reports", { count: data.openReports }) },
    data.unusualXp > 0 && { href: "/admin/moderation#xp", text: t("todo.xp", { count: data.unusualXp }) },
    data.unmatchedPayments > 0 && { href: "/admin/payments?tab=transfers", text: t("todo.payments", { count: data.unmatchedPayments }) },
    data.failingServices.length > 0 && { href: "/admin/health", text: t("todo.services", { names: names(data.failingServices) }) },
    data.featuresOff.length > 0 && { href: "/admin/features", text: t("todo.features", { names: names(data.featuresOff) }) },
    data.releasesWaiting > 0 && { href: "/admin/releases", text: t("todo.releases", { count: data.releasesWaiting }) },
  ].filter((r): r is { href: string; text: string } => Boolean(r));
  return (
    <Card title={t("todo.title")}>
      {rows.length === 0 ? <p className="text-sm text-[var(--web-soft)]">{t("todo.nothing")}</p> : (
        <ul className="-mx-2">
          {rows.map((r) => (
            <li key={r.href}>
              <Link href={r.href} className="flex items-center justify-between gap-3 rounded-xl px-2 py-2.5 text-sm font-bold hover:bg-[var(--bg-surface-hover)]">
                {r.text}<ChevronRight className="h-4 w-4 shrink-0 text-[var(--web-soft)]" aria-hidden />
              </Link>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}
