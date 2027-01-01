import {
  Activity, Award, Banknote, BatteryCharging, BookOpen, Bot, CalendarHeart, Coins, FileCheck2, FileClock, Headphones,
  Image as ImageIcon, LayoutDashboard, Library, ListChecks, type LucideIcon, Megaphone, Rocket, Settings, ShieldAlert, ToggleRight, Users,
} from "lucide-react";

export type NavKey = "overview" | "users" | "support" | "moderation" | "content" | "library" | "workflow" | "media" | "events" | "achievements" | "quests" | "campaigns"
  | "payments" | "plans" | "economy" | "releases" | "features" | "aiTutor" | "health" | "auditLogs" | "settings";
export type GroupKey = "overview" | "learners" | "content" | "activity" | "revenue" | "app" | "system";
/** Số việc đang chờ, máy chủ trả chung một lần cho cả menu. */
export type BadgeKey = "lessonsInReview" | "openReports" | "unmatchedPayments";

export interface NavItem { key: NavKey; href: string; icon: LucideIcon; badge?: BadgeKey }

export const NAV: { key: GroupKey; items: NavItem[] }[] = [
  { key: "overview", items: [{ key: "overview", href: "/admin", icon: LayoutDashboard }] },
  { key: "learners", items: [
    { key: "users", href: "/admin/users", icon: Users },
    { key: "support", href: "/admin/support", icon: Headphones },
    { key: "moderation", href: "/admin/moderation", icon: ShieldAlert, badge: "openReports" },
  ] },
  { key: "content", items: [
    { key: "content", href: "/admin/content", icon: BookOpen },
    { key: "library", href: "/admin/library", icon: Library },
    { key: "workflow", href: "/admin/workflow", icon: FileCheck2, badge: "lessonsInReview" },
    { key: "media", href: "/admin/media", icon: ImageIcon },
  ] },
  { key: "activity", items: [
    { key: "events", href: "/admin/events", icon: CalendarHeart },
    { key: "achievements", href: "/admin/achievements", icon: Award },
    { key: "quests", href: "/admin/quests", icon: ListChecks },
    { key: "campaigns", href: "/admin/campaigns", icon: Megaphone },
  ] },
  { key: "revenue", items: [
    { key: "payments", href: "/admin/payments", icon: Banknote, badge: "unmatchedPayments" },
    { key: "plans", href: "/admin/plans", icon: BatteryCharging },
    { key: "economy", href: "/admin/economy", icon: Coins },
  ] },
  { key: "app", items: [
    { key: "releases", href: "/admin/releases", icon: Rocket },
    { key: "features", href: "/admin/features", icon: ToggleRight },
    { key: "aiTutor", href: "/admin/ai-tutor", icon: Bot },
  ] },
  { key: "system", items: [
    { key: "health", href: "/admin/health", icon: Activity },
    { key: "auditLogs", href: "/admin/audit-logs", icon: FileClock },
    { key: "settings", href: "/admin/settings", icon: Settings },
  ] },
];

export const isActive = (href: string, path: string) => (href === "/admin" ? path === href : path === href || path.startsWith(`${href}/`));

export function findNav(path: string) {
  for (const group of NAV) for (const item of group.items) if (isActive(item.href, path)) return { group, item };
  return null;
}
