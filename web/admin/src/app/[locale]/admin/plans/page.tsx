"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead, useUnsaved } from "@/components/admin/shell-parts";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { FormDialog, useAsk } from "@/components/ui/dialog";
import { Badge, Button, Card, Checkbox, Field, Input, Note, Select } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { SearchInput } from "@/components/ui/search-input";
import { Stat } from "@/components/ui/stat";
import { TabPanel, Tabs } from "@/components/ui/tabs";
import { Link } from "@/i18n/navigation";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import type { PlanReport } from "@/lib/types";
import { useUrlState } from "@/lib/use-url-state";

type Rules = Record<string, number | boolean>;
interface Settings { energy: Rules; plans: Rules; proOnSale: boolean; maxOnSale: boolean }
interface Holder { userId: string; email?: string | null; displayName?: string | null; tier: number; source: number; startsAtUtc: string; endsAtUtc: string; note?: string | null }
interface HolderPage { items: Holder[]; total: number; page: number; pageSize: number; pro: number; max: number; trial: number; expiringIn7Days: number }
interface Insight {
  learners7Days: number; ranOut7Days: number; leftAfterRunningOut: number; leftShare: number; advice: string; adviceCode?: "unknown" | "strict" | "fine" | null;
  days: { day: string; charged: number; practice: number; combo: number; bought: number; refunded: number; ranOut: number }[];
}
interface Product { id: string; code: string; name: string; priceVnd: number; gems: number; sortOrder: number; isActive: boolean; adminOnly: boolean; kind: number; tier: number; durationDays: number }

const BASE = "api/admin/plans", PACKAGES = "api/admin/payments/packages";
const TABS = ["prices", "people", "benefits", "energy"] as const;
const SOURCES = ["bought", "trial", "gift", "fromPro"] as const;
/** Khoảng hợp lệ khớp với PlanRules.Safe và EnergyRules.Safe ở máy chủ. */
const PLAN_FIELDS = { trialDays: [0, 60], proRepairsPerMonth: [0, 10], maxRepairsPerMonth: [0, 10], maxAiTurnsPerDay: [1, 500], freeAiSessionsPerWeek: [0, 7], offlineDays: [0, 30] } as const;
const ENERGY_FIELDS = {
  max: [1, 1000], lessonCost: [0, 1000], practiceReward: [0, 1000], practiceRewardsPerDay: [0, 50], comboChancePercent: [0, 100], comboMaxPerLesson: [0, 1000], comboMaxPerDay: [0, 1000],
  refillCoins: [0, 100000], refillGems: [0, 100000], refillsPerDay: [0, 50], newcomerDays: [0, 365], veteranDays: [0, 365],
} as const;

export default function PlansPage() {
  const t = useTranslations("admin.plans");
  const { values, set } = useUrlState({ tab: "prices", q: "", tier: "", soon: "" });
  const tab = TABS.find((x) => x === values.tab) ?? "prices";
  return (
    <>
      <PageHead title={t("title")} />
      <Tabs id="plans" label={t("title")} value={tab} onChange={(key) => set({ tab: key, q: "", tier: "", soon: "" })} items={TABS.map((key) => ({ key, label: t(`tabs.${key}`) }))} />
      <TabPanel id="plans" value={tab} className="space-y-5">
        {tab === "prices" ? <><Products /><Revenue /></> : tab === "people" ? <People /> : tab === "benefits" ? <RulesCard kind="plans" /> : <><RulesCard kind="energy" /><EnergyInsight /></>}
      </TabPanel>
    </>
  );
}

function RulesCard({ kind }: { kind: "plans" | "energy" }) {
  const query = useQuery({ queryKey: ["plans", "settings"], queryFn: () => apiFetch<Settings>(`${BASE}/settings`) });
  return <QueryView query={query}>{(s) => <RulesForm key={JSON.stringify(s[kind])} kind={kind} settings={s} />}</QueryView>;
}

