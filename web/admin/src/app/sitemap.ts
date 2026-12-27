import type { MetadataRoute } from "next";
import { withLocale } from "@/lib/paths";
import { siteUrl } from "@/lib/public-config";
import { languagesOf, PUBLIC_PATHS } from "@/lib/seo";

export default function sitemap(): MetadataRoute.Sitemap {
  const full = (path: string) => siteUrl() + (path === "/" ? "" : path);
  return PUBLIC_PATHS.flatMap((path) => (["vi", "en"] as const).map((locale) => ({
    url: full(withLocale(locale, path)),
    alternates: { languages: Object.fromEntries(Object.entries(languagesOf(path)).map(([k, v]) => [k, full(v)])) },
  })));
}
