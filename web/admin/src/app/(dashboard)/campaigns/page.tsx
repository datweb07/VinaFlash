"use client";

import { campaignStatusLabel } from "@/lib/labels";
import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import { Badge, Button, ErrorBanner, Input, Skeleton, SurfaceCard } from "@/components/ui/primitives";

interface CampaignRow {
  id: string;
  title: string;
  body: string;
  audienceSegment: string;
  status: string;
  targetCount: number;
  openedCount: number;
  pushedCount: number;
  blockedCount: number;
  failedCount: number;
  createdAt: string;
}

interface FunnelAndCosts {
  funnel: {
    registeredUsers: number;
    completedFirstLesson: number;
    reachedStreak7Days: number;
    firstLessonRatePercent: number;
    streak7RatePercent: number;
  };
  seasonalEventParticipants: number;
  aiTutorCostToday: {
    isFeatureEnabled: boolean;
    isEmergencyDisabled: boolean;
    dailyTurnLimitPerUser: number;
    dailyGlobalCostCapUsd: number;
    totalTurnsToday: number;
    activeUsersToday: number;
    totalTokensToday: number;
    totalEstimatedCostTodayUsd: number;
  };
  speechCloudEstimatedCostUsd: number;
  openReportsCount: number;
  openAnomaliesCount: number;
}

