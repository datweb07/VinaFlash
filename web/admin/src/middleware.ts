import createMiddleware from "next-intl/middleware";
import { NextResponse, type NextRequest } from "next/server";
import { routing } from "@/i18n/routing";
import { isAdminPath, LANGUAGE_COOKIE, movedTo, splitLocale, withLocale } from "@/lib/paths";

const intl = createMiddleware(routing);

/** Thứ tự: đường dẫn cũ, đăng nhập cho trang quản trị, rồi mới tới ngôn ngữ. */
export function middleware(request: NextRequest) {
  const { pathname, search } = request.nextUrl;
  const go = (path: string, status: 307 | 308 = 307) => NextResponse.redirect(new URL(path + search, request.url), status);

  const moved = movedTo(pathname);
  if (moved) return go(moved, 308);

  const { locale, path } = splitLocale(pathname);
  const admin = isAdminPath(path);

  // Lần trước chọn tiếng Anh thì địa chỉ không có /en vẫn mở bản tiếng Anh. Chỉ hai nơi này, trang công khai luôn theo địa chỉ.
  const english = locale === "vi" && request.cookies.get(LANGUAGE_COOKIE)?.value === "en";
  if (english && (admin || path === "/login")) return go(withLocale("en", path));

  if (admin && !request.cookies.get("vf_admin_access")?.value && !request.cookies.get("vf_admin_refresh")?.value) {
    const login = new URL(withLocale(locale, "/login"), request.url);
    login.searchParams.set("next", pathname + search);
    return NextResponse.redirect(login);
  }

  return intl(request);
}

export const config = { matcher: ["/((?!api/|_next/|_vercel|.*\\..*).*)"] };
