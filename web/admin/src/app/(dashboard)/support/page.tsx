"use client";

import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import { Badge, Button, ErrorBanner, Input, Skeleton, SurfaceCard } from "@/components/ui/primitives";

interface SupportUserRow {
  id: string;
  email: string;
  displayName: string;
  isLocked: boolean;
  currentStreak: number;
  totalXp: number;
  coins: number;
  gems: number;
}

export default function UserSupportPage() {
  const qc = useQueryClient();
  const [search, setSearch] = React.useState("");
  const [selectedUser, setSelectedUser] = React.useState<SupportUserRow | null>(null);
  const [restoredStreak, setRestoredStreak] = React.useState("7");
  const [reason, setReason] = React.useState("");

  const usersQuery = useQuery({
    queryKey: ["admin-support-users", search],
    queryFn: () =>
      apiFetch<SupportUserRow[]>(`/api/admin/support/users?q=${encodeURIComponent(search.trim())}`),
  });

  const restoreStreakMutation = useMutation({
    mutationFn: () =>
      apiFetch(`/api/admin/support/users/${selectedUser!.id}/restore-streak`, {
        method: "POST",
        body: JSON.stringify({
          restoredStreak: Number(restoredStreak),
          reason: reason.trim(),
        }),
      }),
    onSuccess: () => {
      toast.success("Đã khôi phục streak cho học viên & ghi AuditLog.");
      setReason("");
      qc.invalidateQueries({ queryKey: ["admin-support-users"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Hỗ trợ người dùng (CSKH)</h1>
        <p className="text-sm text-[var(--text-secondary)]">
          Tra cứu nhanh ví Xu/Kim cương, streak của học viên và hỗ trợ khôi phục streak có ghi AuditLog bắt buộc.
        </p>
      </div>

      <SurfaceCard className="space-y-4">
        <div className="flex flex-col gap-2 sm:flex-row">
          <Input
            placeholder="Tìm theo email hoặc tên hiển thị..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
        </div>

        {usersQuery.isError && <ErrorBanner message={(usersQuery.error as Error).message} />}
        {usersQuery.isLoading ? (
          <Skeleton className="h-36" />
        ) : (usersQuery.data ?? []).length === 0 ? (
          <p className="text-sm text-[var(--text-secondary)]">Không tìm thấy học viên phù hợp.</p>
        ) : (
          <div className="space-y-2">
            {(usersQuery.data ?? []).map((u) => (
              <div
                key={u.id}
                className="flex flex-col gap-2 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-3 sm:flex-row sm:items-center sm:justify-between"
              >
                <div>
                  <p className="text-sm font-bold">
                    {u.displayName} <span className="font-normal text-[var(--text-secondary)]">({u.email})</span>
                  </p>
                  <p className="text-xs text-[var(--text-secondary)]">
                    Streak: {u.currentStreak} ngày • XP: {u.totalXp} • Xu: {u.coins} • Kim cương: {u.gems}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  {u.isLocked && <Badge tone="error">Đang khóa</Badge>}
                  <Button size="sm" variant="secondary" onClick={() => setSelectedUser(u)}>
                    Hỗ trợ Streak
                  </Button>
                </div>
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>

      {selectedUser && (
        <SurfaceCard className="space-y-4">
          <h2 className="text-base font-semibold">
            Khôi phục Streak cho {selectedUser.displayName} ({selectedUser.email})
          </h2>
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              type="number"
              placeholder="Số ngày Streak khôi phục"
              value={restoredStreak}
              onChange={(e) => setRestoredStreak(e.target.value)}
            />
            <Input
              placeholder="Lý do hỗ trợ (bắt buộc ≥ 5 ký tự)"
              value={reason}
              onChange={(e) => setReason(e.target.value)}
            />
          </div>
          <div className="flex gap-2">
            <Button
              disabled={restoreStreakMutation.isPending || reason.trim().length < 5}
              onClick={() => restoreStreakMutation.mutate()}
            >
              Xác nhận khôi phục Streak
            </Button>
            <Button variant="ghost" onClick={() => setSelectedUser(null)}>
              Đóng
            </Button>
          </div>
        </SurfaceCard>
      )}
    </div>
  );
}
