"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable } from "@/components/ui/data-table";
import { FormDialog } from "@/components/ui/dialog";
import { Badge, Button, Card, Field, Input, Textarea } from "@/components/ui/primitives";
import { SearchInput } from "@/components/ui/search-input";
import { Link } from "@/i18n/navigation";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useUrlState } from "@/lib/use-url-state";

interface Person { id: string; email: string; displayName: string; isLocked: boolean; currentStreak: number; totalXp: number; coins: number; gems: number }

export default function SupportPage() {
  const t = useTranslations("admin.support");
  const fmt = useFmt();
  const { values, set, filtered } = useUrlState({ q: "" });
  const [person, setPerson] = React.useState<Person | null>(null);
  const query = useQuery({
    queryKey: ["support", values.q], placeholderData: (old) => old,
    queryFn: () => apiFetch<Person[]>(`api/admin/support/users?q=${encodeURIComponent(values.q)}`),
  });
  return (
    <>
      <PageHead title={t("title")} hint={t("hint")} />
      <Card>
        <SearchInput value={values.q} onChange={(q) => set({ q })} label={t("search")} className="mb-4 max-w-md" />
        <DataTable
          label={t("title")} query={query} rows={query.data} rowKey={(u) => u.id} filtered={filtered} onClear={() => set({ q: "" })} empty={{ title: t("empty") }}
          columns={[
            { key: "name", header: t("person"), sort: (u) => u.displayName, cell: (u) => (
              <div>
                <Link href={`/admin/users/${u.id}`} className="font-bold text-[var(--web-link)] hover:underline">{u.displayName}</Link> {u.isLocked && <Badge tone="error">{t("locked")}</Badge>}
                <p className="break-all text-[13px] text-[var(--web-soft)]">{u.email}</p>
              </div>
            ) },
            { key: "streak", header: t("streak"), right: true, sort: (u) => u.currentStreak, cell: (u) => fmt.num(u.currentStreak) },
            { key: "xp", header: "XP", right: true, sort: (u) => u.totalXp, cell: (u) => fmt.num(u.totalXp) },
            { key: "coins", header: t("coins"), right: true, sort: (u) => u.coins, cell: (u) => fmt.num(u.coins) },
            { key: "gems", header: t("gems"), right: true, sort: (u) => u.gems, cell: (u) => fmt.num(u.gems) },
          ]}
          actions={(u) => <Button size="sm" variant="outline" onClick={() => setPerson(u)}>{t("restore")}</Button>}
        />
      </Card>
      <RestoreDialog key={person?.id} person={person} onClose={() => setPerson(null)} />
    </>
  );
}

function RestoreDialog({ person, onClose }: { person: Person | null; onClose: () => void }) {
  const t = useTranslations("admin.support");
  const common = useTranslations("common");
  const [days, setDays] = React.useState("7");
  const [reason, setReason] = React.useState("");
  const count = Number(days), bad = !Number.isInteger(count) || count < 1 || count > 3650;
  return (
    <FormDialog
      open={person !== null} onClose={onClose} title={t("restoreTitle", { name: person?.displayName ?? "" })} submit={t("restore")} disabled={bad || reason.trim().length < 5}
      refresh={["support", "user", "users"]} done={t("restored", { name: person?.displayName ?? "", count })}
      run={() => sendJson(`api/admin/support/users/${person!.id}/restore-streak`, "POST", { restoredStreak: count, reason: reason.trim() })}
    >
      <p className="text-sm">{t("restoreText", { count: person?.currentStreak ?? 0 })}</p>
      <Field label={t("newStreak")} error={bad && t("range")}><Input type="number" min={1} max={3650} value={days} onChange={(e) => setDays(e.target.value)} /></Field>
      <Field label={common("reason")} hint={common("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}
