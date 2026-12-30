"use client";

import * as React from "react";
import { closestCenter, DndContext, type DragEndEvent, KeyboardSensor, PointerSensor, useSensor, useSensors } from "@dnd-kit/core";
import { arrayMove, SortableContext, sortableKeyboardCoordinates, useSortable, verticalListSortingStrategy } from "@dnd-kit/sortable";
import { CSS } from "@dnd-kit/utilities";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, GripVertical, PanelLeftOpen, Plus } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { PageHead } from "@/components/admin/shell-parts";
import { ExerciseEditor } from "@/components/content-editor/exercise-editor";
import { QueryView } from "@/components/ui/data-table";
import { FormDialog, useAct, useAsk } from "@/components/ui/dialog";
import { Badge, Button, Card, EmptyState, Field, Input, Select } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { SplitPane } from "@/components/ui/split-pane";
import { NEW_COURSE_LEVEL } from "@/content/learner";
import { apiFetch, sendJson, useErrorText } from "@/lib/api-client";
import { contentTone, useLabels } from "@/lib/labels";
import { type PaneState, slugOf } from "@/lib/text";
import type { AdminCourseListItem, AdminCourseTree, AdminLessonNode, ExerciseDto } from "@/lib/types";
import { useUrlState } from "@/lib/use-url-state";
import { cn } from "@/lib/utils";
import { LESSON_PANE } from "./lesson-pane";

const PUBLISHED = 1;
type Naming = { kind: "course" } | { kind: "unit" } | { kind: "lesson"; unitId: string; next: number };
/** Sau số lớn nhất, không phải sau số lượng: xóa bớt rồi thêm mới thì số lượng trùng với mục đang có. */
const nextOrder = (rows: { sortOrder: number }[] | undefined) => Math.max(0, ...(rows ?? []).map((r) => r.sortOrder)) + 1;

