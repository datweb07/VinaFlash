"use client";

import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  DndContext,
  closestCenter,
  PointerSensor,
  useSensor,
  useSensors,
  type DragEndEvent,
} from "@dnd-kit/core";
import {
  SortableContext,
  verticalListSortingStrategy,
  useSortable,
  arrayMove,
} from "@dnd-kit/sortable";
import { CSS } from "@dnd-kit/utilities";
import { Copy, Download, GripVertical, Plus, Trash2, Upload } from "lucide-react";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import {
  EXERCISE_TYPE_LABELS,
  type AdminCourseListItem,
  type AdminCourseTree,
  type AdminLessonNode,
  type ExerciseDto,
} from "@/lib/types";
import {
  Badge,
  Button,
  EmptyState,
  ErrorBanner,
  Input,
  Select,
  Skeleton,
  SurfaceCard,
} from "@/components/ui/primitives";
import { ExerciseEditor } from "@/components/content-editor/exercise-editor";

function SortableExerciseRow({
  exercise,
  onEdit,
  onDelete,
}: {
  exercise: ExerciseDto;
  onEdit: () => void;
  onDelete: () => void;
}) {
  const { attributes, listeners, setNodeRef, transform, transition } = useSortable({
    id: exercise.id,
  });

  const style: React.CSSProperties = {
    transform: CSS.Transform.toString(transform),
    transition,
  };

  return (
    <div
      ref={setNodeRef}
      style={style}
      className="flex items-center justify-between gap-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] px-3 py-2.5"
    >
      <div className="flex min-w-0 items-center gap-2.5">
        <button
          type="button"
          className="cursor-grab text-[var(--text-secondary)] hover:text-[var(--text-primary)]"
          aria-label="Kéo để sắp xếp"
          {...attributes}
          {...listeners}
        >
          <GripVertical className="h-4 w-4" />
        </button>
        <div className="min-w-0">
          <div className="flex items-center gap-2">
            <Badge tone="accent">{EXERCISE_TYPE_LABELS[exercise.type].split(" ")[0]}</Badge>
            <p className="truncate text-sm font-medium">{exercise.prompt}</p>
          </div>
        </div>
      </div>

      <div className="flex shrink-0 gap-1.5">
        <Button size="sm" variant="outlined" onClick={onEdit}>
          Sửa
        </Button>
        <Button size="sm" variant="danger" onClick={onDelete} aria-label="Xóa bài tập">
          <Trash2 className="h-3.5 w-3.5" />
        </Button>
      </div>
    </div>
  );
}

