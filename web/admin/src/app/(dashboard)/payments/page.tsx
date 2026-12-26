"use client";

import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Download, RefreshCw } from "lucide-react";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import { formatDateTime } from "@/lib/utils";
import { auditAction, auditDetails } from "@/lib/labels";
import { Badge, Button, EmptyState, ErrorBanner, Input, Select, Skeleton, SurfaceCard } from "@/components/ui/primitives";

type Tone = "success" | "warning" | "error" | "neutral";

interface Period { amountVnd: number; orders: number }
interface Reconcile { startedAtUtc: string; status: string; summary?: string | null; error?: string | null }
interface Overview {
  enabled: boolean;
  configProblems: string[];
  canReconcile: boolean;
  today: Period;
  week: Period;
  month: Period;
  byPackage: { name: string; amountVnd: number; orders: number }[];
  successRate: number;
  needsAttention: number;
  missedWebhooks: number;
  warning?: string | null;
  lastReconcile?: Reconcile | null;
}
interface OrderRow {
  id: string;
  code: string;
  email?: string | null;
  packageName: string;
  amountVnd: number;
  receivedVnd: number;
  gems: number;
  status: string;
  createdAtUtc: string;
  paidAtUtc?: string | null;
  gemsRevoked: number;
  adminNote?: string | null;
}
interface OrderPage { items: OrderRow[]; total: number; page: number; pageSize: number }
interface OrderDetail { order: OrderRow; currentGems: number; timeline: { atUtc: string; title: string; detail?: string | null }[] }
interface EventRow { id: string; transferredAtUtc: string; amountVnd: number; content: string; gateway: string; outcome: string; outcomeText: string; orderCode?: string | null; note?: string | null }
interface PackageRow { id: string; kind?: number; code: string; name: string; priceVnd: number; gems: number; sortOrder: number; isActive: boolean; adminOnly: boolean }

const STATUS: Record<string, { label: string; tone: Tone }> = {
  Pending: { label: "Chờ tiền", tone: "neutral" },
  Paid: { label: "Đã nạp", tone: "success" },
  Expired: { label: "Hết giờ", tone: "neutral" },
  Cancelled: { label: "Đã hủy", tone: "neutral" },
  Underpaid: { label: "Chuyển thiếu", tone: "warning" },
  NeedsReview: { label: "Cần xem lại", tone: "error" },
  Refunded: { label: "Đã hoàn", tone: "warning" },
};

const BASE = "/api/admin/payments";
const money = (vnd: number) => `${vnd.toLocaleString("vi-VN")} đ`;
const post = (path: string, body: unknown, method = "POST") => apiFetch<never>(`${BASE}/${path}`, { method, body: JSON.stringify(body) });

/** Mọi thao tác đụng tới tiền đều phải kèm lý do; máy chủ cũng kiểm lại. */
function askReason(question: string): string | null {
  const reason = window.prompt(`${question}\n\nLý do (tối thiểu 5 ký tự, sẽ được ghi vào nhật ký):`)?.trim();
  if (reason === undefined) return null;
  if (reason.length < 5) {
    toast.error("Lý do cần ít nhất 5 ký tự.");
    return null;
  }
  return reason;
}

export default function PaymentsPage() {
  const qc = useQueryClient();
  const refresh = () => qc.invalidateQueries({ queryKey: ["payments"] });
  const action = useMutation({
    mutationFn: (run: () => Promise<unknown>) => run(),
    onSuccess: () => {
      toast.success("Đã xong.");
      refresh();
    },
    onError: (e: Error) => toast.error(e.message),
  });
  const run = (work: () => Promise<unknown>) => action.mutate(work);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Nạp tiền</h1>
        <p className="text-sm text-[var(--text-secondary)]">Doanh thu, đơn nạp, tiền chưa khớp và các gói kim cương.</p>
      </div>
      <OverviewSection busy={action.isPending} run={run} />
      <WaitingSection busy={action.isPending} run={run} />
      <OrdersSection busy={action.isPending} run={run} />
      <PackagesSection busy={action.isPending} run={run} />
    </div>
  );
}

interface SectionProps { busy: boolean; run: (work: () => Promise<unknown>) => void }

