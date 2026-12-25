"use client";

import * as React from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { RefreshCw } from "lucide-react";
import { apiFetch } from "@/lib/api-client";
import { formatDateTime } from "@/lib/utils";
import { Badge, Button, ErrorBanner, Skeleton, SurfaceCard } from "@/components/ui/primitives";

interface HealthResponse {
  status: string;
  utcNow: string;
}

interface JobRun {
  id: string;
  jobName: string;
  status: string;
  startedAtUtc: string;
  finishedAtUtc?: string | null;
  processedCount: number;
  failedCount: number;
  summary?: string | null;
  error?: string | null;
}

const JOB_STATUS: Record<string, { label: string; tone: "success" | "warning" | "error" | "neutral" }> = {
  Running: { label: "Đang chạy", tone: "neutral" },
  Succeeded: { label: "Thành công", tone: "success" },
  PartiallyFailed: { label: "Lỗi một phần", tone: "warning" },
  Failed: { label: "Thất bại", tone: "error" },
};

interface ServiceStatus { key: string; name: string; purpose: string; configured: boolean; missing: string[] }
interface ServiceTest { ok: boolean; message: string }

const JOB_NAMES: Record<string, string> = {
  reminders: "Nhắc học",
  "payment-reconcile": "Đối soát tiền nạp",
  "league-settle": "Chốt giải đấu tuần",
  "daily-maintenance": "Bảo trì hằng ngày",
};

export default function HealthPage() {
  const jobsQuery = useQuery({
    queryKey: ["admin-job-runs"],
    queryFn: () => apiFetch<JobRun[]>("/api/admin/job-runs"),
  });

  const healthQuery = useQuery({
    queryKey: ["api-health"],
    queryFn: async () => {
      const started = performance.now();
      const data = await apiFetch<HealthResponse>("/health");
      const latencyMs = Math.round(performance.now() - started);
      return { ...data, latencyMs };
    },
  });

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Tình trạng hoạt động</h1>
          <p className="text-sm text-[var(--text-secondary)]">
            Kiểm tra kết nối trực tiếp từ Web Admin BFF đến Backend VinaFlash API (<code>/health</code>).
          </p>
        </div>

        <Button
          variant="outlined"
          onClick={() => {
            healthQuery.refetch();
            jobsQuery.refetch();
          }}
          disabled={healthQuery.isFetching}
        >
          <RefreshCw className={`h-4 w-4 ${healthQuery.isFetching ? "animate-spin" : ""}`} />
          Kiểm tra lại
        </Button>
      </div>

      {healthQuery.isError && <ErrorBanner message={(healthQuery.error as Error).message} />}

      {healthQuery.isLoading ? (
        <Skeleton className="h-32" />
      ) : healthQuery.data ? (
        <SurfaceCard className="space-y-3">
          <div className="flex items-center justify-between">
            <span className="text-sm font-medium">Trạng thái hệ thống</span>
            <Badge tone="success">{healthQuery.data.status.toLowerCase() === "healthy" ? "Đang chạy tốt" : "Có vấn đề"}</Badge>
          </div>
          <div className="flex items-center justify-between text-sm">
            <span className="text-[var(--text-secondary)]">Độ trễ phản hồi (BFF → API)</span>
            <span className="font-medium">{healthQuery.data.latencyMs} ms</span>
          </div>
          <div className="flex items-center justify-between text-sm">
            <span className="text-[var(--text-secondary)]">Thời gian máy chủ (UTC)</span>
            <span className="font-medium">{formatDateTime(healthQuery.data.utcNow)}</span>
          </div>
        </SurfaceCard>
      ) : null}

      <ServicesSection />

      <SurfaceCard className="space-y-3">
        <div>
          <h2 className="text-base font-semibold">Việc định kỳ</h2>
          <p className="text-xs text-[var(--text-secondary)]">
            50 lần chạy gần nhất. &quot;Bảo trì hằng ngày&quot; phải có một dòng mỗi ngày, nếu thiếu hãy xem tab Actions trên GitHub.
          </p>
        </div>
        {jobsQuery.isError && <ErrorBanner message={(jobsQuery.error as Error).message} />}
        {jobsQuery.isLoading ? (
          <Skeleton className="h-24" />
        ) : jobsQuery.data?.length === 0 ? (
          <p className="text-sm text-[var(--text-secondary)]">Chưa có lần chạy nào.</p>
        ) : (
          <ul className="divide-y divide-[var(--border-subtle)]">
            {(jobsQuery.data ?? []).map((job) => {
              const status = JOB_STATUS[job.status] ?? { label: job.status, tone: "neutral" as const };
              return (
                <li key={job.id} className="flex items-start justify-between gap-3 py-2 text-sm">
                  <div>
                    <p className="font-medium">{JOB_NAMES[job.jobName] ?? job.jobName}</p>
                    <p className="text-xs text-[var(--text-secondary)]">
                      {formatDateTime(job.startedAtUtc)}
                      {(job.error ?? job.summary) ? ` • ${job.error ?? job.summary}` : ""}
                    </p>
                  </div>
                  <Badge tone={status.tone}>{status.label}</Badge>
                </li>
              );
            })}
          </ul>
        )}
      </SurfaceCard>
    </div>
  );
}

function ServicesSection() {
  const { data, error, isLoading } = useQuery({ queryKey: ["admin-services"], queryFn: () => apiFetch<ServiceStatus[]>("/api/admin/services") });
  return (
    <SurfaceCard className="space-y-3">
      <div>
        <h2 className="text-base font-semibold">Dịch vụ kèm theo</h2>
        <p className="text-xs text-[var(--text-secondary)]">
          Chưa cấu hình thì tính năng đó tự tắt, phần còn lại vẫn chạy. Cách lấy từng khóa: docs/BIEN_MOI_TRUONG.md.
        </p>
      </div>
      {error && <ErrorBanner message={(error as Error).message} />}
      {isLoading ? <Skeleton className="h-40" /> : (
        <ul className="divide-y divide-[var(--border-subtle)]">{(data ?? []).map((s) => <ServiceRow key={s.key} service={s} />)}</ul>
      )}
    </SurfaceCard>
  );
}

function ServiceRow({ service }: { service: ServiceStatus }) {
  const test = useMutation({ mutationFn: () => apiFetch<ServiceTest>(`/api/admin/services/${service.key}/test`, { method: "POST" }) });
  const tone = test.data ? (test.data.ok ? "success" : "error") : service.configured ? "neutral" : "warning";
  const label = test.data ? (test.data.ok ? "Đang chạy" : "Có lỗi") : service.configured ? "Đã cấu hình" : "Đang tắt";
  const detail = test.isError ? (test.error as Error).message : test.data?.message ?? (service.configured ? null : `Chưa đặt: ${service.missing.join(", ")}`);
  return (
    <li className="flex flex-wrap items-center justify-between gap-3 py-2 text-sm">
      <div className="min-w-0">
        <p className="font-medium">{service.name} <span className="font-normal text-[var(--text-secondary)]">· {service.purpose}</span></p>
        {detail && <p className="break-words text-xs text-[var(--text-secondary)]" role="status">{detail}</p>}
      </div>
      <div className="flex items-center gap-2">
        <Badge tone={tone}>{label}</Badge>
        {service.configured && <Button variant="outlined" disabled={test.isPending} onClick={() => test.mutate()}>{test.isPending ? "Đang thử" : "Thử"}</Button>}
      </div>
    </li>
  );
}
