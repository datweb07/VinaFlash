"use client";

import * as React from "react";
import { Volume2 } from "lucide-react";
import { EXERCISE_TYPE_LABELS, type ExerciseDto, type ExerciseType } from "@/lib/types";
import { Badge, Button, Input, Select, Textarea } from "@/components/ui/primitives";

interface ExerciseEditorProps {
  lessonId: string;
  nextSortOrder: number;
  initial?: ExerciseDto | null;
  saving: boolean;
  onSave: (payload: {
    id?: string;
    lessonId: string;
    type: ExerciseType;
    sortOrder: number;
    prompt: string;
    explanation: string;
    payloadJson: string;
  }) => void;
  onCancel: () => void;
}

function defaultPayloadFor(type: ExerciseType): Record<string, unknown> {
  switch (type) {
    case 0:
      return { options: ["Đáp án A", "Đáp án B", "Đáp án C", "Đáp án D"], correctIndex: 0, audioText: "" };
    case 1:
    case 2:
      return { sourceText: "", acceptedAnswers: [""], hint: "" };
    case 3:
      return { sourceText: "", correctTokens: ["I", "am", "happy"], distractorTokens: ["is"] };
    case 4:
      return { sentenceWithBlank: "I ___ a student.", acceptedAnswers: ["am"], choices: ["am", "is", "are"], hint: "" };
    case 5:
      return { ttsText: "", acceptedAnswers: [""] };
    case 6:
      return { ttsText: "", options: ["Lựa chọn 1", "Lựa chọn 2"], correctIndex: 0 };
    case 7:
      return { pairs: [{ left: "Hello", right: "Xin chào" }, { left: "Goodbye", right: "Tạm biệt" }] };
    case 8:
      return { targetSentence: "Good morning", phonetic: "/ɡʊd ˈmɔːr.nɪŋ/" };
  }
}

