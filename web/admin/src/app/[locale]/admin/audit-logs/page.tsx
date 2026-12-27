"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useMessages, useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { type PickedUser, UserPicker } from "@/components/admin/user-picker";
import { DataTable } from "@/components/ui/data-table";
import { Card, Field, Input, Select } from "@/components/ui/primitives";
import { buttonClass } from "@/components/ui/primitives";
import { apiFetch } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import type { AuditLogItem, PagedResult } from "@/lib/types";
import { useUrlState } from "@/lib/use-url-state";

const DEFAULTS = { action: "", from: "", to: "", who: "", whoName: "", whoEmail: "" };

export default function AuditLogsPage() {
  const t = useTranslations("admin.auditLogs");
  const fmt = useFmt();
  const labels = useLabels();
  const { values, page, set, filtered } = useUrlState(DEFAULTS);
  const codes = useMessages().admin.labels.auditAction;
  const actions = React.useMemo(() => Object.entries(codes).filter(([code]) => code !== "other").sort((a, b) => a[1].localeCompare(b[1], "vi")), [codes]);

  const filter = new URLSearchParams();
  if (values.action) filter.set("action", values.action);
  if (values.from) filter.set("from", values.from);
  if (values.to) filter.set("to", values.to);
  if (values.who) filter.set("actorUserId", values.who);
  const query = useQuery({
    queryKey: ["audit", filter.toString(), page], placeholderData: (old) => old,
    queryFn: () => apiFetch<PagedResult<AuditLogItem>>(`api/admin/audit-logs?${filter}&page=${page}&pageSize=25`),
  });
  const who: PickedUser | null = values.who ? { id: values.who, displayName: values.whoName, email: values.whoEmail } : null;

  return (
    <>
      <PageHead title={t("title")} hint={t("hint")} action={<a href={`/api/proxy/api/admin/audit-logs/export?${filter}`} download className={buttonClass("outline", "sm")}>{t("download")}</a>} />
      <Card>
        <div className="mb-5 grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          <Field label={t("action")}>
            <Select value={values.action} onChange={(e) => set({ action: e.target.value })}>
              <option value="">{t("allActions")}</option>
              {actions.map(([code, name]) => <option key={code} value={code}>{name}</option>)}
            </Select>
          </Field>
          <UserPicker label={t("who")} value={who} onChange={(u) => set({ who: u?.id ?? "", whoName: u?.displayName ?? "", whoEmail: u?.email ?? "" })} />
          <Field label={t("from")}><Input type="date" value={values.from} max={values.to || undefined} onChange={(e) => set({ from: e.target.value })} /></Field>
          <Field label={t("to")}><Input type="date" value={values.to} min={values.from || undefined} onChange={(e) => set({ to: e.target.value })} /></Field>
        </div>
        <DataTable
          label={t("title")} query={query} rows={query.data?.items} rowKey={(l) => l.id} filtered={filtered} onClear={() => set(DEFAULTS)} empty={{ title: t("empty"), hint: t("emptyHint") }}
          paging={query.data && { page: query.data.page, pages: query.data.totalPages, total: query.data.totalCount, onPage: (p) => set({ page: p }) }}
          columns={[
            { key: "action", header: t("action"), cell: (l) => <><p className="font-bold">{labels.auditAction(l.action)}</p><p className="text-[13px] text-[var(--web-soft)]">{labels.entity(l.entityType)}</p></> },
            { key: "details", header: t("details"), cell: (l) => {
              const rows = labels.details(l.metadataJson);
              return rows.length === 0 ? <span className="text-[var(--web-soft)]">{t("noDetails")}</span> : <ul className="max-w-md space-y-0.5 text-[13px]">{rows.map((d, i) => <li key={i} className="break-words"><span className="text-[var(--web-soft)]">{d.label}:</span> {d.value}</li>)}</ul>;
            } },
            { key: "who", header: t("who"), cell: (l) => <span className="break-all text-[13px]">{l.actorEmail ?? t("gone")}</span> },
            { key: "at", header: t("when"), cell: (l) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(l.createdAt)}</span> },
          ]}
        />
      </Card>
    </>
  );
}
