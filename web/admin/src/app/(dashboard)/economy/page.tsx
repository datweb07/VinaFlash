"use client";

import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import { Badge, Button, ErrorBanner, Input, Skeleton, SurfaceCard } from "@/components/ui/primitives";

interface EconomyDashboard {
  windowDays: number;
  coinsIssued: number;
  coinsSpent: number;
  netCoins: number;
  gemsIssued: number;
  gemsSpent: number;
  netGems: number;
  coinSinkRatio: number;
  inflationWarning: boolean;
  inflationMessage: string;
  transactionCount: number;
}

interface ShopItemRow {
  id: string;
  code: string;
  name: string;
  description: string;
  category: number;
  currency: number;
  price: number;
  maxPerUser?: number | null;
  maxOwnedQuantity?: number | null;
  isActive: boolean;
  sortOrder: number;
}

export default function EconomyAndShopPage() {
  const qc = useQueryClient();

  const dashQuery = useQuery({
    queryKey: ["admin-economy-dashboard"],
    queryFn: () => apiFetch<EconomyDashboard>("/api/admin/economy/dashboard?days=30"),
  });

  const shopQuery = useQuery({
    queryKey: ["admin-shop-items"],
    queryFn: () => apiFetch<ShopItemRow[]>("/api/admin/economy/shop-items"),
  });

  const [adjustUserId, setAdjustUserId] = React.useState("");
  const [adjustCurrency, setAdjustCurrency] = React.useState("0");
  const [adjustAmount, setAdjustAmount] = React.useState("100");
  const [adjustReason, setAdjustReason] = React.useState("");

  const adjustMutation = useMutation({
    mutationFn: () =>
      apiFetch("/api/admin/economy/adjust", {
        method: "POST",
        body: JSON.stringify({
          userId: adjustUserId.trim(),
          currency: Number(adjustCurrency),
          deltaAmount: Number(adjustAmount),
          reason: adjustReason.trim(),
        }),
      }),
    onSuccess: () => {
      toast.success("Đã ghi bút toán điều chỉnh sổ cái & AuditLog.");
      setAdjustReason("");
      qc.invalidateQueries({ queryKey: ["admin-economy-dashboard"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  const toggleShopItemMutation = useMutation({
    mutationFn: (item: ShopItemRow) =>
      apiFetch(`/api/admin/economy/shop-items/${item.id}`, {
        method: "PUT",
        body: JSON.stringify({
          ...item,
          isActive: !item.isActive,
        }),
      }),
    onSuccess: () => {
      toast.success("Đã cập nhật trạng thái vật phẩm Shop.");
      qc.invalidateQueries({ queryKey: ["admin-shop-items"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Kinh tế &amp; Cửa hàng (Shop)</h1>
        <p className="text-sm text-[var(--text-secondary)]">
          Theo dõi phát hành/tiêu hao Xu &amp; Kim cương, cảnh báo lạm phát, điều chỉnh sổ cái bất biến và quản lý vật phẩm Shop.
        </p>
      </div>

      {/* Dashboard Kinh tế */}
      <SurfaceCard className="space-y-4">
        <div className="flex items-center justify-between">
          <h2 className="text-base font-semibold">Tổng quan 30 ngày gần nhất</h2>
          {dashQuery.data && (
            <Badge tone={dashQuery.data.inflationWarning ? "error" : "success"}>
              {dashQuery.data.inflationWarning ? "Cảnh báo lạm phát" : "Cân bằng"}
            </Badge>
          )}
        </div>

        {dashQuery.isError && <ErrorBanner message={(dashQuery.error as Error).message} />}
        {dashQuery.isLoading ? (
          <Skeleton className="h-24" />
        ) : dashQuery.data ? (
          <>
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              <div className="rounded-xl border border-[var(--border-subtle)] p-3">
                <p className="text-xs text-[var(--text-secondary)]">Xu phát hành</p>
                <p className="text-xl font-extrabold">{dashQuery.data.coinsIssued.toLocaleString()}</p>
              </div>
              <div className="rounded-xl border border-[var(--border-subtle)] p-3">
                <p className="text-xs text-[var(--text-secondary)]">Xu tiêu hao</p>
                <p className="text-xl font-extrabold">{dashQuery.data.coinsSpent.toLocaleString()}</p>
              </div>
              <div className="rounded-xl border border-[var(--border-subtle)] p-3">
                <p className="text-xs text-[var(--text-secondary)]">Kim cương phát hành / tiêu</p>
                <p className="text-xl font-extrabold">
                  {dashQuery.data.gemsIssued} / {dashQuery.data.gemsSpent}
                </p>
              </div>
              <div className="rounded-xl border border-[var(--border-subtle)] p-3">
                <p className="text-xs text-[var(--text-secondary)]">Tỷ lệ tiêu hao (Sink Ratio)</p>
                <p className="text-xl font-extrabold">{Math.round(dashQuery.data.coinSinkRatio * 100)}%</p>
              </div>
            </div>
            <p className="text-xs text-[var(--text-secondary)]">{dashQuery.data.inflationMessage}</p>
          </>
        ) : null}
      </SurfaceCard>

      {/* Điều chỉnh thủ công qua sổ cái */}
      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Điều chỉnh sổ cái thủ công (Bắt buộc lý do + AuditLog)</h2>
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Input
            placeholder="User ID (GUID)"
            value={adjustUserId}
            onChange={(e) => setAdjustUserId(e.target.value)}
          />
          <select
            className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] px-3 py-2 text-sm"
            value={adjustCurrency}
            onChange={(e) => setAdjustCurrency(e.target.value)}
          >
            <option value="0">Xu (Coin)</option>
            <option value="1">Kim cương (Gem)</option>
          </select>
          <Input
            type="number"
            placeholder="Số lượng (+/-)"
            value={adjustAmount}
            onChange={(e) => setAdjustAmount(e.target.value)}
          />
          <Input
            placeholder="Lý do điều chỉnh (bắt buộc)"
            value={adjustReason}
            onChange={(e) => setAdjustReason(e.target.value)}
          />
        </div>
        <Button
          disabled={adjustMutation.isPending || !adjustUserId.trim() || adjustReason.trim().length < 5}
          onClick={() => adjustMutation.mutate()}
        >
          Ghi bút toán điều chỉnh
        </Button>
      </SurfaceCard>

      {/* Danh sách vật phẩm Shop */}
      <SurfaceCard className="space-y-4">
        <h2 className="text-base font-semibold">Danh mục vật phẩm Shop</h2>
        {shopQuery.isError && <ErrorBanner message={(shopQuery.error as Error).message} />}
        {shopQuery.isLoading ? (
          <Skeleton className="h-32" />
        ) : (shopQuery.data ?? []).length === 0 ? (
          <p className="text-sm text-[var(--text-secondary)]">Chưa có vật phẩm nào trong cửa hàng.</p>
        ) : (
          <div className="space-y-2">
            {(shopQuery.data ?? []).map((item) => (
              <div
                key={item.id}
                className="flex flex-col gap-2 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-canvas)] p-3 sm:flex-row sm:items-center sm:justify-between"
              >
                <div>
                  <p className="text-sm font-bold">
                    {item.name} <span className="text-xs font-normal text-[var(--text-secondary)]">({item.code})</span>
                  </p>
                  <p className="text-xs text-[var(--text-secondary)]">
                    Giá: {item.price} {item.currency === 1 ? "Kim cương" : "Xu"} • {item.description}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <Badge tone={item.isActive ? "success" : "neutral"}>
                    {item.isActive ? "Đang bán" : "Đang ẩn"}
                  </Badge>
                  <Button
                    size="sm"
                    variant="secondary"
                    disabled={toggleShopItemMutation.isPending}
                    onClick={() => toggleShopItemMutation.mutate(item)}
                  >
                    {item.isActive ? "Tạm ẩn" : "Mở bán"}
                  </Button>
                </div>
              </div>
            ))}
          </div>
        )}
      </SurfaceCard>
    </div>
  );
}