/** Chỉ hiện ô có tên đọc được; trường lạ vẫn được gửi lại nguyên vẹn. */
function RulesForm({ kind, settings }: { kind: "plans" | "energy"; settings: Settings }) {
  const t = useTranslations("admin.plans");
  const ask = useAsk();
  const rules = settings[kind];
  const fields = (kind === "plans" ? PLAN_FIELDS : ENERGY_FIELDS) as Record<string, readonly [number, number]>;
  // Bật tắt năng lượng nằm ở trang Tính năng, ở đây chỉ gửi lại nguyên giá trị cũ
  const flags = kind === "plans" ? (["sellPro", "sellMax"] as const) : [];
  const [draft, setDraft] = React.useState<Record<string, string | boolean>>(() => Object.fromEntries(Object.entries(rules).map(([k, v]) => [k, typeof v === "number" ? String(v) : v])));
  const next = Object.fromEntries(Object.entries(draft).map(([k, v]) => [k, typeof v === "string" ? Number(v) : v]));
  // Không mức nào được vượt quá bình đầy, nếu không thì không ai học nổi một bài
  const range = (key: string) => { const [min, max] = fields[key]!; return ["lessonCost", "practiceReward", "comboMaxPerLesson"].includes(key) ? [min, Math.min(max, Number(draft.max) || max)] as const : [min, max] as const; };
  const bad = (key: string) => { const n = next[key] as number, [min, max] = range(key); return draft[key] === "" || !Number.isInteger(n) || n < min || n > max; };
  const changed = Object.keys(rules).some((k) => next[k] !== rules[k]);
  useUnsaved(changed);
  const name = (key: string) => t(`fields.${key}` as "fields.max");
  const save = (e: React.FormEvent) => {
    e.preventDefault();
    const changes = Object.keys(rules).filter((k) => next[k] !== rules[k]);
    ask({
      title: t(kind === "plans" ? "saveBenefitsTitle" : "saveEnergyTitle"), confirm: t("save"), reason: true, done: t(kind === "plans" ? "benefitsSaved" : "energySaved"), refresh: ["plans", "features"],
      text: <><p>{t("saveText")}</p><ul className="list-disc pl-5">{changes.map((k) => <li key={k}>{t("change", { name: name(k), from: show(rules[k]!), to: show(next[k]!) })}</li>)}</ul></>,
      run: (reason) => sendJson(`${BASE}/settings/${kind}`, "PUT", { rules: next, reason }),
    });
  };
  const show = (v: number | boolean) => (typeof v === "boolean" ? t(v ? "on" : "off") : String(v));
  return (
    <Card title={t(kind === "plans" ? "benefits" : "energyLevels")} action={kind === "energy" ? (
      <span className="flex items-center gap-3"><Badge tone={rules.enabled === true ? "success" : "neutral"}>{t(rules.enabled === true ? "energyOn" : "energyOff")}</Badge><Link href="/admin/features#energy" className="text-sm font-bold text-[var(--web-link)] hover:underline">{t("energySwitch")}</Link></span>
    ) : (
      <span className="flex gap-2"><Badge tone={settings.proOnSale ? "success" : "neutral"}>{t(settings.proOnSale ? "proOn" : "proOff")}</Badge><Badge tone={settings.maxOnSale ? "success" : "neutral"}>{t(settings.maxOnSale ? "maxOn" : "maxOff")}</Badge></span>
    )}>
      {kind === "plans" && rules.sellMax === true && !settings.maxOnSale && <Note tone="warning" className="mb-4">{t(settings.proOnSale || rules.sellPro !== true ? "maxNeedsAi" : "maxNeedsPayments")}</Note>}
      <form onSubmit={save} noValidate>
        <div className="mb-5 flex flex-wrap gap-x-8 gap-y-3 empty:hidden">
          {flags.map((k) => <Checkbox key={k} label={t(`fields.${k}`)} checked={draft[k] === true} onChange={(e) => setDraft({ ...draft, [k]: e.target.checked })} />)}
        </div>
        <div className="grid gap-x-6 gap-y-4 sm:grid-cols-2 xl:grid-cols-3">
          {Object.keys(fields).map((k) => {
            const [min, max] = range(k);
            return <Field key={k} label={name(k)} error={bad(k) && t("range", { min, max })}><Input type="number" min={min} max={max} value={String(draft[k] ?? "")} onChange={(e) => setDraft({ ...draft, [k]: e.target.value })} /></Field>;
          })}
        </div>
        <Button type="submit" className="mt-5" disabled={!changed || Object.keys(fields).some(bad)}>{t("save")}</Button>
      </form>
    </Card>
  );
}

