import type { MetadataRoute } from "next";
import { siteUrl } from "@/lib/public-config";

/** Không chặn /admin ở đây: máy tìm kiếm phải mở được trang mới đọc thấy noindex. */
export default function robots(): MetadataRoute.Robots {
  return { rules: { userAgent: "*", allow: "/", disallow: "/api/" }, sitemap: `${siteUrl()}/sitemap.xml` };
}
