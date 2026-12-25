"use client";

import * as React from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Copy, Trash2, Upload } from "lucide-react";
import { toast } from "sonner";
import { ApiError, apiFetch } from "@/lib/api-client";
import type { MediaAsset, PagedResult, PresignMediaResponse } from "@/lib/types";
import { formatBytes, formatDateTime } from "@/lib/utils";
import {
  Badge,
  Button,
  EmptyState,
  ErrorBanner,
  Skeleton,
  SurfaceCard,
} from "@/components/ui/primitives";

export default function MediaPage() {
  const qc = useQueryClient();
  const [uploading, setUploading] = React.useState(false);

  const mediaQuery = useQuery({
    queryKey: ["admin-media"],
    queryFn: () => apiFetch<PagedResult<MediaAsset>>("/api/admin/media?page=1&pageSize=30"),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => apiFetch(`/api/admin/media/${id}`, { method: "DELETE" }),
    onSuccess: () => {
      toast.success("Đã xóa tệp media.");
      qc.invalidateQueries({ queryKey: ["admin-media"] });
    },
    onError: (e: Error) => toast.error(e.message),
  });

  async function handleFileSelect(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    setUploading(true);
    try {
      const presign = await apiFetch<PresignMediaResponse>("/api/admin/media/presign", {
        method: "POST",
        body: JSON.stringify({
          fileName: file.name,
          contentType: file.type || "application/octet-stream",
          sizeBytes: file.size,
        }),
      });

      if (presign.storageProvider !== "CloudflareR2") {
        // Đi qua máy chủ: máy dev lưu tại chỗ, Cloudinary cần máy chủ ký. Vercel giới hạn mỗi lần gửi 4,5 MB.
        if (presign.storageProvider === "Cloudinary" && file.size > 4.4 * 1024 * 1024) {
          throw new ApiError("Tệp lớn hơn 4,4 MB cần lưu ở Cloudflare R2. Hãy thu nhỏ tệp hoặc đổi nơi lưu.", 413);
        }
        const route = presign.storageProvider === "Cloudinary" ? "upload" : "local-upload";
        await apiFetch(`/api/admin/media/${route}/${presign.assetId}`, {
          method: "PUT",
          headers: { "Content-Type": file.type || "application/octet-stream" },
          body: await file.arrayBuffer(),
        });
      } else {
        // Upload thẳng lên Cloudflare R2 bằng Presigned PUT URL
        const putRes = await fetch(presign.uploadUrl, {
          method: "PUT",
          headers: { "Content-Type": file.type },
          body: file,
        });
        if (!putRes.ok) throw new Error("Chưa tải tệp lên được. Bạn thử lại nhé.");
      }

      toast.success(`Đã tải lên ${file.name}.`);
      qc.invalidateQueries({ queryKey: ["admin-media"] });
    } catch (err) {
      console.error(err);
      toast.error(err instanceof ApiError ? err.message : "Chưa tải tệp lên được. Bạn thử lại nhé.");
    } finally {
      setUploading(false);
      e.target.value = "";
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-semibold">Thư viện Media</h1>
          <p className="text-sm text-[var(--text-secondary)]">
            Upload hình ảnh (≤ 5 MB) và âm thanh (≤ 15 MB).
          </p>
        </div>

        <label className="inline-flex h-10 cursor-pointer items-center gap-2 rounded-full bg-[var(--accent-primary)] px-4 text-sm font-medium text-[var(--accent-on-primary)] hover:opacity-90">
          <Upload className="h-4 w-4" />
          <span>{uploading ? "Đang tải lên..." : "Tải tệp lên"}</span>
          <input
            type="file"
            accept="image/jpeg,image/png,image/webp,audio/mpeg,audio/mp4,audio/wav,audio/ogg"
            disabled={uploading}
            className="hidden"
            onChange={handleFileSelect}
          />
        </label>
      </div>

      {mediaQuery.isError && <ErrorBanner message={(mediaQuery.error as Error).message} />}

      {mediaQuery.isLoading ? (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {[1, 2, 3, 4].map((i) => (
            <Skeleton key={i} className="h-48" />
          ))}
        </div>
      ) : !mediaQuery.data?.items.length ? (
        <EmptyState
          title="Chưa có tệp media nào"
          description="Tải lên ảnh minh họa hoặc file audio để gắn vào bài tập."
        />
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {mediaQuery.data.items.map((item) => {
            const isImage = item.contentType.startsWith("image/");
            return (
              <SurfaceCard key={item.id} className="p-3 space-y-2.5">
                <div className="flex h-32 items-center justify-center overflow-hidden rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-canvas)]">
                  {isImage ? (
                    // eslint-disable-next-line @next/next/no-img-element
                    <img
                      src={item.url}
                      alt={item.storageKey}
                      className="h-full w-full object-cover"
                    />
                  ) : (
                    <Badge tone="accent">{item.contentType}</Badge>
                  )}
                </div>

                <div className="space-y-1">
                  <p className="truncate text-xs font-medium">{item.storageKey.split("/").pop()}</p>
                  <p className="text-[11px] text-[var(--text-secondary)]">
                    {formatBytes(item.sizeBytes)} • {formatDateTime(item.createdAt)}
                  </p>
                </div>

                <div className="flex justify-between gap-2">
                  <Button
                    size="sm"
                    variant="outlined"
                    className="flex-1"
                    onClick={() => {
                      navigator.clipboard.writeText(item.url);
                      toast.success("Đã sao chép URL.");
                    }}
                  >
                    <Copy className="h-3.5 w-3.5" /> Copy URL
                  </Button>
                  <Button
                    size="sm"
                    variant="danger"
                    onClick={() => deleteMutation.mutate(item.id)}
                    aria-label="Xóa"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                  </Button>
                </div>
              </SurfaceCard>
            );
          })}
        </div>
      )}
    </div>
  );
}