function Products() {
  const t = useTranslations("admin.plans");
  const fmt = useFmt();
  const labels = useLabels();
  const ask = useAsk();
  const [draft, setDraft] = React.useState<Product | null>(null);
  const query = useQuery({ queryKey: ["plans", "products"], queryFn: () => apiFetch<Product[]>(PACKAGES) });
  const products = query.data?.filter((p) => p.kind === 1);
  const add = () => setDraft({ id: "", code: "", name: "", priceVnd: 49000, gems: 0, sortOrder: (products?.length ?? 0) + 1, isActive: false, adminOnly: false, kind: 1, tier: 1, durationDays: 30 });
  const toggle = (p: Product) => ask({
    title: t(p.isActive ? "hideTitle" : "showTitle", { name: p.name }), text: t(p.isActive ? "hideText" : "showText"), confirm: t(p.isActive ? "hide" : "show"), done: t(p.isActive ? "hidden" : "shown", { name: p.name }), refresh: ["plans"],
    run: () => sendJson(`${PACKAGES}/${p.id}`, "PUT", { ...p, isActive: !p.isActive }),
  });
  return (
    <Card title={t("priceList")} hint={t("priceHint")} action={<Button size="sm" variant="outline" onClick={add}>{t("add")}</Button>}>
      <DataTable label={t("priceList")} query={query} rows={products} rowKey={(p) => p.id} empty={{ title: t("noProducts"), hint: t("noProductsHint") }}
        columns={[
          { key: "name", header: t("plan"), sort: (p) => p.name, cell: (p) => <><p className="font-bold">{p.name}</p><p className="text-[13px] text-[var(--web-soft)]">{labels.find("tier", String(p.tier))}{p.adminOnly && `, ${t("adminOnly")}`}</p></> },
          { key: "days", header: t("length"), right: true, sort: (p) => p.durationDays, cell: (p) => t("days", { count: p.durationDays }) },
          { key: "price", header: t("price"), right: true, sort: (p) => p.priceVnd, cell: (p) => <>{fmt.vnd(p.priceVnd)}<p className="text-[13px] text-[var(--web-soft)]">{t("per30", { amount: fmt.vnd(Math.round((p.priceVnd * 30) / Math.max(1, p.durationDays))) })}</p></> },
          { key: "status", header: t("status"), sort: (p) => Number(p.isActive), cell: (p) => <Badge tone={p.isActive ? "success" : "neutral"}>{t(p.isActive ? "visible" : "notVisible")}</Badge> },
        ]}
        actions={(p) => <><Button size="sm" variant="outline" onClick={() => setDraft(p)}>{t("edit")}</Button><RowMenu name={p.name} items={[{ label: t(p.isActive ? "hide" : "show"), onSelect: () => toggle(p) }]} /></>} />
      {draft && <ProductDialog key={draft.id} start={draft} onClose={() => setDraft(null)} />}
    </Card>
  );
}

