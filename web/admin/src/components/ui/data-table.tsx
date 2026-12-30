"use client";

import * as React from "react";
import { ArrowDown, ArrowUp, ChevronLeft, ChevronRight } from "lucide-react";
import { useTranslations } from "next-intl";
import type { UseQueryResult } from "@tanstack/react-query";
import { isMissingRoute, useErrorText } from "@/lib/api-client";
import { cn } from "@/lib/utils";
import { Button, EmptyState, Skeleton } from "./primitives";

type Loadable = Pick<UseQueryResult<unknown>, "error" | "refetch" | "isFetching">;

/** Phần chưa tải được: nói vì sao và cho thử lại. Máy chủ chưa có chức năng này thì báo đang cập nhật. */
export function LoadError({ query }: { query: Loadable }) {
  const t = useTranslations("common");
  const errorText = useErrorText();
  return (
    <div role="alert">
      <EmptyState
        title={isMissingRoute(query.error) ? t("updating") : t("failedTitle")} hint={errorText(query.error)}
        action={<Button variant="outline" disabled={query.isFetching} onClick={() => void query.refetch()}>{query.isFetching ? t("loading") : t("retry")}</Button>}
      />
    </div>
  );
}

/** Ba trạng thái của một lần tải: đang tải, lỗi, có dữ liệu. */
export function QueryView<T>({ query, rows = 4, children }: { query: Pick<UseQueryResult<T>, "data"> & Loadable; rows?: number; children: (data: T) => React.ReactNode }) {
  if (query.data !== undefined) return <>{children(query.data)}</>;
  if (query.error) return <LoadError query={query} />;
  return <Loading rows={rows} />;
}

export function Loading({ rows = 4 }: { rows?: number }) {
  const t = useTranslations("common");
  return (
    <div className="space-y-3" role="status" aria-label={t("loading")}>
      {Array.from({ length: rows }, (_, i) => <Skeleton key={i} className="h-10" />)}
    </div>
  );
}

export interface Column<T> {
  key: string;
  header: string;
  cell: (row: T) => React.ReactNode;
  /** Giá trị để sắp xếp ngay trên trang. Bảng phân trang ở máy chủ thì đặt `sortable` và nhận `onSort`. */
  sort?: (row: T) => string | number | null | undefined;
  sortable?: boolean;
  right?: boolean;
}

interface Props<T> {
  columns: Column<T>[];
  query: { data?: unknown } & Loadable;
  rows: T[] | undefined;
  rowKey: (row: T) => string;
  /** Tên bảng cho trình đọc màn hình. */
  label: string;
  actions?: (row: T) => React.ReactNode;
  empty: { title: string; hint?: string; action?: React.ReactNode };
  filtered?: boolean;
  onClear?: () => void;
  paging?: { page: number; pages: number; total: number; onPage: (page: number) => void };
  /** Cột đang sắp ở máy chủ, có dấu trừ là từ lớn tới nhỏ. */
  sorted?: string;
  onSort?: (value: string) => void;
}