export function ExerciseEditor({
  lessonId,
  nextSortOrder,
  initial,
  saving,
  onSave,
  onCancel,
}: ExerciseEditorProps) {
  const [type, setType] = React.useState<ExerciseType>(initial?.type ?? 0);
  const [prompt, setPrompt] = React.useState(initial?.prompt ?? "");
  const [explanation, setExplanation] = React.useState(initial?.explanation ?? "");
  const [payloadObj, setPayloadObj] = React.useState<Record<string, unknown>>(() => {
    if (initial?.payloadJson) {
      try {
        return JSON.parse(initial.payloadJson) as Record<string, unknown>;
      } catch {
        return defaultPayloadFor(initial.type);
      }
    }
    return defaultPayloadFor(0);
  });

  function handleTypeChange(nextType: ExerciseType) {
    setType(nextType);
    setPayloadObj(defaultPayloadFor(nextType));
  }

  function updateField(key: string, value: unknown) {
    setPayloadObj((prev) => ({ ...prev, [key]: value }));
  }

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    onSave({
      id: initial?.id,
      lessonId,
      type,
      sortOrder: initial?.sortOrder ?? nextSortOrder,
      prompt: prompt.trim(),
      explanation: explanation.trim(),
      payloadJson: JSON.stringify(payloadObj),
    });
  }

  const options = (payloadObj.options as string[] | undefined) ?? [];
  const acceptedAnswers = (payloadObj.acceptedAnswers as string[] | undefined) ?? [];
  const pairs = (payloadObj.pairs as { left: string; right: string }[] | undefined) ?? [];
  const correctTokens = (payloadObj.correctTokens as string[] | undefined) ?? [];
  const distractorTokens = (payloadObj.distractorTokens as string[] | undefined) ?? [];

  return (
    <div className="grid gap-6 lg:grid-cols-5">
      {/* Form soạn bài tập */}
      <form onSubmit={handleSubmit} className="space-y-4 lg:col-span-3">
        <div className="grid gap-3 sm:grid-cols-2">
          <div className="space-y-1">
            <label className="text-xs font-medium">Loại bài tập</label>
            <Select
              value={String(type)}
              onChange={(e) => handleTypeChange(Number(e.target.value) as ExerciseType)}
            >
              {(Object.keys(EXERCISE_TYPE_LABELS) as unknown as ExerciseType[]).map((k) => (
                <option key={k} value={String(k)}>
                  {EXERCISE_TYPE_LABELS[k]}
                </option>
              ))}
            </Select>
          </div>
          <div className="space-y-1">
            <label className="text-xs font-medium">Đề bài / Hướng dẫn *</label>
            <Input
              required
              placeholder="Ví dụ: Chọn nghĩa đúng của Good morning"
              value={prompt}
              onChange={(e) => setPrompt(e.target.value)}
            />
          </div>
        </div>

        {/* Form riêng theo từng ExerciseType */}
        {(type === 0 || type === 6) && (
          <div className="space-y-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4">
            {type === 6 && (
              <div className="space-y-1">
                <label className="text-xs font-medium">Câu đọc TTS (tiếng Anh) *</label>
                <Input
                  required
                  placeholder="See you tomorrow"
                  value={String(payloadObj.ttsText ?? "")}
                  onChange={(e) => updateField("ttsText", e.target.value)}
                />
              </div>
            )}
            <div className="space-y-2">
              <label className="text-xs font-medium">Các lựa chọn (mỗi dòng 1 đáp án)</label>
              <Textarea
                value={options.join("\n")}
                onChange={(e) =>
                  updateField(
                    "options",
                    e.target.value.split("\n").map((s) => s.trim())
                  )
                }
              />
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium">Đáp án đúng (chỉ số bắt đầu từ 0)</label>
              <Select
                value={String(payloadObj.correctIndex ?? 0)}
                onChange={(e) => updateField("correctIndex", Number(e.target.value))}
              >
                {options.map((opt, idx) => (
                  <option key={idx} value={String(idx)}>
                    #{idx}: {opt || "(trống)"}
                  </option>
                ))}
              </Select>
            </div>
          </div>
        )}

        {(type === 1 || type === 2) && (
          <div className="space-y-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4">
            <div className="space-y-1">
              <label className="text-xs font-medium">Câu gốc cần dịch *</label>
              <Input
                required
                value={String(payloadObj.sourceText ?? "")}
                onChange={(e) => updateField("sourceText", e.target.value)}
              />
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium">
                Các đáp án chấp nhận được (mỗi dòng 1 đáp án) *
              </label>
              <Textarea
                value={acceptedAnswers.join("\n")}
                onChange={(e) =>
                  updateField(
                    "acceptedAnswers",
                    e.target.value
                      .split("\n")
                      .map((s) => s.trim())
                      .filter(Boolean)
                  )
                }
              />
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium">Gợi ý (tùy chọn)</label>
              <Input
                value={String(payloadObj.hint ?? "")}
                onChange={(e) => updateField("hint", e.target.value)}
              />
            </div>
          </div>
        )}

        {type === 3 && (
          <div className="space-y-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4">
            <div className="space-y-1">
              <label className="text-xs font-medium">Câu nghĩa tiếng Việt *</label>
              <Input
                required
                value={String(payloadObj.sourceText ?? "")}
                onChange={(e) => updateField("sourceText", e.target.value)}
              />
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium">
                Các từ theo đúng thứ tự (phân cách bằng dấu phẩy) *
              </label>
              <Input
                value={correctTokens.join(", ")}
                onChange={(e) =>
                  updateField(
                    "correctTokens",
                    e.target.value
                      .split(",")
                      .map((s) => s.trim())
                      .filter(Boolean)
                  )
                }
              />
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium">Từ gây nhiễu (phân cách bằng dấu phẩy)</label>
              <Input
                value={distractorTokens.join(", ")}
                onChange={(e) =>
                  updateField(
                    "distractorTokens",
                    e.target.value
                      .split(",")
                      .map((s) => s.trim())
                      .filter(Boolean)
                  )
                }
              />
            </div>
          </div>
        )}

        {type === 4 && (
          <div className="space-y-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4">
            <div className="space-y-1">
              <label className="text-xs font-medium">Câu chứa chỗ trống (dùng &quot;___&quot;) *</label>
              <Input
                required
                value={String(payloadObj.sentenceWithBlank ?? "")}
                onChange={(e) => updateField("sentenceWithBlank", e.target.value)}
              />
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium">Đáp án chấp nhận (phân cách dấu phẩy) *</label>
              <Input
                value={acceptedAnswers.join(", ")}
                onChange={(e) =>
                  updateField(
                    "acceptedAnswers",
                    e.target.value
                      .split(",")
                      .map((s) => s.trim())
                      .filter(Boolean)
                  )
                }
              />
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium">Gợi ý chọn nhanh (phân cách dấu phẩy)</label>
              <Input
                value={((payloadObj.choices as string[] | undefined) ?? []).join(", ")}
                onChange={(e) =>
                  updateField(
                    "choices",
                    e.target.value
                      .split(",")
                      .map((s) => s.trim())
                      .filter(Boolean)
                  )
                }
              />
            </div>
          </div>
        )}

        {type === 5 && (
          <div className="space-y-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4">
            <div className="space-y-1">
              <label className="text-xs font-medium">Văn bản TTS đọc tiếng Anh *</label>
              <Input
                required
                value={String(payloadObj.ttsText ?? "")}
                onChange={(e) => updateField("ttsText", e.target.value)}
              />
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium">Đáp án chấp nhận (mỗi dòng 1 câu) *</label>
              <Textarea
                value={acceptedAnswers.join("\n")}
                onChange={(e) =>
                  updateField(
                    "acceptedAnswers",
                    e.target.value
                      .split("\n")
                      .map((s) => s.trim())
                      .filter(Boolean)
                  )
                }
              />
            </div>
          </div>
        )}

        {type === 7 && (
          <div className="space-y-2 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4">
            <div className="flex items-center justify-between">
              <label className="text-xs font-medium">Các cặp từ (Left = Right)</label>
              <Button
                size="sm"
                variant="outlined"
                onClick={() => updateField("pairs", [...pairs, { left: "", right: "" }])}
              >
                + Thêm cặp
              </Button>
            </div>
            {pairs.map((pair, idx) => (
              <div key={idx} className="grid grid-cols-2 gap-2">
                <Input
                  placeholder="Tiếng Anh"
                  value={pair.left}
                  onChange={(e) => {
                    const next = [...pairs];
                    next[idx] = { left: e.target.value, right: pair.right };
                    updateField("pairs", next);
                  }}
                />
                <Input
                  placeholder="Nghĩa tiếng Việt"
                  value={pair.right}
                  onChange={(e) => {
                    const next = [...pairs];
                    next[idx] = { left: pair.left, right: e.target.value };
                    updateField("pairs", next);
                  }}
                />
              </div>
            ))}
          </div>
        )}

        {type === 8 && (
          <div className="space-y-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4">
            <div className="space-y-1">
              <label className="text-xs font-medium">Câu luyện nói mục tiêu *</label>
              <Input
                required
                value={String(payloadObj.targetSentence ?? "")}
                onChange={(e) => updateField("targetSentence", e.target.value)}
              />
            </div>
          </div>
        )}

        <div className="space-y-1">
          <label className="text-xs font-medium">Giải thích sau khi chấm bài</label>
          <Textarea
            placeholder="Giải thích ngắn gọn ngữ pháp hoặc cách dùng từ..."
            value={explanation}
            onChange={(e) => setExplanation(e.target.value)}
          />
        </div>

        <div className="flex justify-end gap-2">
          <Button variant="outlined" onClick={onCancel} disabled={saving}>
            Hủy
          </Button>
          <Button type="submit" disabled={saving}>
            {saving ? "Đang lưu..." : initial ? "Cập nhật bài tập" : "Thêm bài tập"}
          </Button>
        </div>
      </form>

      {/* Xem trước giống giao diện Mobile */}
      <div className="lg:col-span-2">
        <div className="mx-auto max-w-[300px] rounded-[28px] border-2 border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-4 space-y-4">
          <div className="flex items-center justify-between text-[11px] text-[var(--text-secondary)]">
            <span>Xem trước Mobile</span>
            <Badge tone="accent">{EXERCISE_TYPE_LABELS[type].split(" ")[0]}</Badge>
          </div>
          <div className="h-2 w-full rounded-full bg-[var(--bg-surface-hover)]">
            <div className="h-2 w-1/3 rounded-full bg-[var(--accent-primary)]" />
          </div>
          <p className="text-sm font-semibold">
            {prompt || "Đề bài sẽ hiển thị tại đây..."}
          </p>

          {(type === 0 || type === 6) && (
            <div className="space-y-2">
              {type === 6 && (
                <div className="flex items-center justify-center gap-1.5 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-3 text-center text-xs text-[var(--accent-secondary-text)]">
                  <Volume2 className="h-4 w-4 shrink-0" />
                  <span>Nghe: &quot;{String(payloadObj.ttsText || "...")}&quot;</span>
                </div>
              )}
              {options.map((opt, idx) => (
                <div
                  key={idx}
                  className={`rounded-xl border px-3 py-2 text-xs font-medium ${
                    idx === Number(payloadObj.correctIndex)
                      ? "border-[var(--semantic-success)] bg-[var(--semantic-success-soft)] text-[var(--semantic-success)]"
                      : "border-[var(--border-subtle)] bg-[var(--bg-surface)]"
                  }`}
                >
                  {String.fromCharCode(65 + idx)}. {opt || "..."}
                </div>
              ))}
            </div>
          )}

          {(type === 1 || type === 2 || type === 5) && (
            <div className="space-y-2">
              <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-3 text-sm font-medium">
                {String(payloadObj.sourceText ?? payloadObj.ttsText ?? "Câu mẫu...")}
              </div>
              <div className="rounded-xl border border-dashed border-[var(--border-subtle)] p-3 text-xs text-[var(--text-secondary)]">
                Ô nhập câu trả lời của học viên...
              </div>
            </div>
          )}

          {type === 3 && (
            <div className="space-y-2">
              <p className="text-xs text-[var(--text-secondary)]">{String(payloadObj.sourceText || "")}</p>
              <div className="flex flex-wrap gap-1.5">
                {[...correctTokens, ...distractorTokens].map((tok, i) => (
                  <span
                    key={i}
                    className="rounded-full border border-[var(--border-subtle)] bg-[var(--bg-surface)] px-2.5 py-1 text-xs"
                  >
                    {tok}
                  </span>
                ))}
              </div>
            </div>
          )}

          {type === 4 && (
            <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-3 text-sm">
              {String(payloadObj.sentenceWithBlank || "I ___ a student.")}
            </div>
          )}

          {type === 7 && (
            <div className="grid grid-cols-2 gap-1.5">
              {pairs.map((p, i) => (
                <React.Fragment key={i}>
                  <div className="rounded-lg border border-[var(--border-subtle)] px-2 py-1.5 text-xs">
                    {p.left || "..."}
                  </div>
                  <div className="rounded-lg border border-[var(--border-subtle)] px-2 py-1.5 text-xs">
                    {p.right || "..."}
                  </div>
                </React.Fragment>
              ))}
            </div>
          )}

          <div className="rounded-full bg-[var(--accent-primary)] py-2 text-center text-xs font-semibold text-[var(--accent-on-primary)]">
            Kiểm tra
          </div>
        </div>
      </div>
    </div>
  );
}
