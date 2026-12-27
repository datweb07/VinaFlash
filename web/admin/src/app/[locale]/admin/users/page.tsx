"use client";

import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { useUserActions } from "@/components/admin/user-actions";
import { DataTable } from "@/components/ui/data-table";
import { Badge, Card, Select } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { SearchInput } from "@/components/ui/search-input";
import { Link } from "@/i18n/navigation";
import { apiFetch } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import type { AdminUserListItem, PagedResult } from "@/lib/types";
import { useUrlState } from "@/lib/use-url-state";

const DEFAULTS = { q: "", role: "", locked: "", sort: "" };

export default function UsersPage() {
  const t = useTranslations("admin.users");
  const fmt = useFmt();
  const labels = useLabels();
  const act = useUserActions();
  const { values, page, set, filtered } = useUrlState(DEFAULTS);

  const params = new URLSearchParams({ page: String(page), pageSize: "20" });
  if (values.q) params.set("search", values.q);
  if (values.role) params.set("role", values.role);
  if (values.locked) params.set("isLocked", values.locked);
  if (values.sort) params.set("sort", values.sort);
  const query = useQuery({
    queryKey: ["users", "list", params.toString()], placeholderData: (old) => old,
    queryFn: () => apiFetch<PagedResult<AdminUserListItem>>(`api/admin/users?${params}`),
  });

  return (
    <>
      <PageHead title={t("title")} />
      <Card>
        <div className="mb-4 flex flex-wrap gap-3">
          <SearchInput value={values.q} onChange={(q) => set({ q })} label={t("search")} className="w-full sm:w-auto sm:min-w-64 sm:flex-1" />
          <Select aria-label={t("role")} value={values.role} onChange={(e) => set({ role: e.target.value })} className="w-auto flex-1 sm:max-w-52">
            <option value="">{t("allRoles")}</option>
            <option value="User">{labels.role("User")}</option>
            <option value="Admin">{labels.role("Admin")}</option>
          </Select>
          <Select aria-label={t("status")} value={values.locked} onChange={(e) => set({ locked: e.target.value })} className="w-auto flex-1 sm:max-w-52">
            <option value="">{t("allStatuses")}</option>
            <option value="false">{t("active")}</option>
            <option value="true">{t("lockedNow")}</option>
          </Select>
        </div>
        <DataTable
          label={t("title")} query={query} rows={query.data?.items} rowKey={(u) => u.id} filtered={filtered} onClear={() => set({ q: "", role: "", locked: "" })}
          empty={{ title: t("empty"), hint: t("emptyHint") }} sorted={values.sort} onSort={(sort) => set({ sort })}
          paging={query.data && { page: query.data.page, pages: query.data.totalPages, total: query.data.totalCount, onPage: (p) => set({ page: p }) }}
          columns={[
            { key: "name", header: t("person"), sortable: true, cell: (u) => (
              <div className="min-w-0">
                <Link href={`/admin/users/${u.id}`} className="font-bold text-[var(--web-link)] hover:underline">{u.displayName}</Link>
                <p className="break-all text-[13px] text-[var(--web-soft)]">{u.email}</p>
              </div>
            ) },
            { key: "status", header: t("status"), cell: (u) => (
              <span className="inline-flex flex-wrap gap-1">
                <Badge tone={u.isLocked ? "error" : "success"}>{u.isLocked ? t("lockedNow") : t("active")}</Badge>
                {u.roles.includes("Admin") && <Badge tone="accent">{labels.role("Admin")}</Badge>}
              </span>
            ) },
            { key: "xp", header: "XP", sortable: true, right: true, cell: (u) => fmt.num(u.totalXp) },
            { key: "streak", header: t("streak"), right: true, cell: (u) => fmt.num(u.currentStreak) },
            { key: "active", header: t("lastActive"), sortable: true, cell: (u) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(u.lastActiveAt)}</span> },
          ]}
          actions={(u) => {
            const admin = u.roles.includes("Admin");
            return (
              <RowMenu name={u.displayName} items={[
                { label: t("signOut"), onSelect: () => act.signOut(u) },
                admin ? { label: t("demote"), danger: true, onSelect: () => act.demote(u) } : { label: t("promote"), danger: true, onSelect: () => act.promote(u) },
                u.isLocked ? { label: t("unlock"), onSelect: () => act.unlock(u) } : { label: t("lock"), danger: true, onSelect: () => act.lock(u) },
              ]} />
            );
          }}
        />
      </Card>
    </>
  );
}
