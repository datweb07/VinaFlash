"use client";

import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable } from "@/components/ui/data-table";
import { useAct, useAsk } from "@/components/ui/dialog";
import { Badge, Button, Card, Select } from "@/components/ui/primitives";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { contentTone, useLabels } from "@/lib/labels";
import { useUrlState } from "@/lib/use-url-state";

interface Row { id: string; title: string; status: string; authorUserId?: string | null; authorName?: string | null; reviewerName?: string | null; isMine?: boolean; updatedAt: string }
const REFRESH = ["workflow", "todo", "courses", "course"];

export default function WorkflowPage() {
  const t = useTranslations("admin.workflow");
  const fmt = useFmt();
  const labels = useLabels();
  const ask = useAsk();
  const { act, busy } = useAct();
  const { values, set } = useUrlState({ status: "InReview" });
  const query = useQuery({
    queryKey: ["workflow", values.status], placeholderData: (old) => old,
    queryFn: () => apiFetch<Row[]>(`api/admin/workflow/lessons${values.status === "all" ? "" : `?status=${values.status}`}`),
  });
  const approve = (row: Row) => ask({
    title: t("approveTitle", { title: row.title }), text: t("approveText"), confirm: t("approve"), done: t("approved", { title: row.title }), refresh: REFRESH,
    run: () => sendJson(`api/admin/workflow/lessons/${row.id}/approve-publish`, "POST"),
  });
  return (
    <>
      <PageHead title={t("title")} hint={t("hint")} />
      <Card>
        <Select aria-label={t("status")} value={values.status} onChange={(e) => set({ status: e.target.value })} className="mb-4 max-w-60">
          <option value="InReview">{labels.contentStatus("InReview")}</option>
          <option value="Draft">{labels.contentStatus("Draft")}</option>
          <option value="Published">{labels.contentStatus("Published")}</option>
          <option value="all">{t("all")}</option>
        </Select>
        <DataTable
          label={t("title")} query={query} rows={query.data} rowKey={(l) => l.id}
          empty={values.status === "InReview" ? { title: t("nothingWaiting"), hint: t("nothingWaitingHint") } : { title: t("empty") }}
          columns={[
            { key: "title", header: t("lesson"), sort: (l) => l.title, cell: (l) => <span className="font-bold">{l.title}</span> },
            { key: "status", header: t("status"), cell: (l) => <Badge tone={contentTone(l.status)}>{labels.contentStatus(l.status)}</Badge> },
            { key: "author", header: t("author"), cell: (l) => l.authorName ?? t("noOne") },
            { key: "reviewer", header: t("reviewer"), cell: (l) => l.reviewerName ?? t("noOne") },
            { key: "updated", header: t("updated"), sort: (l) => l.updatedAt, cell: (l) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(l.updatedAt)}</span> },
          ]}
          actions={(l) => l.status === "Draft"
            ? <Button size="sm" variant="outline" disabled={busy !== null} onClick={() => void act(l.id, () => sendJson(`api/admin/workflow/lessons/${l.id}/submit-review`, "POST"), t("submitted"), REFRESH)}>{busy === l.id ? t("submitting") : t("submit")}</Button>
            : l.status === "InReview" && (l.isMine ? <span className="text-[13px] text-[var(--web-soft)]">{t("mine")}</span> : <Button size="sm" variant="outline" onClick={() => approve(l)}>{t("approve")}</Button>)}
        />
      </Card>
    </>
  );
}