export function ContentPage({ pane }: { pane: PaneState }) {
  const t = useTranslations("admin.content");
  const labels = useLabels();
  const { act, busy } = useAct();
  const { values, set } = useUrlState({ course: "", lesson: "" });
  const [naming, setNaming] = React.useState<Naming | null>(null);
  const importer = React.useRef<HTMLInputElement>(null);

  const courses = useQuery({ queryKey: ["courses", "list"], queryFn: () => apiFetch<AdminCourseListItem[]>("api/admin/courses") });
  const courseId = courses.data?.find((c) => c.id === values.course)?.id ?? courses.data?.[0]?.id ?? "";
  const query = useQuery({ queryKey: ["courses", "tree", courseId], enabled: courseId !== "", queryFn: () => apiFetch<AdminCourseTree>(`api/admin/courses/${courseId}/tree`) });
  const tree = query.data;
  const lessons = tree?.units.flatMap((u) => u.lessons) ?? [];
  const lesson = lessons.find((l) => l.id === values.lesson) ?? lessons[0] ?? null;

  const download = () => act("export", async () => {
    const data = await apiFetch<unknown>(`api/admin/courses/${courseId}/export`);
    const link = Object.assign(document.createElement("a"), { href: URL.createObjectURL(new Blob([JSON.stringify(data, null, 2)], { type: "application/json" })), download: `${tree!.slug}.json` });
    link.click();
    URL.revokeObjectURL(link.href);
  }, t("exported"));
  const upload = (file: File) => act("import", async () => {
    const created = await apiFetch<AdminCourseListItem>("api/admin/courses/import", { method: "POST", body: await file.text() });
    set({ course: created.id, lesson: "" });
  }, t("imported"), ["courses"]);

  const outline = tree && <Outline tree={tree} lessonId={lesson?.id} onPick={(id) => set({ course: courseId, lesson: id })} onAddLesson={(unitId, next) => setNaming({ kind: "lesson", unitId, next })} />;

  return (
    <>
      <PageHead title={t("title")} action={<Button size="sm" onClick={() => setNaming({ kind: "course" })}>{t("addCourse")}</Button>} />
      <input ref={importer} type="file" accept="application/json" hidden aria-label={t("import")} onChange={(e) => { const file = e.target.files?.[0]; e.target.value = ""; if (file) void upload(file); }} />
      <QueryView query={courses}>
        {(all) => all.length === 0 ? <EmptyState title={t("noCourses")} hint={t("noCoursesHint")} action={<Button variant="outline" onClick={() => importer.current?.click()}>{t("import")}</Button>} /> : (
          <>
            <div className="flex flex-wrap items-center gap-3">
              <Select aria-label={t("course")} value={courseId} onChange={(e) => set({ course: e.target.value, lesson: "" })} className="w-auto min-w-0 max-w-full flex-1 sm:max-w-sm">
                {all.map((c) => <option key={c.id} value={c.id}>{t("courseOption", { title: c.title, status: labels.contentStatus(c.status) })}</option>)}
              </Select>
              {tree && <Badge tone={contentTone(tree.status)}>{labels.contentStatus(tree.status)}</Badge>}
              {tree && <PublishButton kind="course" id={tree.id} title={tree.title} status={tree.status} />}
              <Button variant="outline" disabled={!tree} onClick={() => setNaming({ kind: "unit" })}>{t("addUnit")}</Button>
              <RowMenu name={tree?.title ?? t("course")} items={[{ label: t("export"), disabled: !tree || busy !== null, onSelect: () => void download() }, { label: t("import"), disabled: busy !== null, onSelect: () => importer.current?.click() }]} />
            </div>
            <QueryView query={query}>
              {() => (
                <SplitPane cookie="vf_lessons" initial={pane} from="lg" limits={LESSON_PANE} label={t("resize")} hint={t("resizeHint")} className="items-stretch"
                  left={(collapsed, toggle) => collapsed
                    ? <button type="button" onClick={toggle} aria-label={t("showOutline")} title={t("showOutline")} className="grid h-10 w-10 place-items-center rounded-xl hover:bg-[var(--bg-surface-hover)]"><PanelLeftOpen className="h-5 w-5" aria-hidden /></button>
                    : <div className="min-w-0 flex-1 pr-4">{outline}</div>}>
                  <div className="min-w-0 flex-1 lg:pl-4">
                    <div className={cn("lg:hidden", values.lesson && "hidden")}>{outline}</div>
                    <div className={cn(!values.lesson && "hidden lg:block")}>
                      <Button variant="ghost" size="sm" className="mb-3 lg:hidden" onClick={() => set({ lesson: "" })}><ArrowLeft className="h-4 w-4" aria-hidden />{t("backToOutline")}</Button>
                      {lesson ? <LessonCard key={lesson.id} lesson={lesson} onCopied={(id) => set({ lesson: id })} /> : <EmptyState title={t("noLesson")} hint={t("noLessonHint")} />}
                    </div>
                  </div>
                </SplitPane>
              )}
            </QueryView>
          </>
        )}
      </QueryView>
      {naming && <NameDialog key={JSON.stringify(naming)} naming={naming} courseId={courseId} nextUnit={nextOrder(tree?.units)} nextCourse={nextOrder(courses.data)} onClose={() => setNaming(null)} onCreated={set} />}
    </>
  );
}

function PublishButton({ kind, id, title, status, size }: { kind: "course" | "unit" | "lesson"; id: string; title: string; status: number; size?: "sm" }) {
  const t = useTranslations("admin.content");
  const ask = useAsk();
  const live = status === PUBLISHED;
  return (
    <Button size={size} variant="outline" onClick={() => ask({
      title: t(live ? "hideTitle" : "publishTitle", { title }), text: t(`${live ? "hideText" : "publishText"}.${kind}`), confirm: t(live ? "hide" : "publish"), done: t(live ? "hidden" : "published", { title }), refresh: ["courses", "todo", "workflow"],
      run: () => sendJson(`api/admin/content/${kind}/${id}/${live ? "unpublish" : "publish"}`, "POST"),
    })}>{t(live ? "hide" : "publish")}</Button>
  );
}

