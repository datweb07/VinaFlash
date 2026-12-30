"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { useTodo } from "@/components/admin/shell";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { Dialog, FormDialog, useAct, useAsk } from "@/components/ui/dialog";
import { Badge, Button, buttonClass, Card, Checkbox, Field, Input, Note, Select, Textarea, type Tone } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { SearchInput } from "@/components/ui/search-input";
import { Stat } from "@/components/ui/stat";
import { TabPanel, Tabs } from "@/components/ui/tabs";
import { Link } from "@/i18n/navigation";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import { useUrlState } from "@/lib/use-url-state";

interface Period { amountVnd: number; orders: number }
interface Overview {
  enabled: boolean; configProblems: string[]; canReconcile: boolean; today: Period; week: Period; month: Period; byPackage: { name: string; amountVnd: number; orders: number }[];
  successRate: number; missedWebhooks: number; warning?: string | null; warningCode?: "silent" | "often" | null; lastReconcile?: { startedAtUtc: string; summary?: string | null; error?: string | null } | null;
}
interface Order {
  id: string; code: string; email?: string | null; packageName: string; amountVnd: number; receivedVnd: number; gems: number; status: string; createdAtUtc: string; gemsRevoked: number; kind?: number; adminNote?: string | null;
}
interface Step { atUtc: string; title: string; detail?: string | null; code?: "created" | "moneyIn" | "gemsAdded" | "planOpened" | null; amountVnd?: number | null; outcome?: string | null }
interface Transfer { id: string; transferredAtUtc: string; amountVnd: number; content: string; gateway: string; outcome: string; orderCode?: string | null; note?: string | null }
interface Package { id: string; kind?: number; code: string; name: string; priceVnd: number; gems: number; sortOrder: number; isActive: boolean; adminOnly: boolean }

const STATUS = { Pending: "neutral", Paid: "success", Expired: "neutral", Cancelled: "neutral", Underpaid: "warning", NeedsReview: "error", Refunded: "warning" } as const satisfies Record<string, Tone>;
type Status = keyof typeof STATUS;
const OUTCOMES = ["Credited", "Overpaid", "Underpaid", "DuplicatePayment", "Unmatched", "NeedsReview"] as const;
const TABS = ["orders", "transfers", "packages"] as const;
const BASE = "api/admin/payments";
const REFRESH = ["payments", "todo"];

export default function PaymentsPage() {
  const t = useTranslations("admin.payments");
  const waiting = useTodo().data?.unmatchedPayments ?? 0;
  const { values, set } = useUrlState({ tab: "orders", q: "", status: "" });
  const tab = TABS.find((x) => x === values.tab) ?? "orders";
  return (
    <>
      <PageHead title={t("title")} />
      <Revenue />
      <Card>
        <Tabs id="pay" label={t("title")} value={tab} onChange={(key) => set({ tab: key, q: "", status: "" })} className="mb-4"
          items={TABS.map((key) => ({ key, label: key === "transfers" && waiting > 0 ? t("transfersWaiting", { count: waiting }) : t(`tabs.${key}`) }))} />
        <TabPanel id="pay" value={tab}>{tab === "orders" ? <Orders /> : tab === "transfers" ? <Transfers /> : <Packages />}</TabPanel>
      </Card>
    </>
  );
}

