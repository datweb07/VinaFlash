import { AdminShell } from "@/components/layout/admin-shell";

export default function DashboardGroupLayout({ children }: { children: React.ReactNode }) {
  return <AdminShell>{children}</AdminShell>;
}
