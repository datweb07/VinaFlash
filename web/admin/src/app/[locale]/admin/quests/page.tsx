"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable } from "@/components/ui/data-table";
import { FormDialog, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, Card, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { Stat } from "@/components/ui/stat";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useUrlState } from "@/lib/use-url-state";

type QuestRow = {
  id: string; code: string; title: string; description: string; period: number; ruleType: number;
  targetValue: number; rewardCoins: number; rewardGems: number; isActive: boolean; sortOrder: number;
  claimedCount: number; updatedAt: string; version: string;
};

type DialogState = { mode: "create" } | { mode: "edit"; row: QuestRow } | { mode: "toggle"; row: QuestRow };

const PERIODS = [0, 1, 2] as const;
const SUPPORTED_RULES = [0, 1, 3, 4, 6, 7] as const;
const CODE_RE = /^[A-Z0-9_]{3,80}$/;

export default function QuestsPage() {
  const t = useTranslations("admin.quests");
  const fmt = useFmt();
  const { values, set } = useUrlState({ period: "all", status: "all", search: "" });
  const period = values.period === "daily" || values.period === "weekly" || values.period === "monthly" ? values.period : "all";
  const status = values.status === "active" || values.status === "inactive" ? values.status : "all";
  const [dialog, setDialog] = React.useState<DialogState | null>(null);

  const query = useQuery({
    queryKey: ["quests", period, status],
    queryFn: ({ signal }) => apiFetch<QuestRow[]>(`api/admin/quests?${new URLSearchParams({ period, status })}`, { signal }),
  });

  const allQuery = useQuery({
    queryKey: ["quests", "all", "all"],
    queryFn: ({ signal }) => apiFetch<QuestRow[]>("api/admin/quests", { signal }),
  });

  const allRows = allQuery.data ?? [];
  const activeDaily = allRows.filter((q) => q.isActive && q.period === 0);
  const dailyRuleTypes = new Set(activeDaily.map((q) => q.ruleType)).size;
  const activeWeekly = allRows.filter((q) => q.isActive && q.period === 1).length;
  const activeMonthly = allRows.filter((q) => q.isActive && q.period === 2).length;
  const totalClaims = allRows.reduce((sum, q) => sum + q.claimedCount, 0);

  const needle = values.search.trim().toLocaleLowerCase();
  const filtered = query.data?.filter((q) => !needle || `${q.title} ${q.code} ${q.description}`.toLocaleLowerCase().includes(needle));

  return (
    <div className="space-y-6">
      <PageHead
        title={t("title")}
        hint={t("hint")}
        action={
          <div className="flex flex-wrap gap-2">
            <Button size="sm" variant="outline" disabled={query.isFetching} onClick={() => { void query.refetch(); void allQuery.refetch(); }}>{t("reload")}</Button>
            <Button size="sm" onClick={() => setDialog({ mode: "create" })}>{t("create")}</Button>
          </div>
        }
      />

      <Card>
        <dl className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          <Stat label={t("activeDaily")} value={fmt.num(activeDaily.length)} note={t("dailyRuleTypes", { count: dailyRuleTypes })} />
          <Stat label={t("activeWeekly")} value={fmt.num(activeWeekly)} />
          <Stat label={t("activeMonthly")} value={fmt.num(activeMonthly)} />
          <Stat label={t("totalClaims")} value={fmt.num(totalClaims)} />
        </dl>
        <p className="mt-4 text-sm leading-relaxed text-[var(--web-soft)]">{t("poolHint")}</p>
      </Card>

      <Card>
        <div className="mb-4 grid gap-3 sm:grid-cols-[minmax(0,1fr)_180px_180px]">
          <Field label={t("search")}><Input type="search" maxLength={100} value={values.search} onChange={(e) => set({ search: e.target.value })} /></Field>
          <Field label={t("period")}><Select value={period} onChange={(e) => set({ period: e.target.value })}>
            {(["all", "daily", "weekly", "monthly"] as const).map((p) => <option key={p} value={p}>{t(`periodFilter.${p}`)}</option>)}
          </Select></Field>
          <Field label={t("status")}><Select value={status} onChange={(e) => set({ status: e.target.value })}>
            {(["all", "active", "inactive"] as const).map((s) => <option key={s} value={s}>{t(`statusFilter.${s}`)}</option>)}
          </Select></Field>
        </div>

        <DataTable
          label={t("title")}
          query={query}
          rows={filtered}
          rowKey={(q) => q.id}
          empty={{ title: t("empty") }}
          columns={[
            { key: "title", header: t("name"), sort: (q) => q.title, cell: (q) => <><p className="font-bold break-words">{q.title}</p>{q.description && <p className="max-w-md text-[13px] text-[var(--web-soft)]">{q.description}</p>}<p className="font-mono text-xs text-[var(--web-soft)]">{q.code}</p></> },
            { key: "period", header: t("period"), sort: (q) => q.period, cell: (q) => <Badge tone={q.period === 0 ? "accent" : "neutral"}>{t(`periods.${q.period}` as "periods.0")}</Badge> },
            { key: "goal", header: t("goal"), cell: (q) => t(`rules.${q.ruleType}` as "rules.0", { count: q.targetValue }) },
            { key: "reward", header: t("reward"), cell: (q) => t("coinsGems", { coins: q.rewardCoins, gems: q.rewardGems }) },
            { key: "order", header: t("sortOrder"), right: true, sort: (q) => q.sortOrder, cell: (q) => fmt.num(q.sortOrder) },
            { key: "claims", header: t("claims"), right: true, sort: (q) => q.claimedCount, cell: (q) => fmt.num(q.claimedCount) },
            { key: "status", header: t("status"), sort: (q) => Number(q.isActive), cell: (q) => <Badge tone={q.isActive ? "success" : "neutral"}>{t(q.isActive ? "isOn" : "isOff")}</Badge> },
          ]}
          actions={(q) => (
            <div className="flex flex-wrap gap-2">
              <Button size="sm" variant="outline" onClick={() => setDialog({ mode: "edit", row: q })}>{t("edit")}</Button>
              <Button size="sm" variant="outline" onClick={() => setDialog({ mode: "toggle", row: q })}>{t(q.isActive ? "turnOff" : "turnOn")}</Button>
            </div>
          )}
        />
      </Card>

      <QuestDialog
        key={dialog ? (dialog.mode === "create" ? "create" : `${dialog.mode}-${dialog.row.id}-${dialog.row.version}`) : "closed"}
        dialog={dialog}
        onClose={() => setDialog(null)}
      />
    </div>
  );
}

