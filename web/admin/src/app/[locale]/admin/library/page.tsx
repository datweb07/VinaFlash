"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { PageHead } from "@/components/admin/shell-parts";
import { DataTable } from "@/components/ui/data-table";
import { FormDialog, useOnceKey } from "@/components/ui/dialog";
import { Badge, Button, Card, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { TabPanel, Tabs } from "@/components/ui/tabs";
import { apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import type { PagedResult } from "@/lib/types";
import { useUrlState } from "@/lib/use-url-state";

type StoryLine = { speaker: string; textEn: string; translationVi: string; audioUrl?: string | null };
type StoryQuestion = { prompt: string; options: string[]; correctIndex: number; explanationVi: string };
type StoryRow = {
  id: string; slug: string; title: string; subtitle: string; cefrLevel: number; topic: string;
  isDialogue: boolean; estimatedMinutes: number; estimatedBytes: number; isPublished: boolean;
  lines: StoryLine[]; questions: StoryQuestion[]; updatedAt: string; version: string;
};
type DictRow = {
  id: string; word: string; ipa: string; partOfSpeech: string; meaningVi: string;
  exampleEn: string | null; exampleVi: string | null; cefrLevel: number; updatedAt: string; version: string;
};
type SpotlightRow = {
  id: string; featureDate: string; isIdiom: boolean; expression: string; ipa: string;
  meaningVi: string; exampleEn: string; exampleVi: string; usageTipVi: string | null;
  cefrLevel: number; updatedAt: string; version: string;
};

const TABS = ["stories", "dictionary", "spotlight"] as const;
const LEVELS = [0, 1, 2, 3] as const;
const SLUG_RE = /^[a-z0-9]+(?:-[a-z0-9]+)*$/;
const POS_OPTIONS = ["noun", "verb", "adjective", "adverb", "phrase", "preposition", "conjunction", "interjection"] as const;

export default function LibraryPage() {
  const t = useTranslations("admin.library");
  const { values, page, set } = useUrlState({ tab: "stories", level: "all", status: "all", kind: "all", search: "" });
  const tab = TABS.find((k) => k === values.tab) ?? "stories";

  return (
    <div className="space-y-6">
      <PageHead title={t("title")} hint={t("hint")} />
      <Tabs
        id="admin-library"
        label={t("title")}
        items={TABS.map((key) => ({ key, label: t(`tabs.${key}`) }))}
        value={tab}
        onChange={(next) => set({ tab: next, page: 1, search: "", level: "all", status: "all", kind: "all" })}
      />
      <TabPanel id="admin-library" value={tab}>
        {tab === "stories" ? <StoriesSection page={page} values={values} set={set} /> :
          tab === "dictionary" ? <DictionarySection page={page} values={values} set={set} /> :
            <SpotlightSection page={page} values={values} set={set} />}
      </TabPanel>
    </div>
  );
}

// ==================== STORIES ====================

type StoryDialogState = { mode: "create" } | { mode: "edit"; row: StoryRow } | { mode: "publish"; row: StoryRow };

type LibraryUrlValues = { tab: string; level: string; status: string; kind: string; search: string };

function StoriesSection({ page, values, set }: { page: number; values: LibraryUrlValues; set: (next: Record<string, string | number>) => void }) {
  const t = useTranslations("admin.library");
  const fmt = useFmt();
  const level = ["0", "1", "2", "3"].includes(values.level) ? values.level : "all";
  const status = values.status === "published" || values.status === "draft" ? values.status : "all";
  const [dialog, setDialog] = React.useState<StoryDialogState | null>(null);

  const query = useQuery({
    queryKey: ["library", "stories", page, level, status, values.search],
    queryFn: ({ signal }) => apiFetch<PagedResult<StoryRow>>(`api/admin/library/stories?${new URLSearchParams({
      page: String(page), pageSize: "20", level, status, search: values.search,
    })}`, { signal }),
  });

  return (
    <Card
      title={t("tabs.stories")}
      hint={t("offlineHint")}
      action={
        <div className="flex flex-wrap gap-2">
          <Button size="sm" variant="outline" disabled={query.isFetching} onClick={() => void query.refetch()}>{t("reload")}</Button>
          <Button size="sm" onClick={() => setDialog({ mode: "create" })}>{t("addStory")}</Button>
        </div>
      }
    >
      <div className="mb-4 grid gap-3 sm:grid-cols-[minmax(0,1fr)_160px_180px]">
        <Field label={t("search")}><Input type="search" maxLength={100} value={values.search} onChange={(e) => set({ search: e.target.value, page: 1 })} /></Field>
        <Field label={t("level")}><Select value={level} onChange={(e) => set({ level: e.target.value, page: 1 })}>
          <option value="all">{t("allLevels")}</option>
          {LEVELS.map((l) => <option key={l} value={String(l)}>{t(`levels.${l}` as "levels.0")}</option>)}
        </Select></Field>
        <Field label={t("status")}><Select value={status} onChange={(e) => set({ status: e.target.value, page: 1 })}>
          {(["all", "published", "draft"] as const).map((s) => <option key={s} value={s}>{t(`storyStatus.${s}`)}</option>)}
        </Select></Field>
      </div>
      <DataTable
        label={t("tabs.stories")}
        query={query}
        rows={query.data?.items}
        rowKey={(r) => r.id}
        empty={{ title: t("empty") }}
        paging={{ page, pages: query.data?.totalPages ?? 0, total: query.data?.totalCount ?? 0, onPage: (next) => set({ page: next }) }}
        columns={[
          { key: "title", header: t("storyTitle"), cell: (r) => <><p className="font-bold break-words">{r.title}</p>{r.subtitle && <p className="max-w-md text-[13px] text-[var(--web-soft)]">{r.subtitle}</p>}<p className="font-mono text-xs text-[var(--web-soft)]">{r.slug}</p></> },
          { key: "level", header: t("level"), cell: (r) => <Badge tone="accent">{t(`levels.${r.cefrLevel}` as "levels.0")}</Badge> },
          { key: "topic", header: t("topic"), cell: (r) => <><p>{r.topic}</p><p className="text-[13px] text-[var(--web-soft)]">{t(r.isDialogue ? "dialogue" : "narrative")}</p></> },
          { key: "counts", header: t("contentCount"), cell: (r) => t("linesQuestions", { lines: r.lines.length, questions: r.questions.length }) },
          { key: "status", header: t("status"), cell: (r) => <Badge tone={r.isPublished ? "success" : "neutral"}>{t(r.isPublished ? "published" : "draft")}</Badge> },
          { key: "updated", header: t("updated"), cell: (r) => <span className="text-[13px] text-[var(--web-soft)]">{fmt.dateTime(r.updatedAt)}</span> },
        ]}
        actions={(r) => (
          <div className="flex flex-wrap gap-2">
            <Button size="sm" variant="outline" onClick={() => setDialog({ mode: "edit", row: r })}>{t("edit")}</Button>
            <Button size="sm" variant="outline" onClick={() => setDialog({ mode: "publish", row: r })}>{t(r.isPublished ? "unpublish" : "publish")}</Button>
          </div>
        )}
      />
      <StoryDialog
        key={dialog ? (dialog.mode === "create" ? "create" : `${dialog.mode}-${dialog.row.id}-${dialog.row.version}`) : "closed"}
        dialog={dialog}
        onClose={() => setDialog(null)}
      />
    </Card>
  );
}

function StoryDialog({ dialog, onClose }: { dialog: StoryDialogState | null; onClose: () => void }) {
  const t = useTranslations("admin.library");
  const common = useTranslations("common");
  const isCreate = dialog?.mode === "create";
  const isPublish = dialog?.mode === "publish";
  const row = dialog && dialog.mode !== "create" ? dialog.row : null;

  const [slug, setSlug] = React.useState(row?.slug ?? "");
  const [title, setTitle] = React.useState(row?.title ?? "");
  const [subtitle, setSubtitle] = React.useState(row?.subtitle ?? "");
  const [cefrLevel, setCefrLevel] = React.useState(String(row?.cefrLevel ?? 0));
  const [topic, setTopic] = React.useState(row?.topic ?? t("defaultTopic"));
  const [isDialogue, setIsDialogue] = React.useState(row?.isDialogue ?? true);
  const [minutes, setMinutes] = React.useState(String(row?.estimatedMinutes ?? 3));
  const [isPublished, setIsPublished] = React.useState(isPublish ? !row!.isPublished : (row?.isPublished ?? false));
  const [lines, setLines] = React.useState<StoryLine[]>(row?.lines.length ? row.lines : [{ speaker: "A", textEn: "", translationVi: "" }]);
  const [questions, setQuestions] = React.useState<StoryQuestion[]>(row?.questions ?? []);
  const [reason, setReason] = React.useState("");

  const cleanSlug = slug.trim().toLowerCase();
  const cleanTitle = title.trim();
  const cleanTopic = topic.trim();
  const cleanReason = reason.trim();
  const minNum = Number(minutes);
  const cleanLines = lines.map((l) => ({ speaker: l.speaker.trim(), textEn: l.textEn.trim(), translationVi: l.translationVi.trim(), audioUrl: l.audioUrl?.trim() || null }));
  const cleanQuestions = questions.map((q) => ({
    prompt: q.prompt.trim(),
    options: q.options.map((o) => o.trim()).filter(Boolean),
    correctIndex: q.correctIndex,
    explanationVi: q.explanationVi.trim(),
  }));

  const badSlug = isCreate && (cleanSlug.length < 2 || cleanSlug.length > 120 || !SLUG_RE.test(cleanSlug));
  const badTitle = !isPublish && (cleanTitle.length < 2 || cleanTitle.length > 180);
  const badTopic = !isPublish && (cleanTopic.length < 1 || cleanTopic.length > 100);
  const badMinutes = !isPublish && (!minutes || !Number.isSafeInteger(minNum) || minNum < 1 || minNum > 120);
  const badLines = !isPublish && ((isPublished && cleanLines.length === 0) || cleanLines.some((l) => !l.textEn || !l.translationVi));
  const badQuestions = !isPublish && cleanQuestions.some((q) => q.prompt.length < 2 || q.options.length < 2 || q.correctIndex < 0 || q.correctIndex >= q.options.length);
  const badReason = cleanReason.length < 5 || cleanReason.length > 300;
  const key = useOnceKey(dialog?.mode, row?.id, row?.version, cleanSlug, cleanTitle, subtitle.trim(), cefrLevel, cleanTopic, isDialogue, minNum, isPublished, JSON.stringify(cleanLines), JSON.stringify(cleanQuestions), cleanReason);

  return (
    <FormDialog
      open={dialog !== null}
      onClose={onClose}
      title={isCreate ? t("addStory") : isPublish ? t(isPublished ? "publishTitle" : "unpublishTitle", { title: row!.title }) : t("editStory")}
      submit={isCreate ? t("confirmCreate") : isPublish ? t(isPublished ? "publish" : "unpublish") : t("confirmEdit")}
      wide={!isPublish}
      danger={isPublish && !isPublished}
      disabled={badSlug || badTitle || badTopic || badMinutes || badLines || badQuestions || badReason}
      refresh={["library", "audit"]}
      done={t("saved")}
      run={() => isCreate
        ? sendJson("api/admin/library/stories", "POST", {
            slug: cleanSlug, title: cleanTitle, subtitle: subtitle.trim(), cefrLevel: Number(cefrLevel), topic: cleanTopic,
            isDialogue, estimatedMinutes: minNum, isPublished, lines: cleanLines, questions: cleanQuestions,
            reason: cleanReason, idempotencyKey: key, version: null,
          })
        : sendJson(`api/admin/library/stories/${row!.id}`, "PUT", {
            slug: row!.slug,
            title: isPublish ? row!.title : cleanTitle,
            subtitle: isPublish ? row!.subtitle : subtitle.trim(),
            cefrLevel: isPublish ? row!.cefrLevel : Number(cefrLevel),
            topic: isPublish ? row!.topic : cleanTopic,
            isDialogue: isPublish ? row!.isDialogue : isDialogue,
            estimatedMinutes: isPublish ? row!.estimatedMinutes : minNum,
            isPublished,
            lines: isPublish ? row!.lines : cleanLines,
            questions: isPublish ? row!.questions : cleanQuestions,
            reason: cleanReason, idempotencyKey: key, version: row!.version,
          })}
    >
      {isPublish && row ? (
        <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t(isPublished ? "publishHint" : "unpublishHint")}</p>
      ) : (
        <>
          {isCreate ? (
            <Field label={t("slug")} hint={t("slugHint")} error={slug.length > 0 && badSlug && t("badSlug")}>
              <Input maxLength={120} value={slug} onChange={(e) => setSlug(e.target.value)} />
            </Field>
          ) : row && <p className="font-mono text-xs text-[var(--web-soft)]">{t("slugLocked", { slug: row.slug })}</p>}
          <div className="grid gap-3 sm:grid-cols-2">
            <Field label={t("storyTitle")} error={title.length > 0 && badTitle && t("badTitle")}>
              <Input maxLength={180} value={title} onChange={(e) => setTitle(e.target.value)} />
            </Field>
            <Field label={t("topic")} error={badTopic && t("required")}>
              <Input maxLength={100} value={topic} onChange={(e) => setTopic(e.target.value)} />
            </Field>
          </div>
          <Field label={t("subtitle")}><Input maxLength={300} value={subtitle} onChange={(e) => setSubtitle(e.target.value)} /></Field>
          <div className="grid gap-3 sm:grid-cols-4">
            <Field label={t("level")}><Select value={cefrLevel} onChange={(e) => setCefrLevel(e.target.value)}>
              {LEVELS.map((l) => <option key={l} value={String(l)}>{t(`levels.${l}` as "levels.0")}</option>)}
            </Select></Field>
            <Field label={t("format")}><Select value={isDialogue ? "dialogue" : "narrative"} onChange={(e) => setIsDialogue(e.target.value === "dialogue")}>
              <option value="dialogue">{t("dialogue")}</option>
              <option value="narrative">{t("narrative")}</option>
            </Select></Field>
            <Field label={t("minutes")} error={badMinutes && t("badMinutes")}><Input type="number" min={1} max={120} value={minutes} onChange={(e) => setMinutes(e.target.value)} /></Field>
            <Field label={t("status")}><Select value={isPublished ? "published" : "draft"} onChange={(e) => setIsPublished(e.target.value === "published")}>
              <option value="draft">{t("draft")}</option>
              <option value="published">{t("published")}</option>
            </Select></Field>
          </div>

          <div className="space-y-3 rounded-xl border border-[var(--border-subtle)] p-3">
            <div className="flex items-center justify-between gap-2">
              <p className="text-sm font-bold">{t("linesHeading", { count: lines.length })}</p>
              <Button size="sm" variant="outline" onClick={() => setLines([...lines, { speaker: "", textEn: "", translationVi: "" }])}>{t("addLine")}</Button>
            </div>
            <div className="max-h-60 space-y-2 overflow-y-auto">
              {lines.map((line, i) => (
                <div key={i} className="grid gap-2 rounded-lg bg-[var(--bg-surface-hover)] p-2 sm:grid-cols-[110px_1fr_1fr_auto]">
                  <Input aria-label={t("speaker")} placeholder={t("speaker")} value={line.speaker} onChange={(e) => setLines(lines.map((x, idx) => idx === i ? { ...x, speaker: e.target.value } : x))} />
                  <Input aria-label={t("textEn")} placeholder={t("textEn")} value={line.textEn} onChange={(e) => setLines(lines.map((x, idx) => idx === i ? { ...x, textEn: e.target.value } : x))} />
                  <Input aria-label={t("translationVi")} placeholder={t("translationVi")} value={line.translationVi} onChange={(e) => setLines(lines.map((x, idx) => idx === i ? { ...x, translationVi: e.target.value } : x))} />
                  <Button size="sm" variant="outline" onClick={() => setLines(lines.filter((_, idx) => idx !== i))}>{t("remove")}</Button>
                </div>
              ))}
            </div>
          </div>

          <div className="space-y-3 rounded-xl border border-[var(--border-subtle)] p-3">
            <div className="flex items-center justify-between gap-2">
              <p className="text-sm font-bold">{t("questionsHeading", { count: questions.length })}</p>
              <Button size="sm" variant="outline" onClick={() => setQuestions([...questions, { prompt: "", options: ["", ""], correctIndex: 0, explanationVi: "" }])}>{t("addQuestion")}</Button>
            </div>
            <div className="max-h-60 space-y-3 overflow-y-auto">
              {questions.map((q, i) => (
                <div key={i} className="space-y-2 rounded-lg bg-[var(--bg-surface-hover)] p-3">
                  <div className="flex items-center gap-2">
                    <Input aria-label={t("questionPrompt")} placeholder={t("questionPrompt")} value={q.prompt} onChange={(e) => setQuestions(questions.map((x, idx) => idx === i ? { ...x, prompt: e.target.value } : x))} />
                    <Button size="sm" variant="outline" onClick={() => setQuestions(questions.filter((_, idx) => idx !== i))}>{t("remove")}</Button>
                  </div>
                  <Textarea rows={2} aria-label={t("optionsHint")} placeholder={t("optionsHint")} value={q.options.join("\n")} onChange={(e) => {
                    const opts = e.target.value.split("\n");
                    setQuestions(questions.map((x, idx) => idx === i ? { ...x, options: opts, correctIndex: Math.min(x.correctIndex, Math.max(0, opts.length - 1)) } : x));
                  }} />
                  <div className="grid gap-2 sm:grid-cols-[160px_1fr]">
                    <Select aria-label={t("correctOption")} value={String(q.correctIndex)} onChange={(e) => setQuestions(questions.map((x, idx) => idx === i ? { ...x, correctIndex: Number(e.target.value) } : x))}>
                      {q.options.map((_, idx) => <option key={idx} value={String(idx)}>{t("optionIndex", { number: idx + 1 })}</option>)}
                    </Select>
                    <Input aria-label={t("explanation")} placeholder={t("explanation")} value={q.explanationVi} onChange={(e) => setQuestions(questions.map((x, idx) => idx === i ? { ...x, explanationVi: e.target.value } : x))} />
                  </div>
                </div>
              ))}
            </div>
          </div>
        </>
      )}
      <Field label={common("reason")} hint={t("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}

// ==================== DICTIONARY ====================

type DictDialogState = { mode: "create" } | { mode: "edit"; row: DictRow } | { mode: "delete"; row: DictRow };

function DictionarySection({ page, values, set }: { page: number; values: LibraryUrlValues; set: (next: Record<string, string | number>) => void }) {
  const t = useTranslations("admin.library");
  const level = ["0", "1", "2", "3"].includes(values.level) ? values.level : "all";
  const [dialog, setDialog] = React.useState<DictDialogState | null>(null);

  const query = useQuery({
    queryKey: ["library", "dictionary", page, level, values.search],
    queryFn: ({ signal }) => apiFetch<PagedResult<DictRow>>(`api/admin/library/dictionary?${new URLSearchParams({
      page: String(page), pageSize: "20", level, search: values.search,
    })}`, { signal }),
  });

  return (
    <Card
      title={t("tabs.dictionary")}
      hint={t("dictHint")}
      action={
        <div className="flex flex-wrap gap-2">
          <Button size="sm" variant="outline" disabled={query.isFetching} onClick={() => void query.refetch()}>{t("reload")}</Button>
          <Button size="sm" onClick={() => setDialog({ mode: "create" })}>{t("addWord")}</Button>
        </div>
      }
    >
      <div className="mb-4 grid gap-3 sm:grid-cols-[minmax(0,1fr)_180px]">
        <Field label={t("search")}><Input type="search" maxLength={100} value={values.search} onChange={(e) => set({ search: e.target.value, page: 1 })} /></Field>
        <Field label={t("level")}><Select value={level} onChange={(e) => set({ level: e.target.value, page: 1 })}>
          <option value="all">{t("allLevels")}</option>
          {LEVELS.map((l) => <option key={l} value={String(l)}>{t(`levels.${l}` as "levels.0")}</option>)}
        </Select></Field>
      </div>
      <DataTable
        label={t("tabs.dictionary")}
        query={query}
        rows={query.data?.items}
        rowKey={(r) => r.id}
        empty={{ title: t("empty") }}
        paging={{ page, pages: query.data?.totalPages ?? 0, total: query.data?.totalCount ?? 0, onPage: (next) => set({ page: next }) }}
        columns={[
          { key: "word", header: t("word"), cell: (r) => <><p className="font-bold">{r.word}</p>{r.ipa && <p className="text-[13px] text-[var(--web-soft)]">{r.ipa}</p>}</> },
          { key: "pos", header: t("partOfSpeech"), cell: (r) => r.partOfSpeech },
          { key: "meaning", header: t("meaning"), cell: (r) => <><p className="break-words">{r.meaningVi}</p>{r.exampleEn && <p className="text-[13px] text-[var(--web-soft)]">{r.exampleEn}</p>}</> },
          { key: "level", header: t("level"), cell: (r) => <Badge tone="accent">{t(`levels.${r.cefrLevel}` as "levels.0")}</Badge> },
        ]}
        actions={(r) => (
          <div className="flex flex-wrap gap-2">
            <Button size="sm" variant="outline" onClick={() => setDialog({ mode: "edit", row: r })}>{t("edit")}</Button>
            <Button size="sm" variant="outline" onClick={() => setDialog({ mode: "delete", row: r })}>{t("delete")}</Button>
          </div>
        )}
      />
      <DictDialog
        key={dialog ? (dialog.mode === "create" ? "create" : `${dialog.mode}-${dialog.row.id}-${dialog.row.version}`) : "closed"}
        dialog={dialog}
        onClose={() => setDialog(null)}
      />
    </Card>
  );
}

function DictDialog({ dialog, onClose }: { dialog: DictDialogState | null; onClose: () => void }) {
  const t = useTranslations("admin.library");
  const common = useTranslations("common");
  const isCreate = dialog?.mode === "create";
  const isDelete = dialog?.mode === "delete";
  const row = dialog && dialog.mode !== "create" ? dialog.row : null;

  const [word, setWord] = React.useState(row?.word ?? "");
  const [ipa, setIpa] = React.useState(row?.ipa ?? "");
  const [pos, setPos] = React.useState(row?.partOfSpeech ?? "noun");
  const [meaning, setMeaning] = React.useState(row?.meaningVi ?? "");
  const [exEn, setExEn] = React.useState(row?.exampleEn ?? "");
  const [exVi, setExVi] = React.useState(row?.exampleVi ?? "");
  const [level, setLevel] = React.useState(String(row?.cefrLevel ?? 0));
  const [reason, setReason] = React.useState("");

  const cleanWord = word.trim().toLowerCase();
  const cleanMeaning = meaning.trim();
  const cleanReason = reason.trim();
  const bad = (!isDelete && (!cleanWord || !cleanMeaning || !pos.trim())) || cleanReason.length < 5 || cleanReason.length > 300;
  const key = useOnceKey(dialog?.mode, row?.id, row?.version, cleanWord, ipa.trim(), pos.trim(), cleanMeaning, exEn.trim(), exVi.trim(), level, cleanReason);

  return (
    <FormDialog
      open={dialog !== null}
      onClose={onClose}
      title={isCreate ? t("addWord") : isDelete ? t("deleteWordTitle", { word: row!.word }) : t("editWord")}
      submit={isCreate ? t("confirmCreate") : isDelete ? t("delete") : t("confirmEdit")}
      danger={isDelete}
      disabled={bad}
      refresh={["library", "audit"]}
      done={t("saved")}
      run={() => isCreate
        ? sendJson("api/admin/library/dictionary", "POST", {
            word: cleanWord, ipa: ipa.trim(), partOfSpeech: pos.trim(), meaningVi: cleanMeaning,
            exampleEn: exEn.trim() || null, exampleVi: exVi.trim() || null, cefrLevel: Number(level),
            reason: cleanReason, idempotencyKey: key, version: null,
          })
        : isDelete
          ? sendJson(`api/admin/library/dictionary/${row!.id}/delete`, "POST", { reason: cleanReason, idempotencyKey: key, version: row!.version })
          : sendJson(`api/admin/library/dictionary/${row!.id}`, "PUT", {
              word: cleanWord, ipa: ipa.trim(), partOfSpeech: pos.trim(), meaningVi: cleanMeaning,
              exampleEn: exEn.trim() || null, exampleVi: exVi.trim() || null, cefrLevel: Number(level),
              reason: cleanReason, idempotencyKey: key, version: row!.version,
            })}
    >
      {isDelete ? <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t("deleteHint")}</p> : (
        <>
          <div className="grid gap-3 sm:grid-cols-2">
            <Field label={t("word")}><Input maxLength={100} value={word} onChange={(e) => setWord(e.target.value)} /></Field>
            <Field label={t("ipa")}><Input maxLength={100} value={ipa} onChange={(e) => setIpa(e.target.value)} /></Field>
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <Field label={t("partOfSpeech")}><Select value={POS_OPTIONS.includes(pos as (typeof POS_OPTIONS)[number]) ? pos : "noun"} onChange={(e) => setPos(e.target.value)}>
              {POS_OPTIONS.map((p) => <option key={p} value={p}>{p}</option>)}
            </Select></Field>
            <Field label={t("level")}><Select value={level} onChange={(e) => setLevel(e.target.value)}>
              {LEVELS.map((l) => <option key={l} value={String(l)}>{t(`levels.${l}` as "levels.0")}</option>)}
            </Select></Field>
          </div>
          <Field label={t("meaning")}><Input maxLength={300} value={meaning} onChange={(e) => setMeaning(e.target.value)} /></Field>
          <Field label={t("exampleEn")}><Input maxLength={400} value={exEn} onChange={(e) => setExEn(e.target.value)} /></Field>
          <Field label={t("exampleVi")}><Input maxLength={400} value={exVi} onChange={(e) => setExVi(e.target.value)} /></Field>
        </>
      )}
      <Field label={common("reason")} hint={t("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}

// ==================== DAILY SPOTLIGHT ====================

type SpotlightDialogState = { mode: "create" } | { mode: "edit"; row: SpotlightRow } | { mode: "delete"; row: SpotlightRow };

function SpotlightSection({ page, values, set }: { page: number; values: LibraryUrlValues; set: (next: Record<string, string | number>) => void }) {
  const t = useTranslations("admin.library");
  const fmt = useFmt();
  const kind = values.kind === "word" || values.kind === "idiom" ? values.kind : "all";
  const [dialog, setDialog] = React.useState<SpotlightDialogState | null>(null);

  const query = useQuery({
    queryKey: ["library", "spotlight", page, kind, values.search],
    queryFn: ({ signal }) => apiFetch<PagedResult<SpotlightRow>>(`api/admin/library/spotlight?${new URLSearchParams({
      page: String(page), pageSize: "20", kind, search: values.search,
    })}`, { signal }),
  });

  return (
    <Card
      title={t("tabs.spotlight")}
      hint={t("spotlightHint")}
      action={
        <div className="flex flex-wrap gap-2">
          <Button size="sm" variant="outline" disabled={query.isFetching} onClick={() => void query.refetch()}>{t("reload")}</Button>
          <Button size="sm" onClick={() => setDialog({ mode: "create" })}>{t("addSpotlight")}</Button>
        </div>
      }
    >
      <div className="mb-4 grid gap-3 sm:grid-cols-[minmax(0,1fr)_180px]">
        <Field label={t("search")}><Input type="search" maxLength={100} value={values.search} onChange={(e) => set({ search: e.target.value, page: 1 })} /></Field>
        <Field label={t("kind")}><Select value={kind} onChange={(e) => set({ kind: e.target.value, page: 1 })}>
          {(["all", "word", "idiom"] as const).map((k) => <option key={k} value={k}>{t(`spotlightKind.${k}`)}</option>)}
        </Select></Field>
      </div>
      <DataTable
        label={t("tabs.spotlight")}
        query={query}
        rows={query.data?.items}
        rowKey={(r) => r.id}
        empty={{ title: t("empty") }}
        paging={{ page, pages: query.data?.totalPages ?? 0, total: query.data?.totalCount ?? 0, onPage: (next) => set({ page: next }) }}
        columns={[
          { key: "date", header: t("featureDate"), cell: (r) => fmt.date(r.featureDate) },
          { key: "kind", header: t("kind"), cell: (r) => <Badge tone={r.isIdiom ? "accent" : "neutral"}>{t(r.isIdiom ? "spotlightKind.idiom" : "spotlightKind.word")}</Badge> },
          { key: "expr", header: t("expression"), cell: (r) => <><p className="font-bold">{r.expression}</p>{r.ipa && <p className="text-[13px] text-[var(--web-soft)]">{r.ipa}</p>}</> },
          { key: "meaning", header: t("meaning"), cell: (r) => <><p className="break-words">{r.meaningVi}</p>{r.usageTipVi && <p className="text-[13px] text-[var(--web-soft)]">{r.usageTipVi}</p>}</> },
          { key: "level", header: t("level"), cell: (r) => <Badge tone="accent">{t(`levels.${r.cefrLevel}` as "levels.0")}</Badge> },
        ]}
        actions={(r) => (
          <div className="flex flex-wrap gap-2">
            <Button size="sm" variant="outline" onClick={() => setDialog({ mode: "edit", row: r })}>{t("edit")}</Button>
            <Button size="sm" variant="outline" onClick={() => setDialog({ mode: "delete", row: r })}>{t("delete")}</Button>
          </div>
        )}
      />
      <SpotlightDialog
        key={dialog ? (dialog.mode === "create" ? "create" : `${dialog.mode}-${dialog.row.id}-${dialog.row.version}`) : "closed"}
        dialog={dialog}
        onClose={() => setDialog(null)}
      />
    </Card>
  );
}

function SpotlightDialog({ dialog, onClose }: { dialog: SpotlightDialogState | null; onClose: () => void }) {
  const t = useTranslations("admin.library");
  const common = useTranslations("common");
  const isCreate = dialog?.mode === "create";
  const isDelete = dialog?.mode === "delete";
  const row = dialog && dialog.mode !== "create" ? dialog.row : null;

  const [featureDate, setFeatureDate] = React.useState(row?.featureDate ?? new Date().toISOString().slice(0, 10));
  const [isIdiom, setIsIdiom] = React.useState(row?.isIdiom ?? false);
  const [expression, setExpression] = React.useState(row?.expression ?? "");
  const [ipa, setIpa] = React.useState(row?.ipa ?? "");
  const [meaning, setMeaning] = React.useState(row?.meaningVi ?? "");
  const [exEn, setExEn] = React.useState(row?.exampleEn ?? "");
  const [exVi, setExVi] = React.useState(row?.exampleVi ?? "");
  const [tip, setTip] = React.useState(row?.usageTipVi ?? "");
  const [level, setLevel] = React.useState(String(row?.cefrLevel ?? 1));
  const [reason, setReason] = React.useState("");

  const cleanReason = reason.trim();
  const bad = (!isDelete && (!featureDate || !expression.trim() || !meaning.trim() || !exEn.trim() || !exVi.trim())) ||
    cleanReason.length < 5 || cleanReason.length > 300;
  const key = useOnceKey(dialog?.mode, row?.id, row?.version, featureDate, isIdiom, expression.trim(), ipa.trim(), meaning.trim(), exEn.trim(), exVi.trim(), tip.trim(), level, cleanReason);

  return (
    <FormDialog
      open={dialog !== null}
      onClose={onClose}
      title={isCreate ? t("addSpotlight") : isDelete ? t("deleteSpotlightTitle", { expression: row!.expression }) : t("editSpotlight")}
      submit={isCreate ? t("confirmCreate") : isDelete ? t("delete") : t("confirmEdit")}
      danger={isDelete}
      disabled={bad}
      refresh={["library", "audit"]}
      done={t("saved")}
      run={() => isCreate
        ? sendJson("api/admin/library/spotlight", "POST", {
            featureDate, isIdiom, expression: expression.trim(), ipa: ipa.trim(), meaningVi: meaning.trim(),
            exampleEn: exEn.trim(), exampleVi: exVi.trim(), usageTipVi: tip.trim() || null,
            cefrLevel: Number(level), reason: cleanReason, idempotencyKey: key, version: null,
          })
        : isDelete
          ? sendJson(`api/admin/library/spotlight/${row!.id}/delete`, "POST", { reason: cleanReason, idempotencyKey: key, version: row!.version })
          : sendJson(`api/admin/library/spotlight/${row!.id}`, "PUT", {
              featureDate, isIdiom, expression: expression.trim(), ipa: ipa.trim(), meaningVi: meaning.trim(),
              exampleEn: exEn.trim(), exampleVi: exVi.trim(), usageTipVi: tip.trim() || null,
              cefrLevel: Number(level), reason: cleanReason, idempotencyKey: key, version: row!.version,
            })}
    >
      {isDelete ? <p className="text-sm leading-relaxed text-[var(--web-soft)]">{t("deleteHint")}</p> : (
        <>
          <div className="grid gap-3 sm:grid-cols-3">
            <Field label={t("featureDate")}><Input type="date" value={featureDate} onChange={(e) => setFeatureDate(e.target.value)} /></Field>
            <Field label={t("kind")}><Select value={isIdiom ? "idiom" : "word"} onChange={(e) => setIsIdiom(e.target.value === "idiom")}>
              <option value="word">{t("spotlightKind.word")}</option>
              <option value="idiom">{t("spotlightKind.idiom")}</option>
            </Select></Field>
            <Field label={t("level")}><Select value={level} onChange={(e) => setLevel(e.target.value)}>
              {LEVELS.map((l) => <option key={l} value={String(l)}>{t(`levels.${l}` as "levels.0")}</option>)}
            </Select></Field>
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <Field label={t("expression")}><Input maxLength={160} value={expression} onChange={(e) => setExpression(e.target.value)} /></Field>
            <Field label={t("ipa")}><Input maxLength={160} value={ipa} onChange={(e) => setIpa(e.target.value)} /></Field>
          </div>
          <Field label={t("meaning")}><Input maxLength={300} value={meaning} onChange={(e) => setMeaning(e.target.value)} /></Field>
          <Field label={t("exampleEn")}><Input maxLength={400} value={exEn} onChange={(e) => setExEn(e.target.value)} /></Field>
          <Field label={t("exampleVi")}><Input maxLength={400} value={exVi} onChange={(e) => setExVi(e.target.value)} /></Field>
          <Field label={t("usageTip")}><Textarea maxLength={400} value={tip} onChange={(e) => setTip(e.target.value)} /></Field>
        </>
      )}
      <Field label={common("reason")} hint={t("reasonHint")}><Textarea maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} /></Field>
    </FormDialog>
  );
}
