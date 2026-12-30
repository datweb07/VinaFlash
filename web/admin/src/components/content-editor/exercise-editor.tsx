"use client";

import * as React from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Mic, Plus, Volume2, X } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { useUnsaved } from "@/components/admin/shell-parts";
import { useAsk } from "@/components/ui/dialog";
import { Button, Field, Input, Select, Textarea } from "@/components/ui/primitives";
import { sendJson, useErrorText } from "@/lib/api-client";
import { readIssue } from "@/lib/content-issues";
import type { ExerciseDto, ExerciseType } from "@/lib/types";

type Pair = { left: string; right: string };
type Payload = Record<string, unknown>;
type Part = { key: string; as: "text" | "lines" | "words" | "number"; required?: true; min?: number; max?: number };

export const TYPES: ExerciseType[] = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

/** Mỗi loại câu gồm những ô nào. Tên trường khớp với các *Payload ở VinaFlash.Application. */
const PARTS: Record<ExerciseType, Part[]> = {
  0: [],
  1: [{ key: "sourceText", as: "text", required: true }, { key: "acceptedAnswers", as: "lines", required: true }, { key: "hint", as: "text" }],
  2: [{ key: "sourceText", as: "text", required: true }, { key: "acceptedAnswers", as: "lines", required: true }, { key: "hint", as: "text" }],
  3: [{ key: "sourceText", as: "text", required: true }, { key: "correctTokens", as: "words", required: true }, { key: "distractorTokens", as: "words" }],
  4: [{ key: "sentenceWithBlank", as: "text", required: true }, { key: "acceptedAnswers", as: "lines", required: true }, { key: "choices", as: "words" }, { key: "hint", as: "text" }],
  5: [{ key: "ttsText", as: "text", required: true }, { key: "acceptedAnswers", as: "lines", required: true }],
  6: [{ key: "ttsText", as: "text", required: true }],
  7: [],
  8: [{ key: "targetSentence", as: "text", required: true }, { key: "phonetic", as: "text" }, { key: "translationVi", as: "text" }, { key: "acceptedVariants", as: "lines" },
    { key: "maxDurationSeconds", as: "number", min: 3, max: 60 }, { key: "passScoreThreshold", as: "number", min: 30, max: 100 }],
  9: [{ key: "incorrectSentence", as: "text", required: true }, { key: "wrongSegment", as: "text", required: true }, { key: "acceptedCorrections", as: "lines", required: true }, { key: "hintVi", as: "text" }],
  10: [{ key: "sourceTextVi", as: "text", required: true }, { key: "hintWordsEn", as: "words" }, { key: "acceptedAnswers", as: "lines", required: true }],
};

function blank(type: ExerciseType): Payload {
  if (type === 0) return { options: ["", "", "", ""], correctIndex: 0, audioText: "" };
  if (type === 6) return { ttsText: "", options: ["", ""], correctIndex: 0 };
  if (type === 7) return { pairs: Array.from({ length: 4 }, () => ({ left: "", right: "" })) };
  return Object.fromEntries(PARTS[type].map((p) => [p.key, p.as === "text" ? "" : p.as === "number" ? (p.key === "maxDurationSeconds" ? 12 : 70) : []]));
}

function parse(exercise: ExerciseDto | null): Payload {
  if (!exercise) return blank(0);
  try { return JSON.parse(exercise.payloadJson) as Payload; } catch { return blank(exercise.type); }
}

const list = (value: unknown) => (Array.isArray(value) ? (value as string[]) : []);
const textOf = (value: unknown) => (value === undefined || value === null ? "" : String(value));