function OverviewSection({ busy, run }: SectionProps) {
  const { data, error, isLoading } = useQuery({ queryKey: ["payments", "overview"], queryFn: () => apiFetch<Overview>(`${BASE}/overview`) });
  if (error) return <ErrorBanner message={(error as Error).message} />;
  if (isLoading || !data) return <Skeleton className="h-40" />;

  const ready = data.enabled && data.configProblems.length === 0;
  return (
    <SurfaceCard className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="text-base font-semibold">Doanh thu</h2>
        <Badge tone={ready ? "success" : "warning"}>{ready ? "Đang bán" : "Đang tắt"}</Badge>
      </div>
      {data.configProblems.length > 0 && (
        <p className="text-sm text-[var(--text-secondary)]">Còn thiếu cấu hình trên Render: {data.configProblems.join("; ")}.</p>
      )}
      {data.warning && <ErrorBanner message={data.warning} />}
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <Tile label="Hôm nay" value={money(data.today.amountVnd)} note={`${data.today.orders} đơn`} />
        <Tile label="Tuần này" value={money(data.week.amountVnd)} note={`${data.week.orders} đơn`} />
        <Tile label="Tháng này" value={money(data.month.amountVnd)} note={`${data.month.orders} đơn`} />
        <Tile label="Tỷ lệ trả thành công" value={`${Math.round(data.successRate * 100)}%`} note="Đơn đã đóng trong tháng" />
      </div>
      {data.byPackage.length > 0 && (
        <p className="text-sm">Theo gói trong tháng: {data.byPackage.map((p) => `${p.name} ${money(p.amountVnd)} (${p.orders})`).join(" · ")}</p>
      )}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-[var(--border-subtle)] pt-3 text-sm">
        <div>
          <p className="font-medium">Đối soát với SePay</p>
          <p className="text-xs text-[var(--text-secondary)]">
            {data.lastReconcile
              ? `${formatDateTime(data.lastReconcile.startedAtUtc)}: ${data.lastReconcile.error ?? data.lastReconcile.summary ?? "Đang chạy"}`
              : "Chưa chạy lần nào."}
            {!data.canReconcile && " Cần đặt Sepay__ApiToken để tìm được khoản tiền bị lỡ."}
          </p>
        </div>
        <Button variant="outlined" disabled={busy} onClick={() => run(() => apiFetch(`${BASE}/reconcile`, { method: "POST" }))}>
          <RefreshCw className="h-4 w-4" /> Đối soát ngay
        </Button>
      </div>
    </SurfaceCard>
  );
}

function Tile({ label, value, note }: { label: string; value: string; note: string }) {
  return (
    <div className="rounded-xl border border-[var(--border-subtle)] p-3">
      <p className="text-xs text-[var(--text-secondary)]">{label}</p>
      <p className="text-xl font-extrabold">{value}</p>
      <p className="text-xs text-[var(--text-secondary)]">{note}</p>
    </div>
  );
}

