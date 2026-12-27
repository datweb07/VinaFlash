/** Luật đường dẫn, tách khỏi middleware để kiểm thử được. Không nhập thư viện nào. */

/** Các trang quản trị từng nằm ở gốc trước khi có /admin. */
export const OLD_ADMIN_PATHS = ["users", "content", "workflow", "events", "economy", "payments", "plans", "moderation",
  "campaigns", "support", "media", "achievements", "audit-logs", "health"] as const;

export const LANGUAGE_COOKIE = "vf_lang";

export function splitLocale(pathname: string): { locale: "vi" | "en"; path: string } {
  return pathname === "/en" || pathname.startsWith("/en/")
    ? { locale: "en", path: pathname.slice(3) || "/" }
    : { locale: "vi", path: pathname };
}

export const withLocale = (locale: "vi" | "en", path: string) => (locale === "en" ? (path === "/" ? "/en" : `/en${path}`) : path);

const under = (path: string, root: string) => path === root || path.startsWith(`${root}/`);

/** Đường dẫn mới của một đường dẫn cũ, giữ nguyên phần đuôi. Không phải đường cũ thì trả null. */
export function movedTo(pathname: string): string | null {
  const { locale, path } = splitLocale(pathname);
  if (path === "/about" || path === "/about/") return withLocale(locale, "/");
  return OLD_ADMIN_PATHS.some((p) => under(path, `/${p}`)) ? withLocale(locale, `/admin${path}`) : null;
}

export const isAdminPath = (path: string) => under(path, "/admin");

/** Nơi trở lại sau khi đăng nhập. Chỉ nhận trang quản trị của chính web này, còn lại bỏ để không bị lợi dụng dẫn sang web lạ. */
export function safeNext(next: string | null | undefined): string | null {
  if (!next || !/^\/(en\/)?admin(?=$|[/?#])/.test(next) || /[\\\s]|\/\//.test(next.split(/[?#]/)[0]!)) return null;
  try {
    const url = new URL(next, "https://vinaflash.invalid");
    return url.origin === "https://vinaflash.invalid" && isAdminPath(splitLocale(url.pathname).path) ? url.pathname + url.search + url.hash : null;
  } catch {
    return null;
  }
}
