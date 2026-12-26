"use client";

import * as React from "react";
import Link from "next/link";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import { formatDateTime } from "@/lib/utils";
import { Badge, Button, EmptyState, ErrorBanner, Input, Select, Skeleton, SurfaceCard } from "@/components/ui/primitives";

type Rules = Record<string, number | boolean>;
interface Settings { energy: Rules; plans: Rules; proOnSale: boolean; maxOnSale: boolean; maxBlockedReason?: string | null }
interface Holder { userId: string; email?: string | null; displayName?: string | null; tier: number; source: number; startsAtUtc: string; endsAtUtc: string; note?: string | null }
interface HolderPage { items: Holder[]; total: number; page: number; pageSize: number; pro: number; max: number; trial: number; expiringIn7Days: number }
interface EnergyDay { day: string; charged: number; practice: number; combo: number; bought: number; refunded: number; ranOut: number }
interface Insight { learners7Days: number; ranOut7Days: number; leftAfterRunningOut: number; leftShare: number; advice: string; days: EnergyDay[] }
interface Report {
  revenueThisMonth: { name: string; amountVnd: number; orders: number }[];
  aiDays: { day: string; turns: number; users: number; costUsd: number }[];
  aiUsers30Days: number;
  aiCost30DaysUsd: number;
  costPerUserUsd: number;
  sharedExplanations: number;
  reusedExplanations: number;
  aiFailing: boolean;
}
interface Product { id?: string; code: string; name: string; priceVnd: number; gems: number; sortOrder: number; isActive: boolean; adminOnly: boolean; kind: number; tier: number; durationDays: number }

const BASE = "/api/admin/plans";
const PACKAGES = "/api/admin/payments/packages";
const TIER = ["Miễn phí", "Pro", "Max"];
const SOURCE = ["Mua", "Dùng thử", "Được tặng", "Đổi từ Pro"];
const money = (vnd: number) => `${vnd.toLocaleString("vi-VN")} đ`;
const usd = (value: number) => `${value.toLocaleString("vi-VN", { maximumFractionDigits: 3 })} USD`;

const PLAN_FIELDS: Record<string, string> = {
  sellPro: "Bán gói Pro",
  sellMax: "Bán gói Max",
  trialDays: "Số ngày dùng thử Pro",
  proRepairsPerMonth: "Pro: lượt nối chuỗi mỗi tháng",
  maxRepairsPerMonth: "Max: lượt nối chuỗi mỗi tháng",
  maxAiTurnsPerDay: "Max: lượt AI mỗi ngày",
  freeAiSessionsPerWeek: "Miễn phí: cuộc trò chuyện AI mỗi tuần (khi đã bán Max)",
  offlineDays: "Giữ quyền khi mất mạng (ngày)",
};
const ENERGY_FIELDS: Record<string, string> = {
  enabled: "Bật năng lượng",
  max: "Bình đầy",
  lessonCost: "Mỗi bài học tốn",
  practiceReward: "Ôn tập được cộng",
  practiceRewardsPerDay: "Số lần cộng từ ôn tập mỗi ngày",
  comboChancePercent: "Cơ hội rơi năng lượng khi đúng liên tiếp (%)",
  comboMaxPerLesson: "Rơi tối đa mỗi bài",
  comboMaxPerDay: "Rơi tối đa mỗi ngày",
  refillCoins: "Làm đầy bằng xu",
  refillGems: "Làm đầy bằng kim cương",
  refillsPerDay: "Số lần làm đầy mỗi ngày",
  newcomerDays: "Người mới học không giới hạn (ngày)",
  veteranDays: "Người cũ làm quen không giới hạn (ngày)",
};

function askReason(question: string): string | null {
  const reason = window.prompt(`${question}\n\nLý do (tối thiểu 5 ký tự, sẽ được ghi vào nhật ký):`)?.trim();
  if (reason === undefined) return null;
  if (reason.length < 5) {
    toast.error("Lý do cần ít nhất 5 ký tự.");
    return null;
  }
  return reason;
}