function Revenue() {
  const t = useTranslations("admin.payments");
  const fmt = useFmt();
  const { act, busy } = useAct();
  const query = useQuery({ queryKey: ["payments", "overview"], queryFn: () => apiFetch<Overview>(`${BASE}/overview`) });
  return (
    <QueryView query={query}>
      {(d) => {
        const selling = d.enabled && d.configProblems.length === 0;
        const period = (p: Period) => ({ value: fmt.vnd(p.amountVnd), note: t("orderCount", { count: p.orders }) });
        return (
          <Card title={t("revenue")} action={<Badge tone={selling ? "success" : "warning"}>{t(selling ? "selling" : "notSelling")}</Badge>}>
            {!selling && <Note tone="warning" className="mb-4">{t.rich("setupMissing", { link: (chunks) => <Link href="/admin/health" className="underline">{chunks}</Link> })}</Note>}
            {(d.warningCode || d.warning) && <Note tone="error" className="mb-4">{d.warningCode ? t(`warnings.${d.warningCode}`) : d.warning}</Note>}
            <dl className="grid grid-cols-2 gap-x-6 gap-y-5 lg:grid-cols-4">
              <Stat label={t("today")} {...period(d.today)} />
              <Stat label={t("week")} {...period(d.week)} />
              <Stat label={t("month")} {...period(d.month)} />
              <Stat label={t("successRate")} value={fmt.percent(d.successRate * 100)} note={t("successNote")} />
            </dl>
            {d.byPackage.length > 0 && <p className="mt-5 text-sm"><span className="text-[var(--web-soft)]">{t("byPackage")}</span> {d.byPackage.map((p) => t("packageSum", { name: p.name, amount: fmt.vnd(p.amountVnd), count: p.orders })).join("; ")}</p>}
            <div className="mt-5 flex flex-wrap items-center justify-between gap-3 border-t-2 border-[var(--border-subtle)] pt-4 text-sm">
              <div className="min-w-0 flex-1 basis-64">
                <p className="font-bold">{t("checkTitle")}</p>
                <p className="text-[13px] text-[var(--web-soft)]">{d.lastReconcile ? t("lastCheck", { at: fmt.dateTime(d.lastReconcile.startedAtUtc), result: d.lastReconcile.error ?? d.lastReconcile.summary ?? "" }) : t("neverChecked")}</p>
                {!d.canReconcile && <p className="text-[13px] font-semibold text-[var(--web-warning-text)]">{t("cannotCheck")}</p>}
              </div>
              <Button variant="outline" disabled={busy !== null} onClick={() => void act("check", () => sendJson(`${BASE}/reconcile`, "POST"), t("checked"), REFRESH)}>{t(busy ? "checking" : "checkNow")}</Button>
            </div>
          </Card>
        );
      }}
    </QueryView>
  );
}

function Orders() {
  const t = useTranslations("admin.payments");
  const fmt = useFmt();
  const { values, page, set, filtered } = useUrlState({ q: "", status: "" });
  const [open, setOpen] = React.useState<string | null>(null);
  const filter = new URLSearchParams({ ...(values.status && { status: values.status }), ...(values.q && { search: values.q }) });
  const query = useQuery({
    queryKey: ["payments", "orders", filter.toString(), page], placeholderData: (old) => old,
    queryFn: () => apiFetch<{ items: Order[]; total: number; page: number; pageSize: number }>(`${BASE}/orders?${filter}&page=${page}`),
  });
  const d = query.data;
  return (
    <>
      <div className="mb-4 flex flex-wrap gap-3">
        <SearchInput value={values.q} onChange={(q) => set({ q })} label={t("searchOrders")} className="w-full sm:w-auto sm:min-w-64 sm:flex-1" />
        <Select aria-label={t("status")} value={values.status} onChange={(e) => set({ status: e.target.value })} className="w-auto flex-1 sm:max-w-52">
          <option value="">{t("anyStatus")}</option>
          {(Object.keys(STATUS) as Status[]).map((s) => <option key={s} value={s}>{t(`statuses.${s}`)}</option>)}
        </Select>
        <a href={`/api/proxy/${BASE}/orders.csv?${filter}`} download className={buttonClass("outline")}>{t("download")}</a>
      </div>
      <DataTable label={t("tabs.orders")} query={query} rows={d?.items} rowKey={(o) => o.id} filtered={filtered} onClear={() => set({ q: "", status: "" })} empty={{ title: t("noOrders"), hint: t("noOrdersHint") }}
        paging={d && { page: d.page, pages: Math.max(1, Math.ceil(d.total / d.pageSize)), total: d.total, onPage: (p) => set({ page: p }) }}
        columns={[
          { key: "code", header: t("order"), cell: (o) => <><p className="font-bold">{o.code}</p><p className="break-all text-[13px] text-[var(--web-soft)]">{o.email ?? t("deletedAccount")}</p></> },
          { key: "package", header: t("package"), cell: (o) => o.packageName },
          { key: "amount", header: t("amount"), right: true, cell: (o) => fmt.vnd(o.amountVnd) },
          { key: "status", header: t("status"), cell: (o) => <Badge tone={STATUS[o.status as Status] ?? "neutral"}>{t(`statuses.${o.status in STATUS ? (o.status as Status) : "Pending"}`)}</Badge> },
          { key: "at", header: t("created"), cell: (o) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(o.createdAtUtc)}</span> },
        ]}
        actions={(o) => <Button size="sm" variant="outline" onClick={() => setOpen(o.id)}>{t("open")}</Button>} />
      <OrderDialog key={open} id={open} onClose={() => setOpen(null)} />
    </>
  );
}

