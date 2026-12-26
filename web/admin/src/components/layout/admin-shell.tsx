"use client";

import * as React from "react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useTheme } from "next-themes";
import {
  Activity,
  Award,
  Banknote,
  BatteryCharging,
  BookOpen,
  CalendarHeart,
  Coins,
  FileCheck2,
  FileClock,
  Headphones,
  Image as ImageIcon,
  LayoutDashboard,
  LogOut,
  Megaphone,
  Menu,
  Moon,
  ShieldAlert,
  Sun,
  Users,
  X,
} from "lucide-react";
import { toast } from "sonner";
import { cn } from "@/lib/utils";
import { Button } from "@/components/ui/primitives";

const NAV_ITEMS = [
  { href: "/", label: "Tổng quan", icon: LayoutDashboard },
  { href: "/users", label: "Người dùng", icon: Users },
  { href: "/content", label: "Nội dung học", icon: BookOpen },
  { href: "/workflow", label: "Duyệt nội dung", icon: FileCheck2 },
  { href: "/events", label: "Sự kiện theo mùa", icon: CalendarHeart },
  { href: "/economy", label: "Xu và cửa hàng", icon: Coins },
  { href: "/payments", label: "Nạp tiền", icon: Banknote },
  { href: "/plans", label: "Gói và năng lượng", icon: BatteryCharging },
  { href: "/moderation", label: "Kiểm duyệt & Gian lận", icon: ShieldAlert },
  { href: "/campaigns", label: "Chiến dịch & AI", icon: Megaphone },
  { href: "/support", label: "Hỗ trợ người dùng", icon: Headphones },
  { href: "/media", label: "Thư viện Media", icon: ImageIcon },
  { href: "/achievements", label: "Thành tích & Cấu hình", icon: Award },
  { href: "/audit-logs", label: "Nhật ký thao tác", icon: FileClock },
  { href: "/health", label: "Tình trạng hoạt động", icon: Activity },
];

export function AdminShell({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const { resolvedTheme, setTheme } = useTheme();
  const [mobileOpen, setMobileOpen] = React.useState(false);

  async function handleLogout() {
    await fetch("/api/auth/logout", { method: "POST" });
    toast.success("Đã đăng xuất an toàn.");
    router.push("/login");
    router.refresh();
  }

  return (
    <div className="flex min-h-screen bg-[var(--bg-canvas)] text-[var(--text-primary)]">
      {/* Sidebar Desktop */}
      <aside className="hidden w-64 shrink-0 border-r-2 border-[var(--border-subtle)] bg-[var(--bg-surface)] md:flex md:flex-col">
        <div className="flex h-16 items-center gap-3 border-b-2 border-[var(--border-subtle)] px-5">
          <img
            src="/logo.png"
            alt="VinaFlash"
            className="h-9 w-9 shrink-0 object-contain"
          />
          <div>
            <p className="text-base font-black leading-tight text-[var(--text-primary)]">VinaFlash</p>
            <p className="text-xs font-bold text-[var(--text-secondary)]">Admin Console</p>
          </div>
        </div>

        <nav className="flex-1 space-y-1.5 p-3">
          {NAV_ITEMS.map((item) => {
            const Icon = item.icon;
            const active =
              item.href === "/" ? pathname === "/" : pathname.startsWith(item.href);
            return (
              <Link
                key={item.href}
                href={item.href}
                className={cn(
                  "flex items-center gap-3 rounded-2xl border-2 px-3.5 py-2.5 text-sm font-extrabold transition-colors",
                  active
                    ? "border-[var(--accent-secondary)] bg-[var(--accent-soft)] text-[var(--accent-secondary-text)]"
                    : "border-transparent text-[var(--text-secondary)] hover:bg-[var(--bg-surface-hover)] hover:text-[var(--text-primary)]"
                )}
              >
                <Icon className="h-4 w-4 shrink-0" />
                <span>{item.label}</span>
              </Link>
            );
          })}
        </nav>

        <div className="border-t-2 border-[var(--border-subtle)] p-3 space-y-2">
          <Button
            variant="ghost"
            size="sm"
            className="w-full justify-start"
            onClick={() => setTheme(resolvedTheme === "dark" ? "light" : "dark")}
          >
            {resolvedTheme === "dark" ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
            <span>{resolvedTheme === "dark" ? "Giao diện Sáng" : "Giao diện Tối"}</span>
          </Button>
          <Button
            variant="ghost"
            size="sm"
            className="w-full justify-start text-[var(--semantic-error)]"
            onClick={handleLogout}
          >
            <LogOut className="h-4 w-4" />
            <span>Đăng xuất</span>
          </Button>
        </div>
      </aside>

      {/* Main Content */}
      <div className="flex min-w-0 flex-1 flex-col">
        {/* Top bar (Mobile menu trigger) */}
        <header className="flex h-14 items-center justify-between border-b border-[var(--border-subtle)] bg-[var(--bg-canvas)] px-4 md:hidden">
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => setMobileOpen(!mobileOpen)}
              className="rounded-lg p-2 hover:bg-[var(--bg-surface-hover)]"
              aria-label="Mở menu"
            >
              {mobileOpen ? <X className="h-5 w-5" /> : <Menu className="h-5 w-5" />}
            </button>
            <img src="/logo.png" alt="VinaFlash" className="h-7 w-7 object-contain" />
            <span className="text-sm font-extrabold">VinaFlash Admin</span>
          </div>
          <Button
            variant="ghost"
            size="sm"
            onClick={() => setTheme(resolvedTheme === "dark" ? "light" : "dark")}
          >
            {resolvedTheme === "dark" ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
          </Button>
        </header>

        {mobileOpen && (
          <nav className="border-b-2 border-[var(--border-subtle)] bg-[var(--bg-surface)] p-3 md:hidden">
            <div className="space-y-1.5">
              {NAV_ITEMS.map((item) => {
                const Icon = item.icon;
                const active =
                  item.href === "/" ? pathname === "/" : pathname.startsWith(item.href);
                return (
                  <Link
                    key={item.href}
                    href={item.href}
                    onClick={() => setMobileOpen(false)}
                    className={cn(
                      "flex items-center gap-3 rounded-2xl border-2 px-3.5 py-2.5 text-sm font-extrabold",
                      active
                        ? "border-[var(--accent-secondary)] bg-[var(--accent-soft)] text-[var(--accent-secondary-text)]"
                        : "border-transparent text-[var(--text-secondary)]"
                    )}
                  >
                    <Icon className="h-4 w-4" />
                    <span>{item.label}</span>
                  </Link>
                );
              })}
              <Button
                variant="ghost"
                size="sm"
                className="w-full justify-start text-[var(--semantic-error)]"
                onClick={handleLogout}
              >
                <LogOut className="h-4 w-4" />
                <span>Đăng xuất</span>
              </Button>
            </div>
          </nav>
        )}

        <main className="mx-auto w-full max-w-7xl flex-1 p-6">{children}</main>
      </div>
    </div>
  );
}
