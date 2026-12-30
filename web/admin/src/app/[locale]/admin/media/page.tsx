"use client";

import * as React from "react";
import { useQuery } from "@tanstack/react-query";
import { FileAudio } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { PageHead } from "@/components/admin/shell-parts";
import { QueryView } from "@/components/ui/data-table";
import { useAct, useAsk } from "@/components/ui/dialog";
import { Button, EmptyState } from "@/components/ui/primitives";
import { RowMenu } from "@/components/ui/row-menu";
import { ApiError, apiFetch, sendJson } from "@/lib/api-client";
import { useFmt } from "@/lib/format";
import type { MediaAsset, PagedResult, PresignMediaResponse } from "@/lib/types";
import { useUrlState } from "@/lib/use-url-state";

/** Vercel giới hạn mỗi lần gửi 4,5 MB, nên tệp phải đi qua máy chủ thì không quá mức này. */
const THROUGH_SERVER_LIMIT = 4.4 * 1024 * 1024;

async function upload(file: File) {
  const type = file.type || "application/octet-stream";
  const target = await sendJson<PresignMediaResponse>("api/admin/media/presign", "POST", { fileName: file.name, contentType: type, sizeBytes: file.size });
  if (target.storageProvider === "CloudflareR2") {
    const res = await fetch(target.uploadUrl, { method: "PUT", headers: { "Content-Type": type }, body: file });
    if (!res.ok) throw new ApiError("MEDIA_REJECTED", res.status);
    return;
  }
  if (target.storageProvider === "Cloudinary" && file.size > THROUGH_SERVER_LIMIT) throw new ApiError("MEDIA_TOO_LARGE", 413);
  await apiFetch(`api/admin/media/${target.storageProvider === "Cloudinary" ? "upload" : "local-upload"}/${target.assetId}`, { method: "PUT", headers: { "Content-Type": type }, body: await file.arrayBuffer() });
}

export default function MediaPage() {
  const t = useTranslations("admin.media");
  const common = useTranslations("common");
  const fmt = useFmt();
  const ask = useAsk();
  const { act, busy } = useAct();
  const { page, set } = useUrlState({});
  const picker = React.useRef<HTMLInputElement>(null);
  const query = useQuery({ queryKey: ["media", page], placeholderData: (old) => old, queryFn: () => apiFetch<PagedResult<MediaAsset>>(`api/admin/media?page=${page}&pageSize=24`) });
  const nameOf = (m: MediaAsset) => m.storageKey.split("/").pop() ?? m.storageKey;
  const pick = <Button size="sm" disabled={busy !== null} onClick={() => picker.current?.click()}>{t(busy ? "uploading" : "upload")}</Button>;
  const copy = async (m: MediaAsset) => { try { await navigator.clipboard.writeText(m.url); toast.success(t("copied")); } catch { toast.error(t("copyFailed")); } };
  const remove = (m: MediaAsset) => ask({
    title: t("deleteTitle", { name: nameOf(m) }), text: t("deleteText"), confirm: t("delete"), danger: true, done: t("deleted"), refresh: ["media"], run: () => sendJson(`api/admin/media/${m.id}`, "DELETE"),
  });
  return (
    <>
      <PageHead title={t("title")} hint={t("hint")} action={pick} />
      <input ref={picker} type="file" hidden aria-label={t("upload")} accept="image/jpeg,image/png,image/webp,audio/mpeg,audio/mp4,audio/wav,audio/ogg"
        onChange={(e) => { const file = e.target.files?.[0]; e.target.value = ""; if (file) void act("upload", () => upload(file), t("uploaded", { name: file.name }), ["media"]); }} />
      <QueryView query={query}>
        {(d) => d.items.length === 0 ? <EmptyState title={t("empty")} hint={t("emptyHint")} /> : (
          <>
            <ul className="grid grid-cols-[repeat(auto-fill,minmax(min(100%,190px),1fr))] gap-4">
              {d.items.map((m) => (
                <li key={m.id} className="min-w-0 overflow-hidden rounded-2xl border-2 border-[var(--border-subtle)]">
                  <div className="grid h-36 place-items-center bg-[var(--bg-surface-hover)]">
                    {m.contentType.startsWith("image/")
                      // eslint-disable-next-line @next/next/no-img-element
                      ? <img src={m.url} alt={nameOf(m)} loading="lazy" className="h-36 w-full object-contain" />
                      : <div className="w-full px-3 text-center"><FileAudio className="mx-auto mb-3 h-8 w-8 text-[var(--web-soft)]" aria-hidden /><audio controls preload="none" src={m.url} aria-label={nameOf(m)} className="h-9 w-full" /></div>}
                  </div>
                  <div className="flex items-start gap-1 p-3">
                    <div className="min-w-0 flex-1"><p className="truncate text-sm font-bold" title={nameOf(m)}>{nameOf(m)}</p><p className="text-[13px] text-[var(--web-soft)]">{fmt.bytes(m.sizeBytes)}, {fmt.date(m.createdAt)}</p></div>
                    <RowMenu name={nameOf(m)} items={[{ label: t("copy"), onSelect: () => void copy(m) }, { label: t("delete"), danger: true, onSelect: () => remove(m) }]} />
                  </div>
                </li>
              ))}
            </ul>
            {d.totalPages > 1 && (
              <nav aria-label={t("title")} className="flex items-center justify-end gap-3 text-sm">
                <Button size="sm" variant="outline" disabled={page <= 1} onClick={() => set({ page: page - 1 })}>{common("prev")}</Button>
                {common("page", { page: d.page, total: d.totalPages })}
                <Button size="sm" variant="outline" disabled={page >= d.totalPages} onClick={() => set({ page: page + 1 })}>{common("next")}</Button>
              </nav>
            )}
          </>
        )}
      </QueryView>
    </>
  );
}
