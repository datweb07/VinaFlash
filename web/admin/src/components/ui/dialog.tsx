"use client";

import * as React from "react";
import { X } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { useQueryClient } from "@tanstack/react-query";
import { useErrorText } from "@/lib/api-client";
import { cn } from "@/lib/utils";
import { Button, ErrorNote, Field, Input, Textarea } from "./primitives";

/** Hộp thoại dựng trên thẻ dialog của trình duyệt: giữ focus bên trong, Esc đóng, phần còn lại của trang không bấm được. */
export function Dialog({ open, onClose, title, busy = false, wide = false, side = false, children }: {
  open: boolean; onClose: () => void; title: React.ReactNode; busy?: boolean; wide?: boolean;
  /** Trượt ra từ bên trái, dùng cho menu trên màn hẹp. */
  side?: boolean; children: React.ReactNode;
}) {
  const ref = React.useRef<HTMLDialogElement>(null);
  const id = React.useId();
  const close = useTranslations("common")("close");
  React.useEffect(() => {
    const box = ref.current;
    if (!box) return;
    if (open && !box.open) box.showModal();
    if (!open && box.open) box.close();
  }, [open]);

  const leave = () => { if (!busy) onClose(); };
  return (
    <dialog
      ref={ref} aria-labelledby={id}
      onCancel={(e) => { e.preventDefault(); leave(); }}
      onClose={() => { if (open) onClose(); }}
      onMouseDown={(e) => { if (e.target === ref.current) leave(); }}
      className={cn(
        "bg-[var(--dialog-surface)] text-[var(--text-primary)] backdrop:bg-[var(--dialog-scrim)]",
        side
          ? "m-0 h-dvh max-h-none w-72 max-w-[85vw]"
          : "m-auto max-h-[calc(100dvh-2rem)] w-[calc(100%-2rem)] overflow-y-auto overscroll-contain rounded-2xl border-2 border-[var(--dialog-border)]",
        !side && (wide ? "max-w-3xl" : "max-w-lg")
      )}
    >
      {open && (
        <div className={side ? "flex h-full flex-col" : "p-5 sm:p-6"}>
          <h2 id={id} className={side ? "sr-only" : "pr-10 text-lg font-extrabold"}>{title}</h2>
          {children}
          <button type="button" aria-label={close} onClick={leave} disabled={busy}
            className="absolute right-3 top-3 grid h-9 w-9 place-items-center rounded-xl hover:bg-[var(--bg-surface-hover)]">
            <X className="h-5 w-5" aria-hidden />
          </button>
        </div>
      )}
    </dialog>
  );
}

export interface Question {
  title: string;
  /** Chuyện gì xảy ra, ai bị ảnh hưởng, hoàn tác được không. */
  text: React.ReactNode;
  confirm: string;
  danger?: boolean;
  /** Bắt nhập lý do từ 5 ký tự. */
  reason?: boolean;
  /** Việc rất nặng: phải gõ lại từ này. */
  word?: string;
  run?: (reason: string) => Promise<unknown>;
  done?: string;
  /** Các nhóm dữ liệu cần tải lại sau khi xong. */
  refresh?: string[];
}

const AskContext = React.createContext<(q: Question) => void>(() => undefined);
/** Hỏi xác nhận: `ask({ title, text, confirm, run })`. Hộp tự khóa nút khi đang làm và hiện lỗi ngay bên trong. */
export const useAsk = () => React.useContext(AskContext);

export function AskProvider({ children }: { children: React.ReactNode }) {
  const [question, setQuestion] = React.useState<Question | null>(null);
  return (
    <AskContext.Provider value={setQuestion}>
      {children}
      <Dialog open={question !== null} onClose={() => setQuestion(null)} title={question?.title}>
        {question && <Ask question={question} onClose={() => setQuestion(null)} />}
      </Dialog>
    </AskContext.Provider>
  );
}

