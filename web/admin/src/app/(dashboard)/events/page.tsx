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
  status: number;
  isEmergencyDisabled: boolean;
  priority: number;
  theme: EventTheme;
}

interface EventTheme {
  bannerTitle: string;
  accentHexLight: string;
  mascotHatKey: string;
}

interface HolidayTemplate {
  suggestedCode: string;
  name: string;
  suggestedDateNote: string;
  currencyName: string;
  theme: EventTheme;
}

/** Khớp enum SeasonalEventStatus của máy chủ (trả về dạng số). */
const EVENT_STATUS_LABELS: Record<number, string> = {
  0: "Bản nháp",
  1: "Đã lên lịch",
  2: "Đang diễn ra",
  3: "Đã kết thúc",
  4: "Đang tắt khẩn cấp",
};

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
                  <Badge tone={ev.isEmergencyDisabled ? "error" : ev.status === 2 ? "success" : "neutral"}>
                    {ev.isEmergencyDisabled
                      ? "Đang tắt khẩn cấp"
                      : EVENT_STATUS_LABELS[ev.status] ?? "Không rõ"}
                  </Badge>
                </div>

                {/* Preview Theme */}
                <div
                  className="rounded-xl p-3 text-white text-xs font-semibold"
                  style={{ backgroundColor: ev.theme.accentHexLight }}
                >
                  Xem trước Banner: {ev.theme.bannerTitle} (Phụ kiện mascot:{" "}
                  {ev.theme.mascotHatKey === "none" ? "không có" : ev.theme.mascotHatKey})
                </div>

                <p className="text-xs text-[var(--text-secondary)]">
                  Thời gian: {new Date(ev.startsAtUtc).toLocaleDateString("vi-VN")} →{" "}
                  {new Date(ev.endsAtUtc).toLocaleDateString("vi-VN")}
                </p>

                <Button
                  size="sm"
                  variant={ev.isEmergencyDisabled ? "primary" : "danger"}
                  disabled={emergencyMutation.isPending}
                  onClick={() =>
                    emergencyMutation.mutate({ eventId: ev.eventId, disabled: !ev.isEmergencyDisabled })
                  }
                >
                  {ev.isEmergencyDisabled ? "Mở lại sự kiện" : "Tắt khẩn cấp"}
                </Button>
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>

      <SurfaceCard className="space-y-3">
        <h2 className="text-base font-semibold">Lịch mẫu 11 ngày lễ Việt Nam (WCAG AA)</h2>
        {templatesQuery.isError && <ErrorBanner message={(templatesQuery.error as Error).message} />}
        {templatesQuery.isLoading ? (
          <Skeleton className="h-24" />
        ) : (
          <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
            {(templatesQuery.data ?? []).map((t) => (
              <div
                key={t.suggestedCode}
                className="flex items-center justify-between rounded-xl border border-[var(--border-subtle)] p-3 text-xs"
              >
                <div>
                  <p className="font-bold">{t.name}</p>
                  <p className="text-[var(--text-secondary)]">
                    {t.suggestedDateNote} • {t.currencyName}
                  </p>
                </div>
                <span
                  className="h-5 w-5 rounded-full border border-white/40"
                  style={{ backgroundColor: t.theme.accentHexLight }}
                  title={t.theme.accentHexLight}
                />
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>
    </div>
  );
}
