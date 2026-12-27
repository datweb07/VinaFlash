"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead, useUnsaved } from "@/components/admin/shell-parts";
import { useAct } from "@/components/ui/dialog";
import { Button, Card, Field, Input, Note, Select, Textarea } from "@/components/ui/primitives";
import { TabPanel, Tabs } from "@/components/ui/tabs";
import { apiFetch, sendJson } from "@/lib/api-client";
import { fromVnInput, toVnInput } from "@/lib/text";
import { EventPreview } from "./event-preview";
import { type EventForm, missingParts, type RewardOption } from "./event-types";

const STEPS = ["about", "look", "tasks", "tiers", "gifts", "shop", "finish"] as const;
const COLORS = ["accentHexLight", "accentHexDark", "surfaceTintHexLight", "surfaceTintHexDark"] as const;
const HATS = ["none", "santa_hat", "tet_non_la"] as const;
const FIVE = [0, 1, 2, 3, 4] as const;
type Five = (typeof FIVE)[number];
type Reward = { rewardKind: number; rewardAmount: number; rewardItemCode: string | null };

function Rows<T>({ rows, onChange, create, locked, add, remove, render }: {
  rows: T[]; onChange: (rows: T[]) => void; create: (index: number) => T; locked: boolean; add: string; remove: (number: number) => string; render: (row: T, patch: (value: Partial<T>) => void, index: number) => React.ReactNode;
}) {
  return (
    <div className="space-y-6">
      {rows.map((row, i) => (
        <div key={i} className="border-b-2 border-[var(--border-subtle)] pb-4">
          <div className="grid gap-4 sm:grid-cols-2">{render(row, (value) => onChange(rows.map((r, j) => (j === i ? { ...r, ...value } : r))), i)}</div>
          {!locked && <Button size="sm" variant="ghost" className="mt-2 text-[var(--web-danger-text)]" onClick={() => onChange(rows.filter((_, j) => j !== i))}>{remove(i + 1)}</Button>}
        </div>
      ))}
      <Button size="sm" variant="outline" onClick={() => onChange([...rows, create(rows.length)])}>{add}</Button>
    </div>
  );
}