function Ask({ question: q, onClose }: { question: Question; onClose: () => void }) {
  const t = useTranslations("common");
  const errorText = useErrorText();
  const client = useQueryClient();
  const [reason, setReason] = React.useState("");
  const [word, setWord] = React.useState("");
  const [busy, setBusy] = React.useState(false);
  const [error, setError] = React.useState("");
  const ready = (!q.reason || reason.trim().length >= 5) && (!q.word || word.trim().toLowerCase() === q.word.toLowerCase());

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    if (!ready || busy) return;
    setBusy(true);
    setError("");
    try {
      await q.run?.(reason.trim());
      await Promise.all((q.refresh ?? []).map((key) => client.invalidateQueries({ queryKey: [key] })));
      if (q.done) toast.success(q.done);
      onClose();
    } catch (e) {
      setError(errorText(e));
      setBusy(false);
    }
  }

  return (
    <form onSubmit={submit} className="mt-2 space-y-4">
      <div className="space-y-2 text-sm leading-relaxed">{q.text}</div>
      {q.reason && (
        <Field label={t("reason")} hint={t("reasonHint")}>
          <Textarea value={reason} maxLength={300} onChange={(e) => setReason(e.target.value)} />
        </Field>
      )}
      {q.word && (
        <Field label={t("typeWord", { word: q.word })}>
          <Input value={word} autoComplete="off" onChange={(e) => setWord(e.target.value)} />
        </Field>
      )}
      {error && <ErrorNote>{error}</ErrorNote>}
      <div className="flex flex-wrap justify-end gap-2">
        <Button variant="outline" onClick={onClose} disabled={busy}>{t("cancel")}</Button>
        <Button type="submit" variant={q.danger ? "danger" : "primary"} disabled={!ready || busy}>{busy ? t("working") : q.confirm}</Button>
      </div>
    </form>
  );
}

/** Hộp thoại có ô nhập: khóa nút khi đang gửi, lỗi hiện ngay trong hộp, đang gửi thì không đóng được. */
export function FormDialog({ open, onClose, title, submit, disabled, run, done, refresh = [], wide, danger, children }: {
  open: boolean; onClose: () => void; title: React.ReactNode; submit: string; disabled?: boolean; run: () => Promise<unknown>;
  done?: string; refresh?: string[]; wide?: boolean; danger?: boolean; children: React.ReactNode;
}) {
  const t = useTranslations("common");
  const errorText = useErrorText();
  const client = useQueryClient();
  const [busy, setBusy] = React.useState(false);
  const [error, setError] = React.useState("");
  React.useEffect(() => { if (open) setError(""); }, [open]);

  async function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    e.stopPropagation();
    if (disabled || busy) return;
    setBusy(true);
    setError("");
    try {
      await run();
      await Promise.all(refresh.map((key) => client.invalidateQueries({ queryKey: [key] })));
      if (done) toast.success(done);
      onClose();
    } catch (e) {
      setError(errorText(e));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog open={open} onClose={onClose} title={title} busy={busy} wide={wide}>
      <form onSubmit={onSubmit} noValidate className="mt-3 space-y-4">
        {children}
        {error && <ErrorNote>{error}</ErrorNote>}
        <div className="flex flex-wrap justify-end gap-2">
          <Button variant="outline" onClick={onClose} disabled={busy}>{t("cancel")}</Button>
          <Button type="submit" variant={danger ? "danger" : "primary"} disabled={disabled || busy}>{busy ? t("working") : submit}</Button>
        </div>
      </form>
    </Dialog>
  );
}

/** Mã chống gửi trùng: giữ nguyên khi bấm lại sau lỗi mạng, đổi khi nội dung đổi. */
export function useOnceKey(...values: unknown[]) {
  const content = JSON.stringify(values);
  // eslint-disable-next-line react-hooks/exhaustive-deps
  return React.useMemo(() => (typeof window === "undefined" ? "" : crypto.randomUUID()), [content]);
}

/** Chạy một việc: khóa nút, báo xong hoặc báo lỗi, tải lại dữ liệu liên quan. Trả true khi thành công. */
export function useAct() {
  const errorText = useErrorText();
  const client = useQueryClient();
  const [busy, setBusy] = React.useState<string | null>(null);
  const act = React.useCallback(
    async (key: string, run: () => Promise<unknown>, done?: string, refresh: string[] = []) => {
      setBusy(key);
      try {
        await run();
        await Promise.all(refresh.map((k) => client.invalidateQueries({ queryKey: [k] })));
        if (done) toast.success(done);
        return true;
      } catch (e) {
        toast.error(errorText(e));
        return false;
      } finally {
        setBusy(null);
      }
    },
    [client, errorText]
  );
  return { act, busy };
}
