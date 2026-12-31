"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { FormDialog, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { Link } from "@/i18n/navigation";
import { apiFetch, sendJson } from "@/lib/api-client";

type Avatar = { backgroundCode: string; bodyCode: string; faceCode: string; hairCode: string; hatCode: string | null; accessoryCode: string | null; frameCode: string | null };
type Part = { id: string; code: string; name: string; layer: number; isUnlocked: boolean };
type Title = { code: string; name: string; isUnlocked: boolean };
type Appearance = { username: string; profileInitialized: boolean; storedAvatar: Avatar; avatar: Avatar; avatarSvg: string;
  selectedTitleCode: string | null; selectedTitleName: string | null; version: string; parts: Part[]; titles: Title[] };
type CatalogEntry = { id: string; code: string; name: string; description: string; layer: number | null; assetKey: string;
  unlockSource: number; shopItemCode: string | null; isDefault: boolean; sortOrder: number; isActive: boolean; isDeleted: boolean; version: string };
type Action = "username" | "avatar" | "reset" | "title";
const LAYERS = ["backgroundCode", "bodyCode", "faceCode", "hairCode", "hatCode", "accessoryCode", "frameCode"] as const;
const base = (id: string) => `api/admin/users/${id}/profile`;

export function UserAppearance({ id, onAudit }: { id: string; onAudit: () => void }) {
  const t = useTranslations("admin.appearance");
  const [dialog, setDialog] = React.useState<{ action: Action; data: Appearance } | null>(null);
  const [catalog, setCatalog] = React.useState(false);
  const query = useQuery({ queryKey: ["user", id, "appearance"], queryFn: ({ signal }) => apiFetch<Appearance>(`${base(id)}/appearance`, { signal }), refetchInterval: 10_000 });
  return <div className="space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <p className="max-w-3xl text-sm leading-relaxed text-[var(--web-soft)]">{t("hint")}</p>
      <div className="flex flex-wrap gap-2">
        <Button size="sm" variant="outline" onClick={onAudit}>{t("history")}</Button>
        <Button size="sm" variant="outline" disabled={query.isFetching} onClick={() => void query.refetch()}>{t("reload")}</Button>
        <Button size="sm" variant="outline" onClick={() => setCatalog(!catalog)}>{t(catalog ? "closeCatalog" : "catalog")}</Button>
      </div>
    </div>
    <QueryView query={query}>{(data) => <>
      {!data.profileInitialized && <p className="text-sm text-[var(--web-soft)]">{t("uninitialized")}</p>}
      <div className="grid gap-5 lg:grid-cols-[180px_minmax(0,1fr)]">
        <div className="flex flex-col items-center gap-2 rounded-xl bg-[var(--bg-surface-hover)] p-4">
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img alt={t("preview")} width={144} height={144} src={`data:image/svg+xml;charset=utf-8,${encodeURIComponent(data.avatarSvg)}`} />
          <p className="text-sm font-bold break-all">{data.username || t("noUsername")}</p>
          <p className="text-center text-sm text-[var(--web-soft)]">{data.selectedTitleName || t("noTitle")}</p>
        </div>
        <div className="space-y-4">
          <div className="flex flex-wrap gap-2">
            <Button size="sm" onClick={() => setDialog({ action: "username", data })}>{t("username")}</Button>
            <Button size="sm" variant="outline" onClick={() => setDialog({ action: "avatar", data })}>{t("avatar")}</Button>
            <Button size="sm" variant="outline" onClick={() => setDialog({ action: "reset", data })}>{t("reset")}</Button>
            <Button size="sm" variant="outline" onClick={() => setDialog({ action: "title", data })}>{t("title")}</Button>
          </div>
          <dl className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
            {LAYERS.map((field) => {
              const stored = data.storedAvatar[field];
              const current = data.avatar[field];
              return <div key={field} className="rounded-xl border border-[var(--border-subtle)] p-3 text-sm">
                <dt className="text-[var(--web-soft)]">{t(`layers.${field}`)}</dt>
                <dd className="mt-1 font-bold break-words">{data.parts.find((p) => p.code === current)?.name || current || t("none")}</dd>
                {stored !== current && <p className="mt-1 break-words text-[var(--web-soft)]">{t("stored", { code: stored || t("none") })}</p>}
              </div>;
            })}
          </dl>
          {data.selectedTitleCode && !data.selectedTitleName && <p className="text-sm text-[var(--web-soft)]">{t("unavailableTitle", { code: data.selectedTitleCode })}</p>}
        </div>
      </div>
    </>}</QueryView>
    {catalog && <AppearanceCatalog />}
    <AppearanceDialog key={`${id}-${dialog?.action}-${dialog?.data.version}`} id={id} dialog={dialog} onClose={() => setDialog(null)} />
  </div>;
}