function OrderDialog({ id, onClose }: { id: string | null; onClose: () => void }) {
  const t = useTranslations("admin.payments");
  const fmt = useFmt();
  const labels = useLabels();
  const ask = useAsk();
  const [refunding, setRefunding] = React.useState(false);
  const query = useQuery({ queryKey: ["payments", "order", id], enabled: id !== null, queryFn: () => apiFetch<{ order: Order; currentGems: number; timeline: Step[] }>(`${BASE}/orders/${id}`) });
  const order = query.data?.order;
  const step = (s: Step) => {
    const amount = fmt.vnd(s.amountVnd ?? 0), outcome = OUTCOMES.find((o) => o === s.outcome);
    if (s.code) return { title: t(`steps.${s.code}`, { amount }), detail: outcome ? t(`outcomes.${outcome}`) : null };
    if (s.detail?.startsWith("{")) return { title: labels.auditAction(s.title), detail: labels.details(s.detail).map((d) => `${d.label}: ${d.value}`).join(", ") };
    return { title: s.title, detail: s.detail ?? null };
  };
  return (
    <>
      <Dialog open={id !== null && !refunding} onClose={onClose} title={order ? t("orderTitle", { code: order.code }) : t("order")} wide>
        <div className="mt-4">
          <QueryView query={query}>
            {({ order: o, currentGems, timeline }) => (
              <>
                <dl className="grid grid-cols-2 gap-x-6 gap-y-4 sm:grid-cols-4">
                  <Stat label={t("price")} value={fmt.vnd(o.amountVnd)} note={o.packageName} />
                  <Stat label={t("received")} value={fmt.vnd(o.receivedVnd)} />
                  <Stat label={t("walletNow")} value={fmt.num(currentGems)} note={o.gemsRevoked > 0 ? t("takenBack", { count: o.gemsRevoked }) : undefined} />
                  <Stat label={t("status")} value={<Badge tone={STATUS[o.status as Status] ?? "neutral"}>{t(`statuses.${o.status in STATUS ? (o.status as Status) : "Pending"}`)}</Badge>} />
                </dl>
                {o.adminNote && <p className="mt-4 text-sm"><span className="text-[var(--web-soft)]">{t("note")}</span> {o.adminNote}</p>}
                <h3 className="mb-2 mt-6 text-sm font-extrabold">{t("history")}</h3>
                <ol className="space-y-3 border-l-2 border-[var(--border-subtle)] pl-4 text-sm">
                  {timeline.map((s, i) => {
                    const { title, detail } = step(s);
                    return <li key={i}><p className="font-bold">{title}</p>{detail && <p className="break-words text-[13px]">{detail}</p>}<p className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(s.atUtc)}</p></li>;
                  })}
                </ol>
                <div className="mt-6 flex flex-wrap justify-end gap-2">
                  {["Paid", "Underpaid", "NeedsReview"].includes(o.status) && <Button variant="outline" onClick={() => setRefunding(true)}>{t("refund")}</Button>}
                  {!["Paid", "Refunded"].includes(o.status) && (
                    <Button variant="outline" onClick={() => ask({
                      title: t("approveTitle", { code: o.code }), text: t("approveText", { package: o.packageName, received: fmt.vnd(o.receivedVnd), price: fmt.vnd(o.amountVnd) }), confirm: t("approve"), danger: true, reason: true, word: t("approveWord"),
                      done: t("approved", { code: o.code }), refresh: REFRESH, run: (reason) => sendJson(`${BASE}/orders/${o.id}/approve`, "POST", { reason }),
                    })}>{t("approve")}</Button>
                  )}
                </div>
              </>
            )}
          </QueryView>
        </div>
      </Dialog>
      {order && <RefundDialog open={refunding} order={order} currentGems={query.data!.currentGems} onClose={() => setRefunding(false)} />}
    </>
  );
}

