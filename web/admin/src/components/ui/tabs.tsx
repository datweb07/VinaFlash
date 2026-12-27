"use client";

import * as React from "react";
import { cn } from "@/lib/utils";

/** Thanh tab: mũi tên trái phải để đổi. Nội dung đặt trong `TabPanel` cùng `id`. */
export function Tabs<T extends string>({ id, label, items, value, onChange, className }: {
  id: string; label: string; items: { key: T; label: React.ReactNode }[]; value: T; onChange: (key: T) => void; className?: string;
}) {
  const list = React.useRef<HTMLDivElement>(null);
  function onKeyDown(e: React.KeyboardEvent) {
    const i = items.findIndex((x) => x.key === value);
    const to = { ArrowRight: (i + 1) % items.length, ArrowLeft: (i - 1 + items.length) % items.length, Home: 0, End: items.length - 1 }[e.key];
    if (to === undefined) return;
    e.preventDefault();
    onChange(items[to]!.key);
    (list.current?.children[to] as HTMLElement | undefined)?.focus();
  }
  return (
    <div ref={list} role="tablist" aria-label={label} onKeyDown={onKeyDown} className={cn("flex gap-1 overflow-x-auto border-b-2 border-[var(--border-subtle)]", className)}>
      {items.map((x) => {
        const on = x.key === value;
        return (
          <button key={x.key} type="button" role="tab" id={`${id}-${x.key}`} aria-selected={on} aria-controls={`${id}-panel`} tabIndex={on ? 0 : -1} onClick={() => onChange(x.key)}
            className={cn("-mb-0.5 h-11 shrink-0 whitespace-nowrap border-b-[3px] px-3 text-sm font-bold focus-visible:-outline-offset-2", on ? "border-[var(--web-primary)] text-[var(--text-primary)]" : "border-transparent text-[var(--web-soft)] hover:text-[var(--text-primary)]")}>
            {x.label}
          </button>
        );
      })}
    </div>
  );
}

export const TabPanel = ({ id, value, className, children }: { id: string; value: string; className?: string; children: React.ReactNode }) => (
  <div role="tabpanel" id={`${id}-panel`} aria-labelledby={`${id}-${value}`} className={className}>{children}</div>
);