function AppearanceDialog({ id, dialog, onClose }: { id: string; dialog: { action: Action; data: Appearance } | null; onClose: () => void }) {
  const t = useTranslations("admin.appearance");
  const common = useTranslations("common");
  const action = dialog?.action ?? "username";
  const data = dialog?.data;
  const [username, setUsername] = React.useState("");
  const [avatar, setAvatar] = React.useState(data?.avatar);
  const [titleCode, setTitleCode] = React.useState(data?.selectedTitleCode ?? "");
  const [reason, setReason] = React.useState("");
  const normalized = username.trim().toLowerCase();
  const badUsername = action === "username" && normalized !== "" && (!/^[a-z][a-z0-9_]{2,23}$/.test(normalized) || normalized === data?.username);
  const badAvatar = action === "avatar" && (!avatar || LAYERS.some((field, index) => !data?.parts.some((p) => p.layer === index && p.code === avatar[field] && p.isUnlocked)));
  const badTitle = action === "title" && titleCode !== "" && !data?.titles.some((t) => t.code === titleCode && t.isUnlocked);
  const key = useOnceKey(id, action, data?.version, normalized, avatar, titleCode, reason.trim());
  return <FormDialog open={dialog !== null} onClose={onClose} title={t(action)} submit={t("confirm")} danger={action === "username" || action === "reset" || (action === "title" && !titleCode)}
    disabled={reason.trim().length < 5 || reason.trim().length > 300 || badUsername || badAvatar || badTitle || (action === "title" && titleCode === (data?.selectedTitleCode ?? "")) || (action === "avatar" && LAYERS.every((field) => avatar?.[field] === data?.storedAvatar[field]))}
    refresh={["user", "users", "audit", "appearance-catalog"]} done={t("saved")}
    run={() => sendJson(`${base(id)}/${action === "reset" ? "avatar/reset" : action}`, action === "username" || action === "reset" ? "POST" : "PUT", {
      reason: reason.trim(), idempotencyKey: key, version: data!.version,
      ...(action === "username" ? { username: normalized || null } : action === "avatar" ? { avatar } : action === "title" ? { titleCode: titleCode || null } : {}),
    })}>
    <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t(`${action}Hint`)}</p>
    {action === "username" && <>
      <p className="break-all text-sm">{t("currentUsername", { name: data?.username || t("noUsername") })}</p>
      <Field label={t("newUsername")} hint={t("usernameRules")} error={badUsername && t("badUsername")}>
        <Input autoComplete="off" maxLength={24} value={username} onChange={(e) => setUsername(e.target.value)} />
      </Field>
    </>}
    {action === "avatar" && <div className="grid gap-3 sm:grid-cols-2">
      {LAYERS.map((field, index) => <Field key={field} label={t(`layers.${field}`)}><Select value={avatar?.[field] ?? ""} onChange={(e) => setAvatar({ ...avatar!, [field]: e.target.value })}>
        <option value="" disabled>{t("choose")}</option>
        {data?.parts.filter((p) => p.layer === index).map((p) => <option key={p.id} value={p.code} disabled={!p.isUnlocked}>{p.name}{p.isUnlocked ? "" : ` (${t("locked")})`}</option>)}
      </Select></Field>)}
    </div>}
    {action === "title" && <Field label={t("selectedTitle")}><Select value={titleCode} onChange={(e) => setTitleCode(e.target.value)}>
      <option value="">{t("noTitle")}</option>
      {data?.selectedTitleCode && !data.titles.some((title) => title.code === data.selectedTitleCode) && <option value={data.selectedTitleCode} disabled>{t("unavailableTitle", { code: data.selectedTitleCode })}</option>}
      {data?.titles.map((title) => <option key={title.code} value={title.code} disabled={!title.isUnlocked}>{title.name}{title.isUnlocked ? "" : ` (${t("locked")})`}</option>)}
    </Select></Field>}
    <Field label={common("reason")} hint={t("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
  </FormDialog>;
}

function AppearanceCatalog() {
  const t = useTranslations("admin.appearance");
  const [kind, setKind] = React.useState<"parts" | "titles">("parts");
  const [search, setSearch] = React.useState("");
  const [layer, setLayer] = React.useState("");
  const [editing, setEditing] = React.useState<{ kind: "parts" | "titles"; item: CatalogEntry } | null>(null);
  const query = useQuery({ queryKey: ["appearance-catalog", kind], queryFn: ({ signal }) => apiFetch<CatalogEntry[]>(`api/admin/appearance/${kind}`, { signal }) });
  const rows = query.data?.filter((item) => `${item.name} ${item.code}`.toLocaleLowerCase().includes(search.trim().toLocaleLowerCase()) && (kind === "titles" || !layer || String(item.layer) === layer));
  return <section className="space-y-4 border-t border-[var(--border-subtle)] pt-5" aria-label={t("catalog")}>
    <div className="flex flex-wrap items-center justify-between gap-3"><h3 className="font-extrabold">{t("catalog")}</h3><Link href="/admin/audit-logs" className="text-sm font-bold text-[var(--web-link)]">{t("catalogHistory")}</Link></div>
    <p className="max-w-3xl text-sm leading-relaxed text-[var(--web-soft)]">{t("catalogHint")}</p>
    <div className="grid gap-3 sm:grid-cols-3">
      <Field label={t("kind")}><Select value={kind} onChange={(e) => { setKind(e.target.value as "parts" | "titles"); setLayer(""); }}><option value="parts">{t("parts")}</option><option value="titles">{t("titles")}</option></Select></Field>
      <Field label={t("search")}><Input type="search" value={search} maxLength={100} onChange={(e) => setSearch(e.target.value)} /></Field>
      {kind === "parts" && <Field label={t("layer")}><Select value={layer} onChange={(e) => setLayer(e.target.value)}><option value="">{t("allLayers")}</option>{LAYERS.map((field, i) => <option key={field} value={i}>{t(`layers.${field}`)}</option>)}</Select></Field>}
    </div>
    <DataTable label={t("catalog")} query={query} rows={rows} rowKey={(r) => r.id} empty={{ title: t("noResults") }} columns={[
      { key: "name", header: t("name"), cell: (r) => <><p className="font-bold break-words">{r.name}</p><p className="text-[13px] text-[var(--web-soft)]">{r.code}</p>{r.isDefault && <Badge tone="neutral">{t("default")}</Badge>}</> },
      { key: "layer", header: t("layer"), cell: (r) => { const field = r.layer == null ? undefined : LAYERS[r.layer]; return field ? t(`layers.${field}`) : t("titles"); } },
      { key: "unlock", header: t("unlock"), cell: (r) => t(r.isDefault || r.unlockSource === 0 ? "free" : r.unlockSource === 1 ? "shop" : r.unlockSource === 2 ? "achievement" : "event") },
      { key: "order", header: t("order"), right: true, cell: (r) => r.sortOrder },
      { key: "status", header: t("status"), cell: (r) => <Badge tone={r.isActive && !r.isDeleted ? "success" : "neutral"}>{t(r.isDeleted ? "deleted" : r.isActive ? "active" : "hidden")}</Badge> },
    ]} actions={(item) => <Button size="sm" variant="outline" disabled={item.isDeleted} onClick={() => setEditing({ kind, item })}>{t("edit")}</Button>} />
    <CatalogDialog key={`${editing?.kind}-${editing?.item.id}-${editing?.item.version}`} editing={editing} onClose={() => setEditing(null)} />
  </section>;
}

function CatalogDialog({ editing, onClose }: { editing: { kind: "parts" | "titles"; item: CatalogEntry } | null; onClose: () => void }) {
  const t = useTranslations("admin.appearance");
  const common = useTranslations("common");
  const item = editing?.item;
  const [name, setName] = React.useState(item?.name ?? "");
  const [description, setDescription] = React.useState(item?.description ?? "");
  const [order, setOrder] = React.useState(String(item?.sortOrder ?? 0));
  const [active, setActive] = React.useState(item?.isActive ?? false);
  const [reason, setReason] = React.useState("");
  const amount = Number(order);
  const key = useOnceKey(editing?.kind, item?.id, item?.version, name.trim(), description.trim(), amount, active, reason.trim());
  return <FormDialog open={editing !== null} onClose={onClose} title={t("edit")} submit={t("confirm")} danger={!active}
    disabled={!name.trim() || name.trim().length > 120 || description.trim().length > 300 || !order || !Number.isSafeInteger(amount) || amount < 0 || amount > 10000 || reason.trim().length < 5 || reason.trim().length > 300 || (item?.isDefault && !active) || (name.trim() === item?.name && description.trim() === item?.description && amount === item?.sortOrder && active === item?.isActive)}
    refresh={["appearance-catalog", "user", "audit"]} done={t("catalogSaved")}
    run={() => sendJson(`api/admin/appearance/${editing!.kind}/${item!.id}`, "PUT", { name: name.trim(), description: description.trim(), sortOrder: amount, isActive: active,
      reason: reason.trim(), idempotencyKey: key, version: item!.version })}>
    <p className="break-words text-sm text-[var(--web-soft)]">{item?.code}</p>
    <Field label={t("name")} hint={common("learnerText")}><Input maxLength={120} value={name} onChange={(e) => setName(e.target.value)} /></Field>
    {editing?.kind === "titles" && <Field label={t("description")}><Textarea maxLength={300} value={description} onChange={(e) => setDescription(e.target.value)} /></Field>}
    <Field label={t("order")}><Input type="number" min={0} max={10000} step={1} value={order} onChange={(e) => setOrder(e.target.value)} /></Field>
    <Field label={t("status")} hint={item?.isDefault ? t("defaultProtected") : t("hideHint")}><Select value={active ? "active" : "hidden"} onChange={(e) => setActive(e.target.value === "active")}><option value="active">{t("active")}</option><option value="hidden" disabled={item?.isDefault}>{t("hidden")}</option></Select></Field>
    <Field label={common("reason")} hint={t("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
  </FormDialog>;
}