function RefundDialog({ open, order, currentGems, onClose }: { open: boolean; order: Order; currentGems: number; onClose: () => void }) {
  const t = useTranslations("admin.payments");
  const common = useTranslations("common");
  const fmt = useFmt();
  const [reason, setReason] = React.useState("");
  const [takeBack, setTakeBack] = React.useState(false);
  const plan = order.kind === 1, canTake = order.status === "Paid" && (plan || order.gems > 0);
  return (
    <FormDialog open={open} onClose={onClose} title={t("refundTitle", { code: order.code })} submit={t("refund")} danger disabled={reason.trim().length < 5} done={t("refunded", { code: order.code })} refresh={REFRESH}
      run={() => sendJson(`${BASE}/orders/${order.id}/refund`, "POST", { reason: reason.trim(), revokeGems: canTake && takeBack })}>
      <p className="text-sm">{t("refundText", { amount: fmt.vnd(order.receivedVnd) })}</p>
      {canTake && <Checkbox checked={takeBack} onChange={(e) => setTakeBack(e.target.checked)} label={plan ? t("takeBackPlan") : t("takeBack", { count: order.gems })} hint={plan ? t("takeBackPlanHint") : t(currentGems < order.gems ? "takeBackPart" : "takeBackAll", { count: currentGems })} />}
      <Field label={common("reason")} hint={common("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}

function Transfers() {
  const t = useTranslations("admin.payments");
  const fmt = useFmt();
  const ask = useAsk();
  const [linking, setLinking] = React.useState<Transfer | null>(null);
  const query = useQuery({ queryKey: ["payments", "events"], queryFn: () => apiFetch<Transfer[]>(`${BASE}/events`) });
  const handled = (e: Transfer) => ask({
    title: t("handledTitle", { amount: fmt.vnd(e.amountVnd) }), text: t("handledText"), confirm: t("handled"), reason: true, done: t("handledDone"), refresh: REFRESH,
    run: (reason) => sendJson(`${BASE}/events/${e.id}/resolve`, "POST", { reason }),
  });
  return (
    <>
      <DataTable label={t("tabs.transfers")} query={query} rows={query.data} rowKey={(e) => e.id} empty={{ title: t("noTransfers"), hint: t("noTransfersHint") }}
        columns={[
          { key: "amount", header: t("amount"), sort: (e) => e.amountVnd, cell: (e) => <span className="font-bold">{fmt.vnd(e.amountVnd)}</span> },
          { key: "why", header: t("why"), cell: (e) => <>{t(`outcomes.${OUTCOMES.find((o) => o === e.outcome) ?? "NeedsReview"}`)}{e.orderCode && <p className="text-[13px] text-[var(--web-soft)]">{e.orderCode}</p>}</> },
          { key: "content", header: t("content"), cell: (e) => <span className="block max-w-sm break-words">{e.content || t("noContent")}{e.note && <span className="block text-[13px] text-[var(--web-soft)]">{e.note}</span>}</span> },
          { key: "bank", header: t("bank"), cell: (e) => e.gateway },
          { key: "at", header: t("arrived"), sort: (e) => e.transferredAtUtc, cell: (e) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(e.transferredAtUtc)}</span> },
        ]}
        actions={(e) => e.orderCode
          ? <Button size="sm" variant="outline" onClick={() => handled(e)}>{t("handled")}</Button>
          : <><Button size="sm" variant="outline" onClick={() => setLinking(e)}>{t("link")}</Button><RowMenu name={fmt.vnd(e.amountVnd)} items={[{ label: t("handled"), onSelect: () => handled(e) }]} /></>} />
      <LinkDialog key={linking?.id} transfer={linking} onClose={() => setLinking(null)} />
    </>
  );
}

function LinkDialog({ transfer, onClose }: { transfer: Transfer | null; onClose: () => void }) {
  const t = useTranslations("admin.payments");
  const common = useTranslations("common");
  const fmt = useFmt();
  const [code, setCode] = React.useState("");
  const [reason, setReason] = React.useState("");
  return (
    <FormDialog open={transfer !== null} onClose={onClose} title={t("linkTitle", { amount: fmt.vnd(transfer?.amountVnd ?? 0) })} submit={t("link")} disabled={!code.trim() || reason.trim().length < 5} done={t("linked")} refresh={REFRESH}
      run={() => sendJson(`${BASE}/events/${transfer!.id}/attach`, "POST", { orderCode: code.trim(), reason: reason.trim() })}>
      <p className="text-sm">{t("linkText")}</p>
      <Field label={t("orderCode")} hint={t("orderCodeHint")}><Input autoComplete="off" value={code} onChange={(e) => setCode(e.target.value)} /></Field>
      <Field label={common("reason")} hint={common("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}

const NEW: Package = { id: "", code: "", name: "", priceVnd: 19000, gems: 100, sortOrder: 10, isActive: true, adminOnly: false };

function Packages() {
  const t = useTranslations("admin.payments");
  const fmt = useFmt();
  const ask = useAsk();
  const [draft, setDraft] = React.useState<Package | null>(null);
  const query = useQuery({ queryKey: ["payments", "packages"], queryFn: () => apiFetch<Package[]>(`${BASE}/packages`) });
  const toggle = (p: Package) => ask({
    title: t(p.isActive ? "hideTitle" : "showTitle", { name: p.name }), text: t(p.isActive ? "hideText" : "showText"), confirm: t(p.isActive ? "hide" : "show"), done: t(p.isActive ? "hidden" : "shown", { name: p.name }), refresh: REFRESH,
    run: () => sendJson(`${BASE}/packages/${p.id}`, "PUT", { ...p, isActive: !p.isActive }),
  });
  return (
    <>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <p className="max-w-prose text-sm text-[var(--web-soft)]">{t.rich("packagesHint", { link: (chunks) => <Link href="/admin/plans" className="font-bold text-[var(--web-link)] underline">{chunks}</Link> })}</p>
        <Button variant="outline" onClick={() => setDraft(NEW)}>{t("addPackage")}</Button>
      </div>
      <DataTable label={t("tabs.packages")} query={query} rows={query.data?.filter((p) => p.kind !== 1)} rowKey={(p) => p.id} empty={{ title: t("noPackages") }}
        columns={[
          { key: "name", header: t("package"), sort: (p) => p.name, cell: (p) => <><p className="font-bold">{p.name}</p>{p.adminOnly && <p className="text-[13px] text-[var(--web-soft)]">{t("adminOnly")}</p>}</> },
          { key: "price", header: t("price"), right: true, sort: (p) => p.priceVnd, cell: (p) => fmt.vnd(p.priceVnd) },
          { key: "gems", header: t("gems"), right: true, sort: (p) => p.gems, cell: (p) => <>{fmt.num(p.gems)}<p className="text-[13px] text-[var(--web-soft)]">{t("perGem", { amount: fmt.vnd(Math.round(p.priceVnd / Math.max(1, p.gems))) })}</p></> },
          { key: "status", header: t("status"), sort: (p) => Number(p.isActive), cell: (p) => <Badge tone={p.isActive ? "success" : "neutral"}>{t(p.isActive ? "visible" : "notVisible")}</Badge> },
        ]}
        actions={(p) => <><Button size="sm" variant="outline" onClick={() => setDraft(p)}>{t("editPackage")}</Button><RowMenu name={p.name} items={[{ label: t(p.isActive ? "hide" : "show"), onSelect: () => toggle(p) }]} /></>} />
      <PackageDialog key={draft?.id ?? "none"} start={draft} onClose={() => setDraft(null)} />
    </>
  );
}

function PackageDialog({ start, onClose }: { start: Package | null; onClose: () => void }) {
  const t = useTranslations("admin.payments");
  const common = useTranslations("common");
  const [d, setD] = React.useState({ ...NEW, ...start, priceVnd: String(start?.priceVnd ?? NEW.priceVnd), gems: String(start?.gems ?? NEW.gems), sortOrder: String(start?.sortOrder ?? NEW.sortOrder) });
  const price = Number(d.priceVnd), gems = Number(d.gems);
  const badPrice = !Number.isInteger(price) || price < 1000 || price > 10_000_000, badGems = !Number.isInteger(gems) || gems < 1;
  const text = (key: "code" | "name" | "priceVnd" | "gems" | "sortOrder") => ({ value: d[key], onChange: (e: React.ChangeEvent<HTMLInputElement>) => setD({ ...d, [key]: e.target.value }) });
  return (
    <FormDialog open={start !== null} onClose={onClose} title={start?.id ? t("editTitle", { name: start.name }) : t("addPackage")} submit={t(start?.id ? "savePackage" : "addPackage")} disabled={!d.code.trim() || !d.name.trim() || badPrice || badGems}
      done={t("packageSaved", { name: d.name })} refresh={REFRESH}
      run={() => sendJson(start?.id ? `${BASE}/packages/${start.id}` : `${BASE}/packages`, start?.id ? "PUT" : "POST", { ...d, priceVnd: price, gems, sortOrder: Number(d.sortOrder) || 0 })}>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={t("name")} hint={common("learnerText")}><Input maxLength={80} {...text("name")} /></Field>
        <Field label={t("code")} hint={t("codeHint")}><Input maxLength={40} {...text("code")} /></Field>
        <Field label={t("priceVnd")} hint={t("priceHint")} error={badPrice && t("priceRange")}><Input type="number" {...text("priceVnd")} /></Field>
        <Field label={t("gemCount")} error={badGems && t("gemRange")}><Input type="number" {...text("gems")} /></Field>
        <Field label={t("position")} hint={t("positionHint")}><Input type="number" {...text("sortOrder")} /></Field>
      </div>
      <Checkbox label={t("onlyAdmins")} hint={t("onlyAdminsHint")} checked={d.adminOnly} onChange={(e) => setD({ ...d, adminOnly: e.target.checked })} />
    </FormDialog>
  );
}