function WaitingSection({ busy, run }: SectionProps) {
  const { data, error, isLoading } = useQuery({ queryKey: ["payments", "events"], queryFn: () => apiFetch<EventRow[]>(`${BASE}/events`) });

  function attach(row: EventRow) {
    const orderCode = window.prompt(`Gắn khoản ${money(row.amountVnd)} vào mã đơn nào? (dạng VF và 10 ký tự)`)?.trim();
    if (!orderCode) return;
    const reason = askReason(`Gắn khoản ${money(row.amountVnd)} vào đơn ${orderCode}. Đủ tiền thì kim cương được cộng ngay.`);
    if (reason) run(() => post(`events/${row.id}/attach`, { orderCode, reason }));
  }

  function resolve(row: EventRow) {
    const reason = askReason(`Đánh dấu đã xử lý khoản ${money(row.amountVnd)}. Thao tác này không cộng kim cương.`);
    if (reason) run(() => post(`events/${row.id}/resolve`, { reason }));
  }

  return (
    <SurfaceCard className="space-y-3">
      <h2 className="text-base font-semibold">Giao dịch chưa khớp và cần xem lại</h2>
      {error && <ErrorBanner message={(error as Error).message} />}
      {isLoading ? <Skeleton className="h-20" /> : !data?.length ? (
        <p className="text-sm text-[var(--text-secondary)]">Không có khoản nào đang chờ.</p>
      ) : (
        <ul className="divide-y divide-[var(--border-subtle)]">
          {data.map((row) => (
            <li key={row.id} className="flex flex-wrap items-center justify-between gap-3 py-3 text-sm">
              <div className="min-w-0">
                <p className="font-bold">{money(row.amountVnd)} · {row.outcomeText}{row.orderCode ? ` · ${row.orderCode}` : ""}</p>
                <p className="break-words text-[var(--text-secondary)]">{row.content || "(không có nội dung)"}</p>
                <p className="text-xs text-[var(--text-secondary)]">{formatDateTime(row.transferredAtUtc)} · {row.gateway}{row.note ? ` · ${row.note}` : ""}</p>
              </div>
              <div className="flex gap-2">
                {!row.orderCode && <Button disabled={busy} onClick={() => attach(row)}>Gắn vào đơn</Button>}
                <Button variant="outlined" disabled={busy} onClick={() => resolve(row)}>Đã xử lý</Button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </SurfaceCard>
  );
}

function OrdersSection({ busy, run }: SectionProps) {
  const [status, setStatus] = React.useState("");
  const [typed, setTyped] = React.useState("");
  const [search, setSearch] = React.useState("");
  const [page, setPage] = React.useState(1);
  const [open, setOpen] = React.useState<string | null>(null);
  const filter = new URLSearchParams({ ...(status && { status }), ...(search && { search }) });
  const { data, error, isLoading } = useQuery({
    queryKey: ["payments", "orders", status, search, page],
    queryFn: () => apiFetch<OrderPage>(`${BASE}/orders?${filter}&page=${page}`),
  });
  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;

  return (
    <SurfaceCard className="space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="text-base font-semibold">Đơn nạp</h2>
        <a className="inline-flex items-center gap-1 text-sm font-bold underline" href={`/api/proxy${BASE}/orders.csv?${filter}`}>
          <Download className="h-4 w-4" /> Xuất CSV
        </a>
      </div>
      <form className="flex flex-wrap gap-2" onSubmit={(e) => { e.preventDefault(); setSearch(typed.trim()); setPage(1); }}>
        <Input className="max-w-xs" aria-label="Tìm đơn" placeholder="Mã đơn hoặc email" value={typed} onChange={(e) => setTyped(e.target.value)} />
        <Select className="max-w-48" aria-label="Lọc trạng thái" value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
          <option value="">Mọi trạng thái</option>
          {Object.entries(STATUS).map(([key, s]) => <option key={key} value={key}>{s.label}</option>)}
        </Select>
        <Button type="submit" variant="outlined">Tìm</Button>
      </form>
      {error && <ErrorBanner message={(error as Error).message} />}
      {isLoading ? <Skeleton className="h-32" /> : !data?.items.length ? (
        <EmptyState title="Không có đơn nào" description="Thử bỏ bớt bộ lọc." />
      ) : (
        <ul className="divide-y divide-[var(--border-subtle)]">
          {data.items.map((o) => (
            <li key={o.id} className="py-3 text-sm">
              <button type="button" className="flex w-full flex-wrap items-center justify-between gap-3 text-left" aria-expanded={open === o.id} onClick={() => setOpen(open === o.id ? null : o.id)}>
                <span>
                  <span className="font-bold">{o.code}</span> · {o.packageName} · {money(o.amountVnd)}
                  <span className="block text-xs text-[var(--text-secondary)]">{o.email ?? "Tài khoản đã xóa"} · {formatDateTime(o.createdAtUtc)}</span>
                </span>
                <Badge tone={STATUS[o.status]?.tone ?? "neutral"}>{STATUS[o.status]?.label ?? o.status}</Badge>
              </button>
              {open === o.id && <OrderPanel id={o.id} busy={busy} run={run} />}
            </li>
          ))}
        </ul>
      )}
      {pages > 1 && (
        <div className="flex items-center gap-3 text-sm">
          <Button variant="outlined" disabled={page <= 1} onClick={() => setPage(page - 1)}>Trước</Button>
          Trang {page}/{pages}
          <Button variant="outlined" disabled={page >= pages} onClick={() => setPage(page + 1)}>Sau</Button>
        </div>
      )}
    </SurfaceCard>
  );
}

function OrderPanel({ id, busy, run }: SectionProps & { id: string }) {
  const { data, error, isLoading } = useQuery({ queryKey: ["payments", "order", id], queryFn: () => apiFetch<OrderDetail>(`${BASE}/orders/${id}`) });
  if (error) return <ErrorBanner message={(error as Error).message} />;
  if (isLoading || !data) return <Skeleton className="mt-3 h-24" />;
  const { order, timeline, currentGems } = data;
  const canApprove = !["Paid", "Refunded"].includes(order.status);
  const canRefund = ["Paid", "Underpaid", "NeedsReview"].includes(order.status);

  function approve() {
    const reason = askReason(`Duyệt tay đơn ${order.code}: cộng ${order.gems} kim cương dù hệ thống chưa thấy đủ tiền.`);
    if (reason) run(() => post(`orders/${id}/approve`, { reason }));
  }

  function refund() {
    const reason = askReason(`Ghi nhận hoàn tiền đơn ${order.code}. Bạn phải tự chuyển trả ${money(order.receivedVnd)} ở ngân hàng.`);
    if (!reason) return;
    const revokeGems = order.status === "Paid" && window.confirm(
      `Thu hồi kim cương của đơn này? Người dùng còn ${currentGems}, đơn đã cộng ${order.gems}.` +
      (currentGems < order.gems ? " Đã tiêu bớt nên chỉ thu hồi được phần còn lại." : ""));
    run(() => post(`orders/${id}/refund`, { reason, revokeGems }));
  }

  return (
    <div className="mt-3 space-y-3 rounded-xl border border-[var(--border-subtle)] p-3">
      <p>Đã nhận {money(order.receivedVnd)} · Kim cương trong ví hiện tại: {currentGems}{order.gemsRevoked > 0 ? ` · Đã thu hồi ${order.gemsRevoked}` : ""}</p>
      {order.adminNote && <p className="text-[var(--text-secondary)]">Ghi chú: {order.adminNote}</p>}
      <ol className="space-y-1">
        {timeline.map((t, i) => (
          <li key={i}>
            <span className="text-xs text-[var(--text-secondary)]">{formatDateTime(t.atUtc)}</span> <b>{auditAction(t.title)}</b>
            {t.detail && <span className="text-[var(--text-secondary)]"> {t.detail.startsWith("{") ? auditDetails(t.detail).map((d) => `${d.label}: ${d.value}`).join(", ") : t.detail}</span>}
          </li>
        ))}
      </ol>
      <div className="flex flex-wrap gap-2">
        {canApprove && <Button disabled={busy} onClick={approve}>Duyệt tay</Button>}
        {canRefund && <Button variant="danger" disabled={busy} onClick={refund}>Ghi nhận hoàn tiền</Button>}
      </div>
    </div>
  );
}

const NEW_PACKAGE: PackageRow = { id: "", code: "", name: "", priceVnd: 19000, gems: 100, sortOrder: 10, isActive: true, adminOnly: false };

function PackagesSection({ busy, run }: SectionProps) {
  const { data, error, isLoading } = useQuery({ queryKey: ["payments", "packages"], queryFn: () => apiFetch<PackageRow[]>(`${BASE}/packages`) });
  const [draft, setDraft] = React.useState<PackageRow | null>(null);
  const save = (p: PackageRow) => run(async () => {
    await post(p.id ? `packages/${p.id}` : "packages", p, p.id ? "PUT" : "POST");
    setDraft(null);
  });
  const number = (key: "priceVnd" | "gems" | "sortOrder", label: string) => (
    <label className="space-y-1 text-xs font-bold">{label}
      <Input type="number" value={draft![key]} onChange={(e) => setDraft({ ...draft!, [key]: Number(e.target.value) })} />
    </label>
  );

  return (
    <SurfaceCard className="space-y-3">
      <div className="flex items-center justify-between">
        <h2 className="text-base font-semibold">Gói nạp</h2>
        <Button variant="outlined" onClick={() => setDraft(NEW_PACKAGE)}>Thêm gói</Button>
      </div>
      <p className="text-xs text-[var(--text-secondary)]">Đổi giá chỉ áp dụng cho đơn mới. Đơn đã tạo giữ nguyên giá cũ. Gói Pro và Max nằm ở trang Gói và năng lượng.</p>
      {error && <ErrorBanner message={(error as Error).message} />}
      {isLoading ? <Skeleton className="h-24" /> : (
        <ul className="divide-y divide-[var(--border-subtle)]">
          {(data ?? []).filter((p) => p.kind !== 1).map((p) => (
            <li key={p.id} className="flex flex-wrap items-center justify-between gap-3 py-2 text-sm">
              <span>
                <b>{p.name}</b> · {money(p.priceVnd)} · {p.gems} kim cương
                <span className="text-xs text-[var(--text-secondary)]"> · {Math.round(p.priceVnd / p.gems)} đ mỗi viên{p.adminOnly ? " · chỉ quản trị viên thấy" : ""}</span>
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
          {number("priceVnd", "Giá (đồng)")}
          {number("gems", "Số kim cương")}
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
