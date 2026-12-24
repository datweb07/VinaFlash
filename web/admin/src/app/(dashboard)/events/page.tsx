"use client";

import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import { Badge, Button, ConfirmDialog, ErrorBanner, Skeleton, SurfaceCard } from "@/components/ui/primitives";
import { EventEditor } from "./event-editor";
import { EventConfig, EventForm, EventSummary, HolidayTemplate, STATUS_LABELS, emptyForm } from "./event-types";

type Editing = { eventId: string | null; form: EventForm; running: boolean };

export default function EventsAdminPage() {
  const qc = useQueryClient();
  const [editing, setEditing] = React.useState<Editing | null>(null);
  const [stopping, setStopping] = React.useState<EventSummary | null>(null);

  const eventsQuery = useQuery({
    queryKey: ["admin-events"],
    queryFn: () => apiFetch<EventSummary[]>("/api/admin/events"),
  });
  const templatesQuery = useQuery({
    queryKey: ["admin-event-templates"],
    queryFn: () => apiFetch<HolidayTemplate[]>("/api/admin/events/templates"),
  });

  const emergencyMutation = useMutation({
    mutationFn: ({ eventId, disabled }: { eventId: string; disabled: boolean }) =>
      apiFetch(`/api/admin/events/${eventId}/emergency-toggle`, { method: "POST", body: JSON.stringify({ disabled }) }),
    onSuccess: () => {
      toast.success("Đã cập nhật trạng thái khẩn cấp sự kiện.");
      setStopping(null);
      qc.invalidateQueries({ queryKey: ["admin-events"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  async function open(eventId: string, duplicate: boolean) {
    try {
      const data = await apiFetch<EventConfig>(`/api/admin/events/${eventId}`);
      setEditing(
        duplicate
          ? { eventId: null, running: false, form: { ...data.config, code: `${data.config.code}_copy`, name: `${data.config.name} (bản sao)`, status: 0 } }
          : { eventId, running: data.isRunning, form: data.config }
      );
    } catch (e) {
      toast.error((e as Error).message);
    }
  }

  if (editing) {
    return (
      <EventEditor
        eventId={editing.eventId}
        initial={editing.form}
        running={editing.running}
        onClose={(saved) => {
          setEditing(null);
          if (saved) qc.invalidateQueries({ queryKey: ["admin-events"] });
        }}
      />
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold">Sự kiện theo mùa</h1>
          <p className="text-sm text-[var(--text-secondary)]">Tạo, sửa, đặt lịch và dừng khẩn cấp sự kiện.</p>
        </div>
        <Button onClick={() => setEditing({ eventId: null, running: false, form: emptyForm() })}>Tạo sự kiện</Button>
      </div>

      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Danh sách sự kiện</h2>
        {eventsQuery.isError && <ErrorBanner message={(eventsQuery.error as Error).message} />}
        {eventsQuery.isLoading ? (
          <Skeleton className="h-36" />
        ) : (eventsQuery.data ?? []).length === 0 ? (
          <p className="text-sm text-[var(--text-secondary)]">Chưa có sự kiện nào được tạo.</p>
        ) : (
          <div className="grid gap-4 md:grid-cols-2">
            {(eventsQuery.data ?? []).map((ev) => (
              <div key={ev.eventId} className="space-y-3 rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4">
                <div className="flex items-start justify-between gap-2">
                  <div>
                    <p className="text-base font-bold">{ev.name}</p>
                    <p className="text-xs text-[var(--text-secondary)]">Mã: {ev.code} • Vật phẩm: {ev.currencyName}</p>
                  </div>
                  <Badge tone={ev.isEmergencyDisabled ? "error" : ev.status === 2 ? "success" : "neutral"}>
                    {ev.isEmergencyDisabled ? "Đang tắt khẩn cấp" : STATUS_LABELS[ev.status] ?? "Không rõ"}
                  </Badge>
                </div>
                <div className="rounded-xl p-3 text-xs font-semibold text-white" style={{ backgroundColor: ev.theme.accentHexLight }}>
                  {ev.theme.bannerTitle}
                </div>
                <p className="text-xs text-[var(--text-secondary)]">
                  Thời gian: {new Date(ev.startsAtUtc).toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" })} →{" "}
                  {new Date(ev.endsAtUtc).toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" })}
                </p>
                <div className="flex flex-wrap gap-2">
                  <Button size="sm" variant="outlined" onClick={() => open(ev.eventId, false)}>Sửa</Button>
                  <Button size="sm" variant="outlined" onClick={() => open(ev.eventId, true)}>Nhân bản</Button>
                  <Button
                    size="sm"
                    variant={ev.isEmergencyDisabled ? "primary" : "danger"}
                    disabled={emergencyMutation.isPending}
                    onClick={() =>
                      ev.isEmergencyDisabled ? emergencyMutation.mutate({ eventId: ev.eventId, disabled: false }) : setStopping(ev)
                    }
                  >
                    {ev.isEmergencyDisabled ? "Mở lại sự kiện" : "Tắt khẩn cấp"}
                  </Button>
                </div>
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>

      <SurfaceCard className="space-y-3">
        <h2 className="text-base font-semibold">Tạo từ mẫu ngày lễ</h2>
        {templatesQuery.isError && <ErrorBanner message={(templatesQuery.error as Error).message} />}
        {templatesQuery.isLoading ? (
          <Skeleton className="h-24" />
        ) : (
          <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
            {(templatesQuery.data ?? []).map((t) => (
              <button
                key={t.suggestedCode}
                type="button"
                onClick={() => setEditing({ eventId: null, running: false, form: emptyForm(t) })}
                className="flex cursor-pointer items-center justify-between rounded-xl border border-[var(--border-subtle)] p-3 text-left text-xs hover:bg-[var(--bg-surface-hover)]"
              >
                <span>
                  <span className="block font-bold">{t.name}</span>
                  <span className="text-[var(--text-secondary)]">{t.suggestedDateNote} • {t.currencyName}</span>
                </span>
                <span className="h-5 w-5 rounded-full border border-white/40" style={{ backgroundColor: t.theme.accentHexLight }} />
              </button>
            ))}
          </div>
        )}
      </SurfaceCard>

      <ConfirmDialog
        open={stopping !== null}
        title="Dừng khẩn cấp sự kiện?"
        description={`"${stopping?.name}" sẽ biến mất khỏi app ngay. Tiến độ người học được giữ nguyên.`}
        confirmLabel="Dừng ngay"
        danger
        loading={emergencyMutation.isPending}
        onConfirm={() => stopping && emergencyMutation.mutate({ eventId: stopping.eventId, disabled: true })}
        onCancel={() => setStopping(null)}
      />
    </div>
  );
}
