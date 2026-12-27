"use client";

import * as React from "react";
import { cn } from "@/lib/utils";
import { dragPane, PANE, type PaneState, writePane } from "@/lib/text";

interface Props {
  /** Tên cookie nhớ độ rộng. */
  cookie: string;
  initial: PaneState;
  label: string;
  /** Lời gợi ý khi rê chuột vào thanh kéo. */
  hint: string;
  left: React.ReactNode | ((collapsed: boolean, toggle: () => void) => React.ReactNode);
  children: React.ReactNode;
  limits?: typeof PANE;
  /** Bấm Ctrl+B ở bất cứ đâu để thu hoặc mở. */
  shortcut?: boolean;
  /** Từ độ rộng màn hình nào thì chia hai phần. Khung nằm trong khung khác cần nhiều chỗ hơn nên dùng lg. */
  from?: "md" | "lg";
  className?: string;
  leftClassName?: string;
}

/**
 * Hai phần trái và phải, kéo thanh ở giữa để đổi độ rộng. Lúc kéo chỉ đổi biến CSS, không vẽ lại nội dung.
 * Màn hình hẹp chỉ còn phần phải, phần trái do nơi dùng tự lo.
 */
export function SplitPane({ cookie, initial, label, hint, left, children, limits = PANE, shortcut = false, from = "md", className, leftClassName }: Props) {
  const root = React.useRef<HTMLDivElement>(null);
  const bar = React.useRef<HTMLDivElement>(null);
  const [pane, setPane] = React.useState(initial);
  const live = React.useRef(initial);
  const [dragging, setDragging] = React.useState(false);

  const paint = React.useCallback((next: PaneState) => {
    live.current = next;
    root.current?.style.setProperty("--pane", `${next.collapsed ? limits.rail : next.width}px`);
    bar.current?.setAttribute("aria-valuenow", String(next.collapsed ? limits.rail : next.width));
  }, [limits]);

  const commit = React.useCallback((next: PaneState) => {
    paint(next);
    setPane(next);
    document.cookie = `${cookie}=${writePane(next)}; path=/; max-age=31536000; samesite=lax`;
  }, [cookie, paint]);

  const toggle = React.useCallback(() => commit({ ...live.current, collapsed: !live.current.collapsed }), [commit]);

  React.useEffect(() => {
    if (!shortcut) return;
    const onKey = (e: KeyboardEvent) => {
      if (!(e.ctrlKey || e.metaKey) || e.altKey || e.shiftKey || e.key.toLowerCase() !== "b") return;
      if ((e.target as HTMLElement).closest?.("input, textarea, select, [contenteditable=true]")) return;
      e.preventDefault();
      toggle();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [shortcut, toggle]);

  function at(clientX: number): PaneState {
    const box = root.current!.getBoundingClientRect();
    const next = dragPane(clientX - box.left, box.width, limits);
    return next.collapsed ? { width: live.current.width, collapsed: true } : next;
  }

  function onKeyDown(e: React.KeyboardEvent) {
    const width = root.current!.getBoundingClientRect().width;
    const now = live.current;
    const move = (to: number) => commit({ width: dragPane(Math.max(limits.min, to), width, limits).width, collapsed: false });
    if (e.key === "ArrowLeft") now.collapsed || now.width - 16 < limits.min ? commit({ ...now, collapsed: true }) : move(now.width - 16);
    else if (e.key === "ArrowRight") move(now.collapsed ? limits.min : now.width + 16);
    else if (e.key === "Home") move(limits.min);
    else if (e.key === "End") move(limits.max);
    else if (e.key === "Enter") toggle();
    else return;
    e.preventDefault();
  }

  return (
    <div ref={root} className={cn("flex min-h-0 min-w-0", dragging && "select-none", className)}
      style={{ "--pane": `${initial.collapsed ? limits.rail : initial.width}px`, "--rest": `${limits.rest}px` } as React.CSSProperties}>
      <div className={cn("hidden w-[var(--pane)] max-w-[calc(100%-var(--rest))] shrink-0", from === "md" ? "md:flex" : "lg:flex", leftClassName)}>
        {typeof left === "function" ? left(pane.collapsed, toggle) : left}
      </div>
      <div
        ref={bar} role="separator" tabIndex={0} aria-label={label} title={hint} aria-orientation="vertical"
        aria-valuemin={limits.rail} aria-valuemax={limits.max} aria-valuenow={initial.collapsed ? limits.rail : initial.width}
        onKeyDown={onKeyDown}
        onDoubleClick={() => commit({ width: limits.fallback, collapsed: false })}
        onPointerDown={(e) => { if (e.button !== 0) return; e.preventDefault(); e.currentTarget.focus(); e.currentTarget.setPointerCapture(e.pointerId); setDragging(true); }}
        onPointerMove={(e) => { if (dragging) paint(at(e.clientX)); }}
        onLostPointerCapture={() => { if (dragging) { setDragging(false); commit(live.current); } }}
        onPointerUp={(e) => e.currentTarget.releasePointerCapture(e.pointerId)}
        className={cn("group relative z-20 -mx-[5px] hidden w-2.5 shrink-0 cursor-col-resize touch-none", from === "md" ? "md:block" : "lg:block", dragging && "bg-transparent")}
      >
        <span aria-hidden className={cn("absolute inset-y-0 left-1 w-0.5 bg-[var(--border-subtle)] transition-colors group-hover:bg-[var(--web-focus)] group-focus-visible:bg-[var(--web-focus)]", dragging && "bg-[var(--web-focus)]")} />
      </div>
      {children}
    </div>
  );
}
