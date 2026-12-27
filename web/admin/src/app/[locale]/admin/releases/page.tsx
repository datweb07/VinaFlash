"use client";

import * as React from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { QueryView } from "@/components/ui/data-table";
import { useAct } from "@/components/ui/dialog";
import { Badge, Button, Card, Note, Switch, type Tone } from "@/components/ui/primitives";
import { TabPanel, Tabs } from "@/components/ui/tabs";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import type { PlatformCard, ReleaseBoard, Stage } from "@/lib/types";
import { SYSTEM_NAME } from "@/lib/system-name";
import { useUrlState } from "@/lib/use-url-state";
import { NextApp } from "./next-app";
import { Stores } from "./stores";
import { Systems } from "./systems";
import { Versions } from "./versions";

const TABS = ["versions", "systems", "stores", "next"] as const;
const STAGE_TONE: Record<Stage, Tone> = { released: "success", beta: "accent", paused: "warning", none: "neutral" };

export default function ReleasesPage() {
  const t = useTranslations("admin.releases");
  const fmt = useFmt();
  const client = useQueryClient();
  const { act, busy } = useAct();
  const { values, set } = useUrlState({ tab: "versions" });
  const tab = TABS.find((x) => x === values.tab) ?? "versions";
  const query = useQuery({ queryKey: ["releases"], queryFn: () => apiFetch<ReleaseBoard>("api/admin/releases") });
  const sync = () => act("sync", async () => {
    client.setQueryData(["releases"], await sendJson<ReleaseBoard>("api/admin/releases/sync", "POST"));
  }, t("synced"), ["todo"]).then((ok) => { if (!ok) void query.refetch(); });
  const board = query.data;

  return (
    <>
      <PageHead title={t("title")} action={board && <Button size="sm" variant="outline" disabled={busy === "sync"} onClick={sync}>{t(busy === "sync" ? "syncing" : "sync")}</Button>} />
      <QueryView query={query} rows={6}>
        {(b) => (
          <>
            <p className="text-sm text-[var(--web-soft)]">{b.sync.lastSuccessUtc ? t("lastSync", { time: fmt.dateTime(b.sync.lastSuccessUtc) }) : t("neverSynced")}</p>
            {b.sync.failed && <Note tone="warning">{t("syncFailed")}</Note>}
            <Tabs id="releases" label={t("title")} value={tab} onChange={(key) => set({ tab: key })} items={TABS.map((key) => ({ key, label: t(`tabs.${key}`) }))} />
            <TabPanel id="releases" value={tab} className="space-y-5">
              {tab === "versions" ? (
                <>
                  <ul className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">{b.platforms.map((p) => <PlatformBox key={p.platform} card={p} />)}</ul>
                  <AutoAnnounce on={b.settings.autoAnnounce} />
                  <Versions releases={b.releases} />
                </>
              ) : tab === "systems" ? <Systems cards={b.platforms} /> : tab === "stores" ? <Stores stores={b.stores} /> : <NextApp cards={b.platforms} />}
            </TabPanel>
          </>
        )}
      </QueryView>
    </>
  );
}

function PlatformBox({ card }: { card: PlatformCard }) {
  const t = useTranslations("admin.releases");
  const fmt = useFmt();
  const labels = useLabels();
  return (
    <li className="min-w-0 rounded-2xl border-2 border-[var(--border-subtle)] bg-[var(--bg-surface)] p-4 sm:p-5">
      <div className="flex items-start justify-between gap-2">
        <h2 className="font-extrabold">{labels.find("platform", card.platform)}</h2>
        <Badge tone={STAGE_TONE[card.stage]}>{t(`stages.${card.stage}`)}</Badge>
      </div>
      {card.currentVersion ? (
        <>
          <p className="mt-2 text-2xl font-extrabold tabular-nums">{card.currentVersion}</p>
          <p className="text-[13px] text-[var(--web-soft)]">{t("releasedOn", { date: fmt.date(card.currentPublishedAtUtc) })}</p>
          <ul className="mt-3 space-y-1.5 text-[13px]">
            {card.files.map((f) => (
              <li key={f.name} className="flex items-baseline justify-between gap-3">
                <span className="min-w-0 break-all">{f.name}</span><span className="shrink-0 text-[var(--web-soft)]">{t("downloads", { count: f.downloads })}</span>
              </li>
            ))}
          </ul>
        </>
      ) : <p className="mt-2 text-sm text-[var(--web-soft)]">{t(card.stage === "paused" ? "pausedHint" : "noneHint")}</p>}
      {card.support.minOs && <p className="mt-3 text-[13px] text-[var(--web-soft)]">{t("needs", { system: `${SYSTEM_NAME[card.platform] ?? card.platform} ${card.support.minOs}` })}</p>}
    </li>
  );
}

function AutoAnnounce({ on }: { on: boolean }) {
  const t = useTranslations("admin.releases");
  const { act, busy } = useAct();
  return (
    <Card>
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0"><p className="text-sm font-bold">{t("auto")}</p><p className="mt-0.5 max-w-prose text-sm text-[var(--web-soft)]">{t(on ? "autoOn" : "autoOff")}</p></div>
        <Switch checked={on} label={t("auto")} disabled={busy !== null} onChange={(next) => void act("auto", () => sendJson("api/admin/releases/settings", "PUT", { autoAnnounce: next }), t(next ? "autoSavedOn" : "autoSavedOff"), ["releases"])} />
      </div>
    </Card>
  );
}
