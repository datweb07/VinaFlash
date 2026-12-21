"use client";

import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import type { AdminAchievement, AppSetting } from "@/lib/types";
import {
  Badge,
  Button,
  ErrorBanner,
  Input,
  Skeleton,
  SurfaceCard,
} from "@/components/ui/primitives";

export default function AchievementsAndSettingsPage() {
  const qc = useQueryClient();

  const achievementsQuery = useQuery({
    queryKey: ["admin-achievements"],
    queryFn: () => apiFetch<AdminAchievement[]>("/api/admin/achievements"),
  });

  const settingsQuery = useQuery({
    queryKey: ["admin-settings"],
    queryFn: () => apiFetch<AppSetting[]>("/api/admin/settings"),
  });

  const [draftValues, setDraftValues] = React.useState<Record<string, string>>({});

  React.useEffect(() => {
    if (settingsQuery.data) {
      const next: Record<string, string> = {};
      for (const s of settingsQuery.data) next[s.key] = s.valueJson;
      setDraftValues(next);
    }
  }, [settingsQuery.data]);

  const updateSettingMutation = useMutation({
    mutationFn: ({ key, valueJson }: { key: string; valueJson: string }) =>
      apiFetch<AppSetting>(`/api/admin/settings/${encodeURIComponent(key)}`, {
        method: "PUT",
        body: JSON.stringify({ valueJson }),
      }),
    onSuccess: (s) => {
      toast.success(`Đã cập nhật cấu hình "${s.key}".`);
      qc.invalidateQueries({ queryKey: ["admin-settings"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const toggleAchievementMutation = useMutation({
    mutationFn: (a: AdminAchievement) =>
      apiFetch(`/api/admin/achievements/${a.id}`, {
        method: "PUT",
        body: JSON.stringify({
          code: a.code,
          title: a.title,
          description: a.description,
          iconName: a.iconName,
          ruleType: a.ruleType,
          threshold: a.threshold,
          isActive: !a.isActive,
        }),
      }),
    onSuccess: () => {
      toast.success("Đã cập nhật trạng thái huy hiệu.");
      qc.invalidateQueries({ queryKey: ["admin-achievements"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Thành tích &amp; Cấu hình hệ thống</h1>
        <p className="text-sm text-[var(--text-secondary)]">
          Quản lý feature flags (như hệ thống tim), trần XP và danh sách huy hiệu gamification.
        </p>
      </div>

      {/* Feature Flags / App Settings */}
      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Feature Flags &amp; Tham số học tập</h2>
        {settingsQuery.isError && <ErrorBanner message={(settingsQuery.error as Error).message} />}
        {settingsQuery.isLoading ? (
          <Skeleton className="h-32" />
        ) : (
          <div className="space-y-3">
            {(settingsQuery.data ?? []).map((setting) => (
              <div
                key={setting.key}
                className="flex flex-col gap-2 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-3.5 sm:flex-row sm:items-center sm:justify-between"
              >
                <div className="min-w-0">
                  <p className="text-sm font-semibold">{setting.key}</p>
                  <p className="text-xs text-[var(--text-secondary)]">{setting.description}</p>
                </div>
                <div className="flex items-center gap-2 sm:w-72">
                  <Input
                    value={draftValues[setting.key] ?? setting.valueJson}
                    onChange={(e) =>
                      setDraftValues((prev) => ({ ...prev, [setting.key]: e.target.value }))
                    }
                  />
                  <Button
                    size="sm"
                    disabled={updateSettingMutation.isPending}
                    onClick={() =>
                      updateSettingMutation.mutate({
                        key: setting.key,
                        valueJson: draftValues[setting.key] ?? setting.valueJson,
                      })
                    }
                  >
                    Lưu
                  </Button>
                </div>
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>

      {/* Achievements */}
      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Danh sách Huy hiệu / Thành tích</h2>
        {achievementsQuery.isError && (
          <ErrorBanner message={(achievementsQuery.error as Error).message} />
        )}
        {achievementsQuery.isLoading ? (
          <Skeleton className="h-44" />
        ) : (
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {(achievementsQuery.data ?? []).map((a) => (
              <div
                key={a.id}
                className="flex flex-col justify-between gap-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4"
              >
                <div className="space-y-1">
                  <div className="flex items-center justify-between gap-2">
                    <Badge tone="accent">{a.code}</Badge>
                    <Badge tone={a.isActive ? "success" : "neutral"}>
                      {a.isActive ? "Đang bật" : "Đã tắt"}
                    </Badge>
                  </div>
                  <p className="pt-1 text-sm font-semibold">{a.title}</p>
                  <p className="text-xs text-[var(--text-secondary)]">{a.description}</p>
                </div>

                <div className="flex items-center justify-between border-t border-[var(--border-subtle)]/60 pt-2 text-xs text-[var(--text-secondary)]">
                  <span>
                    Mốc: {a.threshold} • {a.unlockedUsersCount} người đạt
                  </span>
                  <Button
                    size="sm"
                    variant="outlined"
                    onClick={() => toggleAchievementMutation.mutate(a)}
                  >
                    {a.isActive ? "Tắt" : "Bật"}
                  </Button>
                </div>
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>
    </div>
  );
}
