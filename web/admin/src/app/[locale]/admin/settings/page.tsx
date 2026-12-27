"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { ChevronRight } from "lucide-react";
import { useTranslations } from "next-intl";
import { PageHead, useUnsaved } from "@/components/admin/shell-parts";
import { QueryView } from "@/components/ui/data-table";
import { useAsk } from "@/components/ui/dialog";
import { Button, Card, Checkbox, Field, Input } from "@/components/ui/primitives";
import { Link } from "@/i18n/navigation";
import { apiFetch, sendJson } from "@/lib/api-client";
import { fromVnInput, toVnInput } from "@/lib/text";

interface Setting { key: string; valueJson: string; updatedAt: string }
type Range = readonly [min: number, max: number, fallback: number];

/** Khoảng và giá trị mặc định khớp với SettingCatalog và các lớp đọc ở máy chủ. */
const LEARNING = { dailyXpCapPerLesson: [1, 1000, 40] } as const satisfies Record<string, Range>;
const AI = { "ai.tutor.daily_turn_limit": [1, 100, 15], "ai.tutor.daily_global_cost_cap_usd": [0.01, 1000, 5] } as const satisfies Record<string, Range>;
const COINS = {
  lessonPassCoins: [0, 10000, 10], perfectLessonBonusCoins: [0, 10000, 5], dailyGoalCoins: [0, 10000, 15], dailyCoinEarnCap: [10, 10000, 120],
  streakMilestoneCoins: [0, 10000, 20], streakMilestoneGems: [0, 10000, 5], achievementUnlockGems: [0, 10000, 5],
} as const satisfies Record<string, Range>;
const FIELD = { dailyXpCapPerLesson: "xpCap", "ai.tutor.daily_turn_limit": "aiTurns", "ai.tutor.daily_global_cost_cap_usd": "aiCost" } as const;
const ELSEWHERE = [["switches", "/admin/features"], ["energy", "/admin/plans?tab=energy"], ["plans", "/admin/plans?tab=benefits"], ["packages", "/admin/payments?tab=packages"], ["versions", "/admin/releases"]] as const;
const FORMULA = "economyFormulas", BANNER = "web.banner";

const parse = (json?: string): unknown => { try { return JSON.parse(json ?? ""); } catch { return undefined; } };
/** Bản cũ có thể đã lưu số trong dấu nháy. */
const numberOf = (value: unknown, fallback: number) => { const n = typeof value === "string" ? Number(value) : value; return typeof n === "number" && Number.isFinite(n) ? n : fallback; };
const put = (key: string, value: unknown, reason: string, old?: Setting) =>
  sendJson(`api/admin/settings/${encodeURIComponent(key)}`, "PUT", { valueJson: JSON.stringify(value), reason, updatedAtUtc: old?.updatedAt ?? null });

export default function SettingsPage() {
  const t = useTranslations("admin.settings");
  const query = useQuery({ queryKey: ["settings"], queryFn: () => apiFetch<Setting[]>("api/admin/settings") });
  return (
    <>
      <PageHead title={t("title")} />
      <QueryView query={query} rows={8}>
        {(list) => {
          const row = (key: string) => list.find((s) => s.key === key);
          const single = (fields: Record<string, Range>) => Object.fromEntries(Object.entries(fields).map(([k, r]) => [k, numberOf(parse(row(k)?.valueJson), r[2])]));
          const formula = (parse(row(FORMULA)?.valueJson) ?? {}) as Record<string, unknown>;
          // Tên trường có thể viết hoa chữ đầu ở bản cũ
          const read = (key: string) => formula[key] ?? formula[key[0]!.toUpperCase() + key.slice(1)];
          const stamp = (keys: string[]) => keys.map((k) => row(k)?.updatedAt).join();
          return (
            <>
              <Banner key={stamp([BANNER])} row={row(BANNER)} />
              <Numbers key={`x${stamp(Object.keys(LEARNING))}`} section="learning" fields={LEARNING} values={single(LEARNING)} save={(next, reason) => put("dailyXpCapPerLesson", next.dailyXpCapPerLesson, reason, row("dailyXpCapPerLesson"))} />
              <Numbers key={`c${stamp([FORMULA])}`} section="coins" fields={COINS} values={Object.fromEntries(Object.entries(COINS).map(([k, r]) => [k, numberOf(read(k), r[2])]))} save={(next, reason) => put(FORMULA, next, reason, row(FORMULA))} />
              <Numbers key={`a${stamp(Object.keys(AI))}`} section="ai" fields={AI} values={single(AI)}
                save={async (next, reason, changed) => { for (const k of changed) await put(k, next[k], reason, row(k)); }} />
              <Card title={t("elsewhere.title")} hint={t("elsewhere.hint")}>
                <ul className="-mx-2">
                  {ELSEWHERE.map(([key, href]) => (
                    <li key={key}><Link href={href} className="flex items-center justify-between gap-3 rounded-xl px-2 py-2.5 text-sm font-bold hover:bg-[var(--bg-surface-hover)]">{t(`elsewhere.${key}`)}<ChevronRight className="h-4 w-4 shrink-0 text-[var(--web-soft)]" aria-hidden /></Link></li>
                  ))}
                </ul>
              </Card>
            </>
          );
        }}
      </QueryView>
    </>
  );
}

