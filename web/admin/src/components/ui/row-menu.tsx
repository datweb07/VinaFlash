"use client";

import * as React from "react";
import { MoreHorizontal } from "lucide-react";
import { useTranslations } from "next-intl";
import { cn } from "@/lib/utils";

export interface MenuItem { label: string; onSelect: () => void; danger?: boolean; disabled?: boolean }

/** Menu ba chấm trên từng dòng. Dùng popover của trình duyệt nên không bị bảng cắt mất. */
export function RowMenu({ items, name }: { items: (MenuItem | false | null | undefined)[]; name: string }) {
  const t = useTranslations("common");
  const id = React.useId();
  const button = React.useRef<HTMLButtonElement>(null);
  const menu = React.useRef<HTMLDivElement>(null);
  const [open, setOpen] = React.useState(false);
  const list = items.filter((i): i is MenuItem => Boolean(i));
  if (list.length === 0) return null;

  function show() {
    const box = menu.current!, at = button.current!.getBoundingClientRect();
    box.showPopover();
    const { offsetWidth: w, offsetHeight: h } = box;
    box.style.left = `${Math.max(8, Math.min(at.right - w, window.innerWidth - w - 8))}px`;
    box.style.top = `${at.bottom + h + 8 > window.innerHeight ? Math.max(8, at.top - h - 4) : at.bottom + 4}px`;
    box.querySelector<HTMLElement>("[role=menuitem]:not(:disabled)")?.focus();
  }

  function onKeyDown(e: React.KeyboardEvent) {
    const all = [...menu.current!.querySelectorAll<HTMLElement>("[role=menuitem]:not(:disabled)")];
    const i = all.indexOf(document.activeElement as HTMLElement);
    const to = { ArrowDown: (i + 1) % all.length, ArrowUp: (i - 1 + all.length) % all.length, Home: 0, End: all.length - 1 }[e.key];
    if (to !== undefined) { e.preventDefault(); all[to]?.focus(); }
    if (e.key === "Tab") menu.current!.hidePopover();
  }

  return (
    <>
      <button ref={button} type="button" aria-haspopup="menu" aria-expanded={open} aria-controls={id} aria-label={t("moreFor", { name })}
        onClick={() => (open ? menu.current!.hidePopover() : show())}
        className="grid h-9 w-9 shrink-0 place-items-center rounded-xl text-[var(--web-soft)] hover:bg-[var(--bg-surface-hover)] hover:text-[var(--text-primary)]">
        <MoreHorizontal className="h-5 w-5" aria-hidden />
      </button>
      <div ref={menu} id={id} popover="auto" role="menu" aria-label={t("moreFor", { name })} onKeyDown={onKeyDown}
        onToggle={(e) => { const now = (e.nativeEvent as unknown as { newState: string }).newState === "open"; setOpen(now); if (!now) button.current?.focus({ preventScroll: true }); }}
        className="fixed min-w-48 rounded-xl border-2 border-[var(--dialog-border)] bg-[var(--dialog-surface)] p-1 text-[var(--text-primary)] shadow-lg">
        {list.map((item) => (
          <button key={item.label} type="button" role="menuitem" disabled={item.disabled}
            onClick={() => { menu.current!.hidePopover(); item.onSelect(); }}
            className={cn("block w-full rounded-lg px-3 py-2 text-left text-sm font-semibold hover:bg-[var(--bg-surface-hover)] disabled:text-[var(--web-soft)]",
              item.danger && "text-[var(--web-danger-text)]")}>
            {item.label}
          </button>
        ))}
      </div>
    </>
  );
}
