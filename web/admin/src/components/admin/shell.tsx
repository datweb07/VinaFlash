"use client";

import * as React from "react";
import { ChevronDown, ExternalLink, LogOut, Menu, PanelLeftClose, PanelLeftOpen, Search } from "lucide-react";
import { useQuery } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { LanguageSwitch } from "@/components/language-switch";
import { ThemeButton } from "@/components/theme-button";
import { AskProvider, Dialog } from "@/components/ui/dialog";
import { SplitPane } from "@/components/ui/split-pane";
import { Link, usePathname, useRouter } from "@/i18n/navigation";
import { apiFetch } from "@/lib/api-client";
import type { PaneState } from "@/lib/text";
import type { AdminTodo, UserProfile } from "@/lib/types";
import { cn } from "@/lib/utils";
import { findNav, type GroupKey, isActive, NAV } from "./nav";
import { QuickSearch } from "./quick-search";
import { StartingNotice, UnsavedProvider, useScrollMemory } from "./shell-parts";

const GROUPS_COOKIE = "vf_nav";

/** Số việc đang chờ: gọi một lần cho cả menu và trang Tổng quan. Máy chủ chưa có thì menu chỉ không hiện số. */
export const useTodo = () =>
  useQuery({ queryKey: ["todo"], queryFn: () => apiFetch<AdminTodo>("api/admin/todo"), staleTime: 60_000, refetchInterval: 5 * 60_000, retry: false });

export function AdminShell({ pane, closedGroups, children }: { pane: PaneState; closedGroups: string[]; children: React.ReactNode }) {
  const t = useTranslations("admin.shell");
  const path = usePathname();
  const [drawer, setDrawer] = React.useState(false);
  const [searching, setSearching] = React.useState(false);
  const [closed, setClosed] = React.useState(() => new Set(closedGroups));
  const main = React.useRef<HTMLElement>(null);
  useScrollMemory(main);
  React.useEffect(() => setDrawer(false), [path]);

  React.useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") { e.preventDefault(); setSearching(true); }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  function toggleGroup(key: GroupKey) {
    const next = new Set(closed);
    if (!next.delete(key)) next.add(key);
    setClosed(next);
    document.cookie = `${GROUPS_COOKIE}=${[...next].join(".")}; path=/; max-age=31536000; samesite=lax`;
  }

  const menu = (collapsed: boolean, toggle?: () => void) => (
    <Sidebar collapsed={collapsed} toggle={toggle} closed={closed} onGroup={toggleGroup} />
  );

  return (
    <AskProvider>
      <UnsavedProvider>
        <a href="#main" className="sr-only z-50 rounded-xl bg-[var(--web-primary)] px-4 py-2 font-bold text-white focus:not-sr-only focus:fixed focus:left-3 focus:top-3">{t("skip")}</a>
        <SplitPane cookie="vf_shell" initial={pane} label={t("resize")} hint={t("resizeHint")} shortcut left={menu} className="h-dvh overflow-hidden" leftClassName="h-full">
          <div className="flex min-w-0 flex-1 flex-col">
            <header className="flex h-14 shrink-0 items-center gap-2 border-b-2 border-[var(--border-subtle)] px-3 sm:gap-3 sm:px-5">
              <button type="button" aria-label={t("openMenu")} onClick={() => setDrawer(true)} className="grid h-10 w-10 shrink-0 place-items-center rounded-xl hover:bg-[var(--bg-surface-hover)] md:hidden">
                <Menu className="h-5 w-5" aria-hidden />
              </button>
              <Crumbs path={path} />
              <button type="button" onClick={() => setSearching(true)} aria-label={t("search")}
                className="ml-auto flex h-9 items-center gap-2 rounded-xl border-2 border-[var(--border-subtle)] px-2.5 text-sm text-[var(--web-soft)] hover:bg-[var(--bg-surface-hover)]">
                <Search className="h-4 w-4" aria-hidden />
                <span className="hidden lg:inline">{t("search")}</span>
                <kbd className="hidden rounded bg-[var(--bg-surface-hover)] px-1.5 text-xs lg:inline">Ctrl K</kbd>
              </button>
              <div id="page-action" className="flex shrink-0 items-center gap-2 empty:hidden" />
            </header>
            <StartingNotice />
            <main id="main" ref={main} tabIndex={-1} className="min-h-0 flex-1 overflow-y-auto overscroll-contain outline-none">
              <div className="mx-auto w-full max-w-[1400px] space-y-5 px-3 py-5 sm:px-5">{children}</div>
            </main>
          </div>
        </SplitPane>
        <Dialog side open={drawer} onClose={() => setDrawer(false)} title={t("menu")}>{menu(false)}</Dialog>
        <Dialog open={searching} onClose={() => setSearching(false)} title={t("search")}><QuickSearch onDone={() => setSearching(false)} /></Dialog>
      </UnsavedProvider>
    </AskProvider>
  );
}