export function EventEditor({ eventId, initial, running, onClose }: { eventId: string | null; initial: EventForm; running: boolean; onClose: () => void }) {
  const t = useTranslations("admin.events");
  const common = useTranslations("common");
  const { act, busy } = useAct();
  const [form, setForm] = React.useState(initial);
  const [step, setStep] = React.useState<(typeof STEPS)[number]>("about");
  const [saved, setSaved] = React.useState(false);
  useUnsaved(!saved && JSON.stringify(form) !== JSON.stringify(initial));
  const set = (value: Partial<EventForm>) => setForm((current) => ({ ...current, ...value }));
  const options = useQuery({ queryKey: ["events", "rewards"], queryFn: () => apiFetch<RewardOption[]>("api/admin/events/reward-options") });
  const missing = missingParts(form);
  const at = STEPS.indexOf(step);

  const save = (status: EventForm["status"]) => act("save", async () => {
    await sendJson(eventId ? `api/admin/events/${eventId}` : "api/admin/events", eventId ? "PUT" : "POST", { ...form, status });
    setSaved(true);
    setTimeout(onClose);
  }, t(status === 1 ? "scheduled" : "saved", { name: form.name }), ["events"]);

  const text = (key: "code" | "name" | "currencyCode" | "currencyName" | "bannerTitle" | "bannerSubtitle", hint?: string) => <Field label={t(key)} hint={hint}><Input value={form[key]} onChange={(e) => set({ [key]: e.target.value })} /></Field>;
  const number = (value: number, onChange: (n: number) => void, label: string, disabled = false, hint?: string) => <Field label={label} hint={hint}><Input type="number" min={0} value={value} disabled={disabled} onChange={(e) => onChange(Number(e.target.value))} /></Field>;
  const word = (value: string, onChange: (v: string) => void, label: string) => <Field label={label} hint={common("learnerText")}><Input value={value} onChange={(e) => onChange(e.target.value)} /></Field>;
  const when = (key: "startsAtUtc" | "endsAtUtc") => <Field label={t(key)}><Input type="datetime-local" value={toVnInput(form[key])} onChange={(e) => e.target.value && set({ [key]: fromVnInput(e.target.value)! })} /></Field>;
  const reward = (row: Reward, patch: (value: { rewardKind?: Five; rewardAmount?: number; rewardItemCode?: string | null }) => void) => (
    <>
      <Field label={t("rewardKind")}><Select value={row.rewardKind} onChange={(e) => patch({ rewardKind: Number(e.target.value) as Five, rewardItemCode: null })}>{FIVE.map((k) => <option key={k} value={k}>{t(`rewardKinds.${k}`)}</option>)}</Select></Field>
      {row.rewardKind >= 2 ? (
        <Field label={t("rewardItem")}>
          <Select value={row.rewardItemCode ?? ""} onChange={(e) => patch({ rewardItemCode: e.target.value, rewardAmount: 1 })}><option value="">{t("choose")}</option>{(options.data ?? []).filter((o) => o.kind === row.rewardKind).map((o) => <option key={o.code} value={o.code}>{o.name}</option>)}</Select>
        </Field>
      ) : number(row.rewardAmount, (n) => patch({ rewardAmount: n }), t("rewardAmount"))}
    </>
  );
  const listProps = { locked: running, remove: (n: number) => t("remove", { number: n }) };
  const newCode = (prefix: string, i: number) => `${prefix}_${i + 1}_${Date.now() % 10000}`;

  return (
    <>
      <PageHead title={eventId ? t("editTitle", { name: initial.name }) : t("create")} />
      {running && <Note tone="warning">{t("runningNote")}</Note>}
      <Card action={<Button size="sm" variant="ghost" onClick={onClose}>{t("backToList")}</Button>} title={form.name || t("newEvent")}>
        <Tabs id="event" label={t("steps")} value={step} onChange={setStep} items={STEPS.map((key) => ({ key, label: t(`stepNames.${key}`) }))} className="mb-5" />
        <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_300px]">
          <TabPanel id="event" value={step} className="min-w-0">
            {step === "about" && (
              <div className="grid gap-4 sm:grid-cols-2">
                {text("name", common("learnerText"))}{text("code", t("codeHint"))}{when("startsAtUtc")}{when("endsAtUtc")}{text("currencyName", t("currencyHint"))}{text("currencyCode", t("currencyCodeHint"))}
                {number(form.priority, (n) => set({ priority: n }), t("priority"), false, t("priorityHint"))}
                <Field label={t("description")} hint={common("learnerText")}><Textarea value={form.description} onChange={(e) => set({ description: e.target.value })} /></Field>
              </div>
            )}
            {step === "look" && (
              <div className="grid gap-4 sm:grid-cols-2">
                {text("bannerTitle", common("learnerText"))}{text("bannerSubtitle", common("learnerText"))}
                {COLORS.map((key) => <Field key={key} label={t(key)}><Input type="color" value={form[key]} onChange={(e) => set({ [key]: e.target.value.toUpperCase() })} /></Field>)}
                <Field label={t("hat")}>
                  <Select value={form.mascotHatKey} onChange={(e) => set({ mascotHatKey: e.target.value })}>
                    {HATS.map((k) => <option key={k} value={k}>{t(`hats.${k}`)}</option>)}
                    {!HATS.some((k) => k === form.mascotHatKey) && <option value={form.mascotHatKey}>{t("hats.unknown")}</option>}
                  </Select>
                </Field>
              </div>
            )}
            {step === "tasks" && (
              <Rows {...listProps} rows={form.tasks} onChange={(tasks) => set({ tasks })} add={t("addTask")} create={(i) => ({ code: newCode("task", i), title: "", description: "", ruleType: 0 as const, targetValue: 1, currencyReward: 10 })}
                render={(row, patch) => (
                  <>
                    {word(row.title, (title) => patch({ title }), t("taskName"))}{word(row.description, (description) => patch({ description }), t("description"))}
                    <Field label={t("countBy")}><Select value={row.ruleType} onChange={(e) => patch({ ruleType: Number(e.target.value) as Five })}>{FIVE.map((k) => <option key={k} value={k}>{t(`taskRules.${k}`)}</option>)}</Select></Field>
                    {number(row.targetValue, (n) => patch({ targetValue: n }), t("target"), running)}{number(row.currencyReward, (n) => patch({ currencyReward: n }), t("gives"))}
                  </>
                )} />
            )}
            {step === "tiers" && (
              <Rows {...listProps} rows={form.rewardTiers} onChange={(rows) => set({ rewardTiers: rows.map((r, i) => ({ ...r, tierOrder: i + 1 })) })} add={t("addTier")}
                create={(i) => ({ tierOrder: i + 1, requiredCurrency: (i + 1) * 40, title: "", rewardKind: 0 as const, rewardAmount: 30, rewardItemCode: null })}
                render={(row, patch) => <>{word(row.title, (title) => patch({ title }), t("tierName", { number: row.tierOrder }))}{number(row.requiredCurrency, (n) => patch({ requiredCurrency: n }), t("needs"), running)}{reward(row, patch)}</>} />
            )}
            {step === "gifts" && (
              <Rows {...listProps} rows={form.dailyGifts} onChange={(rows) => set({ dailyGifts: rows.map((r, i) => ({ ...r, step: i + 1 })) })} add={t("addGift")} create={(i) => ({ step: i + 1, requiredLessons: i + 1, currencyReward: 5 })}
                render={(row, patch) => <>{number(row.requiredLessons, (n) => patch({ requiredLessons: n }), t("giftLessons", { number: row.step }), running)}{number(row.currencyReward, (n) => patch({ currencyReward: n }), t("gives"))}</>} />
            )}
            {step === "shop" && (
              <Rows {...listProps} rows={form.shopItems} onChange={(shopItems) => set({ shopItems })} add={t("addShop")}
                create={(i) => ({ code: newCode("item", i), name: "", description: "", costEventCurrency: 20, maxPurchasesPerUser: 1, rewardKind: 0 as const, rewardAmount: 25, rewardItemCode: null })}
                render={(row, patch) => (
                  <>
                    {word(row.name, (name) => patch({ name }), t("shopName"))}{word(row.description, (description) => patch({ description }), t("description"))}{number(row.costEventCurrency, (n) => patch({ costEventCurrency: n }), t("cost"), running)}
                    {number(row.maxPurchasesPerUser ?? 0, (n) => patch({ maxPurchasesPerUser: n || null }), t("limit"), false, t("limitHint"))}{reward(row, patch)}
                  </>
                )} />
            )}
            {step === "finish" && (
              <div className="space-y-4 text-sm">
                {missing.length > 0 ? <Note tone="warning"><p>{t("missing")}</p><ul className="list-disc pl-5">{missing.map((k) => <li key={k}>{t(`missingParts.${k}`)}</li>)}</ul></Note> : <p>{t("complete")}</p>}
                <p className="text-[var(--web-soft)]">{t("scheduleHint")}</p>
                <div className="flex flex-wrap gap-2">
                  <Button disabled={busy !== null} onClick={() => void save(running ? form.status : 1)}>{t(running ? "save" : "schedule")}</Button>
                  {!running && <Button variant="outline" disabled={busy !== null} onClick={() => void save(0)}>{t("saveDraft")}</Button>}
                </div>
              </div>
            )}
            {step !== "finish" && <div className="mt-6 flex justify-end gap-2">{at > 0 && <Button variant="outline" onClick={() => setStep(STEPS[at - 1]!)}>{t("back")}</Button>}<Button variant="outline" onClick={() => setStep(STEPS[at + 1]!)}>{t("next")}</Button></div>}
          </TabPanel>
          <EventPreview form={form} />
        </div>
      </Card>
    </>
  );
}
