"use client";

import * as React from "react";
import { createPortal } from "react-dom";
import { useIsFetching, useIsMutating } from "@tanstack/react-query";
import { usePathname as usePath } from "next/navigation";
import { useTranslations } from "next-intl";
import { Dialog } from "@/components/ui/dialog";
import { Button } from "@/components/ui/primitives";

/** Tiêu đề trang. Nút chính nằm trên thanh cố định, luôn bấm được dù cuộn tới đâu. */
export function PageHead({ title, hint, action }: { title: string; hint?: React.ReactNode; action?: React.ReactNode }) {
  const [slot, setSlot] = React.useState<HTMLElement | null>(null);
  React.useEffect(() => setSlot(document.getElementById("page-action")), []);
  React.useEffect(() => { document.title = `${title} - VinaFlash`; }, [title]);
  return (
    <div>
      <h1 className="text-2xl font-extrabold">{title}</h1>
      {hint && <p className="mt-1 max-w-prose text-sm text-[var(--web-soft)]">{hint}</p>}
      {slot && action && createPortal(action, slot)}
    </div>
  );
}

/** Máy chủ miễn phí ngủ khi vắng. Chờ quá 4 giây thì nói rõ thay vì để trang đứng im. */
export function StartingNotice() {
  const t = useTranslations("common");
  const waiting = useIsFetching() + useIsMutating() > 0;
  const [slow, setSlow] = React.useState(false);
  React.useEffect(() => {
    if (!waiting) { setSlow(false); return; }
    const timer = setTimeout(() => setSlow(true), 4000);
    return () => clearTimeout(timer);
  }, [waiting]);
  return (
    <div role="status">
      {slow && <p className="border-b-2 border-[var(--border-subtle)] bg-[var(--semantic-warning-soft)] px-5 py-2 text-sm font-bold text-[var(--web-warning-text)]">{t("starting")}</p>}
    </div>
  );
}

const spots = new Map<string, number>();

/** Cửa sổ không cuộn nữa nên trình duyệt không tự nhớ chỗ: trang mới thì về đầu, bấm Quay lại thì về đúng chỗ cũ. */
export function useScrollMemory(ref: React.RefObject<HTMLElement | null>) {
  const path = usePath();
  const back = React.useRef(false);
  const current = React.useRef(path);

  React.useEffect(() => {
    const onPop = () => { back.current = window.location.pathname !== current.current; };
    const box = ref.current;
    const onScroll = () => { if (box) spots.set(current.current, box.scrollTop); };
    window.addEventListener("popstate", onPop);
    box?.addEventListener("scroll", onScroll, { passive: true });
    return () => { window.removeEventListener("popstate", onPop); box?.removeEventListener("scroll", onScroll); };
  }, [ref]);

  React.useLayoutEffect(() => {
    const box = ref.current;
    if (!box || current.current === path) return;
    const target = back.current ? (spots.get(path) ?? 0) : 0;
    current.current = path;
    back.current = false;
    box.scrollTop = target;
    if (!target) return;
    // Dữ liệu có thể về sau khi trang đã hiện: chờ nội dung đủ dài rồi mới tới đúng chỗ, người dùng tự cuộn thì thôi
    const inner = box.firstElementChild!;
    const grow = new ResizeObserver(() => { box.scrollTop = target; if (Math.abs(box.scrollTop - target) < 2) stop(); });
    const stop = () => { grow.disconnect(); clearTimeout(timer); for (const e of ["wheel", "touchstart", "keydown", "pointerdown"]) box.removeEventListener(e, stop); };
    const timer = setTimeout(stop, 4000);
    for (const e of ["wheel", "touchstart", "keydown", "pointerdown"]) box.addEventListener(e, stop, { passive: true });
    grow.observe(inner);
    return stop;
  }, [path, ref]);
}

const UnsavedContext = React.createContext<React.RefObject<Set<string>> | null>(null);

/** Đang sửa dở mà bấm sang trang khác, đóng tab hay tải lại thì hỏi trước. */
export function UnsavedProvider({ children }: { children: React.ReactNode }) {
  const dirty = React.useRef(new Set<string>());
  const t = useTranslations("common");
  const [link, setLink] = React.useState<HTMLAnchorElement | null>(null);

  React.useEffect(() => {
    const onUnload = (e: BeforeUnloadEvent) => { if (dirty.current.size) e.preventDefault(); };
    const onClick = (e: MouseEvent) => {
      const a = (e.target as HTMLElement).closest?.("a[href]") as HTMLAnchorElement | null;
      if (!a || !dirty.current.size || e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || a.target === "_blank") return;
      if (a.origin !== location.origin || a.pathname === location.pathname && a.hash) return;
      e.preventDefault();
      e.stopPropagation();
      setLink(a);
    };
    window.addEventListener("beforeunload", onUnload);
    document.addEventListener("click", onClick, true);
    return () => { window.removeEventListener("beforeunload", onUnload); document.removeEventListener("click", onClick, true); };
  }, []);

  return (
    <UnsavedContext.Provider value={dirty}>
      {children}
      <Dialog open={link !== null} onClose={() => setLink(null)} title={t("unsavedTitle")}>
        <p className="mt-2 text-sm">{t("unsavedText")}</p>
        <div className="mt-5 flex flex-wrap justify-end gap-2">
          <Button variant="outline" onClick={() => setLink(null)}>{t("stay")}</Button>
          <Button variant="danger" onClick={() => { const a = link; dirty.current.clear(); setLink(null); a?.click(); }}>{t("leave")}</Button>
        </div>
      </Dialog>
    </UnsavedContext.Provider>
  );
}

/** Báo cho khung biết phần này đang sửa dở. */
export function useUnsaved(isDirty: boolean) {
  const store = React.useContext(UnsavedContext);
  const id = React.useId();
  React.useEffect(() => {
    if (isDirty) store?.current.add(id);
    return () => { store?.current.delete(id); };
  }, [isDirty, id, store]);
}