function ProductDialog({ start, onClose }: { start: Product; onClose: () => void }) {
  const t = useTranslations("admin.plans");
  const common = useTranslations("common");
  const [d, setD] = React.useState({ ...start, priceVnd: String(start.priceVnd), durationDays: String(start.durationDays), sortOrder: String(start.sortOrder) });
  const price = Number(d.priceVnd), days = Number(d.durationDays);
  const badPrice = !Number.isInteger(price) || price < 1000 || price > 10_000_000, badDays = !Number.isInteger(days) || days < 1 || days > 3650;
  const text = (key: "code" | "name" | "priceVnd" | "durationDays" | "sortOrder") => ({ value: d[key], onChange: (e: React.ChangeEvent<HTMLInputElement>) => setD({ ...d, [key]: e.target.value }) });
  return (
    <FormDialog open onClose={onClose} title={start.id ? t("editTitle", { name: start.name }) : t("add")} submit={t(start.id ? "saveProduct" : "add")} disabled={!d.code.trim() || !d.name.trim() || badPrice || badDays} done={t("productSaved", { name: d.name })} refresh={["plans"]}
      run={() => { const { id, ...body } = { ...d, priceVnd: price, durationDays: days, sortOrder: Number(d.sortOrder) || 0 }; return sendJson(id ? `${PACKAGES}/${id}` : PACKAGES, id ? "PUT" : "POST", body); }}>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={t("name")} hint={common("learnerText")}><Input maxLength={80} {...text("name")} /></Field>
        <Field label={t("code")} hint={t("codeHint")}><Input maxLength={40} {...text("code")} /></Field>
        <Field label={t("kind")}><Select value={d.tier} onChange={(e) => setD({ ...d, tier: Number(e.target.value) })}><option value="1">Pro</option><option value="2">Max</option></Select></Field>
        <Field label={t("lengthDays")} error={badDays && t("daysRange")}><Input type="number" {...text("durationDays")} /></Field>
        <Field label={t("priceVnd")} error={badPrice && t("priceRange")}><Input type="number" {...text("priceVnd")} /></Field>
        <Field label={t("position")} hint={t("positionHint")}><Input type="number" {...text("sortOrder")} /></Field>
      </div>
      <Checkbox label={t("onlyAdmins")} checked={d.adminOnly} onChange={(e) => setD({ ...d, adminOnly: e.target.checked })} />
    </FormDialog>
  );
}

function Revenue() {
  const t = useTranslations("admin.plans");
  const fmt = useFmt();
  const query = useQuery({ queryKey: ["plans", "report"], queryFn: () => apiFetch<PlanReport>(`${BASE}/report`) });
  // Máy chủ trả tên tiếng Việt, tên gói nằm ở cuối
  const name = (text: string) => { const tier = /(Pro|Max)$/.exec(text)?.[1]; return tier ? t("revenuePlan", { tier }) : t("revenueGems"); };
  return (
    <Card title={t("revenue")}>
      <DataTable label={t("revenue")} query={query} rows={query.data?.revenueThisMonth} rowKey={(r) => r.name} empty={{ title: t("noRevenue") }} columns={[
        { key: "name", header: t("item"), sort: (r) => r.name, cell: (r) => <span className="font-bold">{name(r.name)}</span> },
        { key: "orders", header: t("orders"), right: true, sort: (r) => r.orders, cell: (r) => fmt.num(r.orders) },
        { key: "amount", header: t("amount"), right: true, sort: (r) => r.amountVnd, cell: (r) => fmt.vnd(r.amountVnd) },
      ]} />
    </Card>
  );
}

