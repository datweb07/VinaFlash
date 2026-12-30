"use client";

import { useEffect, useRef, useState } from "react";
import { useTranslations } from "next-intl";
import { Play } from "lucide-react";

/** Từ cỡ này trở lên dùng bản ngang, nhỏ hơn dùng bản dọc. Khớp với các lớp `sm:` bên dưới. */
const WIDE = "(min-width: 640px)";
const BOX = "aspect-[9/16] w-full rounded-3xl border-2 border-[var(--border-subtle)] bg-[#fdfdfd] sm:aspect-video";

/**
 * Video giới thiệu. Mở trang chỉ tải ảnh bìa; bấm mới tải đúng một bản video hợp với màn hình.
 * Tệp nằm ở public/video, dựng bằng tools/video/build.py.
 */
export function IntroVideo() {
  const t = useTranslations("site.home.video");
  const [file, setFile] = useState<"ngang" | "doc" | null>(null);
  const [failed, setFailed] = useState(false);
  const video = useRef<HTMLVideoElement>(null);

  // Nút vừa bấm biến mất nên chuyển tiêu điểm sang video, người dùng bàn phím bấm cách là dừng được
  useEffect(() => { if (file) video.current?.focus({ preventScroll: true }); }, [file]);

  if (file) {
    return (
      <video ref={video} src={`/video/${file}.mp4`} poster={`/video/${file}.webp`} controls autoPlay playsInline tabIndex={0} aria-label={t("label")}
        onError={() => { setFailed(true); setFile(null); }} className={BOX} />
    );
  }
  return (
    <>
      <button type="button" onClick={() => { setFailed(false); setFile(window.matchMedia(WIDE).matches ? "ngang" : "doc"); }} className={`group relative block overflow-hidden ${BOX}`}>
        <picture>
          <source media={WIDE} srcSet="/video/ngang.webp" width={1280} height={720} />
          <img src="/video/doc.webp" alt="" width={720} height={1280} loading="lazy" decoding="async" className="h-full w-full object-cover" />
        </picture>
        <span className="absolute inset-x-0 bottom-[7%] mx-auto flex w-fit items-center gap-3 rounded-2xl bg-[var(--web-primary)] px-6 py-3.5 text-lg font-extrabold text-white shadow-[0_4px_0_var(--web-primary-shadow)] transition-[transform,box-shadow] group-hover:bg-[var(--web-primary-hover,var(--web-primary))] group-active:translate-y-1 group-active:shadow-none">
          <Play className="h-6 w-6 fill-current" aria-hidden />{t("play")}
        </span>
      </button>
      <p role="status" className={failed ? "mt-3 text-center font-bold" : undefined}>{failed && t("failed")}</p>
    </>
  );
}
