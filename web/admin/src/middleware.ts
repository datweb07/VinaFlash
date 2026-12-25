import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";

const PUBLIC_PATHS = ["/about", "/download", "/terms", "/refund", "/contact", "/privacy", "/delete-account", "/feedback", "/login", "/api/auth/login", "/icon.png", "/apple-icon.png", "/logo.png"];
const STATIC_ASSET_REGEX = /\.(?:png|jpg|jpeg|gif|webp|svg|ico|woff|woff2|ttf|otf|css|js|map)$/i;

export function middleware(request: NextRequest) {
  const { pathname } = request.nextUrl;

  if (
    pathname.startsWith("/_next") ||
    pathname.startsWith("/favicon") ||
    STATIC_ASSET_REGEX.test(pathname) ||
    PUBLIC_PATHS.some((p) => pathname.startsWith(p)) ||
    pathname.startsWith("/api/")
  ) {
    return NextResponse.next();
  }

  const hasSession =
    Boolean(request.cookies.get("vf_admin_access")?.value) ||
    Boolean(request.cookies.get("vf_admin_refresh")?.value);

  if (!hasSession) {
    // Khách mở tên miền trống thì thấy trang giới thiệu, không phải màn đăng nhập quản trị
    if (pathname === "/") return NextResponse.redirect(new URL("/about", request.url));
    const loginUrl = new URL("/login", request.url);
    loginUrl.searchParams.set("next", pathname);
    return NextResponse.redirect(loginUrl);
  }

  return NextResponse.next();
}

export const config = {
  matcher: [
    "/((?!_next/static|_next/image|favicon\\.ico|icon\\.png|apple-icon\\.png|logo\\.png|.*\\.(?:png|jpg|jpeg|svg|ico|webp|gif)$).*)",
  ],
};