export function ExerciseEditor({ lessonId, nextSortOrder, initial, onClose }: { lessonId: string; nextSortOrder: number; initial: ExerciseDto | null; onClose: () => void }) {
  const t = useTranslations("admin.exercise");
  const common = useTranslations("common");
  const errorText = useErrorText();
  const qc = useQueryClient();
  const ask = useAsk();
  const [type, setType] = React.useState<ExerciseType>(initial?.type ?? 0);
  const [prompt, setPrompt] = React.useState(initial?.prompt ?? "");
  const [explanation, setExplanation] = React.useState(initial?.explanation ?? "");
  // Mỗi loại giữ phần đã gõ riêng: đổi loại rồi đổi lại thì không mất
  const [payloads, setPayloads] = React.useState<Partial<Record<ExerciseType, Payload>>>(() => ({ [initial?.type ?? 0]: parse(initial) }));
  const payload = payloads[type] ?? blank(type);
  const [saved, setSaved] = React.useState(false);
  const start = React.useRef(JSON.stringify([type, prompt, explanation, payload]));
  useUnsaved(!saved && start.current !== JSON.stringify([type, prompt, explanation, payload]));

  const set = (key: string, value: unknown) => setPayloads((all) => ({ ...all, [type]: { ...(all[type] ?? blank(type)), [key]: value } }));
  const options = list(payload.options);
  const pairs = (payload.pairs as Pair[] | undefined) ?? [];

  const missing = !prompt.trim()
    || PARTS[type].some((p) => p.required && (p.as === "text" ? !textOf(payload[p.key]).trim() : list(payload[p.key]).length === 0))
    || PARTS[type].some((p) => p.as === "number" && !(Number(payload[p.key]) >= p.min! && Number(payload[p.key]) <= p.max!))
    || ((type === 0 || type === 6) && (options.length < 2 || options.some((o) => !o.trim())))
    || (type === 7 && (pairs.length < 2 || pairs.some((p) => !p.left.trim() || !p.right.trim())));

  const body = () => ({ id: initial?.id, lessonId, type, sortOrder: initial?.sortOrder ?? nextSortOrder, prompt: prompt.trim(), explanation: explanation.trim(), payloadJson: JSON.stringify(payload) });
  const send = () => sendJson(initial ? `api/admin/exercises/${initial.id}` : "api/admin/exercises", initial ? "PUT" : "POST", body());
  const finish = () => { setSaved(true); setTimeout(onClose); };

  const save = useMutation({
    mutationFn: async () => {
      const issues = await sendJson<string[]>("api/admin/exercises/check", "POST", body());
      if (issues.length > 0) return issues;
      await send();
      return null;
    },
    onSuccess: (issues) => {
      if (!issues) {
        toast.success(t("saved"));
        void qc.invalidateQueries({ queryKey: ["courses"] });
        finish();
        return;
      }
      ask({
        title: t("issuesTitle", { count: issues.length }), confirm: t("saveAnyway"), done: t("saved"), refresh: ["courses"], run: async () => { await send(); finish(); },
        text: <><p>{t("issuesText")}</p><ul className="list-disc space-y-1 pl-5">{issues.map((text) => { const issue = readIssue(text); return <li key={text}>{issue ? t(`issues.${issue.key}` as "issues.repeated", { word: issue.word }) : text}</li>; })}</ul></>,
      });
    },
    onError: (e) => toast.error(errorText(e)),
  });

  return (
    <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_280px]">
      <form noValidate className="min-w-0 space-y-4" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
        <h3 className="font-extrabold">{t(initial ? "editTitle" : "newTitle")}</h3>
        <Field label={t("type")}>
          <Select value={type} onChange={(e) => setType(Number(e.target.value) as ExerciseType)}>{TYPES.map((k) => <option key={k} value={k}>{t(`types.${k}` as "types.0")}</option>)}</Select>
        </Field>
        <Field label={t("prompt")} hint={common("learnerText")}><Input maxLength={500} placeholder={t("promptExample")} value={prompt} onChange={(e) => setPrompt(e.target.value)} /></Field>

        {PARTS[type].map((p) => {
          const label = t(`parts.${p.key}` as "parts.hint");
          const hintKey = p.as === "lines" ? "onePerLine" : p.as === "words" ? "commas" : p.key === "sentenceWithBlank" ? "blankHint" : p.as === "number" ? "range" : p.required ? null : "optional";
          const hint = hintKey ? t(hintKey, { min: p.min ?? 0, max: p.max ?? 0 }) : "";
          if (p.as === "lines" || p.as === "words") return <ListField key={`${type}-${p.key}`} label={label} hint={p.required ? hint : `${hint} ${t("optional")}`} by={p.as} value={list(payload[p.key])} onChange={(v) => set(p.key, v)} />;
          return (
            <Field key={`${type}-${p.key}`} label={label} hint={hint || undefined}>
              <Input type={p.as === "number" ? "number" : "text"} min={p.min} max={p.max} value={textOf(payload[p.key])} onChange={(e) => set(p.key, p.as === "number" ? Number(e.target.value) : e.target.value)} />
            </Field>
          );
        })}

        {(type === 0 || type === 6) && (
          <fieldset className="space-y-2">
            <legend className="text-sm font-bold">{t("options")}</legend>
            <p className="text-[13px] text-[var(--web-soft)]">{t("optionsHint")}</p>
            {options.map((option, i) => (
              <div key={i} className="flex items-center gap-2">
                <input type="radio" name="correct" checked={i === Number(payload.correctIndex)} onChange={() => set("correctIndex", i)} aria-label={t("markRight", { number: i + 1 })} className="h-[18px] w-[18px] shrink-0 accent-[var(--web-primary)]" />
                <Input aria-label={t("option", { number: i + 1 })} value={option} onChange={(e) => set("options", options.map((o, j) => (j === i ? e.target.value : o)))} />
                <RemoveButton label={t("removeOption", { number: i + 1 })} disabled={options.length <= 2} onClick={() => {
                  const right = Number(payload.correctIndex);
                  setPayloads((all) => ({ ...all, [type]: { ...payload, options: options.filter((_, j) => j !== i), correctIndex: right === i ? 0 : right > i ? right - 1 : right } }));
                }} />
              </div>
            ))}
            <Button size="sm" variant="ghost" disabled={options.length >= 6} onClick={() => set("options", [...options, ""])}><Plus className="h-4 w-4" aria-hidden />{t("addOption")}</Button>
          </fieldset>
        )}

        {type === 7 && (
          <fieldset className="space-y-2">
            <legend className="text-sm font-bold">{t("pairs")}</legend>
            <p className="text-[13px] text-[var(--web-soft)]">{t("pairsHint")}</p>
            {pairs.map((pair, i) => (
              <div key={i} className="flex items-center gap-2">
                {(["left", "right"] as const).map((side) => <Input key={side} aria-label={t(side, { number: i + 1 })} value={pair[side]} onChange={(e) => set("pairs", pairs.map((x, j) => (j === i ? { ...x, [side]: e.target.value } : x)))} />)}
                <RemoveButton label={t("removePair", { number: i + 1 })} disabled={pairs.length <= 2} onClick={() => set("pairs", pairs.filter((_, j) => j !== i))} />
              </div>
            ))}
            <Button size="sm" variant="ghost" onClick={() => set("pairs", [...pairs, { left: "", right: "" }])}><Plus className="h-4 w-4" aria-hidden />{t("addPair")}</Button>
          </fieldset>
        )}

        <Field label={t("explanation")} hint={`${t("explanationHint")} ${common("learnerText")}`}><Textarea maxLength={1000} value={explanation} onChange={(e) => setExplanation(e.target.value)} /></Field>
        <div className="flex flex-wrap items-center justify-end gap-2">
          {missing && <p className="mr-auto text-[13px] text-[var(--web-soft)]">{t("missing")}</p>}
          <Button variant="outline" onClick={onClose} disabled={save.isPending}>{common("cancel")}</Button>
          <Button type="submit" disabled={save.isPending || missing}>{save.isPending ? common("saving") : t(initial ? "save" : "add")}</Button>
        </div>
      </form>
      <Preview type={type} prompt={prompt} payload={payload} />
    </div>
  );
}