function Numbers({ section, fields, values, save }: {
  section: "learning" | "coins" | "ai"; fields: Record<string, Range>; values: Record<string, number>; save: (next: Record<string, number>, reason: string, changed: string[]) => Promise<unknown>;
}) {
  const t = useTranslations("admin.settings");
  const ask = useAsk();
  const [draft, setDraft] = React.useState<Record<string, string>>(() => Object.fromEntries(Object.entries(values).map(([k, v]) => [k, String(v)])));
  const next = Object.fromEntries(Object.entries(draft).map(([k, v]) => [k, Number(v)]));
  const money = (k: string) => k === "ai.tutor.daily_global_cost_cap_usd";
  const bad = (k: string) => { const [min, max] = fields[k]!, n = next[k]!; return draft[k]!.trim() === "" || !Number.isFinite(n) || n < min || n > max || !money(k) && !Number.isInteger(n); };
  const changed = Object.keys(fields).filter((k) => next[k] !== values[k]);
  useUnsaved(changed.length > 0);
  const name = (k: string) => t(`fields.${FIELD[k as keyof typeof FIELD] ?? (k as keyof typeof COINS)}`);
  return (
    <Card title={t(`${section}.title`)} hint={t(`${section}.hint`)}>
      <form noValidate onSubmit={(e) => {
        e.preventDefault();
        ask({
          title: t("saveTitle", { name: t(`${section}.title`) }), confirm: t("save"), reason: true, done: t("saved", { name: t(`${section}.title`) }), refresh: ["settings"],
          text: <><p>{t("saveText")}</p><ul className="list-disc pl-5">{changed.map((k) => <li key={k}>{t("change", { name: name(k), from: values[k]!, to: next[k]! })}</li>)}</ul></>,
          run: (reason) => save(next, reason, changed),
        });
      }}>
        <div className="grid gap-x-6 gap-y-4 sm:grid-cols-2 xl:grid-cols-3">
          {Object.entries(fields).map(([k, [min, max]]) => (
            <Field key={k} label={name(k)} error={bad(k) && t("range", { min, max })}><Input type="number" min={min} max={max} step={money(k) ? "0.01" : 1} value={draft[k]} onChange={(e) => setDraft({ ...draft, [k]: e.target.value })} /></Field>
          ))}
        </div>
        <Button type="submit" variant="outline" className="mt-5" disabled={changed.length === 0 || Object.keys(fields).some(bad)}>{t("save")}</Button>
      </form>
    </Card>
  );
}

interface BannerValue { on: boolean; textVi: string; textEn: string; link: string | null; startsAtUtc: string | null; endsAtUtc: string | null }

function Banner({ row }: { row?: Setting }) {
  const t = useTranslations("admin.settings.banner");
  const ask = useAsk();
  const start = { on: false, textVi: "", textEn: "", link: null, startsAtUtc: null, endsAtUtc: null, ...(parse(row?.valueJson) as Partial<BannerValue> | undefined) };
  const initial = { on: start.on, vi: start.textVi, en: start.textEn, link: start.link ?? "", from: toVnInput(start.startsAtUtc), to: toVnInput(start.endsAtUtc) };
  const [d, setD] = React.useState(initial);
  const dirty = JSON.stringify(d) !== JSON.stringify(initial);
  useUnsaved(dirty);
  const badLink = d.link.trim() !== "" && !/^https:\/\/[^\s/@]+\.[^\s@]+$/i.test(d.link.trim());
  const badTime = d.from !== "" && d.to !== "" && d.to <= d.from, over = d.on && d.to !== "" && new Date(fromVnInput(d.to)!).getTime() <= Date.now();
  const need = (text: string) => d.on && !text.trim() && t("needText");
  const text = (key: "vi" | "en" | "link" | "from" | "to") => ({ value: d[key], onChange: (e: React.ChangeEvent<HTMLInputElement>) => setD({ ...d, [key]: e.target.value }) });
  return (
    <Card title={t("title")} hint={t("hint")}>
      <form noValidate className="space-y-4" onSubmit={(e) => {
        e.preventDefault();
        ask({
          title: t(d.on ? "showTitle" : "hideTitle"), text: t(d.on ? "showText" : "hideText"), confirm: t("save"), reason: true, done: t("saved"), refresh: ["settings"],
          run: (reason) => put(BANNER, { on: d.on, textVi: d.vi.trim(), textEn: d.en.trim(), link: d.link.trim() || null, startsAtUtc: fromVnInput(d.from), endsAtUtc: fromVnInput(d.to) }, reason, row),
        });
      }}>
        <Checkbox label={t("on")} checked={d.on} onChange={(e) => setD({ ...d, on: e.target.checked })} />
        <div className="grid gap-4 md:grid-cols-2">
          <Field label={t("vi")} error={need(d.vi)}><Input maxLength={200} {...text("vi")} /></Field>
          <Field label={t("en")} error={need(d.en)}><Input maxLength={200} {...text("en")} /></Field>
          <Field label={t("from")} hint={t("fromHint")}><Input type="datetime-local" {...text("from")} /></Field>
          <Field label={t("to")} hint={t("toHint")} error={badTime ? t("badTime") : over && t("over")}><Input type="datetime-local" {...text("to")} /></Field>
        </div>
        <Field label={t("link")} hint={t("linkHint")} error={badLink && t("badLink")}><Input type="url" inputMode="url" maxLength={500} {...text("link")} /></Field>
        <Button type="submit" variant="outline" disabled={!dirty || badLink || badTime || !!need(d.vi) || !!need(d.en)}>{t("save")}</Button>
      </form>
    </Card>
  );
}
