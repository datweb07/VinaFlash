"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { type PickedUser, UserPicker } from "@/components/admin/user-picker";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { FormDialog, useAsk, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, Card, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { Stat } from "@/components/ui/stat";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";

interface Dashboard { coinsIssued: number; coinsSpent: number; gemsIssued: number; gemsSpent: number; coinSinkRatio: number; inflationWarning: boolean }
interface Item {
  id: string; code: string; name: string; description: string; category: number; currency: number; price: number; maxPerUser?: number | null; maxOwnedQuantity?: number | null;
  isActive: boolean; sortOrder: number; iconKey?: string | null;
}

export default function EconomyPage() {
  const t = useTranslations("admin.economy");
  const fmt = useFmt();
  const ask = useAsk();
  const [adjusting, setAdjusting] = React.useState(false);
  const [editing, setEditing] = React.useState<Item | null>(null);
  const dash = useQuery({ queryKey: ["economy"], queryFn: () => apiFetch<Dashboard>("api/admin/economy/dashboard?days=30") });
  const shop = useQuery({ queryKey: ["shop-items"], queryFn: () => apiFetch<Item[]>("api/admin/economy/shop-items") });
  const price = (i: Item) => t(i.currency === 1 ? "gemPrice" : "coinPrice", { count: i.price });
  const toggle = (i: Item) => ask({
    title: t(i.isActive ? "hideTitle" : "showTitle", { name: i.name }), text: t(i.isActive ? "hideText" : "showText", { price: price(i) }), confirm: t(i.isActive ? "hide" : "show"),
    done: t(i.isActive ? "hidden" : "shown", { name: i.name }), refresh: ["shop-items"], run: () => sendJson(`api/admin/economy/shop-items/${i.id}`, "PUT", { ...i, isActive: !i.isActive }),
  });
  return (
    <>
      <PageHead title={t("title")} action={<Button size="sm" onClick={() => setAdjusting(true)}>{t("adjust")}</Button>} />
      <QueryView query={dash}>
        {(d) => (
          <Card title={t("last30")} action={<Badge tone={d.inflationWarning ? "warning" : "success"}>{t(d.inflationWarning ? "tooMany" : "balanced")}</Badge>}>
            <dl className="grid grid-cols-2 gap-x-6 gap-y-5 lg:grid-cols-5">
              <Stat label={t("coinsIssued")} value={fmt.num(d.coinsIssued)} />
              <Stat label={t("coinsSpent")} value={fmt.num(d.coinsSpent)} />
              <Stat label={t("share")} value={fmt.percent(d.coinSinkRatio * 100)} />
              <Stat label={t("gemsIssued")} value={fmt.num(d.gemsIssued)} />
              <Stat label={t("gemsSpent")} value={fmt.num(d.gemsSpent)} />
            </dl>
            <p className="mt-4 max-w-prose text-sm text-[var(--web-soft)]">{t(d.inflationWarning ? "tooManyText" : "balancedText")}</p>
          </Card>
        )}
      </QueryView>
      <Card title={t("items")}>
        <DataTable label={t("items")} query={shop} rows={shop.data} rowKey={(i) => i.id} empty={{ title: t("noItems") }}
          columns={[
            { key: "name", header: t("item"), sort: (i) => i.name, cell: (i) => <><p className="font-bold">{i.name}</p><p className="max-w-lg text-[13px] text-[var(--web-soft)]">{i.description}</p></> },
            { key: "price", header: t("price"), sort: (i) => i.price, right: true, cell: price },
            { key: "status", header: t("status"), sort: (i) => Number(i.isActive), cell: (i) => <Badge tone={i.isActive ? "success" : "neutral"}>{t(i.isActive ? "onSale" : "notOnSale")}</Badge> },
          ]}
          actions={(i) => (
            <>
              <Button size="sm" variant="outline" onClick={() => setEditing(i)}>{t("edit")}</Button>
              <RowMenu name={i.name} items={[{ label: t(i.isActive ? "hide" : "show"), onSelect: () => toggle(i) }]} />
            </>
          )} />
      </Card>
      <AdjustDialog key={String(adjusting)} open={adjusting} onClose={() => setAdjusting(false)} />
      <ItemDialog key={editing?.id} item={editing} onClose={() => setEditing(null)} />
    </>
  );
}

function AdjustDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const t = useTranslations("admin.economy");
  const common = useTranslations("common");
  const [user, setUser] = React.useState<PickedUser | null>(null);
  const [currency, setCurrency] = React.useState("0");
  const [amount, setAmount] = React.useState("100");
  const [reason, setReason] = React.useState("");
  const key = useOnceKey(user?.id, currency, amount, reason);
  const count = Number(amount), bad = !Number.isInteger(count) || count === 0 || Math.abs(count) > 1_000_000;
  return (
    <FormDialog open={open} onClose={onClose} title={t("adjust")} submit={t(count < 0 ? "take" : "give")} disabled={!user || bad || reason.trim().length < 5} refresh={["economy", "support"]}
      done={t(count < 0 ? "taken" : "given", { count: Math.abs(count), unit: t(currency === "1" ? "gems" : "coins"), name: user?.displayName ?? "" })}
      run={() => sendJson("api/admin/economy/adjust", "POST", { userId: user!.id, currency: Number(currency), deltaAmount: count, reason: reason.trim(), idempotencyKey: `admin:${key}` })}>
      <UserPicker value={user} onChange={setUser} />
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={t("unit")}><Select value={currency} onChange={(e) => setCurrency(e.target.value)}><option value="0">{t("coins")}</option><option value="1">{t("gems")}</option></Select></Field>
        <Field label={t("amount")} hint={t("amountHint")} error={bad && t("amountRange")}><Input type="number" value={amount} onChange={(e) => setAmount(e.target.value)} /></Field>
      </div>
      <Field label={common("reason")} hint={common("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}

function ItemDialog({ item, onClose }: { item: Item | null; onClose: () => void }) {
  const t = useTranslations("admin.economy");
  const common = useTranslations("common");
  const [draft, setDraft] = React.useState(item);
  const [text, setText] = React.useState(String(item?.price ?? 0));
  const price = Number(text);
  return (
    <FormDialog open={item !== null} onClose={onClose} title={t("editTitle", { name: item?.name ?? "" })} submit={t("save")} disabled={!draft?.name.trim() || text === "" || !Number.isInteger(price) || price < 0} refresh={["shop-items"]}
      done={t("saved", { name: draft?.name ?? "" })} run={() => sendJson(`api/admin/economy/shop-items/${draft!.id}`, "PUT", { ...draft, price })}>
      {draft && (
        <>
          <Field label={t("name")} hint={common("learnerText")}><Input maxLength={120} value={draft.name} onChange={(e) => setDraft({ ...draft, name: e.target.value })} /></Field>
          <Field label={t("description")} hint={common("learnerText")}><Textarea maxLength={400} value={draft.description} onChange={(e) => setDraft({ ...draft, description: e.target.value })} /></Field>
          <Field label={t(draft.currency === 1 ? "priceGems" : "priceCoins")}><Input type="number" min={0} value={text} onChange={(e) => setText(e.target.value)} /></Field>
        </>
      )}
    </FormDialog>
  );
}