export default function CampaignsAndAiPage() {
  const qc = useQueryClient();

  const campaignsQuery = useQuery({
    queryKey: ["admin-campaigns"],
    queryFn: () => apiFetch<CampaignRow[]>("/api/admin/campaigns"),
  });

  const funnelQuery = useQuery({
    queryKey: ["admin-funnel-costs"],
    queryFn: () => apiFetch<FunnelAndCosts>("/api/admin/analytics/funnel-and-costs"),
  });

  const [title, setTitle] = React.useState("");
  const [body, setBody] = React.useState("");
  const [segment, setSegment] = React.useState("All");
  const [killReason, setKillReason] = React.useState("");

  const createMutation = useMutation({
    mutationFn: () =>
      apiFetch("/api/admin/campaigns", {
        method: "POST",
        body: JSON.stringify({ title: title.trim(), body: body.trim(), audienceSegment: segment, scheduledAtUtc: null }),
      }),
    onSuccess: () => {
      toast.success("Đã tạo chiến dịch thông báo mới.");
      setTitle("");
      setBody("");
      qc.invalidateQueries({ queryKey: ["admin-campaigns"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const sendMutation = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/admin/campaigns/${id}/send`, { method: "POST" }),
    onSuccess: () => {
      toast.success("Đã xử lý chiến dịch. Xem số liệu trong danh sách.");
      qc.invalidateQueries({ queryKey: ["admin-campaigns"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const aiKillSwitchMutation = useMutation({
    mutationFn: (emergencyDisabled: boolean) =>
      apiFetch("/api/admin/ai-tutor/emergency-kill-switch", {
        method: "POST",
        body: JSON.stringify({
          emergencyDisabled,
          reason: killReason.trim() || "Điều chỉnh công tắc khẩn cấp từ Admin Console",
        }),
      }),
    onSuccess: () => {
      toast.success("Đã cập nhật công tắc khẩn cấp AI Gia sư.");
      setKillReason("");
      qc.invalidateQueries({ queryKey: ["admin-funnel-costs"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Chiến dịch Thông báo, Phễu &amp; Chi phí AI</h1>
        <p className="text-sm text-[var(--text-secondary)]">
          Soạn chiến dịch nhắm nhóm đối tượng, theo dõi phễu giữ chân và giám sát ngân sách AI Gia sư / Speech.
        </p>
      </div>

      {/* Phễu chuyển đổi & Chi phí AI */}
      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Phễu chuyển đổi &amp; Chi phí AI/Speech hôm nay</h2>
        {funnelQuery.isError && <ErrorBanner message={(funnelQuery.error as Error).message} />}
        {funnelQuery.isLoading ? (
          <Skeleton className="h-28" />
        ) : funnelQuery.data ? (
          <div className="space-y-4">
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              <div className="rounded-xl border border-[var(--border-subtle)] p-3">
                <p className="text-xs text-[var(--text-secondary)]">Đăng ký → Bài đầu tiên</p>
                <p className="text-xl font-extrabold">
                  {funnelQuery.data.funnel.completedFirstLesson} / {funnelQuery.data.funnel.registeredUsers} (
                  {funnelQuery.data.funnel.firstLessonRatePercent}%)
                </p>
              </div>
              <div className="rounded-xl border border-[var(--border-subtle)] p-3">
                <p className="text-xs text-[var(--text-secondary)]">Có chuỗi từ 7 ngày</p>
                <p className="text-xl font-extrabold">
                  {funnelQuery.data.funnel.reachedStreak7Days} ({funnelQuery.data.funnel.streak7RatePercent}%)
                </p>
              </div>
              <div className="rounded-xl border border-[var(--border-subtle)] p-3">
                <p className="text-xs text-[var(--text-secondary)]">AI Gia sư hôm nay</p>
                <p className="text-xl font-extrabold">
                  {funnelQuery.data.aiTutorCostToday.totalTurnsToday} lượt • $
                  {funnelQuery.data.aiTutorCostToday.totalEstimatedCostTodayUsd.toFixed(4)}
                </p>
              </div>
              <div className="rounded-xl border border-[var(--border-subtle)] p-3">
                <p className="text-xs text-[var(--text-secondary)]">Chi phí Speech Cloud</p>
                <p className="text-xl font-extrabold">${funnelQuery.data.speechCloudEstimatedCostUsd.toFixed(2)} (Local)</p>
              </div>
            </div>

            <div className="flex flex-col gap-2 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-3 sm:flex-row sm:items-center sm:justify-between">
              <div>
                <p className="text-sm font-bold">
                  Công tắc tắt khẩn cấp AI Gia sư:{" "}
                  <Badge tone={funnelQuery.data.aiTutorCostToday.isEmergencyDisabled ? "error" : "success"}>
                    {funnelQuery.data.aiTutorCostToday.isEmergencyDisabled ? "ĐANG TẮT KHẨN CẤP" : "Bình thường"}
                  </Badge>
                </p>
                <p className="text-xs text-[var(--text-secondary)]">
                  Feature flag ai.tutor.enabled: {funnelQuery.data.aiTutorCostToday.isFeatureEnabled ? "BẬT" : "TẮT (mặc định)"}
                </p>
              </div>
              <div className="flex items-center gap-2">
                <Input
                  placeholder="Lý do bật/tắt khẩn cấp"
                  value={killReason}
                  onChange={(e) => setKillReason(e.target.value)}
                />
                <Button
                  size="sm"
                  variant={funnelQuery.data.aiTutorCostToday.isEmergencyDisabled ? "primary" : "danger"}
                  disabled={aiKillSwitchMutation.isPending}
                  onClick={() =>
                    aiKillSwitchMutation.mutate(!funnelQuery.data!.aiTutorCostToday.isEmergencyDisabled)
                  }
                >
                  {funnelQuery.data.aiTutorCostToday.isEmergencyDisabled ? "Gỡ chặn AI" : "Tắt khẩn cấp AI"}
                </Button>
              </div>
            </div>
          </div>
        ) : null}
      </SurfaceCard>

      {/* Soạn chiến dịch thông báo */}
      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Soạn chiến dịch thông báo mới</h2>
        <div className="grid gap-3 sm:grid-cols-3">
          <Input placeholder="Tiêu đề chiến dịch" value={title} onChange={(e) => setTitle(e.target.value)} />
          <Input placeholder="Nội dung thông điệp nhẹ nhàng" value={body} onChange={(e) => setBody(e.target.value)} />
          <select
            className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] px-3 py-2 text-sm"
            value={segment}
            onChange={(e) => setSegment(e.target.value)}
          >
            <option value="All">Tất cả người dùng</option>
            <option value="StreakAtRisk">Đang có chuỗi cần giữ</option>
            <option value="Active7Days">Hoạt động 7 ngày qua</option>
            <option value="Inactive3Days">Vắng 3 ngày trở lên</option>
          </select>
        </div>
        <Button
          disabled={createMutation.isPending || !title.trim() || !body.trim()}
          onClick={() => createMutation.mutate()}
        >
          Lưu nháp chiến dịch
        </Button>
      </SurfaceCard>

      {/* Danh sách chiến dịch */}
      <SurfaceCard className="space-y-3">
        <h2 className="text-base font-semibold">Danh sách chiến dịch</h2>
        {campaignsQuery.isError && <ErrorBanner message={(campaignsQuery.error as Error).message} />}
        {campaignsQuery.isLoading ? (
          <Skeleton className="h-28" />
        ) : (campaignsQuery.data ?? []).length === 0 ? (
          <p className="text-sm text-[var(--text-secondary)]">Chưa có chiến dịch thông báo nào.</p>
        ) : (
          <div className="space-y-2">
            {(campaignsQuery.data ?? []).map((c) => (
              <div
                key={c.id}
                className="flex flex-col gap-2 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-3 sm:flex-row sm:items-center sm:justify-between"
              >
                <div>
                  <p className="text-sm font-bold">{c.title}</p>
                  <p className="text-xs text-[var(--text-secondary)]">
                    Nhóm: {c.audienceSegment} • Vào hộp thư: {c.targetCount} • Đã đẩy: {c.pushedCount} • Bị chặn:{" "}
                    {c.blockedCount} • Lỗi: {c.failedCount}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <Badge tone={c.status === "Sent" ? "success" : "neutral"}>{campaignStatusLabel(c.status)}</Badge>
                  {c.status !== "Sent" && (
                    <Button
                      size="sm"
                      disabled={sendMutation.isPending}
                      onClick={() => sendMutation.mutate(c.id)}
                    >
                      {c.status === "Sending" ? "Gửi tiếp" : "Phát ngay"}
                    </Button>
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
