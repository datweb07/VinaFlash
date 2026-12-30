"use client";

import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { useAsk } from "@/components/ui/dialog";
import { Badge, Button, buttonClass, Card, Note } from "@/components/ui/primitives";
import { Stat } from "@/components/ui/stat";
import { Link } from "@/i18n/navigation";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import type { PlanReport } from "@/lib/types";

interface Summary {
  isFeatureEnabled: boolean; isEmergencyDisabled: boolean; dailyTurnLimitPerUser: number; dailyGlobalCostCapUsd: number;
  totalTurnsToday: number; activeUsersToday: number; totalEstimatedCostTodayUsd: number;
  models?: ModelUse[] | null; modelDayEndsAtUtc?: string | null;
}

interface ModelUse {
  model: string; used: number; dailyLimit: number; minuteLimit: number; fallbacks: number; calls: number;
  firstTextMedianMs?: number | null; totalMedianMs?: number | null; restUntilUtc?: string | null;
}

export default function AiTutorPage() {
  const t = useTranslations("admin.aiTutor");
  const fmt = useFmt();
  const ask = useAsk();
  const summary = useQuery({ queryKey: ["ai"], queryFn: () => apiFetch<Summary>("api/admin/ai-tutor/cost-summary") });
  const report = useQuery({ queryKey: ["plans", "report"], queryFn: () => apiFetch<PlanReport>("api/admin/plans/report") });
  const seconds = (ms?: number | null) => (ms == null ? t("noData") : t("seconds", { value: fmt.num(Math.round(ms / 100) / 10) }));
  const stop = (off: boolean) => ask({
    title: t(off ? "stopTitle" : "resumeTitle"), text: t(off ? "stopText" : "resumeText"), confirm: t(off ? "stop" : "resume"), danger: off, reason: true,
    done: t(off ? "stopped" : "resumed"), refresh: ["ai", "features", "todo"],
    run: (reason) => sendJson("api/admin/ai-tutor/emergency-kill-switch", "POST", { emergencyDisabled: off, reason }),
  });
  return (
    <>
      <PageHead title={t("title")} />
      <QueryView query={summary}>
        {(s) => {
          const on = s.isFeatureEnabled && !s.isEmergencyDisabled;
          return (
            <Card title={t("now")} action={<Badge tone={on ? "success" : "warning"}>{t(on ? "on" : "off")}</Badge>}>
              <p className="max-w-prose text-sm">{t(s.isEmergencyDisabled ? "whyEmergency" : s.isFeatureEnabled ? "whyOn" : "whyOff")}</p>
              <dl className="mt-5 grid grid-cols-2 gap-x-6 gap-y-5 lg:grid-cols-4">
                <Stat label={t("turnsToday")} value={fmt.num(s.totalTurnsToday)} note={t("turnLimit", { count: s.dailyTurnLimitPerUser })} />
                <Stat label={t("peopleToday")} value={fmt.num(s.activeUsersToday)} />
                <Stat label={t("costToday")} value={fmt.usd(s.totalEstimatedCostTodayUsd)} note={t("costCap", { amount: fmt.usd(s.dailyGlobalCostCapUsd) })} />
              </dl>
              <div className="mt-5 flex flex-wrap gap-2">
                <Button variant="outline" onClick={() => stop(!s.isEmergencyDisabled)}>{t(s.isEmergencyDisabled ? "resume" : "stop")}</Button>
                <Link href="/admin/features#ai.tutor" className={buttonClass("ghost")}>{t("openSwitch")}</Link>
              </div>
            </Card>
          );
        }}
      </QueryView>
      {!!summary.data?.models?.length && (
        <Card title={t("models")} hint={t("modelsHint", { time: summary.data.modelDayEndsAtUtc ? fmt.dateTime(summary.data.modelDayEndsAtUtc) : "" })}>
          <DataTable label={t("models")} query={summary} rows={summary.data.models} rowKey={(m) => m.model} empty={{ title: t("noDays") }} columns={[
            { key: "model", header: t("model"), cell: (m) => <>{m.model}{m.restUntilUtc && <Badge tone="warning" className="ml-2">{t("resting")}</Badge>}</> },
            { key: "used", header: t("used"), right: true, sort: (m) => m.used, cell: (m) => `${fmt.num(m.used)} / ${fmt.num(m.dailyLimit)}` },
            { key: "fallbacks", header: t("fallbacks"), right: true, sort: (m) => m.fallbacks, cell: (m) => fmt.num(m.fallbacks) },
            { key: "first", header: t("firstText"), right: true, sort: (m) => m.firstTextMedianMs ?? 0, cell: (m) => seconds(m.firstTextMedianMs) },
            { key: "total", header: t("wholeReply"), right: true, sort: (m) => m.totalMedianMs ?? 0, cell: (m) => seconds(m.totalMedianMs) },
          ]} />
        </Card>
      )}
      <QueryView query={report}>
        {(r) => (
          <Card title={t("last30")} hint={t("estimate")}>
            {r.aiFailing && <Note tone="error" className="mb-4">{t("failing")}</Note>}
            <dl className="mb-6 grid grid-cols-2 gap-x-6 gap-y-5 lg:grid-cols-4">
              <Stat label={t("people")} value={fmt.num(r.aiUsers30Days)} />
              <Stat label={t("cost")} value={fmt.usd(r.aiCost30DaysUsd)} />
              <Stat label={t("perPerson")} value={fmt.usd(r.costPerUserUsd)} />
              <Stat label={t("reused")} value={fmt.num(r.reusedExplanations)} note={t("written", { count: r.sharedExplanations })} />
            </dl>
            <DataTable label={t("byDay")} query={report} rows={r.aiDays} rowKey={(d) => d.day} empty={{ title: t("noDays") }} columns={[
              { key: "day", header: t("day"), sort: (d) => d.day, cell: (d) => fmt.date(d.day) },
              { key: "turns", header: t("turns"), right: true, sort: (d) => d.turns, cell: (d) => fmt.num(d.turns) },
              { key: "users", header: t("people"), right: true, sort: (d) => d.users, cell: (d) => fmt.num(d.users) },
              { key: "cost", header: t("cost"), right: true, sort: (d) => d.costUsd, cell: (d) => fmt.usd(d.costUsd) },
            ]} />
          </Card>
        )}
      </QueryView>
    </>
  );
}