function QuestDialog({ dialog, onClose }: { dialog: DialogState | null; onClose: () => void }) {
  const t = useTranslations("admin.quests");
  const common = useTranslations("common");
  const isCreate = dialog?.mode === "create";
  const isToggle = dialog?.mode === "toggle";
  const row = dialog && dialog.mode !== "create" ? dialog.row : null;

  const [code, setCode] = React.useState(row?.code ?? "");
  const [title, setTitle] = React.useState(row?.title ?? "");
  const [description, setDescription] = React.useState(row?.description ?? "");
  const [period, setPeriod] = React.useState(String(row?.period ?? 0));
  const [ruleType, setRuleType] = React.useState(String(row?.ruleType ?? 0));
  const [targetValue, setTargetValue] = React.useState(String(row?.targetValue ?? 1));
  const [rewardCoins, setRewardCoins] = React.useState(String(row?.rewardCoins ?? 20));
  const [rewardGems, setRewardGems] = React.useState(String(row?.rewardGems ?? 0));
  const [sortOrder, setSortOrder] = React.useState(String(row?.sortOrder ?? 10));
  const [isActive, setIsActive] = React.useState(isToggle ? !row!.isActive : (row?.isActive ?? true));
  const [reason, setReason] = React.useState("");

  const cleanCode = code.trim().toUpperCase();
  const cleanTitle = title.trim();
  const cleanDesc = description.trim();
  const cleanReason = reason.trim();
  const periodNum = Number(period);
  const ruleNum = Number(ruleType);
  const targetNum = Number(targetValue);
  const coinsNum = Number(rewardCoins);
  const gemsNum = Number(rewardGems);
  const orderNum = Number(sortOrder);

  const badCode = isCreate && !CODE_RE.test(cleanCode);
  const badTitle = !isToggle && (cleanTitle.length < 2 || cleanTitle.length > 160);
  const badTarget = !isToggle && (!targetValue || !Number.isSafeInteger(targetNum) || targetNum < 1 || targetNum > 100_000);
  const badCoins = !isToggle && (!rewardCoins || !Number.isSafeInteger(coinsNum) || coinsNum < 0 || coinsNum > 100_000);
  const badGems = !isToggle && (!rewardGems || !Number.isSafeInteger(gemsNum) || gemsNum < 0 || gemsNum > 10_000);
  const noReward = !isToggle && !badCoins && !badGems && coinsNum + gemsNum <= 0;
  const badOrder = !isToggle && (!sortOrder || !Number.isSafeInteger(orderNum) || orderNum < 0 || orderNum > 10_000);
  const badReason = cleanReason.length < 5 || cleanReason.length > 300;
  const unchanged = dialog?.mode === "edit" && row !== null &&
    cleanTitle === row.title && cleanDesc === row.description && periodNum === row.period &&
    ruleNum === row.ruleType && targetNum === row.targetValue && coinsNum === row.rewardCoins &&
    gemsNum === row.rewardGems && isActive === row.isActive && orderNum === row.sortOrder;

  const key = useOnceKey(
    dialog?.mode, row?.id, row?.version, cleanCode, cleanTitle, cleanDesc,
    periodNum, ruleNum, targetNum, coinsNum, gemsNum, isActive, orderNum, cleanReason,
  );

  const submitLabel = isCreate ? t("confirmCreate") : isToggle ? t(isActive ? "turnOn" : "turnOff") : t("confirmEdit");
  const dialogTitle = isCreate ? t("createTitle") : isToggle ? t(isActive ? "onTitle" : "offTitle", { title: row!.title }) : t("editTitle");

  return (
    <FormDialog
      open={dialog !== null}
      onClose={onClose}
      title={dialogTitle}
      submit={submitLabel}
      wide={!isToggle}
      danger={isToggle && !isActive}
      disabled={badCode || badTitle || badTarget || badCoins || badGems || noReward || badOrder || badReason || unchanged}
      refresh={["quests", "audit"]}
      done={t("saved")}
      run={() => isCreate
        ? sendJson("api/admin/quests", "POST", {
            code: cleanCode, title: cleanTitle, description: cleanDesc, period: periodNum, ruleType: ruleNum,
            targetValue: targetNum, rewardCoins: coinsNum, rewardGems: gemsNum, isActive, sortOrder: orderNum,
            reason: cleanReason, idempotencyKey: key,
          })
        : sendJson(`api/admin/quests/${row!.id}`, "PUT", {
            title: isToggle ? row!.title : cleanTitle,
            description: isToggle ? row!.description : cleanDesc,
            period: isToggle ? row!.period : periodNum,
            ruleType: isToggle ? row!.ruleType : ruleNum,
            targetValue: isToggle ? row!.targetValue : targetNum,
            rewardCoins: isToggle ? row!.rewardCoins : coinsNum,
            rewardGems: isToggle ? row!.rewardGems : gemsNum,
            isActive,
            sortOrder: isToggle ? row!.sortOrder : orderNum,
            reason: cleanReason,
            idempotencyKey: key,
            version: row!.version,
          })}
    >
      {isToggle && row ? (
        <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t(isActive ? "onText" : "offText")}</p>
      ) : (
        <>
          {isCreate ? (
            <Field label={t("code")} hint={t("codeHint")} error={code.length > 0 && badCode && t("badCode")}>
              <Input maxLength={80} value={code} onChange={(e) => setCode(e.target.value)} />
            </Field>
          ) : row && (
            <p className="font-mono text-xs text-[var(--web-soft)]">{t("codeLocked", { code: row.code })}</p>
          )}
          <Field label={t("name")} error={title.length > 0 && badTitle && t("badTitle")}>
            <Input maxLength={160} value={title} onChange={(e) => setTitle(e.target.value)} />
          </Field>
          <Field label={t("description")}>
            <Textarea maxLength={400} value={description} onChange={(e) => setDescription(e.target.value)} />
          </Field>
          <div className="grid gap-3 sm:grid-cols-2">
            <Field label={t("period")}>
              <Select value={period} onChange={(e) => setPeriod(e.target.value)}>
                {PERIODS.map((p) => <option key={p} value={p}>{t(`periods.${p}` as "periods.0")}</option>)}
              </Select>
            </Field>
            <Field label={t("ruleType")}>
              <Select value={ruleType} onChange={(e) => setRuleType(e.target.value)}>
                {SUPPORTED_RULES.map((r) => <option key={r} value={r}>{t(`ruleNames.${r}` as "ruleNames.0")}</option>)}
              </Select>
            </Field>
          </div>
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <Field label={t("targetValue")} error={badTarget && t("badTarget")}>
              <Input type="number" min={1} max={100000} step={1} value={targetValue} onChange={(e) => setTargetValue(e.target.value)} />
            </Field>
            <Field label={t("rewardCoins")} error={(badCoins || noReward) && t(noReward ? "needReward" : "badCoins")}>
              <Input type="number" min={0} max={100000} step={1} value={rewardCoins} onChange={(e) => setRewardCoins(e.target.value)} />
            </Field>
            <Field label={t("rewardGems")} error={(badGems || noReward) && t(noReward ? "needReward" : "badGems")}>
              <Input type="number" min={0} max={10000} step={1} value={rewardGems} onChange={(e) => setRewardGems(e.target.value)} />
            </Field>
            <Field label={t("sortOrder")} error={badOrder && t("badOrder")}>
              <Input type="number" min={0} max={10000} step={1} value={sortOrder} onChange={(e) => setSortOrder(e.target.value)} />
            </Field>
          </div>
          <Field label={t("status")}>
            <Select value={isActive ? "on" : "off"} onChange={(e) => setIsActive(e.target.value === "on")}>
              <option value="on">{t("isOn")}</option>
              <option value="off">{t("isOff")}</option>
            </Select>
          </Field>
        </>
      )}
      <Field label={common("reason")} hint={t("reasonHint")}>
        <Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </FormDialog>
  );
}