function Outline({ tree, lessonId, onPick, onAddLesson }: { tree: AdminCourseTree; lessonId?: string; onPick: (id: string) => void; onAddLesson: (unitId: string, next: number) => void }) {
  const t = useTranslations("admin.content");
  const labels = useLabels();
  if (tree.units.length === 0) return <EmptyState title={t("noUnits")} hint={t("noUnitsHint")} />;
  return (
    <nav aria-label={t("outline")} className="space-y-6">
      {tree.units.map((unit) => (
        <section key={unit.id}>
          <h2 className="text-sm font-extrabold">{unit.title}</h2>
          <div className="mb-2 mt-1.5 flex flex-wrap items-center gap-2">
            <Badge tone={contentTone(unit.status)}>{labels.contentStatus(unit.status)}</Badge>
            <PublishButton size="sm" kind="unit" id={unit.id} title={unit.title} status={unit.status} />
            <Button size="sm" variant="ghost" onClick={() => onAddLesson(unit.id, nextOrder(unit.lessons))}>{t("addLesson")}</Button>
          </div>
          <ul className="space-y-0.5">
            {unit.lessons.map((l) => (
              <li key={l.id}>
                <button type="button" aria-current={l.id === lessonId ? "true" : undefined} onClick={() => onPick(l.id)}
                  className={cn("w-full rounded-xl px-3 py-2 text-left text-sm font-semibold hover:bg-[var(--bg-surface-hover)]", l.id === lessonId && "bg-[var(--accent-soft)] font-extrabold")}>
                  {l.title}
                  <span className="block text-[13px] font-normal text-[var(--web-soft)]">{t("lessonNote", { count: l.exercises.length, status: labels.contentStatus(l.status) })}</span>
                </button>
              </li>
            ))}
          </ul>
        </section>
      ))}
    </nav>
  );
}

function LessonCard({ lesson, onCopied }: { lesson: AdminLessonNode; onCopied: (id: string) => void }) {
  const t = useTranslations("admin.content");
  const errorText = useErrorText();
  const labels = useLabels();
  const qc = useQueryClient();
  const { act, busy } = useAct();
  const ask = useAsk();
  const [editing, setEditing] = React.useState<ExerciseDto | "new" | null>(null);
  // Thứ tự mới hiện ngay lúc thả, không đợi máy chủ
  const [order, setOrder] = React.useState<string[] | null>(null);
  const exercises = order ? order.flatMap((id) => lesson.exercises.find((x) => x.id === id) ?? []) : lesson.exercises;
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 6 } }), useSensor(KeyboardSensor, { coordinateGetter: sortableKeyboardCoordinates }));
  const reorder = useMutation({
    mutationFn: (ids: string[]) => sendJson("api/admin/content/reorder", "PUT", { entityType: "exercise", items: ids.map((id, i) => ({ id, sortOrder: i + 1 })) }),
    onSuccess: async () => { toast.success(t("orderSaved")); await qc.invalidateQueries({ queryKey: ["courses"] }); },
    onError: (e) => toast.error(errorText(e)),
    onSettled: () => setOrder(null),
  });
  const onDragEnd = ({ active, over }: DragEndEvent) => {
    if (!over || active.id === over.id) return;
    const ids = exercises.map((x) => x.id);
    const next = arrayMove(ids, ids.indexOf(String(active.id)), ids.indexOf(String(over.id)));
    setOrder(next);
    reorder.mutate(next);
  };
  const copy = () => act("copy", async () => { onCopied((await sendJson<AdminLessonNode>(`api/admin/lessons/${lesson.id}/duplicate`, "POST")).id); }, t("lessonCopied"), ["courses"]);
  const remove = (x: ExerciseDto) => ask({ title: t("deleteTitle"), text: t("deleteText", { prompt: x.prompt }), confirm: t("delete"), danger: true, done: t("deleted"), refresh: ["courses"], run: () => sendJson(`api/admin/exercises/${x.id}`, "DELETE") });
  const place = (id: string | number) => exercises.findIndex((x) => x.id === id) + 1;

  return (
    <Card title={lesson.title} hint={t("lessonHint", { count: lesson.exercises.length, xp: lesson.xpReward })} action={<Badge tone={contentTone(lesson.status)}>{labels.contentStatus(lesson.status)}</Badge>}>
      {editing ? (
        <ExerciseEditor lessonId={lesson.id} nextSortOrder={nextOrder(lesson.exercises)} initial={editing === "new" ? null : editing} onClose={() => setEditing(null)} />
      ) : (
        <>
          <div className="mb-4 flex flex-wrap gap-2">
            <Button size="sm" onClick={() => setEditing("new")}><Plus className="h-4 w-4" aria-hidden />{t("addExercise")}</Button>
            <PublishButton size="sm" kind="lesson" id={lesson.id} title={lesson.title} status={lesson.status} />
            <Button size="sm" variant="outline" disabled={busy !== null} onClick={() => void copy()}>{t("copyLesson")}</Button>
          </div>
          {exercises.length === 0 ? <EmptyState title={t("noExercises")} hint={t("noExercisesHint")} /> : (
            <DndContext id="exercises" sensors={sensors} collisionDetection={closestCenter} onDragEnd={onDragEnd} accessibility={{
              screenReaderInstructions: { draggable: t("dragHelp") },
              announcements: {
                onDragStart: ({ active }) => t("dragStart", { place: place(active.id) }),
                onDragOver: ({ over }) => (over ? t("dragOver", { place: place(over.id) }) : undefined),
                onDragEnd: ({ over }) => (over ? t("dragEnd", { place: place(over.id) }) : undefined),
                onDragCancel: () => t("dragCancel"),
              },
            }}>
              <SortableContext items={exercises.map((x) => x.id)} strategy={verticalListSortingStrategy}>
                <ol className="divide-y-2 divide-[var(--border-subtle)] border-y-2 border-[var(--border-subtle)]">
                  {exercises.map((x, i) => <ExerciseRow key={x.id} exercise={x} number={i + 1} onEdit={() => setEditing(x)} onDelete={() => remove(x)} />)}
                </ol>
              </SortableContext>
            </DndContext>
          )}
        </>
      )}
    </Card>
  );
}