export default function ContentPage() {
  const qc = useQueryClient();
  const [selectedCourseId, setSelectedCourseId] = React.useState<string>("");
  const [selectedLessonId, setSelectedLessonId] = React.useState<string>("");
  const [editingExercise, setEditingExercise] = React.useState<ExerciseDto | "new" | null>(null);
  const [newCourseTitle, setNewCourseTitle] = React.useState("");
  const [newCourseSlug, setNewCourseSlug] = React.useState("");
  const [showNewCourse, setShowNewCourse] = React.useState(false);

  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 6 } }));

  const coursesQuery = useQuery({
    queryKey: ["admin-courses"],
    queryFn: () => apiFetch<AdminCourseListItem[]>("/api/admin/courses"),
  });

  React.useEffect(() => {
    if (!selectedCourseId && coursesQuery.data?.length) {
      setSelectedCourseId(coursesQuery.data[0]!.id);
    }
  }, [coursesQuery.data, selectedCourseId]);

  const treeQuery = useQuery({
    queryKey: ["admin-course-tree", selectedCourseId],
    enabled: Boolean(selectedCourseId),
    queryFn: () => apiFetch<AdminCourseTree>(`/api/admin/courses/${selectedCourseId}/tree`),
  });

  const tree = treeQuery.data;

  const selectedLesson: AdminLessonNode | null = React.useMemo(() => {
    if (!tree) return null;
    for (const u of tree.units) {
      const found = u.lessons.find((l) => l.id === selectedLessonId);
      if (found) return found;
    }
    return tree.units[0]?.lessons[0] ?? null;
  }, [tree, selectedLessonId]);

  const invalidateTree = () => {
    qc.invalidateQueries({ queryKey: ["admin-courses"] });
    qc.invalidateQueries({ queryKey: ["admin-course-tree", selectedCourseId] });
  };

  const createCourseMutation = useMutation({
    mutationFn: () =>
      apiFetch<AdminCourseListItem>("/api/admin/courses", {
        method: "POST",
        body: JSON.stringify({
          slug: newCourseSlug.trim().toLowerCase(),
          title: newCourseTitle.trim(),
          description: "",
          level: "A1 - Cơ bản",
          sortOrder: (coursesQuery.data?.length ?? 0) + 1,
        }),
      }),
    onSuccess: (created) => {
      toast.success("Đã tạo khóa học mới.");
      setSelectedCourseId(created.id);
      setNewCourseTitle("");
      setNewCourseSlug("");
      setShowNewCourse(false);
      invalidateTree();
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const addUnitMutation = useMutation({
    mutationFn: async () => {
      const title = window.prompt("Nhập tên chương mới (VD: Chương 3: Du lịch):");
      if (!title?.trim()) return;
      await apiFetch("/api/admin/units", {
        method: "POST",
        body: JSON.stringify({
          courseId: selectedCourseId,
          title: title.trim(),
          sortOrder: (tree?.units.length ?? 0) + 1,
        }),
      });
    },
    onSuccess: () => {
      toast.success("Đã thêm chương mới.");
      invalidateTree();
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const addLessonMutation = useMutation({
    mutationFn: async (unitId: string) => {
      const title = window.prompt("Nhập tên bài học mới (VD: Bài 1: Đặt phòng khách sạn):");
      if (!title?.trim()) return;
      const unit = tree?.units.find((u) => u.id === unitId);
      const created = await apiFetch<AdminLessonNode>("/api/admin/lessons", {
        method: "POST",
        body: JSON.stringify({
          unitId,
          title: title.trim(),
          sortOrder: (unit?.lessons.length ?? 0) + 1,
          xpReward: 20,
        }),
      });
      setSelectedLessonId(created.id);
    },
    onSuccess: () => {
      toast.success("Đã tạo bài học mới.");
      invalidateTree();
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const duplicateLessonMutation = useMutation({
    mutationFn: (lessonId: string) =>
      apiFetch<AdminLessonNode>(`/api/admin/lessons/${lessonId}/duplicate`, { method: "POST" }),
    onSuccess: (cloned) => {
      toast.success("Đã nhân bản bài học.");
      setSelectedLessonId(cloned.id);
      invalidateTree();
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const publishMutation = useMutation({
    mutationFn: ({ entityType, id, publish }: { entityType: string; id: string; publish: boolean }) =>
      apiFetch(`/api/admin/content/${entityType}/${id}/${publish ? "publish" : "unpublish"}`, {
        method: "POST",
      }),
    onSuccess: () => {
      toast.success("Đã cập nhật trạng thái xuất bản.");
      invalidateTree();
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const saveExerciseMutation = useMutation({
    mutationFn: async (payload: {
      id?: string;
      lessonId: string;
      type: number;
      sortOrder: number;
      prompt: string;
      explanation: string;
      payloadJson: string;
    }) => {
      const issues = await apiFetch<string[]>("/api/admin/exercises/check", {
        method: "POST",
        body: JSON.stringify(payload),
      });
      if (
        issues.length > 0 &&
        !window.confirm(`Câu hỏi còn ${issues.length} điểm nên xem lại:\n\n- ${issues.join("\n- ")}\n\nVẫn lưu?`)
      ) {
        throw new Error("Chưa lưu. Bạn sửa rồi lưu lại nhé.");
      }
      if (payload.id) {
        return apiFetch(`/api/admin/exercises/${payload.id}`, {
          method: "PUT",
          body: JSON.stringify(payload),
        });
      }
      return apiFetch("/api/admin/exercises", {
        method: "POST",
        body: JSON.stringify(payload),
      });
    },
    onSuccess: () => {
      toast.success("Đã lưu bài tập.");
      setEditingExercise(null);
      invalidateTree();
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const deleteExerciseMutation = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/admin/exercises/${id}`, { method: "DELETE" }),
    onSuccess: () => {
      toast.success("Đã xóa bài tập.");
      invalidateTree();
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const reorderMutation = useMutation({
    mutationFn: (items: { id: string; sortOrder: number }[]) =>
      apiFetch("/api/admin/content/reorder", {
        method: "PUT",
        body: JSON.stringify({ entityType: "exercise", items }),
      }),
    onSuccess: () => {
      toast.success("Đã lưu thứ tự bài tập.");
      invalidateTree();
    },
    onError: (e: Error) => toast.error(e.message),
  });

  function handleDragEnd(event: DragEndEvent) {
    if (!selectedLesson) return;
    const { active, over } = event;
    if (!over || active.id === over.id) return;

    const oldIndex = selectedLesson.exercises.findIndex((e) => e.id === active.id);
    const newIndex = selectedLesson.exercises.findIndex((e) => e.id === over.id);
    if (oldIndex < 0 || newIndex < 0) return;

    const reordered = arrayMove(selectedLesson.exercises, oldIndex, newIndex);
    reorderMutation.mutate(reordered.map((ex, idx) => ({ id: ex.id, sortOrder: idx + 1 })));
  }

  async function handleExportCourse() {
    if (!selectedCourseId) return;
    try {
      const data = await apiFetch<unknown>(`/api/admin/courses/${selectedCourseId}/export`);
      const blob = new Blob([JSON.stringify(data, null, 2)], { type: "application/json" });
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `${tree?.slug ?? "course"}.json`;
      a.click();
      URL.revokeObjectURL(url);
      toast.success("Đã xuất tệp khóa học.");
    } catch (e) {
      toast.error((e as Error).message);
    }
  }

  async function handleImportCourse(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    try {
      const text = await file.text();
      const created = await apiFetch<AdminCourseListItem>("/api/admin/courses/import", {
        method: "POST",
        body: text,
      });
      toast.success(`Đã nhập khóa học "${created.title}" ở dạng bản nháp.`);
      setSelectedCourseId(created.id);
      invalidateTree();
    } catch (err) {
      toast.error((err as Error).message);
    } finally {
      e.target.value = "";
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Quản trị nội dung học</h1>
          <p className="text-sm text-[var(--text-secondary)]">
            Soạn khóa học, chương, bài học, kéo thả sắp xếp bài tập và xem trước giao diện mobile.
          </p>
        </div>

        <div className="flex flex-wrap gap-2">
          <Button variant="outlined" size="sm" onClick={handleExportCourse} disabled={!tree}>
            <Download className="h-4 w-4" /> Export JSON
          </Button>
          <label className="inline-flex h-8 cursor-pointer items-center gap-2 rounded-full border border-[var(--border-subtle)] px-3 text-xs font-medium hover:bg-[var(--bg-surface-hover)]">
            <Upload className="h-3.5 w-3.5" /> Import JSON
            <input type="file" accept="application/json" className="hidden" onChange={handleImportCourse} />
          </label>
          <Button size="sm" onClick={() => setShowNewCourse((v) => !v)}>
            <Plus className="h-4 w-4" /> Khóa học mới
          </Button>
        </div>
      </div>

      {showNewCourse && (
        <SurfaceCard>
          <div className="grid gap-3 sm:grid-cols-3">
            <Input
              placeholder="Tên khóa học (VD: Tiếng Anh Giao Tiếp)"
              value={newCourseTitle}
              onChange={(e) => setNewCourseTitle(e.target.value)}
            />
            <Input
              placeholder="Slug (VD: tieng-anh-giao-tiep)"
              value={newCourseSlug}
              onChange={(e) => setNewCourseSlug(e.target.value)}
            />
            <Button
              disabled={createCourseMutation.isPending || !newCourseTitle || !newCourseSlug}
              onClick={() => createCourseMutation.mutate()}
            >
              Tạo khóa học (bản nháp)
            </Button>
          </div>
        </SurfaceCard>
      )}

      {coursesQuery.isError && <ErrorBanner message={(coursesQuery.error as Error).message} />}

      <div className="grid gap-6 lg:grid-cols-12">
        {/* Cột trái: Cây Khóa học > Chương > Bài học */}
        <div className="space-y-4 lg:col-span-4">
          <SurfaceCard className="space-y-3">
            <div className="space-y-1.5">
              <label className="text-xs font-medium text-[var(--text-secondary)]">Khóa học</label>
              <Select
                value={selectedCourseId}
                onChange={(e) => {
                  setSelectedCourseId(e.target.value);
                  setSelectedLessonId("");
                  setEditingExercise(null);
                }}
              >
                {(coursesQuery.data ?? []).map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.title} ({c.status === 1 ? "Đã xuất bản" : c.status === 2 ? "Chờ duyệt" : "Bản nháp"})
                  </option>
                ))}
              </Select>
            </div>

            {tree && (
              <div className="flex flex-wrap items-center justify-between gap-2 pt-1">
                <Badge tone={tree.status === 1 ? "success" : "warning"}>
                  {tree.status === 1 ? "Đã xuất bản" : tree.status === 2 ? "Chờ duyệt" : "Bản nháp"}
                </Badge>
                <div className="flex gap-1.5">
                  <Button
                    size="sm"
                    variant="outlined"
                    onClick={() =>
                      publishMutation.mutate({
                        entityType: "course",
                        id: tree.id,
                        publish: tree.status !== 1,
                      })
                    }
                  >
                    {tree.status === 1 ? "Hủy xuất bản" : "Xuất bản"}
                  </Button>
                  <Button size="sm" variant="outlined" onClick={() => addUnitMutation.mutate()}>
                    + Chương
                  </Button>
                </div>
              </div>
            )}
          </SurfaceCard>

          {treeQuery.isLoading ? (
            <Skeleton className="h-64" />
          ) : tree ? (
            <div className="space-y-3">
              {tree.units.map((unit) => (
                <SurfaceCard key={unit.id} className="p-4 space-y-2.5">
                  <div className="flex items-start justify-between gap-2">
                    <div>
                      <p className="text-sm font-semibold">{unit.title}</p>
                      <Badge tone={unit.status === 1 ? "success" : "neutral"} className="mt-1">
                        {unit.status === 1 ? "Đã xuất bản" : unit.status === 2 ? "Chờ duyệt" : "Bản nháp"}
                      </Badge>
                    </div>
                    <div className="flex gap-1">
                      <Button
                        size="sm"
                        variant="ghost"
                        onClick={() =>
                          publishMutation.mutate({
                            entityType: "unit",
                            id: unit.id,
                            publish: unit.status !== 1,
                          })
                        }
                      >
                        {unit.status === 1 ? "Ẩn" : "Xuất bản"}
                      </Button>
                      <Button size="sm" variant="outlined" onClick={() => addLessonMutation.mutate(unit.id)}>
                        + Bài
                      </Button>
                    </div>
                  </div>

                  <div className="space-y-1.5">
                    {unit.lessons.map((lesson) => {
                      const active = selectedLesson?.id === lesson.id;
                      return (
                        <button
                          key={lesson.id}
                          type="button"
                          onClick={() => {
                            setSelectedLessonId(lesson.id);
                            setEditingExercise(null);
                          }}
                          className={`flex w-full items-center justify-between rounded-lg border px-3 py-2 text-left text-xs transition-colors cursor-pointer ${
                            active
                              ? "border-[var(--accent-primary)] bg-[var(--accent-soft)] text-[var(--accent-primary)] font-semibold"
                              : "border-[var(--border-subtle)] bg-[var(--bg-canvas)] hover:bg-[var(--bg-surface-hover)]"
                          }`}
                        >
                          <span className="truncate">{lesson.title}</span>
                          <span className="shrink-0 opacity-80">
                            {lesson.exercises.length} câu • {lesson.status === 1 ? "Đã xuất bản" : lesson.status === 2 ? "Chờ duyệt" : "Bản nháp"}
                          </span>
                        </button>
                      );
                    })}
                  </div>
                </SurfaceCard>
              ))}
            </div>
          ) : null}
        </div>

        {/* Cột phải: Chi tiết Bài học & Danh sách Bài tập (kéo thả) */}
        <div className="space-y-4 lg:col-span-8">
          {!selectedLesson ? (
            <EmptyState
              title="Chọn một bài học để bắt đầu soạn"
              description="Chọn bài học ở cây bên trái hoặc tạo bài học mới."
            />
          ) : (
            <SurfaceCard className="space-y-4">
              <div className="flex flex-wrap items-start justify-between gap-3 border-b border-[var(--border-subtle)] pb-4">
                <div>
                  <div className="flex items-center gap-2">
                    <h2 className="text-lg font-semibold">{selectedLesson.title}</h2>
                    <Badge tone={selectedLesson.status === 1 ? "success" : "warning"}>
                      {selectedLesson.status === 1 ? "Đã xuất bản" : selectedLesson.status === 2 ? "Chờ duyệt" : "Bản nháp"}
                    </Badge>
                  </div>
                  <p className="text-xs text-[var(--text-secondary)]">
                    Thưởng {selectedLesson.xpReward} XP • {selectedLesson.exercises.length} bài tập
                  </p>
                </div>

                <div className="flex flex-wrap gap-2">
                  <Button
                    size="sm"
                    variant="outlined"
                    onClick={() => duplicateLessonMutation.mutate(selectedLesson.id)}
                  >
                    <Copy className="h-3.5 w-3.5" /> Nhân bản
                  </Button>
                  <Button
                    size="sm"
                    variant="outlined"
                    onClick={() =>
                      publishMutation.mutate({
                        entityType: "lesson",
                        id: selectedLesson.id,
                        publish: selectedLesson.status !== 1,
                      })
                    }
                  >
                    {selectedLesson.status === 1 ? "Hủy xuất bản" : "Xuất bản bài học"}
                  </Button>
                  <Button size="sm" onClick={() => setEditingExercise("new")}>
                    <Plus className="h-3.5 w-3.5" /> Thêm bài tập
                  </Button>
                </div>
              </div>

              {editingExercise ? (
                <ExerciseEditor
                  lessonId={selectedLesson.id}
                  nextSortOrder={selectedLesson.exercises.length + 1}
                  initial={editingExercise === "new" ? null : editingExercise}
                  saving={saveExerciseMutation.isPending}
                  onCancel={() => setEditingExercise(null)}
                  onSave={(payload) => saveExerciseMutation.mutate(payload)}
                />
              ) : !selectedLesson.exercises.length ? (
                <EmptyState
                  title="Bài học chưa có bài tập nào"
                  description="Thêm ít nhất 1 bài tập hợp lệ trước khi xuất bản bài học."
                  action={
                    <Button onClick={() => setEditingExercise("new")}>
                      + Thêm bài tập đầu tiên
                    </Button>
                  }
                />
              ) : (
                <DndContext
                  sensors={sensors}
                  collisionDetection={closestCenter}
                  onDragEnd={handleDragEnd}
                >
                  <SortableContext
                    items={selectedLesson.exercises.map((e) => e.id)}
                    strategy={verticalListSortingStrategy}
                  >
                    <div className="space-y-2">
                      {selectedLesson.exercises.map((ex) => (
                        <SortableExerciseRow
                          key={ex.id}
                          exercise={ex}
                          onEdit={() => setEditingExercise(ex)}
                          onDelete={() => deleteExerciseMutation.mutate(ex.id)}
                        />
                      ))}
                    </div>
                  </SortableContext>
                </DndContext>
              )}
            </SurfaceCard>
          )}
        </div>
      </div>
    </div>
  );
}