const RemoveButton = ({ label, disabled, onClick }: { label: string; disabled: boolean; onClick: () => void }) => (
  <button type="button" aria-label={label} title={label} disabled={disabled} onClick={onClick} className="grid h-9 w-9 shrink-0 place-items-center rounded-xl text-[var(--web-soft)] hover:bg-[var(--bg-surface-hover)] disabled:opacity-40"><X className="h-4 w-4" aria-hidden /></button>
);

/** Giữ nguyên chữ đang gõ, kể cả dòng trống và dấu cách cuối. Danh sách gửi đi mới được dọn sạch. */
function ListField({ label, hint, by, value, onChange }: { label: string; hint: string; by: "lines" | "words"; value: string[]; onChange: (value: string[]) => void }) {
  const [text, setText] = React.useState(value.join(by === "lines" ? "\n" : ", "));
  const change = (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => {
    setText(e.target.value);
    onChange(e.target.value.split(by === "lines" ? "\n" : ",").map((x) => x.trim()).filter(Boolean));
  };
  return <Field label={label} hint={hint}>{by === "lines" ? <Textarea value={text} onChange={change} /> : <Input value={text} onChange={change} />}</Field>;
}

/** Bản vẽ lại cho dễ hình dung. Màn hình thật do app vẽ. */
function Preview({ type, prompt, payload }: { type: ExerciseType; prompt: string; payload: Payload }) {
  const t = useTranslations("admin.exercise");
  const box = "rounded-xl border-2 border-[var(--border-subtle)] px-3 py-2";
  const chips = (words: string[]) => <div className="flex flex-wrap gap-1.5">{words.map((w, i) => <span key={i} className={box}>{w}</span>)}</div>;
  const answer = <div className={`${box} border-dashed text-[var(--web-soft)]`}>{t("typeHere")}</div>;
  const listen = <div className={`${box} flex items-center gap-2`}><Volume2 className="h-4 w-4 shrink-0" aria-hidden />{textOf(payload.ttsText) || t("nothingYet")}</div>;
  return (
    <aside aria-label={t("preview")} className="min-w-0">
      <p className="mb-2 text-sm font-bold text-[var(--web-soft)]">{t("preview")}</p>
      <div className="mx-auto max-w-[320px] space-y-4 break-words rounded-3xl border-2 border-[var(--border-subtle)] p-4 text-sm font-semibold">
        <p className="text-base font-extrabold">{prompt || t("promptEmpty")}</p>
        {type === 6 && listen}
        {(type === 0 || type === 6) && list(payload.options).map((o, i) => (
          <div key={i} className={i === Number(payload.correctIndex) ? "rounded-xl border-2 border-[var(--semantic-success)] bg-[var(--semantic-success-soft)] px-3 py-2" : box}>{o || t("nothingYet")}</div>
        ))}
        {(type === 1 || type === 2) && <><div className={box}>{textOf(payload.sourceText) || t("nothingYet")}</div>{answer}</>}
        {type === 3 && <><p>{textOf(payload.sourceText) || t("nothingYet")}</p>{chips([...list(payload.correctTokens), ...list(payload.distractorTokens)])}</>}
        {type === 4 && <><div className={box}>{textOf(payload.sentenceWithBlank) || t("nothingYet")}</div>{list(payload.choices).length > 0 ? chips(list(payload.choices)) : answer}</>}
        {type === 5 && <>{listen}{answer}</>}
        {type === 7 && <div className="grid grid-cols-2 gap-2">{((payload.pairs as Pair[] | undefined) ?? []).map((p, i) => <React.Fragment key={i}><div className={box}>{p.left || t("nothingYet")}</div><div className={box}>{p.right || t("nothingYet")}</div></React.Fragment>)}</div>}
        {type === 8 && (
          <>
            <div className={box}><p>{textOf(payload.targetSentence) || t("nothingYet")}</p>{[payload.phonetic, payload.translationVi].filter(Boolean).map((x, i) => <p key={i} className="text-[13px] font-normal text-[var(--web-soft)]">{textOf(x)}</p>)}</div>
            <div className="text-center"><span className="mx-auto mb-1 grid h-12 w-12 place-items-center rounded-full bg-[var(--web-primary)] text-white"><Mic className="h-5 w-5" aria-hidden /></span><p className="text-[13px] font-normal text-[var(--web-soft)]">{t("speakNote", { seconds: Number(payload.maxDurationSeconds ?? 12), score: Number(payload.passScoreThreshold ?? 70) })}</p></div>
          </>
        )}
        {type === 9 && <><div className={box}>{textOf(payload.incorrectSentence) || t("nothingYet")}</div>{answer}</>}
        {type === 10 && <><div className={box}>{textOf(payload.sourceTextVi) || t("nothingYet")}</div>{chips(list(payload.hintWordsEn))}{answer}</>}
      </div>
    </aside>
  );
}
