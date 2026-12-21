"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { RefreshCw } from "lucide-react";
import { apiFetch } from "@/lib/api-client";
import { formatDateTime } from "@/lib/utils";
import { Badge, Button, ErrorBanner, Skeleton, SurfaceCard } from "@/components/ui/primitives";

interface HealthResponse {
  status: string;
  utcNow: string;
}

export default function HealthPage() {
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
          <h1 className="text-2xl font-semibold">Sức khỏe hệ thống</h1>
          <p className="text-sm text-[var(--text-secondary)]">
            Kiểm tra kết nối trực tiếp từ Web Admin BFF đến Backend VinaFlash API (<code>/health</code>).
          </p>
        </div>

        <Button
          variant="outlined"
          onClick={() => healthQuery.refetch()}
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
            <span className="text-sm font-medium">Trạng thái Backend API</span>
            <Badge tone="success">{healthQuery.data.status.toUpperCase()}</Badge>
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
    </div>
  );
}
