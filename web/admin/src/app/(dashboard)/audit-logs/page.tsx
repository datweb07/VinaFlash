"use client";

import { auditActionLabel, auditDetails, entityLabel } from "@/lib/labels";
import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "@/lib/api-client";
import type { AuditLogItem, PagedResult } from "@/lib/types";
import { formatDateTime } from "@/lib/utils";
import {
  Badge,
  Button,
  EmptyState,
  ErrorBanner,
  Input,
  Skeleton,
  SurfaceCard,
} from "@/components/ui/primitives";

export default function AuditLogsPage() {
  const [actionFilter, setActionFilter] = React.useState("");
  const [page, setPage] = React.useState(1);

  const params = new URLSearchParams({ page: String(page), pageSize: "25" });
  if (actionFilter.trim()) params.set("action", actionFilter.trim());

  const logsQuery = useQuery({
    queryKey: ["admin-audit-logs", actionFilter, page],
    queryFn: () =>
      apiFetch<PagedResult<AuditLogItem>>(`/api/admin/audit-logs?${params.toString()}`),
  });

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Nhật ký thao tác (Audit Log)</h1>
          <p className="text-sm text-[var(--text-secondary)]">
            Ghi vết toàn bộ thao tác quản trị nhạy cảm (khóa user, đổi role, xuất bản, xóa nội dung).
          </p>
        </div>

        <div className="w-64">
          <Input
            placeholder="Lọc theo Action (VD: USER_LOCK)"
            value={actionFilter}
            onChange={(e) => {
              setActionFilter(e.target.value);
              setPage(1);
            }}
          />
        </div>
      </div>

      {logsQuery.isError && <ErrorBanner message={(logsQuery.error as Error).message} />}

      {logsQuery.isLoading ? (
        <Skeleton className="h-80" />
      ) : !logsQuery.data?.items.length ? (
        <EmptyState title="Chưa có nhật ký thao tác nào" />
      ) : (
        <SurfaceCard className="p-0 overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-[var(--border-subtle)] bg-[var(--bg-canvas)] text-xs text-[var(--text-secondary)]">
                <tr>
                  <th className="px-4 py-3">Thời gian</th>
                  <th className="px-4 py-3">Quản trị viên</th>
                  <th className="px-4 py-3">Hành động</th>
                  <th className="px-4 py-3">Đối tượng</th>
                  <th className="px-4 py-3">Chi tiết</th>
                </tr>
              </thead>
              <tbody>
                {logsQuery.data.items.map((log) => (
                  <tr key={log.id} className="border-b border-[var(--border-subtle)]/60">
                    <td className="px-4 py-2.5 text-xs text-[var(--text-secondary)] whitespace-nowrap">
                      {formatDateTime(log.createdAt)}
                    </td>
                    <td className="px-4 py-2.5 text-xs font-medium">
                      {log.actorEmail ?? log.actorUserId}
                    </td>
                    <td className="px-4 py-2.5">
                      <Badge tone="accent">{auditActionLabel(log.action)}</Badge>
                    </td>
                    <td className="px-4 py-2.5 text-xs">
                      {entityLabel(log.entityType)}
                      </td>
                    <td className="max-w-xs px-4 py-2.5 text-xs text-[var(--text-secondary)]">
                      {auditDetails(log.metadataJson).map((d) => (
                        <div key={d.label}>
                          <span className="font-bold">{d.label}:</span> {d.value}
                        </div>
                      ))}
                      {auditDetails(log.metadataJson).length === 0 && "-"}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="flex items-center justify-between border-t border-[var(--border-subtle)] px-4 py-3 text-xs text-[var(--text-secondary)]">
            <span>
              Trang {logsQuery.data.page} / {Math.max(1, logsQuery.data.totalPages)}
            </span>
            <div className="flex gap-2">
              <Button size="sm" variant="outlined" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                Trước
              </Button>
              <Button
                size="sm"
                variant="outlined"
                disabled={page >= logsQuery.data.totalPages}
                onClick={() => setPage((p) => p + 1)}
              >
                Sau
              </Button>
            </div>
          </div>
        </SurfaceCard>
      )}
    </div>
  );
}
