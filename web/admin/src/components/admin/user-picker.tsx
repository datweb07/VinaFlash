"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { Button, Field, Input } from "@/components/ui/primitives";
import { apiFetch } from "@/lib/api-client";
import type { AdminUserListItem, PagedResult } from "@/lib/types";
import { cn } from "@/lib/utils";

export type PickedUser = Pick<AdminUserListItem, "id" | "displayName" | "email">;

/** Tìm và chọn một người dùng theo email hoặc tên, thay cho ô bắt dán mã. */
export function UserPicker({ value, onChange, label }: { value: PickedUser | null; onChange: (user: PickedUser | null) => void; label?: string }) {
  const t = useTranslations("admin.picker");
  const id = React.useId();
  const [text, setText] = React.useState("");
  const [asked, setAsked] = React.useState("");
  const [at, setAt] = React.useState(0);
  const [open, setOpen] = React.useState(false);
  React.useEffect(() => { const timer = setTimeout(() => setAsked(text.trim()), 300); return () => clearTimeout(timer); }, [text]);
  const query = useQuery({
    queryKey: ["users", "pick", asked], enabled: asked.length >= 2,
    queryFn: () => apiFetch<PagedResult<AdminUserListItem>>(`api/admin/users?page=1&pageSize=8&search=${encodeURIComponent(asked)}`),
  });
  const items = asked.length >= 2 ? (query.data?.items ?? []) : [];
  const active = Math.min(at, items.length - 1);
  const choose = (u: PickedUser) => { onChange(u); setText(""); setOpen(false); };

  if (value) {
    return (
      <div className="space-y-1">
        <p className="text-sm font-bold">{label ?? t("label")}</p>
        <div className="flex items-center gap-3 rounded-xl border-2 border-[var(--border-subtle)] px-3 py-2">
          <p className="min-w-0 flex-1 text-sm"><span className="block truncate font-bold">{value.displayName}</span><span className="block truncate text-[13px] text-[var(--web-soft)]">{value.email}</span></p>
          <Button variant="ghost" size="sm" onClick={() => onChange(null)}>{t("change")}</Button>
        </div>
      </div>
    );
  }

  return (
    <div className="relative">
      <Field label={label ?? t("label")}>
        <Input role="combobox" autoComplete="off" aria-expanded={open && items.length > 0} aria-controls={`${id}-list`} aria-activedescendant={open && items[active] ? `${id}-${active}` : undefined}
          placeholder={t("hint")} value={text}
          onChange={(e) => { setText(e.target.value); setAt(0); setOpen(true); }}
          onFocus={() => setOpen(true)} onBlur={() => setOpen(false)}
          onKeyDown={(e) => {
            if (!open || items.length === 0) return;
            if (e.key === "ArrowDown" || e.key === "ArrowUp") { e.preventDefault(); setAt((active + (e.key === "ArrowDown" ? 1 : -1) + items.length) % items.length); }
            else if (e.key === "Enter") { e.preventDefault(); choose(items[active]!); }
            else if (e.key === "Escape") { e.preventDefault(); e.stopPropagation(); setOpen(false); }
          }} />
      </Field>
      {open && asked.length >= 2 && (
        <div className="absolute inset-x-0 top-full z-20 mt-1 max-h-72 overflow-y-auto rounded-xl border-2 border-[var(--dialog-border)] bg-[var(--dialog-surface)] p-1 shadow-lg">
          <ul id={`${id}-list`} role="listbox" aria-label={label ?? t("label")}>
            {items.map((u, i) => (
              <li key={u.id} id={`${id}-${i}`} role="option" aria-selected={i === active} onMouseMove={() => setAt(i)} onMouseDown={(e) => { e.preventDefault(); choose(u); }}
                className={cn("cursor-pointer rounded-lg px-3 py-1.5 text-sm", i === active && "bg-[var(--accent-soft)]")}>
                <span className="block truncate font-bold">{u.displayName}</span>
                <span className="block truncate text-[13px] text-[var(--web-soft)]">{u.email}</span>
              </li>
            ))}
          </ul>
          {items.length === 0 && <p role="status" className="px-3 py-2 text-sm text-[var(--web-soft)]">{query.isFetching ? t("searching") : query.isError ? t("failed") : t("none")}</p>}
        </div>
      )}
    </div>
  );
}
