"use client";

import { useEffect, useState } from "react";
import { useTranslations } from "next-intl";
import { Check, Copy, Download } from "lucide-react";
import { TabPanel, Tabs } from "@/components/ui/tabs";
import type { PublicPlatform, SiteFile } from "@/lib/platforms";
import { textLink, thick } from "./button";

export interface PlatformView {
  platform: PublicPlatform;
  /** Dòng nhỏ dưới nút: phiên bản, ngày, dung lượng, hệ điều hành cần có. Máy chủ ghép sẵn theo ngôn ngữ. */
  facts: string;
  files: SiteFile[]; stores: { name: string; link: string }[]; note: string | null; endsOn: string | null;
}

/** Tệp chính của một hệ máy. Android có thêm tệp cho máy đời cũ, không để làm nút chính. */
const mainFile = (files: SiteFile[]) => files.find((f) => !/android-universal/i.test(f.name)) ?? files[0];

/** iPad tự nhận là Mac, chỉ khác ở chỗ có màn hình cảm ứng nên phải hỏi ngay trên máy. */
function useMine(guess: PublicPlatform) {
  const [mine, setMine] = useState(guess);
  useEffect(() => { if (guess === "macos" && navigator.maxTouchPoints > 1) setMine("ios"); }, [guess]);
  return [mine, setMine] as const;
}

function FileDetails({ file }: { file: SiteFile }) {
  const t = useTranslations("site.download");
  const [copied, setCopied] = useState(false);
  return (
    <dl className="space-y-1 rounded-2xl bg-[var(--bg-surface-hover)] p-4 text-sm">
      <dt className="font-bold">{t("fileName")}</dt>
      <dd className="break-all">{file.name}</dd>
      {file.sha256 && (
        <>
          <dt className="pt-2 font-bold">{t("sha")}</dt>
          <dd className="break-all font-mono text-[13px]">{file.sha256}</dd>
          <dd className="pt-2">
            <button type="button" onClick={() => void navigator.clipboard.writeText(file.sha256!).then(() => setCopied(true), () => setCopied(false))}
              className="inline-flex items-center gap-2 rounded-xl border-2 border-[var(--border-subtle)] bg-[var(--bg-surface)] px-3 py-1.5 font-bold hover:bg-[var(--bg-surface-hover)]">
              {copied ? <Check className="h-4 w-4" aria-hidden /> : <Copy className="h-4 w-4" aria-hidden />}<span role="status">{t(copied ? "copied" : "copy")}</span>
            </button>
          </dd>
        </>
      )}
    </dl>
  );
}

/** Nút lớn cho đúng máy đang xem, các hệ khác nằm nhỏ bên dưới. Bấm hệ khác thì phần trên đổi theo. */
export function DownloadPanel({ views, guess }: { views: PlatformView[]; guess: PublicPlatform }) {
  const t = useTranslations("site.download");
  const [mine, setMine] = useMine(guess);
  const view = views.find((v) => v.platform === mine);
  const file = view && mainFile(view.files);
  const others = views.filter((v) => v.platform !== mine && (v.files.length > 0 || v.stores.length > 0));
  return (
    <>
      <div className="rounded-3xl border-2 border-[var(--border-subtle)] p-5 sm:p-8" aria-live="polite">
        {view && (file || view.stores.length > 0) ? (
          <>
            {mine === "ios" && file && <p className="mb-4 max-w-[60ch] font-bold">{t("iosNote")}</p>}
            <div className="flex flex-wrap items-center gap-4">
              {file && <a href={file.url} className={thick("green", "px-8 py-4 text-lg")}><Download className="h-6 w-6" aria-hidden />{t(`get.${mine}`)}</a>}
              {view.stores.map((s) => <a key={s.link} href={s.link} className={thick("plain", "px-8 py-4 text-lg")}>{t("store", { name: s.name })}</a>)}
            </div>
            <p className="mt-5 text-[var(--web-soft)]">{view.facts}</p>
            {view.note && <p className="mt-2 font-bold">{view.note}</p>}
            {view.endsOn && <p className="mt-2 font-bold">{view.endsOn}</p>}
            {view.files.filter((f) => f !== file).map((f) => <p key={f.name} className="mt-2"><a href={f.url} className={textLink}>{t("universal")}</a></p>)}
            {file && (
              <details className="mt-4">
                <summary className="w-fit font-bold">{t("file")}</summary>
                <div className="mt-3 space-y-3">{view.files.map((f) => <FileDetails key={f.name} file={f} />)}</div>
              </details>
            )}
          </>
        ) : <p className="font-bold">{t("missing", { system: t(`name.${mine}`) })}</p>}
      </div>
      {others.length > 0 && (
        <div className="flex flex-wrap items-center gap-x-3 gap-y-3">
          <p className="mr-1 font-bold">{t("others")}</p>
          {others.map((v) => <button key={v.platform} type="button" onClick={() => setMine(v.platform)} className="rounded-xl border-2 border-[var(--border-subtle)] px-4 py-2 font-bold hover:bg-[var(--bg-surface-hover)]">{t(`name.${v.platform}`)}</button>)}
        </div>
      )}
    </>
  );
}

/** Hướng dẫn cài theo tab, mở sẵn tab hợp với máy đang xem. */
export function GuideTabs({ guides, guess }: { guides: { platform: PublicPlatform; body: React.ReactNode }[]; guess: PublicPlatform }) {
  const t = useTranslations("site.download");
  const [mine, setMine] = useMine(guess);
  const open = guides.find((g) => g.platform === mine) ?? guides[0]!;
  return (
    <>
      <Tabs id="guide" label={t("guide.pick")} value={open.platform} onChange={setMine} items={guides.map((g) => ({ key: g.platform, label: t(`name.${g.platform}`) }))} />
      <TabPanel id="guide" value={open.platform} className="space-y-5 pt-6">{open.body}</TabPanel>
    </>
  );
}
