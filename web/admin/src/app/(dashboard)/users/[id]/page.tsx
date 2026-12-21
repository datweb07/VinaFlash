"use client";

import * as React from "react";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft } from "lucide-react";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import type { AdminUserDetail } from "@/lib/types";
import { formatDateTime } from "@/lib/utils";
import {
  Badge,
  Button,
  EmptyState,
  ErrorBanner,
  Skeleton,
  SurfaceCard,
} from "@/components/ui/primitives";

export default function UserDetailPage() {
  const params = useParams<{ id: string }>();
  const qc = useQueryClient();

  const detailQuery = useQuery({
    queryKey: ["admin-user-detail", params.id],
    queryFn: () => apiFetch<AdminUserDetail>(`/api/admin/users/${params.id}`),
  });

  const revokeMutation = useMutation({
    mutationFn: () =>
      apiFetch<{ revokedCount: number }>(`/api/admin/users/${params.id}/revoke-tokens`, {
        method: "POST",
      }),
    onSuccess: (res) => {
      toast.success(`Đã thu hồi ${res.revokedCount} refresh token.`);
      qc.invalidateQueries({ queryKey: ["admin-user-detail", params.id] });
    },
    onError: (err: Error) => toast.error(err.message),
  });

  if (detailQuery.isLoading) return <Skeleton className="h-96" />;
  if (detailQuery.isError) return <ErrorBanner message={(detailQuery.error as Error).message} />;
  const user = detailQuery.data;
  if (!user) return null;

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between gap-4">
        <div className="space-y-1">
          <Link
            href="/users"
            className="inline-flex items-center gap-1.5 text-xs text-[var(--text-secondary)] hover:text-[var(--text-primary)]"
          >
            <ArrowLeft className="h-3.5 w-3.5" /> Quay lại danh sách
          </Link>
          <h1 className="text-2xl font-semibold">{user.displayName}</h1>
          <div className="flex flex-wrap items-center gap-2 text-sm text-[var(--text-secondary)]">
            <span>{user.email}</span>
            {user.roles.map((r) => (
              <Badge key={r} tone={r === "Admin" ? "accent" : "neutral"}>
                {r}
              </Badge>
            ))}
            <Badge tone={user.isLocked ? "error" : "success"}>
              {user.isLocked ? "Đã khóa" : "Đang hoạt động"}
            </Badge>
          </div>
        </div>

        <Button
          variant="outlined"
          disabled={revokeMutation.isPending}
          onClick={() => revokeMutation.mutate()}
        >
          Thu hồi toàn bộ token
        </Button>
      </div>

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <SurfaceCard>
          <p className="text-xs text-[var(--text-secondary)]">Tổng XP</p>
          <p className="mt-1 text-2xl font-bold text-[var(--accent-primary)]">{user.totalXp}</p>
          <p className="text-xs text-[var(--text-secondary)]">Mục tiêu: {user.dailyGoalXp} XP/ngày</p>
        </SurfaceCard>
        <SurfaceCard>
          <p className="text-xs text-[var(--text-secondary)]">Chuỗi Streak</p>
          <p className="mt-1 text-2xl font-bold text-[var(--semantic-warning-text)]">
            {user.currentStreak} ngày
          </p>
          <p className="text-xs text-[var(--text-secondary)]">Dài nhất: {user.longestStreak} ngày</p>
        </SurfaceCard>
        <SurfaceCard>
          <p className="text-xs text-[var(--text-secondary)]">Bài học hoàn thành</p>
          <p className="mt-1 text-2xl font-bold">{user.completedLessonsCount}</p>
          <p className="text-xs text-[var(--text-secondary)]">Múi giờ: {user.timeZoneId}</p>
        </SurfaceCard>
        <SurfaceCard>
          <p className="text-xs text-[var(--text-secondary)]">Flashcard SM-2</p>
          <p className="mt-1 text-2xl font-bold">{user.totalCardsCount} thẻ</p>
          <p className="text-xs text-[var(--text-secondary)]">
            {user.totalDecksCount} bộ thẻ • {user.totalReviewsCount} lượt ôn
          </p>
        </SurfaceCard>
      </div>

      <SurfaceCard>
        <h2 className="mb-3 text-sm font-semibold">Lịch sử hoàn thành bài học gần nhất</h2>
        {!user.recentAttempts.length ? (
          <EmptyState title="Chưa có lượt làm bài nào" />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead>
                <tr className="border-b border-[var(--border-subtle)] text-xs text-[var(--text-secondary)]">
                  <th className="py-2">Bài học</th>
                  <th className="py-2">Đúng / Tổng</th>
                  <th className="py-2">XP nhận</th>
                  <th className="py-2">Kết quả</th>
                  <th className="py-2 text-right">Thời điểm</th>
                </tr>
              </thead>
              <tbody>
                {user.recentAttempts.map((a) => (
                  <tr key={a.id} className="border-b border-[var(--border-subtle)]/60">
                    <td className="py-2.5 font-medium">{a.lessonTitle}</td>
                    <td className="py-2.5">
                      {a.correctCount} / {a.totalQuestions}
                    </td>
                    <td className="py-2.5">+{a.xpAwarded} XP</td>
                    <td className="py-2.5">
                      <Badge tone={a.isPassed ? "success" : "error"}>
                        {a.isPassed ? "Đạt" : "Chưa đạt"}
                      </Badge>
                    </td>
                    <td className="py-2.5 text-right text-xs text-[var(--text-secondary)]">
                      {formatDateTime(a.completedAt)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </SurfaceCard>
    </div>
  );
}
