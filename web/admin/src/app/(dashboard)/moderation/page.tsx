"use client";

import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import { Badge, Button, ErrorBanner, Skeleton, SurfaceCard } from "@/components/ui/primitives";

interface ModerationReport {
  id: string;
  reporterName: string;
  reportedName: string;
  reportedLocked: boolean;
  reason: string;
  details?: string | null;
  status: string;
  createdAt: string;
}

interface XpAnomalyRow {
  flagId: string;
  displayName: string;
  username: string;
  weekKey: string;
  xpInWindow: number;
  thresholdXpPerHour: number;
  reason: string;
  status: number;
}

/** Khớp enum AnomalyFlagStatus của máy chủ (trả về dạng số). */
const ANOMALY_OPEN = 0;
const ANOMALY_STATUS_LABELS: Record<number, string> = {
  0: "Chờ xem xét",
  1: "Hợp lệ",
  2: "Đã loại khỏi League",
};

const REPORT_STATUS_LABELS: Record<string, string> = {
  Open: "Chờ xử lý",
  Reviewed: "Đã xem xét",
  Dismissed: "Đã bác bỏ",
  ActionTaken: "Đã xử lý",
};

export default function ModerationAndFraudPage() {
  const qc = useQueryClient();

  const reportsQuery = useQuery({
    queryKey: ["admin-moderation-reports"],
    queryFn: () => apiFetch<ModerationReport[]>("/api/admin/moderation/reports"),
  });

  const anomaliesQuery = useQuery({
    queryKey: ["admin-league-anomalies"],
    queryFn: () => apiFetch<XpAnomalyRow[]>("/api/admin/league/anomalies"),
  });

  const resolveReportMutation = useMutation({
    mutationFn: ({ reportId, lockUser }: { reportId: string; lockUser: boolean }) =>
      apiFetch(`/api/admin/moderation/reports/${reportId}/resolve`, {
        method: "POST",
        body: JSON.stringify({
          resolutionStatus: lockUser ? 3 : 2, // ActionTaken : Dismissed
          actionNote: lockUser ? "Khóa tài khoản vi phạm từ hàng đợi kiểm duyệt" : "Bác bỏ báo cáo sau khi xác minh",
          lockReportedUser: lockUser,
          lockDays: 7,
        }),
      }),
    onSuccess: () => {
      toast.success("Đã xử lý báo cáo vi phạm & ghi AuditLog.");
      qc.invalidateQueries({ queryKey: ["admin-moderation-reports"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const reviewAnomalyMutation = useMutation({
    mutationFn: ({ flagId, disqualify }: { flagId: string; disqualify: boolean }) =>
      apiFetch(`/api/admin/league/anomalies/${flagId}/review`, {
        method: "POST",
        body: JSON.stringify({ confirmDisqualify: disqualify }),
      }),
    onSuccess: () => {
      toast.success("Đã cập nhật kết quả rà soát gian lận League.");
      qc.invalidateQueries({ queryKey: ["admin-league-anomalies"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Kiểm duyệt &amp; Chống gian lận</h1>
        <p className="text-sm text-[var(--text-secondary)]">
          Xử lý hàng đợi báo cáo vi phạm cộng đồng và danh sách cảnh báo bất thường XP/giờ trong League 2.0.
        </p>
      </div>

      {/* Hàng đợi báo cáo vi phạm */}
      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Hàng đợi báo cáo người dùng</h2>
        {reportsQuery.isError && <ErrorBanner message={(reportsQuery.error as Error).message} />}
        {reportsQuery.isLoading ? (
          <Skeleton className="h-28" />
        ) : (reportsQuery.data ?? []).length === 0 ? (
          <p className="text-sm text-[var(--text-secondary)]">Không có báo cáo nào đang chờ xử lý.</p>
        ) : (
          <div className="space-y-2">
            {(reportsQuery.data ?? []).map((r) => (
              <div
                key={r.id}
                className="flex flex-col gap-2 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-3 sm:flex-row sm:items-center sm:justify-between"
              >
                <div>
                  <p className="text-sm font-bold">
                    {r.reportedName} <span className="font-normal text-[var(--text-secondary)]">bị báo cáo bởi {r.reporterName}</span>
                  </p>
                  <p className="text-xs text-[var(--text-secondary)]">
                    Lý do: {r.reason} {r.details ? `- ${r.details}` : ""}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <Badge tone={r.status === "Open" ? "warning" : "neutral"}>{REPORT_STATUS_LABELS[r.status] ?? r.status}</Badge>
                  {r.status === "Open" && (
                    <>
                      <Button
                        size="sm"
                        variant="secondary"
                        disabled={resolveReportMutation.isPending}
                        onClick={() => resolveReportMutation.mutate({ reportId: r.id, lockUser: false })}
                      >
                        Bác bỏ
                      </Button>
                      <Button
                        size="sm"
                        variant="danger"
                        disabled={resolveReportMutation.isPending}
                        onClick={() => resolveReportMutation.mutate({ reportId: r.id, lockUser: true })}
                      >
                        Khóa 7 ngày
                      </Button>
                    </>
                  )}
                </div>
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>

      {/* Danh sách bất thường XP / Gian lận League */}
      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Cảnh báo bất thường XP / Gian lận League</h2>
        {anomaliesQuery.isError && <ErrorBanner message={(anomaliesQuery.error as Error).message} />}
        {anomaliesQuery.isLoading ? (
          <Skeleton className="h-28" />
        ) : (anomaliesQuery.data ?? []).length === 0 ? (
          <p className="text-sm text-[var(--text-secondary)]">Không có cảnh báo bất thường XP nào.</p>
        ) : (
          <div className="space-y-2">
            {(anomaliesQuery.data ?? []).map((a) => (
              <div
                key={a.flagId}
                className="flex flex-col gap-2 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-3 sm:flex-row sm:items-center sm:justify-between"
              >
                <div>
                  <p className="text-sm font-bold">
                    {a.displayName} (@{a.username}) • Tuần {a.weekKey}
                  </p>
                  <p className="text-xs text-[var(--text-secondary)]">
                    {a.xpInWindow} XP/giờ (ngưỡng {a.thresholdXpPerHour}) - {a.reason}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <Badge tone={a.status === ANOMALY_OPEN ? "error" : "neutral"}>
                    {ANOMALY_STATUS_LABELS[a.status] ?? "Không rõ"}
                  </Badge>
                  {a.status === ANOMALY_OPEN && (
                    <>
                      <Button
                        size="sm"
                        variant="secondary"
                        disabled={reviewAnomalyMutation.isPending}
                        onClick={() => reviewAnomalyMutation.mutate({ flagId: a.flagId, disqualify: false })}
                      >
                        Hợp lệ
                      </Button>
                      <Button
                        size="sm"
                        variant="danger"
                        disabled={reviewAnomalyMutation.isPending}
                        onClick={() => reviewAnomalyMutation.mutate({ flagId: a.flagId, disqualify: true })}
                      >
                        Loại khỏi League
                      </Button>
                    </>
                  )}
                </div>
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>
    </div>
  );
}
