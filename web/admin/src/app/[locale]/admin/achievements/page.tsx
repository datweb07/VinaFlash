"use client";

import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable } from "@/components/ui/data-table";
import { useAsk } from "@/components/ui/dialog";
import { Badge, Button, Card } from "@/components/ui/primitives";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import type { AdminAchievement } from "@/lib/types";

const RULES = ["lessons", "xp", "streak", "perfect", "cards", "perfectRow", "speaking", "practice", "friends", "events"] as const;

export default function AchievementsPage() {
  const t = useTranslations("admin.achievements");
  const fmt = useFmt();
  const ask = useAsk();
  const query = useQuery({ queryKey: ["achievements"], queryFn: () => apiFetch<AdminAchievement[]>("api/admin/achievements") });
  const toggle = ({ id, unlockedUsersCount: _, ...a }: AdminAchievement) => ask({
    title: t(a.isActive ? "offTitle" : "onTitle", { title: a.title }), text: t(a.isActive ? "offText" : "onText"), confirm: t(a.isActive ? "turnOff" : "turnOn"), done: t(a.isActive ? "offDone" : "onDone", { title: a.title }), refresh: ["achievements"],
    run: () => sendJson(`api/admin/achievements/${id}`, "PUT", { ...a, isActive: !a.isActive }),
  });
  return (
    <>
      <PageHead title={t("title")} />
      <Card>
        <DataTable label={t("title")} query={query} rows={query.data} rowKey={(a) => a.id} empty={{ title: t("empty") }}
          columns={[
            { key: "title", header: t("name"), sort: (a) => a.title, cell: (a) => <><p className="font-bold">{a.title}</p><p className="max-w-lg text-[13px] text-[var(--web-soft)]">{a.description}</p></> },
            { key: "goal", header: t("goal"), cell: (a) => t(`rules.${RULES[a.ruleType] ?? "other"}`, { count: a.threshold }) },
            { key: "got", header: t("got"), right: true, sort: (a) => a.unlockedUsersCount, cell: (a) => fmt.num(a.unlockedUsersCount) },
            { key: "status", header: t("status"), sort: (a) => Number(a.isActive), cell: (a) => <Badge tone={a.isActive ? "success" : "neutral"}>{t(a.isActive ? "isOn" : "isOff")}</Badge> },
          ]}
          actions={(a) => <Button size="sm" variant="outline" onClick={() => toggle(a)}>{t(a.isActive ? "turnOff" : "turnOn")}</Button>} />
      </Card>
    </>
  );
}