/** Bảng dùng chung: tiêu đề dính, sắp xếp, phân trang, đủ ba trạng thái. Chỗ hẹp thì mỗi dòng thành một thẻ. */
export function DataTable<T>({ columns, query, rows, rowKey, label, actions, empty, filtered, onClear, paging, sorted, onSort }: Props<T>) {
  const t = useTranslations("common");
  const [local, setLocal] = React.useState("");
  const current = onSort ? (sorted ?? "") : local;
  const key = current.replace(/^-/, ""), down = current.startsWith("-");

  const shown = React.useMemo(() => {
    const by = onSort ? undefined : columns.find((c) => c.key === key)?.sort;
    if (!rows || !by) return rows;
    return [...rows].sort((a, b) => {
      const x = by(a), y = by(b);
      if (x == null || y == null) return x == null ? (y == null ? 0 : 1) : -1;
      return (typeof x === "number" && typeof y === "number" ? x - y : String(x).localeCompare(String(y), "vi")) * (down ? -1 : 1);
    });
  }, [rows, columns, key, down, onSort]);

  // Xóa dòng cuối cùng của trang cuối, hoặc mở link cũ: lùi về trang còn dữ liệu thay vì báo trống
  const past = !!paging && paging.total > 0 && paging.page > paging.pages && !query.isFetching;
  React.useEffect(() => { if (past) paging.onPage(Math.max(1, paging.pages)); });

  if (past) return <Loading rows={6} />;
  if (!shown) return query.error ? <LoadError query={query} /> : <Loading rows={6} />;
  if (shown.length === 0) {
    return filtered
      ? <EmptyState title={t("emptyFiltered")} action={onClear && <Button variant="outline" onClick={onClear}>{t("clearFilters")}</Button>} />
      : <EmptyState {...empty} />;
  }

  const sortTo = (c: string) => (onSort ?? setLocal)(key !== c ? c : down ? "" : `-${c}`);
  return (
    <div className="@container">
      <table aria-label={label} className="hidden w-full border-separate border-spacing-0 text-left text-sm @2xl:table">
        <thead>
          <tr>
            {columns.map((c) => (
              <th key={c.key} scope="col" aria-sort={key === c.key ? (down ? "descending" : "ascending") : undefined}
                className={cn("sticky top-0 z-10 border-b-2 border-[var(--border-subtle)] bg-[var(--bg-surface)] px-2 py-2.5 text-[13px] font-bold text-[var(--web-soft)] first:pl-0", c.right && "text-right")}>
                {c.sort || c.sortable ? (
                  <button type="button" onClick={() => sortTo(c.key)} aria-label={t("sortBy", { column: c.header })} className="inline-flex items-center gap-1 rounded hover:text-[var(--text-primary)]">
                    {c.header}
                    {key === c.key && (down ? <ArrowDown className="h-3.5 w-3.5" aria-hidden /> : <ArrowUp className="h-3.5 w-3.5" aria-hidden />)}
                  </button>
                ) : c.header}
              </th>
            ))}
            {actions && <th scope="col" className="sticky top-0 z-10 border-b-2 border-[var(--border-subtle)] bg-[var(--bg-surface)]"><span className="sr-only">{t("more")}</span></th>}
          </tr>
        </thead>
        <tbody className={cn(query.isFetching && "opacity-70")}>
          {shown.map((row) => (
            <tr key={rowKey(row)} className="hover:bg-[var(--bg-surface-hover)]">
              {columns.map((c) => (
                <td key={c.key} className={cn("border-b border-[var(--border-subtle)] px-2 py-2.5 align-middle first:pl-0", c.right && "text-right tabular-nums")}>{c.cell(row)}</td>
              ))}
              {actions && <td className="border-b border-[var(--border-subtle)] py-1 text-right"><div className="flex items-center justify-end gap-1">{actions(row)}</div></td>}
            </tr>
          ))}
        </tbody>
      </table>

      <ul aria-label={label} className="divide-y-2 divide-[var(--border-subtle)] @2xl:hidden">
        {shown.map((row) => (
          <li key={rowKey(row)} className="space-y-1.5 py-3 first:pt-0">
            <div className="flex items-start gap-2">
              <div className="min-w-0 flex-1 break-words">{columns[0]!.cell(row)}</div>
              {actions && <div className="flex max-w-[55%] shrink-0 items-center gap-1 text-right">{actions(row)}</div>}
            </div>
            <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
              {columns.slice(1).map((c) => (
                <React.Fragment key={c.key}>
                  <dt className="text-[var(--web-soft)]">{c.header}</dt>
                  <dd className="min-w-0 break-words text-right">{c.cell(row)}</dd>
                </React.Fragment>
              ))}
            </dl>
          </li>
        ))}
      </ul>

      {paging && (paging.pages > 1 || paging.total > 0) && (
        <nav aria-label={label} className="mt-4 flex flex-wrap items-center justify-between gap-3 text-sm text-[var(--web-soft)]">
          <span>{t("total", { count: paging.total })}</span>
          {paging.pages > 1 && (
            <span className="flex items-center gap-2">
              <Button variant="outline" size="sm" aria-label={t("prev")} disabled={paging.page <= 1} onClick={() => paging.onPage(paging.page - 1)}><ChevronLeft className="h-4 w-4" aria-hidden /></Button>
              {t("page", { page: paging.page, total: paging.pages })}
              <Button variant="outline" size="sm" aria-label={t("next")} disabled={paging.page >= paging.pages} onClick={() => paging.onPage(paging.page + 1)}><ChevronRight className="h-4 w-4" aria-hidden /></Button>
            </span>
          )}
        </nav>
      )}
    </div>
  );
}
