"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { Input } from "@/components/ui/primitives";
import { Link } from "@/i18n/navigation";
import { apiFetch } from "@/lib/api-client";
import { codeKey, plain } from "@/lib/text";
import type { AdminUserListItem, FeatureList, PagedResult } from "@/lib/types";
import { cn } from "@/lib/utils";
import { NAV } from "./nav";

interface Hit { id: string; href: string; name: string; kind: string }

/** Ô tìm nhanh: tới trang, tới công tắc tính năng, tìm người dùng. Gõ không dấu vẫn ra. */
export function QuickSearch({ onDone }: { onDone: () => void }) {
  const t = useTranslations("admin");
  const id = React.useId();
  const [text, setText] = React.useState("");
  const [asked, setAsked] = React.useState("");
  const [at, setAt] = React.useState(0);
  const list = React.useRef<HTMLUListElement>(null);
  React.useEffect(() => { const timer = setTimeout(() => setAsked(text.trim()), 300); return () => clearTimeout(timer); }, [text]);

  const features = useQuery({ queryKey: ["features"], queryFn: () => apiFetch<FeatureList>("api/admin/features"), retry: false });
  const users = useQuery({
    queryKey: ["users", "quick", asked], enabled: asked.length >= 2, retry: false,
    queryFn: () => apiFetch<PagedResult<AdminUserListItem>>(`api/admin/users?page=1&pageSize=6&search=${encodeURIComponent(asked)}`),
  });

  const words = plain(text).split(/\s+/).filter(Boolean);
  const match = (name: string) => words.every((w) => plain(name).includes(w));
  const pages: Hit[] = NAV.flatMap((g) => g.items.map((i) => ({ id: i.key, href: i.href, name: t(`nav.items.${i.key}`), kind: g.items.length > 1 ? t(`nav.groups.${g.key}`) : "" })));
  const switches: Hit[] = (features.data?.items ?? []).flatMap((f) => {
    const key = `labels.feature.${codeKey(f.code)}`;
    return t.has(key as never) ? [{ id: `f-${f.code}`, href: `/admin/features#${f.code}`, name: t(key as never), kind: t("nav.items.features") }] : [];
  });
  const hits: Hit[] = [
    ...pages.filter((h) => match(`${h.name} ${h.kind}`)),
    ...(words.length ? switches.filter((h) => match(h.name)) : []),
    ...(asked.length >= 2 ? (users.data?.items ?? []) : []).map((u) => ({ id: u.id, href: `/admin/users/${u.id}`, name: u.displayName, kind: u.email })),
  ].slice(0, 20);
  const active = Math.min(at, hits.length - 1);

  function onKeyDown(e: React.KeyboardEvent) {
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      const next = (active + (e.key === "ArrowDown" ? 1 : -1) + hits.length) % Math.max(1, hits.length);
      setAt(next);
      list.current?.children[next]?.scrollIntoView({ block: "nearest" });
    } else if (e.key === "Enter") {
      e.preventDefault();
      list.current?.children[active]?.querySelector("a")?.click();
    }
  }

  return (
    <div className="mt-3">
      <Input role="combobox" aria-expanded aria-controls={id} aria-activedescendant={hits[active] ? `${id}-${active}` : undefined} aria-label={t("shell.search")}
        placeholder={t("shell.searchHint")} value={text} onChange={(e) => { setText(e.target.value); setAt(0); }} onKeyDown={onKeyDown} />
      <ul ref={list} id={id} role="listbox" aria-label={t("shell.results")} className="mt-3 max-h-[50vh] overflow-y-auto overscroll-contain">
        {hits.map((h, i) => (
          <li key={h.id} id={`${id}-${i}`} role="option" aria-selected={i === active} onMouseMove={() => setAt(i)}>
            <Link href={h.href} tabIndex={-1} onClick={onDone} className={cn("flex items-center justify-between gap-4 rounded-xl px-3 py-2 text-sm font-bold", i === active && "bg-[var(--accent-soft)] text-[var(--accent-secondary-text)]")}>
              <span className="truncate">{h.name}</span>
              <span className="truncate text-[13px] font-normal text-[var(--web-soft)]">{h.kind}</span>
            </Link>
          </li>
        ))}
      </ul>
      <p role="status" className="text-sm text-[var(--web-soft)]">{hits.length === 0 && (users.isFetching ? t("shell.searching") : t("shell.noResults"))}</p>
    </div>
  );
}
