/** Cấu hình của các trang công khai. Đọc lúc có người mở trang, thiếu thì phần đó tự ẩn. */
export const GITHUB_REPO = "datweb07/VinaFlash";
export const contactEmail = () => process.env.CONTACT_EMAIL?.trim() || null;
export const turnstileSiteKey = () => process.env.NEXT_PUBLIC_TURNSTILE_SITE_KEY?.trim() || null;
export const analyticsToken = () => process.env.CF_ANALYTICS_TOKEN?.trim() || null;
export const publicApiUrl = () => (process.env.VINAFLASH_API_URL ?? "http://localhost:8080").replace(/\/+$/, "");
