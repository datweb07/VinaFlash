import type { Metadata } from "next";
import { withLocale } from "./paths";

/** Trang công khai có mặt trong sitemap. */
export const PUBLIC_PATHS = ["/", "/download", "/contact", "/feedback", "/privacy", "/terms", "/refund", "/delete-account"] as const;

export const languagesOf = (path: string) => ({ vi: withLocale("vi", path), en: withLocale("en", path), "x-default": withLocale("vi", path) });

export function pageMeta(locale: "vi" | "en", path: string, title: string, description: string): Metadata {
  const full = title.includes("VinaFlash") ? title : `${title} - VinaFlash`;
  const image = { url: `/share/${locale}.png`, width: 1200, height: 630, alt: "VinaFlash" };
  return {
    title: full, description,
    alternates: { canonical: withLocale(locale, path), languages: languagesOf(path) },
    openGraph: { type: "website", siteName: "VinaFlash", title: full, description, url: withLocale(locale, path), locale: locale === "vi" ? "vi_VN" : "en_US", images: [image] },
    twitter: { card: "summary_large_image", title: full, description, images: [image.url] },
  };
}
