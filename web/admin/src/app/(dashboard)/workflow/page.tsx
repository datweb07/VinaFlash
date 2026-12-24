"use client";

import { contentStatusLabel } from "@/lib/labels";
import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import { Badge, Button, ErrorBanner, Skeleton, SurfaceCard } from "@/components/ui/primitives";

interface WorkflowLessonRow {
  id: string;
  title: string;
  status: string;
  authorUserId?: string | null;
  reviewedByUserId?: string | null;
  reviewedAtUtc?: string | null;
  updatedAt: string;
}

export default function ContentWorkflowPage() {
  const qc = useQueryClient();

  const lessonsQuery = useQuery({
    queryKey: ["admin-workflow-lessons"],
    queryFn: () => apiFetch<WorkflowLessonRow[]>("/api/admin/workflow/lessons"),
  });

  const submitMutation = useMutation({
    mutationFn: (lessonId: string) =>
      apiFetch(`/api/admin/workflow/lessons/${lessonId}/submit-review`, { method: "POST" }),
    onSuccess: () => {
      toast.success("Đã gửi bài học sang trạng thái Chờ duyệt (InReview).");
      qc.invalidateQueries({ queryKey: ["admin-workflow-lessons"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const approveMutation = useMutation({
    mutationFn: (lessonId: string) =>
      apiFetch(`/api/admin/workflow/lessons/${lessonId}/approve-publish`, { method: "POST" }),
    onSuccess: () => {
      toast.success("Đã duyệt & xuất bản bài học.");
      qc.invalidateQueries({ queryKey: ["admin-workflow-lessons"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Quy trình duyệt nội dung (Draft → Review → Published)</h1>
        <p className="text-sm text-[var(--text-secondary)]">
          Áp dụng nguyên tắc tách quyền (Separation of Duties): người duyệt xuất bản bắt buộc phải khác người soạn gửi duyệt.
        </p>
      </div>

      <SurfaceCard className="space-y-4">
        {lessonsQuery.isError && <ErrorBanner message={(lessonsQuery.error as Error).message} />}
        {lessonsQuery.isLoading ? (
          <Skeleton className="h-40" />
        ) : (lessonsQuery.data ?? []).length === 0 ? (
          <p className="text-sm text-[var(--text-secondary)]">Chưa có bài học nào trong quy trình duyệt.</p>
        ) : (
          <div className="space-y-2">
            {(lessonsQuery.data ?? []).map((lesson) => (
              <div
                key={lesson.id}
                className="flex flex-col gap-2 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-3.5 sm:flex-row sm:items-center sm:justify-between"
              >
                <div>
                  <p className="text-sm font-bold">{lesson.title}</p>
                  <p className="text-xs text-[var(--text-secondary)]">
                    Cập nhật: {new Date(lesson.updatedAt).toLocaleString("vi-VN")}
                    {lesson.authorUserId ? ` • Người soạn: ${lesson.authorUserId.slice(0, 8)}` : ""}
                    {lesson.reviewedByUserId ? ` • Người duyệt: ${lesson.reviewedByUserId.slice(0, 8)}` : ""}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <Badge
                    tone={
                      lesson.status === "Published"
                        ? "success"
                        : lesson.status === "InReview"
                        ? "warning"
                        : "neutral"
                    }
                  >
                    {contentStatusLabel(lesson.status)}
                  </Badge>
                  {lesson.status === "Draft" && (
                    <Button
                      size="sm"
                      variant="secondary"
                      disabled={submitMutation.isPending}
                      onClick={() => submitMutation.mutate(lesson.id)}
                    >
                      Gửi duyệt
                    </Button>
                  )}
                  {lesson.status === "InReview" && (
                    <Button
                      size="sm"
                      disabled={approveMutation.isPending}
                      onClick={() => approveMutation.mutate(lesson.id)}
                    >
                      Duyệt &amp; Xuất bản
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
