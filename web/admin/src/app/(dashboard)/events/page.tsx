"use client";

import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import { Badge, Button, ErrorBanner, Skeleton, SurfaceCard } from "@/components/ui/primitives";

interface SeasonalEventSummary {
  eventId: string;
  code: string;
  name: string;
  description: string;
  currencyName: string;
  startsAtUtc: string;
  endsAtUtc: string;
  status: string;
  emergencyDisabled: boolean;
  priority: number;
  theme?: {
    primaryLightHex?: string;
    primaryDarkHex?: string;
    bannerText?: string;
    mascotAccessory?: string;
  };
}

interface HolidayTemplate {
  code: string;
  name: string;
  suggestedMonthDay: string;
  currencyName: string;
  primaryLightHex: string;
  primaryDarkHex: string;
}

export default function EventsAdminPage() {
  const qc = useQueryClient();

  const eventsQuery = useQuery({
    queryKey: ["admin-events"],
    queryFn: () => apiFetch<SeasonalEventSummary[]>("/api/admin/events"),
  });

  const templatesQuery = useQuery({
    queryKey: ["admin-event-templates"],
    queryFn: () => apiFetch<HolidayTemplate[]>("/api/admin/events/templates"),
  });

  const emergencyMutation = useMutation({
    mutationFn: ({ eventId, disabled }: { eventId: string; disabled: boolean }) =>
      apiFetch(`/api/admin/events/${eventId}/emergency-toggle`, {
        method: "POST",
        body: JSON.stringify({ disabled }),
      }),
    onSuccess: () => {
      toast.success("Đã cập nhật trạng thái khẩn cấp sự kiện.");
      qc.invalidateQueries({ queryKey: ["admin-events"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Sự kiện theo mùa</h1>
        <p className="text-sm text-[var(--text-secondary)]">
          Quản lý lịch sự kiện lễ hội, xem trước giao diện theme đạt chuẩn WCAG AA và công tắc tắt khẩn cấp.
        </p>
      </div>

      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Danh sách sự kiện đang cấu hình</h2>
        {eventsQuery.isError && <ErrorBanner message={(eventsQuery.error as Error).message} />}
        {eventsQuery.isLoading ? (
          <Skeleton className="h-36" />
        ) : (eventsQuery.data ?? []).length === 0 ? (
          <p className="text-sm text-[var(--text-secondary)]">Chưa có sự kiện nào được tạo.</p>
        ) : (
          <div className="grid gap-4 md:grid-cols-2">
            {(eventsQuery.data ?? []).map((ev) => (
              <div
                key={ev.eventId}
                className="rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4 space-y-3"
              >
                <div className="flex items-start justify-between gap-2">
                  <div>
                    <p className="font-bold text-base">{ev.name}</p>
                    <p className="text-xs text-[var(--text-secondary)]">
                      Mã: {ev.code} • Vật phẩm: {ev.currencyName}
                    </p>
                  </div>
                  <Badge tone={ev.emergencyDisabled ? "error" : "success"}>
                    {ev.emergencyDisabled ? "Đang tắt khẩn cấp" : ev.status}
                  </Badge>
                </div>

                {/* Preview Theme */}
                <div
                  className="rounded-xl p-3 text-white text-xs font-semibold"
                  style={{ backgroundColor: ev.theme?.primaryLightHex ?? "#2563EB" }}
                >
                  Xem trước Banner: {ev.theme?.bannerText ?? ev.name} (Phụ kiện mascot:{" "}
                  {ev.theme?.mascotAccessory ?? "mặc định"})
                </div>

                <p className="text-xs text-[var(--text-secondary)]">
                  Thời gian: {new Date(ev.startsAtUtc).toLocaleDateString("vi-VN")} →{" "}
                  {new Date(ev.endsAtUtc).toLocaleDateString("vi-VN")}
                </p>

                <Button
                  size="sm"
                  variant={ev.emergencyDisabled ? "primary" : "danger"}
                  disabled={emergencyMutation.isPending}
                  onClick={() =>
                    emergencyMutation.mutate({ eventId: ev.eventId, disabled: !ev.emergencyDisabled })
                  }
                >
                  {ev.emergencyDisabled ? "Mở lại sự kiện" : "Tắt khẩn cấp"}
                </Button>
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>

      <SurfaceCard className="space-y-3">
        <h2 className="text-base font-semibold">Lịch mẫu 11 ngày lễ Việt Nam (WCAG AA)</h2>
        {templatesQuery.isLoading ? (
          <Skeleton className="h-24" />
        ) : (
          <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
            {(templatesQuery.data ?? []).map((t) => (
              <div
                key={t.code}
                className="flex items-center justify-between rounded-xl border border-[var(--border-subtle)] p-3 text-xs"
              >
                <div>
                  <p className="font-bold">{t.name}</p>
                  <p className="text-[var(--text-secondary)]">
                    {t.suggestedMonthDay} • {t.currencyName}
                  </p>
                </div>
                <span
                  className="h-5 w-5 rounded-full border border-white/40"
                  style={{ backgroundColor: t.primaryLightHex }}
                  title={t.primaryLightHex}
                />
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>
    </div>
  );
}