function People() {
  const t = useTranslations("admin.plans");
  const fmt = useFmt();
  const labels = useLabels();
  const ask = useAsk();
  const { values, page, set, filtered } = useUrlState({ q: "", tier: "", soon: "" });
  const params = new URLSearchParams({ page: String(page), expiring: String(values.soon === "1"), ...(values.tier && { tier: values.tier }), ...(values.q && { search: values.q }) }).toString();
  const query = useQuery({ queryKey: ["plans", "holders", params], placeholderData: (old) => old, queryFn: () => apiFetch<HolderPage>(`${BASE}/holders?${params}`) });
  const d = query.data;
  const nameOf = (h: Holder) => h.displayName ?? h.email ?? t("noName");
  const revoke = (h: Holder) => ask({
    title: t("revokeTitle", { name: nameOf(h) }), text: t("revokeText"), confirm: t("revoke"), danger: true, reason: true, done: t("revoked", { name: nameOf(h) }), refresh: ["plans", "user"],
    run: (reason) => sendJson(`${BASE}/users/${h.userId}/revoke`, "POST", { reason }),
  });
  return (
    <Card title={t("people")} hint={t("peopleHint")}>
      {d && <dl className="mb-6 grid grid-cols-2 gap-x-6 gap-y-5 lg:grid-cols-4"><Stat label="Pro" value={fmt.num(d.pro)} /><Stat label="Max" value={fmt.num(d.max)} /><Stat label={t("onTrial")} value={fmt.num(d.trial)} /><Stat label={t("endingSoon")} value={fmt.num(d.expiringIn7Days)} /></dl>}
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <SearchInput value={values.q} onChange={(q) => set({ q })} label={t("search")} className="w-full sm:w-auto sm:min-w-64 sm:flex-1" />
        <Select aria-label={t("plan")} value={values.tier} onChange={(e) => set({ tier: e.target.value })} className="w-auto flex-1 sm:max-w-40"><option value="">{t("anyPlan")}</option><option value="1">Pro</option><option value="2">Max</option></Select>
        <Checkbox label={t("onlyEnding")} checked={values.soon === "1"} onChange={(e) => set({ soon: e.target.checked ? "1" : "" })} />
      </div>
      <DataTable label={t("people")} query={query} rows={d?.items} rowKey={(h) => `${h.userId}-${h.startsAtUtc}`} filtered={filtered} onClear={() => set({ q: "", tier: "", soon: "" })} empty={{ title: t("noPeople"), hint: t("noPeopleHint") }}
        paging={d && { page: d.page, pages: Math.max(1, Math.ceil(d.total / d.pageSize)), total: d.total, onPage: (p) => set({ page: p }) }}
        columns={[
          { key: "name", header: t("person"), cell: (h) => <><Link href={`/admin/users/${h.userId}`} className="font-bold text-[var(--web-link)] hover:underline">{nameOf(h)}</Link><p className="break-all text-[13px] text-[var(--web-soft)]">{h.email}</p></> },
          { key: "plan", header: t("plan"), cell: (h) => <Badge tone="accent">{labels.find("tier", String(h.tier))}</Badge> },
          { key: "source", header: t("source"), cell: (h) => <>{t(`sources.${SOURCES[h.source] ?? "other"}`)}{h.note && <p className="max-w-xs break-words text-[13px] text-[var(--web-soft)]">{h.note}</p>}</> },
          { key: "ends", header: t("ends"), cell: (h) => fmt.date(h.endsAtUtc) },
        ]}
        actions={(h) => <RowMenu name={nameOf(h)} items={[{ label: t("revoke"), danger: true, onSelect: () => revoke(h) }]} />} />
    </Card>
  );
}

function EnergyInsight() {
  const t = useTranslations("admin.plans");
  const fmt = useFmt();
  const query = useQuery({ queryKey: ["plans", "insight"], queryFn: () => apiFetch<Insight>(`${BASE}/energy-insight`) });
  return (
    <QueryView query={query}>
      {(d) => (
        <Card title={t("tooStrict")}>
          <p className="mb-5 max-w-prose text-sm">{d.adviceCode ? t(`advice.${d.adviceCode}`) : d.advice}</p>
          <dl className="mb-6 grid gap-x-6 gap-y-5 sm:grid-cols-3">
            <Stat label={t("learners7")} value={fmt.num(d.learners7Days)} />
            <Stat label={t("ranOut7")} value={fmt.num(d.ranOut7Days)} />
            <Stat label={t("left")} value={t("leftValue", { count: d.leftAfterRunningOut, share: fmt.percent(d.leftShare * 100) })} note={t("leftNote")} />
          </dl>
          <DataTable label={t("energyByDay")} query={query} rows={d.days} rowKey={(x) => x.day} empty={{ title: t("noEnergyDays") }} columns={[
            { key: "day", header: t("day"), sort: (x) => x.day, cell: (x) => fmt.date(x.day) },
            ...(["charged", "practice", "combo", "bought", "refunded", "ranOut"] as const).map((k) => ({ key: k, header: t(`energy.${k}`), right: true, sort: (x: Insight["days"][number]) => x[k], cell: (x: Insight["days"][number]) => fmt.num(x[k]) })),
          ]} />
        </Card>
      )}
    </QueryView>
  );
}