function Crumbs({ path }: { path: string }) {
  const t = useTranslations("admin.nav");
  const at = findNav(path);
  if (!at) return <span className="min-w-0 flex-1" />;
  const deeper = path !== at.item.href;
  const group = at.group.items.length > 1;
  return (
    <nav aria-label={t("crumbs")} className={cn("min-w-0 truncate text-sm font-bold", !deeper && "invisible sm:visible")}>
      {group && <span className="hidden text-[var(--web-soft)] sm:inline">{t(`groups.${at.group.key}`)} <span aria-hidden>/</span> </span>}
      {deeper ? <Link href={at.item.href} className="hover:underline">{t(`items.${at.item.key}`)}</Link> : <span aria-current="page">{t(`items.${at.item.key}`)}</span>}
    </nav>
  );
}

function Sidebar({ collapsed, toggle, closed, onGroup }: {
  collapsed: boolean; toggle?: () => void; closed: Set<string>; onGroup: (key: GroupKey) => void;
}) {
  const t = useTranslations("admin");
  const path = usePathname();
  const router = useRouter();
  const todo = useTodo().data;
  const email = useQuery({ queryKey: ["me"], queryFn: () => apiFetch<UserProfile>("api/auth/me"), staleTime: Infinity }).data?.email;

  async function signOut() {
    await fetch("/api/auth/logout", { method: "POST" }).catch(() => undefined);
    router.push("/login");
    router.refresh();
  }

  // Mở thẳng một trang ở cuối menu trên màn hình thấp thì mục đó vẫn nằm trong tầm nhìn
  const menu = React.useRef<HTMLElement>(null);
  // Chạy lại khi có email vì dòng đó làm phần menu ngắn đi. Phải có ngoặc nhọn: trình duyệt mới trả về Promise từ scrollIntoView, React sẽ tưởng đó là hàm dọn
  React.useEffect(() => { menu.current?.querySelector("[aria-current=page]")?.scrollIntoView({ block: "nearest" }); }, [path, email]);

  const FoldIcon = collapsed ? PanelLeftOpen : PanelLeftClose;
  const fold = toggle && (
    <button type="button" onClick={toggle} aria-expanded={!collapsed} aria-label={t(collapsed ? "shell.expand" : "shell.collapse")} title={`${t(collapsed ? "shell.expand" : "shell.collapse")} (Ctrl+B)`}
      className="grid h-9 w-9 shrink-0 place-items-center rounded-xl text-[var(--web-soft)] hover:bg-[var(--bg-surface-hover)] hover:text-[var(--text-primary)]">
      <FoldIcon className="h-5 w-5" aria-hidden />
    </button>
  );
  const small = "flex h-9 items-center gap-2.5 rounded-xl px-2.5 text-sm font-semibold text-[var(--web-soft)] hover:bg-[var(--bg-surface-hover)] hover:text-[var(--text-primary)]";

  return (
    <div className="flex h-full w-full min-w-0 flex-col bg-[var(--bg-surface)]">
      <div className={cn("flex h-14 shrink-0 items-center gap-2 border-b-2 border-[var(--border-subtle)] px-3", collapsed && "justify-center")}>
        {!collapsed && (
          <Link href="/admin" className="flex min-w-0 flex-1 items-center gap-2.5 rounded-lg font-black">
            <img src="/logo.png" alt="" width={32} height={32} className="h-8 w-8 shrink-0 object-contain" />
            <span className="truncate">VinaFlash</span>
          </Link>
        )}
        {fold}
      </div>

      <nav ref={menu} aria-label={t("shell.menu")} className={cn("min-h-0 flex-1 overflow-y-auto overscroll-contain py-3", collapsed ? "px-2" : "px-3")}>
        {NAV.map((group) => {
          const single = group.items.length === 1;
          const holdsPage = group.items.some((i) => isActive(i.href, path));
          const hidden = !collapsed && !single && closed.has(group.key);
          const waiting = group.items.reduce((sum, i) => sum + (i.badge ? (todo?.[i.badge] ?? 0) : 0), 0);
          return (
            <div key={group.key} className={cn("mb-2", collapsed && "border-b-2 border-[var(--border-subtle)] pb-2 last:border-0")}>
              {!single && !collapsed && (
                <button type="button" aria-expanded={!hidden} onClick={() => onGroup(group.key)}
                  className="flex h-8 w-full items-center gap-2 rounded-lg px-2.5 text-[13px] font-bold text-[var(--web-soft)] hover:text-[var(--text-primary)]">
                  <span className="truncate">{t(`nav.groups.${group.key}`)}</span>
                  {hidden && (waiting > 0 ? <Count n={waiting} label={t("shell.waiting", { count: waiting })} /> : holdsPage && <span aria-hidden className="h-2 w-2 rounded-full bg-[var(--web-focus)]" />)}
                  <ChevronDown aria-hidden className={cn("ml-auto h-4 w-4 shrink-0 transition-transform", hidden && "-rotate-90")} />
                </button>
              )}
              {!hidden && (
                <ul className="space-y-0.5">
                  {group.items.map(({ key, href, icon: Icon, badge }) => {
                    const active = isActive(href, path);
                    const count = badge ? (todo?.[badge] ?? 0) : 0;
                    const name = t(`nav.items.${key}`);
                    return (
                      <li key={key}>
                        <Link href={href} aria-current={active ? "page" : undefined} title={collapsed ? name : undefined}
                          className={cn("relative flex h-10 scroll-my-3 items-center gap-3 rounded-xl text-sm font-bold", collapsed ? "justify-center" : "px-2.5",
                            active ? "bg-[var(--accent-soft)] text-[var(--accent-secondary-text)]" : "text-[var(--text-primary)] hover:bg-[var(--bg-surface-hover)]")}>
                          <Icon className="h-[18px] w-[18px] shrink-0" aria-hidden />
                          <span className={collapsed ? "sr-only" : "min-w-0 flex-1 truncate"}>{name}</span>
                          {count > 0 && <Count n={count} label={t("shell.waiting", { count })} small={collapsed} />}
                        </Link>
                      </li>
                    );
                  })}
                </ul>
              )}
            </div>
          );
        })}
      </nav>

      <div className={cn("shrink-0 space-y-1 border-t-2 border-[var(--border-subtle)] p-3", collapsed && "flex flex-col items-center px-2")}>
        {!collapsed && (
          <>
            {email && <p className="truncate px-2.5 text-[13px] text-[var(--web-soft)]" title={email}>{email}</p>}
            <div className="flex flex-wrap items-center justify-between gap-1"><LanguageSwitch /><ThemeButton /></div>
          </>
        )}
        {collapsed && <ThemeButton />}
        <Link href="/" className={small} title={t("shell.website")}><ExternalLink className="h-[18px] w-[18px] shrink-0" aria-hidden /><span className={collapsed ? "sr-only" : "truncate"}>{t("shell.website")}</span></Link>
        <button type="button" onClick={signOut} className={cn(small, !collapsed && "w-full")} title={t("shell.signOut")}><LogOut className="h-[18px] w-[18px] shrink-0" aria-hidden /><span className={collapsed ? "sr-only" : "truncate"}>{t("shell.signOut")}</span></button>
      </div>
    </div>
  );
}

function Count({ n, label, small }: { n: number; label: string; small?: boolean }) {
  return (
    <span className={cn("shrink-0 rounded-full bg-[var(--web-primary)] text-center font-bold text-white", small ? "absolute right-1 top-0.5 min-w-4 px-1 text-[10px] leading-4" : "min-w-5 px-1.5 text-xs leading-5")}>
      <span aria-hidden>{n > 99 ? "99+" : n}</span>
      <span className="sr-only">{label}</span>
    </span>
  );
}
