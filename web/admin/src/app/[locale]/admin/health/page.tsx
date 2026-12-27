"use client";

import { useMutation, useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable, QueryView } from "@/components/ui/data-table";
import { Badge, Button, Card } from "@/components/ui/primitives";
import { Stat } from "@/components/ui/stat";
import { ApiError, apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import { useLabels } from "@/lib/labels";
import { codeKey } from "@/lib/text";

interface Health { status: string; utcNow: string; ms: number }
interface Job { id: string; jobName: string; status: string; startedAtUtc: string; summary?: string | null; error?: string | null }
interface Service { key: string; name: string; purpose: string; configured: boolean; missing: string[] }
interface Test { ok: boolean; message: string }

const JOB_TONE = { Running: "neutral", Succeeded: "success", PartiallyFailed: "warning", Failed: "error" } as const;
type JobStatus = keyof typeof JOB_TONE;
const JOBS = { reminders: "reminders", "payment-reconcile": "reconcile", "league-settle": "league", "daily-maintenance": "daily" } as const;

export default function HealthPage() {
  const t = useTranslations("admin.health");
  const fmt = useFmt();
  const health = useQuery({
    queryKey: ["health"],
    queryFn: async (): Promise<Health> => {
      const started = performance.now();
      const data = await apiFetch<Omit<Health, "ms">>("health");
      return { ...data, ms: Math.round(performance.now() - started) };
    },
  });
  const services = useQuery({ queryKey: ["services"], queryFn: () => apiFetch<Service[]>("api/admin/services") });
  const jobs = useQuery({ queryKey: ["jobs"], queryFn: () => apiFetch<Job[]>("api/admin/job-runs") });
  const busy = health.isFetching || jobs.isFetching;
  return (
    <>
      <PageHead title={t("title")} action={<Button size="sm" variant="outline" disabled={busy} onClick={() => { void health.refetch(); void jobs.refetch(); }}>{t(busy ? "checking" : "check")}</Button>} />
      <QueryView query={health} rows={2}>
        {(h) => {
          const good = h.status.toLowerCase() === "healthy";
          return (
            <Card title={t("server")} action={<Badge tone={good ? "success" : "error"}>{t(good ? "good" : "bad")}</Badge>}>
              <dl className="grid gap-x-6 gap-y-5 sm:grid-cols-2">
                <Stat label={t("answer")} value={t("ms", { count: h.ms })} />
                <Stat label={t("clock")} value={fmt.dateTime(h.utcNow)} note={t("clockNote")} />
              </dl>
            </Card>
          );
        }}
      </QueryView>
      <Card title={t("services")} hint={t("servicesHint")}>
        <QueryView query={services}>{(list) => <ul className="divide-y-2 divide-[var(--border-subtle)]">{list.map((s) => <ServiceRow key={s.key} service={s} />)}</ul>}</QueryView>
      </Card>
      <Card title={t("jobs")} hint={t("jobsHint")}>
        <DataTable label={t("jobs")} query={jobs} rows={jobs.data} rowKey={(j) => j.id} empty={{ title: t("noJobs"), hint: t("noJobsHint") }} columns={[
          { key: "name", header: t("job"), sort: (j) => j.jobName, cell: (j) => <span className="font-bold">{t(`jobNames.${JOBS[j.jobName as keyof typeof JOBS] ?? "other"}`)}</span> },
          { key: "status", header: t("result"), cell: (j) => <Badge tone={JOB_TONE[j.status as JobStatus] ?? "neutral"}>{t(`jobStatuses.${j.status in JOB_TONE ? (j.status as JobStatus) : "Running"}`)}</Badge> },
          { key: "note", header: t("note"), cell: (j) => <span className="block max-w-md break-words text-[13px] text-[var(--web-soft)]">{j.error ?? j.summary ?? t("noNote")}</span> },
          { key: "at", header: t("when"), sort: (j) => j.startedAtUtc, cell: (j) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(j.startedAtUtc)}</span> },
        ]} />
      </Card>
    </>
  );
}

function ServiceRow({ service }: { service: Service }) {
  const t = useTranslations("admin.health");
  const labels = useLabels();
  const test = useMutation({ mutationFn: () => sendJson<Test>(`api/admin/services/${service.key}/test`, "POST") });
  const result = test.data;
  const name = labels.find("service", service.key) ?? service.name;
  // Hàng này báo cài đặt bị hỏng chứ không phải dịch vụ, nên không có gì để thử kết nối
  const isSettings = service.key === "settings";
  const broken = service.missing.map((key) => labels.find("setting", codeKey(key)) ?? labels.find("feature", codeKey(key.replace(/^feature\./, ""))) ?? key).join(", ");
  // Câu trả lời khi thử là chữ của máy chủ, có thể kèm tên biến còn sai: trang này được phép hiện
  const detail = test.isError ? (test.error instanceof ApiError && test.error.detail) || t("testFailed") : (result?.message ?? (service.configured ? null : isSettings ? t("broken", { names: broken }) : t("missing", { names: service.missing.join(", ") })));
  return (
    <li className="flex flex-wrap items-center justify-between gap-3 py-3 text-sm first:pt-0 last:pb-0">
      <div className="min-w-0 flex-1 basis-64">
        <p className="font-bold">{name}</p>
        <p className="text-[13px] text-[var(--web-soft)]">{labels.find("servicePurpose", service.key) ?? service.purpose}</p>
        <p role="status" className="break-words text-[13px] empty:hidden">{detail}</p>
      </div>
      <div className="flex items-center gap-3">
        <Badge tone={result ? (result.ok ? "success" : "error") : service.configured ? "neutral" : "warning"}>{t(result ? (result.ok ? "working" : "failing") : isSettings ? (service.configured ? "good" : "bad") : service.configured ? "ready" : "off")}</Badge>
        {service.configured && !isSettings && <Button size="sm" variant="outline" disabled={test.isPending} aria-label={t("testOf", { name })} onClick={() => test.mutate()}>{t(test.isPending ? "testing" : "test")}</Button>}
      </div>
    </li>
  );
}
