"use client";

import * as React from "react";
import Link from "next/link";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  flexRender,
  getCoreRowModel,
  useReactTable,
  type ColumnDef,
} from "@tanstack/react-table";
import { toast } from "sonner";
import { apiFetch } from "@/lib/api-client";
import type { AdminUserListItem, PagedResult } from "@/lib/types";
import { formatDateTime } from "@/lib/utils";
import {
  Badge,
  Button,
  ConfirmDialog,
  EmptyState,
  ErrorBanner,
  Input,
  Select,
  Skeleton,
  SurfaceCard,
} from "@/components/ui/primitives";

export default function UsersPage() {
  const qc = useQueryClient();
  const [search, setSearch] = React.useState("");
  const [roleFilter, setRoleFilter] = React.useState("");
  const [lockFilter, setLockFilter] = React.useState("");
  const [page, setPage] = React.useState(1);

  const [confirmState, setConfirmState] = React.useState<{
    type: "lock" | "unlock" | "role";
    user: AdminUserListItem;
    nextRole?: string;
  } | null>(null);

  const queryParams = new URLSearchParams({
    page: String(page),
    pageSize: "15",
  });
  if (search.trim()) queryParams.set("search", search.trim());
  if (roleFilter) queryParams.set("role", roleFilter);
  if (lockFilter) queryParams.set("isLocked", lockFilter);

  const usersQuery = useQuery({
    queryKey: ["admin-users", search, roleFilter, lockFilter, page],
    queryFn: () =>
      apiFetch<PagedResult<AdminUserListItem>>(`/api/admin/users?${queryParams.toString()}`),
  });

  const actionMutation = useMutation({
    mutationFn: async (state: NonNullable<typeof confirmState>) => {
      if (state.type === "lock") {
        await apiFetch(`/api/admin/users/${state.user.id}/lock`, { method: "POST" });
      } else if (state.type === "unlock") {
        await apiFetch(`/api/admin/users/${state.user.id}/unlock`, { method: "POST" });
      } else if (state.type === "role" && state.nextRole) {
        await apiFetch(`/api/admin/users/${state.user.id}/role`, {
          method: "PUT",
          body: JSON.stringify({ role: state.nextRole }),
        });
      }
    },
    onSuccess: () => {
      toast.success("Cập nhật tài khoản thành công.");
      setConfirmState(null);
      qc.invalidateQueries({ queryKey: ["admin-users"] });
    },
    onError: (err: Error) => {
      toast.error(err.message);
    },
  });

  const columns: ColumnDef<AdminUserListItem>[] = [
    {
      header: "Người dùng",
      cell: ({ row }) => (
        <div>
          <Link
            href={`/users/${row.original.id}`}
            className="font-medium text-[var(--accent-primary)] hover:underline"
          >
            {row.original.displayName}
          </Link>
          <p className="text-xs text-[var(--text-secondary)]">{row.original.email}</p>
        </div>
      ),
    },
    {
      header: "Vai trò",
      cell: ({ row }) => (
        <div className="flex gap-1">
          {row.original.roles.map((r) => (
            <Badge key={r} tone={r === "Admin" ? "accent" : "neutral"}>
              {r}
            </Badge>
          ))}
        </div>
      ),
    },
    {
      header: "Trạng thái",
      cell: ({ row }) =>
        row.original.isLocked ? (
          <Badge tone="error">Đã khóa</Badge>
        ) : (
          <Badge tone="success">Hoạt động</Badge>
        ),
    },
    {
      header: "XP / Streak",
      cell: ({ row }) => (
        <span className="text-sm">
          {row.original.totalXp} XP • {row.original.currentStreak} ngày
        </span>
      ),
    },
    {
      header: "Hoạt động cuối",
      cell: ({ row }) => (
        <span className="text-xs text-[var(--text-secondary)]">
          {formatDateTime(row.original.lastActiveAt ?? row.original.createdAt)}
        </span>
      ),
    },
    {
      header: "Thao tác",
      cell: ({ row }) => {
        const u = row.original;
        const isAdmin = u.roles.includes("Admin");
        return (
          <div className="flex flex-wrap gap-1.5">
            <Button
              size="sm"
              variant="outlined"
              onClick={() =>
                setConfirmState({
                  type: "role",
                  user: u,
                  nextRole: isAdmin ? "User" : "Admin",
                })
              }
            >
              {isAdmin ? "Hạ User" : "Lên Admin"}
            </Button>
            <Button
              size="sm"
              variant={u.isLocked ? "outlined" : "danger"}
              onClick={() =>
                setConfirmState({ type: u.isLocked ? "unlock" : "lock", user: u })
              }
            >
              {u.isLocked ? "Mở khóa" : "Khóa"}
            </Button>
          </div>
        );
      },
    },
  ];

  const table = useReactTable({
    data: usersQuery.data?.items ?? [],
    columns,
    getCoreRowModel: getCoreRowModel(),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold">Quản lý người dùng</h1>
        <p className="text-sm text-[var(--text-secondary)]">
          Tìm kiếm, xem tiến độ học tập, khóa/mở khóa và phân quyền quản trị.
        </p>
      </div>

      {/* Filters */}
      <SurfaceCard>
        <div className="grid gap-3 sm:grid-cols-3">
          <Input
            placeholder="Tìm theo email hoặc tên hiển thị..."
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
          />
          <Select
            value={roleFilter}
            onChange={(e) => {
              setRoleFilter(e.target.value);
              setPage(1);
            }}
          >
            <option value="">Tất cả vai trò</option>
            <option value="User">User</option>
            <option value="Admin">Admin</option>
          </Select>
          <Select
            value={lockFilter}
            onChange={(e) => {
              setLockFilter(e.target.value);
              setPage(1);
            }}
          >
            <option value="">Tất cả trạng thái</option>
            <option value="false">Đang hoạt động</option>
            <option value="true">Đã khóa</option>
          </Select>
        </div>
      </SurfaceCard>

      {usersQuery.isError && <ErrorBanner message={(usersQuery.error as Error).message} />}

      {usersQuery.isLoading ? (
        <Skeleton className="h-72" />
      ) : !usersQuery.data?.items.length ? (
        <EmptyState
          title="Không tìm thấy người dùng nào"
          description="Thử thay đổi bộ lọc hoặc từ khóa tìm kiếm."
        />
      ) : (
        <SurfaceCard className="p-0 overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-[var(--border-subtle)] bg-[var(--bg-canvas)] text-xs text-[var(--text-secondary)]">
                {table.getHeaderGroups().map((hg) => (
                  <tr key={hg.id}>
                    {hg.headers.map((h) => (
                      <th key={h.id} className="px-4 py-3 font-medium">
                        {flexRender(h.column.columnDef.header, h.getContext())}
                      </th>
                    ))}
                  </tr>
                ))}
              </thead>
              <tbody>
                {table.getRowModel().rows.map((row) => (
                  <tr
                    key={row.id}
                    className="border-b border-[var(--border-subtle)]/60 hover:bg-[var(--bg-surface-hover)]/40"
                  >
                    {row.getVisibleCells().map((cell) => (
                      <td key={cell.id} className="px-4 py-3">
                        {flexRender(cell.column.columnDef.cell, cell.getContext())}
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {/* Pagination */}
          <div className="flex items-center justify-between border-t border-[var(--border-subtle)] px-4 py-3 text-xs text-[var(--text-secondary)]">
            <span>
              Trang {usersQuery.data.page} / {Math.max(1, usersQuery.data.totalPages)} • Tổng{" "}
              {usersQuery.data.totalCount} tài khoản
            </span>
            <div className="flex gap-2">
              <Button
                size="sm"
                variant="outlined"
                disabled={page <= 1}
                onClick={() => setPage((p) => p - 1)}
              >
                Trước
              </Button>
              <Button
                size="sm"
                variant="outlined"
                disabled={page >= usersQuery.data.totalPages}
                onClick={() => setPage((p) => p + 1)}
              >
                Sau
              </Button>
            </div>
          </div>
        </SurfaceCard>
      )}

      <ConfirmDialog
        open={Boolean(confirmState)}
        danger={confirmState?.type === "lock"}
        loading={actionMutation.isPending}
        title={
          confirmState?.type === "lock"
            ? "Khóa tài khoản người dùng?"
            : confirmState?.type === "unlock"
            ? "Mở khóa tài khoản?"
            : "Thay đổi vai trò người dùng?"
        }
        description={
          confirmState?.type === "lock"
            ? `Tài khoản ${confirmState.user.email} sẽ bị khóa và thu hồi toàn bộ phiên đăng nhập hiện tại.`
            : confirmState?.type === "unlock"
            ? `Cho phép tài khoản ${confirmState.user.email} đăng nhập trở lại.`
            : `Chuyển vai trò của ${confirmState?.user.email} sang ${confirmState?.nextRole}?`
        }
        confirmLabel="Xác nhận"
        onCancel={() => setConfirmState(null)}
        onConfirm={() => confirmState && actionMutation.mutate(confirmState)}
      />
    </div>
  );
}
