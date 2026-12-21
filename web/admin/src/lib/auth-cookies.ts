import { cookies } from "next/headers";

export const ACCESS_TOKEN_COOKIE = "vf_admin_access";
export const REFRESH_TOKEN_COOKIE = "vf_admin_refresh";

export function getBackendApiBaseUrl(): string {
  return (process.env.VINAFLASH_API_URL ?? "http://localhost:8080").replace(/\/+$/, "");
}

export async function setAuthCookies(accessToken: string, refreshToken: string) {
  const cookieStore = await cookies();
  const isProd = process.env.NODE_ENV === "production";

  cookieStore.set(ACCESS_TOKEN_COOKIE, accessToken, {
    httpOnly: true,
    secure: isProd,
    sameSite: "lax",
    path: "/",
    maxAge: 60 * 20, // 20 phút
  });

  cookieStore.set(REFRESH_TOKEN_COOKIE, refreshToken, {
    httpOnly: true,
    secure: isProd,
    sameSite: "lax",
    path: "/",
    maxAge: 60 * 60 * 24 * 14, // 14 ngày
  });
}

export async function clearAuthCookies() {
  const cookieStore = await cookies();
  cookieStore.delete(ACCESS_TOKEN_COOKIE);
  cookieStore.delete(REFRESH_TOKEN_COOKIE);
}