function ExerciseRow({ exercise, number, onEdit, onDelete }: { exercise: ExerciseDto; number: number; onEdit: () => void; onDelete: () => void }) {
  const t = useTranslations("admin.content");
  const types = useTranslations("admin.exercise.types");
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({ id: exercise.id });
  return (
    <li ref={setNodeRef} style={{ transform: CSS.Translate.toString(transform), transition }} className={cn("flex items-center gap-2 bg-[var(--bg-surface)] py-2.5", isDragging && "relative z-10 shadow-lg")}>
      <button type="button" aria-label={t("move", { number })} className="grid h-9 w-8 shrink-0 cursor-grab touch-none place-items-center rounded-lg text-[var(--web-soft)] hover:bg-[var(--bg-surface-hover)]" {...attributes} {...listeners}><GripVertical className="h-4 w-4" aria-hidden /></button>
      <div className="min-w-0 flex-1"><p className="break-words text-sm font-bold">{exercise.prompt}</p><p className="text-[13px] text-[var(--web-soft)]">{types(String(exercise.type) as "0")}</p></div>
      <Button size="sm" variant="outline" onClick={onEdit}>{t("editExercise")}</Button>
      <RowMenu name={exercise.prompt} items={[{ label: t("delete"), danger: true, onSelect: onDelete }]} />
    </li>
  );
}

function NameDialog({ naming, courseId, nextUnit, nextCourse, onClose, onCreated }: {
  naming: Naming; courseId: string; nextUnit: number; nextCourse: number; onClose: () => void; onCreated: (next: { course?: string; lesson?: string }) => void;
}) {
  const t = useTranslations("admin.content");
  const common = useTranslations("common");
  const [title, setTitle] = React.useState("");
  const [slug, setSlug] = React.useState<string | null>(null);
  const path = slug ?? slugOf(title);
  async function create() {
    const name = title.trim();
    if (naming.kind === "course") {
      const made = await sendJson<AdminCourseListItem>("api/admin/courses", "POST", { slug: path, title: name, description: "", level: NEW_COURSE_LEVEL, sortOrder: nextCourse });
      onCreated({ course: made.id, lesson: "" });
    } else if (naming.kind === "unit") await sendJson("api/admin/units", "POST", { courseId, title: name, sortOrder: nextUnit });
    else {
      const made = await sendJson<AdminLessonNode>("api/admin/lessons", "POST", { unitId: naming.unitId, title: name, sortOrder: naming.next, xpReward: 20 });
      onCreated({ course: courseId, lesson: made.id });
    }
  }
  const button = t(({ course: "addCourse", unit: "addUnit", lesson: "addLesson" } as const)[naming.kind]);
  return (
    <FormDialog open onClose={onClose} title={button} submit={button} disabled={!title.trim() || (naming.kind === "course" && !path)} done={t("created", { title: title.trim() })} refresh={["courses"]} run={create}>
      <Field label={t(`names.${naming.kind}`)} hint={common("learnerText")}><Input maxLength={160} placeholder={t(`examples.${naming.kind}`)} value={title} onChange={(e) => setTitle(e.target.value)} /></Field>
      {naming.kind === "course" && <Field label={t("slug")} hint={t("slugHint")}><Input maxLength={120} value={path} onChange={(e) => setSlug(e.target.value.toLowerCase().replace(/[^a-z0-9-]/g, ""))} /></Field>}
    </FormDialog>
  );
}