interface SectionProps { busy: boolean; run: (work: () => Promise<unknown>) => void }

export default function PlansPage() {
  const qc = useQueryClient();
  const action = useMutation({
    mutationFn: (work: () => Promise<unknown>) => work(),
    onSuccess: () => {
      toast.success("Đã xong.");
      qc.invalidateQueries({ queryKey: ["plans"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });
  const props = { busy: action.isPending, run: (work: () => Promise<unknown>) => action.mutate(work) };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Gói và năng lượng</h1>
        <p className="text-sm text-[var(--text-secondary)]">Bán gì, giá bao nhiêu, ai đang dùng, AI tốn bao nhiêu và luật năng lượng có quá gắt không.</p>
      </div>
      <SettingsSection {...props} />
      <ProductsSection {...props} />
      <HoldersSection {...props} />
      <ReportSection />
      <InsightSection />
    </div>
  );
}

function SettingsSection({ busy, run }: SectionProps) {
  const { data, error } = useQuery({ queryKey: ["plans", "settings"], queryFn: () => apiFetch<Settings>(`${BASE}/settings`) });
  if (error) return <ErrorBanner message={(error as Error).message} />;
  if (!data) return <Skeleton className="h-60" />;
  const save = (path: string, name: string) => (rules: Rules) => {
    const reason = askReason(`Lưu ${name}?`);
    if (reason) run(() => apiFetch(`${BASE}/settings/${path}`, { method: "PUT", body: JSON.stringify({ rules, reason }) }));
  };
  return (
    <>
      <SurfaceCard className="space-y-4">
        <div className="flex flex-wrap items-center gap-2">
          <h2 className="mr-auto text-base font-semibold">Cấu hình gói</h2>
          <Badge tone={data.proOnSale ? "success" : "neutral"}>{data.proOnSale ? "Pro đang bán" : "Pro chưa bán"}</Badge>
          <Badge tone={data.maxOnSale ? "success" : "neutral"}>{data.maxOnSale ? "Max đang bán" : "Max chưa bán"}</Badge>
        </div>
        {data.maxBlockedReason && <ErrorBanner message={data.maxBlockedReason} />}
        <RulesForm key={JSON.stringify(data.plans)} rules={data.plans} fields={PLAN_FIELDS} busy={busy} onSave={save("plans", "cấu hình gói")} />
      </SurfaceCard>
      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Luật năng lượng</h2>
        <RulesForm key={JSON.stringify(data.energy)} rules={data.energy} fields={ENERGY_FIELDS} busy={busy} onSave={save("energy", "luật năng lượng")} />
      </SurfaceCard>
    </>
  );
}

/** Chỉ hiện những ô có tên tiếng Việt; trường lạ vẫn được gửi lại nguyên vẹn. */
function RulesForm({ rules, fields, busy, onSave }: { rules: Rules; fields: Record<string, string>; busy: boolean; onSave: (rules: Rules) => void }) {
  const [draft, setDraft] = React.useState(rules);
  const changed = Object.keys(fields).some((key) => draft[key] !== rules[key]);
  return (
    <form className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3" onSubmit={(e) => { e.preventDefault(); onSave(draft); }}>
      {Object.entries(fields).map(([key, label]) =>
        typeof rules[key] === "boolean" ? (
          <label key={key} className="flex items-center gap-2 text-sm font-medium">
            <input type="checkbox" checked={draft[key] === true} onChange={(e) => setDraft({ ...draft, [key]: e.target.checked })} /> {label}
          </label>
        ) : (
          <label key={key} className="space-y-1 text-xs font-bold">{label}
            <Input type="number" min={0} required value={String(draft[key] ?? 0)} onChange={(e) => setDraft({ ...draft, [key]: Number(e.target.value) })} />
          </label>
        )
      )}
      <div className="sm:col-span-2 lg:col-span-3">
        <Button type="submit" disabled={busy || !changed}>Lưu</Button>
      </div>
    </form>
  );
}

function ProductsSection({ busy, run }: SectionProps) {
  const { data, error } = useQuery({ queryKey: ["plans", "products"], queryFn: () => apiFetch<Product[]>(PACKAGES) });
  const [draft, setDraft] = React.useState<Product | null>(null);
  if (error) return <ErrorBanner message={(error as Error).message} />;
  if (!data) return <Skeleton className="h-40" />;
  const products = data.filter((p) => p.kind === 1);
  const save = ({ id, ...body }: Product) => {
    run(() => apiFetch(id ? `${PACKAGES}/${id}` : PACKAGES, { method: id ? "PUT" : "POST", body: JSON.stringify(body) }));
    setDraft(null);
  };
  const number = (key: "priceVnd" | "durationDays" | "sortOrder", label: string) => (
    <label className="space-y-1 text-xs font-bold">{label}
      <Input type="number" min={0} required value={draft?.[key] ?? 0} onChange={(e) => draft && setDraft({ ...draft, [key]: Number(e.target.value) })} />
    </label>
  );
  return (
    <SurfaceCard className="space-y-4">
      <div className="flex items-center justify-between gap-3">
        <h2 className="text-base font-semibold">Bảng giá</h2>
        <Button variant="outlined" onClick={() => setDraft({ code: "", name: "", priceVnd: 49000, gems: 0, sortOrder: products.length + 1, isActive: false, adminOnly: false, kind: 1, tier: 1, durationDays: 30 })}>Thêm gói</Button>
      </div>
      {products.length === 0 ? <EmptyState title="Chưa có gói học nào" /> : (
        <ul className="divide-y divide-[var(--border-subtle)]">
          {products.map((p) => (
            <li key={p.id} className="flex flex-wrap items-center justify-between gap-3 py-3 text-sm">
              <span>
                <b>{p.name}</b> · {TIER[p.tier]} · {p.durationDays} ngày · {money(p.priceVnd)} ({money(Math.round((p.priceVnd * 30) / Math.max(1, p.durationDays)))} mỗi 30 ngày)
                {!p.isActive && <Badge tone="neutral">Đang ẩn</Badge>}
              </span>
              <span className="flex gap-2">
                <Button variant="outlined" onClick={() => setDraft(p)}>Sửa</Button>
                <Button variant="outlined" disabled={busy} onClick={() => save({ ...p, isActive: !p.isActive })}>{p.isActive ? "Ẩn" : "Hiện"}</Button>
              </span>
            </li>
          ))}
        </ul>
      )}
      {draft && (
        <form className="grid gap-3 rounded-xl border border-[var(--border-subtle)] p-3 sm:grid-cols-3" onSubmit={(e) => { e.preventDefault(); save(draft); }}>
          <label className="space-y-1 text-xs font-bold">Mã gói
            <Input required maxLength={40} value={draft.code} onChange={(e) => setDraft({ ...draft, code: e.target.value })} />
          </label>
          <label className="space-y-1 text-xs font-bold">Tên hiện trong app
            <Input required maxLength={80} value={draft.name} onChange={(e) => setDraft({ ...draft, name: e.target.value })} />
          </label>
          <label className="space-y-1 text-xs font-bold">Loại
            <Select value={String(draft.tier)} onChange={(e) => setDraft({ ...draft, tier: Number(e.target.value) })}>
              <option value="1">Pro</option>
              <option value="2">Max</option>
            </Select>
          </label>
          {number("durationDays", "Thời hạn (ngày)")}
          {number("priceVnd", "Giá trả một lần (đồng)")}
          {number("sortOrder", "Thứ tự")}
          <label className="flex items-center gap-2 text-sm">
            <input type="checkbox" checked={draft.adminOnly} onChange={(e) => setDraft({ ...draft, adminOnly: e.target.checked })} /> Chỉ quản trị viên thấy
          </label>
          <div className="flex gap-2 sm:col-span-3">
            <Button type="submit" disabled={busy}>Lưu gói</Button>
            <Button type="button" variant="outlined" onClick={() => setDraft(null)}>Bỏ</Button>
          </div>
        </form>
      )}
    </SurfaceCard>
  );
}

function HoldersSection({ busy, run }: SectionProps) {
  const [tier, setTier] = React.useState("");
  const [expiring, setExpiring] = React.useState(false);
  const [search, setSearch] = React.useState("");
  const [page, setPage] = React.useState(1);
  const query = new URLSearchParams({ page: String(page), expiring: String(expiring), ...(tier && { tier }), ...(search && { search }) }).toString();
  const { data, error } = useQuery({ queryKey: ["plans", "holders", query], queryFn: () => apiFetch<HolderPage>(`${BASE}/holders?${query}`) });
  const revoke = (h: Holder) => {
    const reason = askReason(`Thu hồi mọi gói của ${h.email ?? "người này"}? Tiền không tự hoàn, muốn hoàn thì làm ở trang Nạp tiền.`);
    if (reason) run(() => apiFetch(`${BASE}/users/${h.userId}/revoke`, { method: "POST", body: JSON.stringify({ reason }) }));
  };
  return (
    <SurfaceCard className="space-y-4">
      <h2 className="text-base font-semibold">Người đang dùng gói</h2>
      {error && <ErrorBanner message={(error as Error).message} />}
      {data && (
        <div className="grid gap-3 sm:grid-cols-4">
          <Tile label="Pro" value={String(data.pro)} />
          <Tile label="Max" value={String(data.max)} />
          <Tile label="Trong đó dùng thử" value={String(data.trial)} />
          <Tile label="Hết hạn trong 7 ngày" value={String(data.expiringIn7Days)} />
        </div>
      )}
      <div className="flex flex-wrap items-center gap-3">
        <Input className="max-w-xs" placeholder="Tìm theo email" value={search} onChange={(e) => { setSearch(e.target.value); setPage(1); }} />
        <Select className="max-w-40" value={tier} onChange={(e) => { setTier(e.target.value); setPage(1); }}>
          <option value="">Mọi gói</option>
          <option value="1">Pro</option>
          <option value="2">Max</option>
        </Select>
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={expiring} onChange={(e) => { setExpiring(e.target.checked); setPage(1); }} /> Sắp hết hạn
        </label>
      </div>
      {!data ? !error && <Skeleton className="h-24" /> : data.items.length === 0 ? <EmptyState title="Chưa có ai" /> : (
        <ul className="divide-y divide-[var(--border-subtle)]">
          {data.items.map((h) => (
            <li key={`${h.userId}-${h.startsAtUtc}`} className="flex flex-wrap items-center justify-between gap-3 py-3 text-sm">
              <span>
                <Link className="font-semibold underline" href={`/users/${h.userId}`}>{h.displayName ?? h.email ?? "Không tên"}</Link> {h.email}
                <span className="block text-xs text-[var(--text-secondary)]">{TIER[h.tier]} · {SOURCE[h.source] ?? "Khác"} · đến {formatDateTime(h.endsAtUtc)}{h.note && ` · ${h.note}`}</span>
              </span>
              <Button variant="outlined" disabled={busy} onClick={() => revoke(h)}>Thu hồi</Button>
            </li>
          ))}
        </ul>
      )}
      {data && data.total > data.pageSize && (
        <div className="flex items-center gap-3 text-sm">
          <Button variant="outlined" disabled={page === 1} onClick={() => setPage(page - 1)}>Trước</Button>
          Trang {page}/{Math.ceil(data.total / data.pageSize)}
          <Button variant="outlined" disabled={page * data.pageSize >= data.total} onClick={() => setPage(page + 1)}>Sau</Button>
        </div>
      )}
      <p className="text-xs text-[var(--text-secondary)]">Muốn tặng gói hay chỉnh năng lượng cho một người, mở trang chi tiết của người đó.</p>
    </SurfaceCard>
  );
}

function ReportSection() {
  const { data, error } = useQuery({ queryKey: ["plans", "report"], queryFn: () => apiFetch<Report>(`${BASE}/report`) });
  if (error) return <ErrorBanner message={(error as Error).message} />;
  if (!data) return <Skeleton className="h-60" />;
  return (
    <SurfaceCard className="space-y-4">
      <div className="flex items-center justify-between gap-3">
        <h2 className="text-base font-semibold">Doanh thu và AI</h2>
        <Badge tone={data.aiFailing ? "error" : "success"}>{data.aiFailing ? "AI đang lỗi" : "AI không báo lỗi"}</Badge>
      </div>
      <p className="text-sm">
        Tháng này: {data.revenueThisMonth.length === 0 ? "chưa có đơn nào." : data.revenueThisMonth.map((r) => `${r.name} ${money(r.amountVnd)} (${r.orders} đơn)`).join(" · ")}
      </p>
      <div className="grid gap-3 sm:grid-cols-4">
        <Tile label="Người dùng AI, 30 ngày" value={String(data.aiUsers30Days)} />
        <Tile label="Chi phí AI, 30 ngày" value={usd(data.aiCost30DaysUsd)} note="Ước tính theo giá công bố" />
        <Tile label="Trung bình mỗi người" value={usd(data.costPerUserUsd)} />
        <Tile label="Lời giải dùng lại" value={String(data.reusedExplanations)} note={`${data.sharedExplanations} lời giải đã soạn`} />
      </div>
      <Table head={["Ngày", "Lượt AI", "Số người", "Chi phí"]} rows={data.aiDays.map((d) => [d.day, d.turns, d.users, usd(d.costUsd)])} />
    </SurfaceCard>
  );
}

function InsightSection() {
  const { data, error } = useQuery({ queryKey: ["plans", "insight"], queryFn: () => apiFetch<Insight>(`${BASE}/energy-insight`) });
  if (error) return <ErrorBanner message={(error as Error).message} />;
  if (!data) return <Skeleton className="h-60" />;
  return (
    <SurfaceCard className="space-y-4">
      <h2 className="text-base font-semibold">Luật năng lượng có quá gắt không</h2>
      <p className="text-sm">{data.advice}</p>
      <div className="grid gap-3 sm:grid-cols-3">
        <Tile label="Người học, 7 ngày" value={String(data.learners7Days)} />
        <Tile label="Từng hết năng lượng, 7 ngày" value={String(data.ranOut7Days)} />
        <Tile label="Hết rồi bỏ đi" value={`${data.leftAfterRunningOut} (${Math.round(data.leftShare * 100)}%)`} note="Hết từ 2 đến 9 ngày trước, chưa học lại" />
      </div>
      <Table
        head={["Ngày", "Đã dùng", "Ôn tập", "Rơi thêm", "Mua", "Hoàn lại", "Lượt hết"]}
        rows={data.days.map((d) => [d.day, d.charged, d.practice, d.combo, d.bought, d.refunded, d.ranOut])}
      />
    </SurfaceCard>
  );
}

function Table({ head, rows }: { head: string[]; rows: (string | number)[][] }) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-left text-sm">
        <thead>
          <tr className="border-b border-[var(--border-subtle)] text-xs text-[var(--text-secondary)]">{head.map((h) => <th key={h} className="py-2 pr-4 font-medium">{h}</th>)}</tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row[0]} className="border-b border-[var(--border-subtle)]">{row.map((cell, i) => <td key={i} className="py-2 pr-4 tabular-nums">{cell}</td>)}</tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function Tile({ label, value, note }: { label: string; value: string; note?: string }) {
  return (
    <div className="rounded-xl border border-[var(--border-subtle)] p-3">
      <p className="text-xs text-[var(--text-secondary)]">{label}</p>
      <p className="text-lg font-semibold tabular-nums">{value}</p>
      {note && <p className="text-xs text-[var(--text-secondary)]">{note}</p>}
    </div>
  );
}
