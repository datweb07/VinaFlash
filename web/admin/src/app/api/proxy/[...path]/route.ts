import { cookies } from "next/headers";
import { NextResponse } from "next/server";
import {
  ACCESS_TOKEN_COOKIE,
  clearAuthCookies,
  getBackendApiBaseUrl,
  REFRESH_TOKEN_COOKIE,
  setAuthCookies,
} from "@/lib/auth-cookies";
import type { AuthResponse } from "@/lib/types";

/** Máy chủ miễn phí cần tới gần một phút để thức dậy. */
export const maxDuration = 60;

type Session = { access: string; refresh: string } | null;

/**
 * Một trang gọi nhiều API cùng lúc. Nếu mỗi yêu cầu tự đổi mã bằng cùng một mã làm mới, máy chủ coi là mã bị lộ
 * và đăng xuất mọi thiết bị. Các yêu cầu cùng mã vì vậy dùng chung một lần đổi.
 */
const refreshing = new Map<string, Promise<Session>>();

async function askForSession(refreshToken: string): Promise<Session> {
  const res = await fetch(`${getBackendApiBaseUrl()}/api/auth/refresh`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ refreshToken }),
    cache: "no-store",
  });
  // Chỉ khi máy chủ nói rõ mã làm mới không dùng được mới là hết phiên. Máy chủ trục trặc hay đang giới hạn số lần gọi
  // (429, các máy của Vercel dùng chung địa chỉ mạng) thì báo lỗi để thử lại, đừng đăng xuất
  if ([400, 401, 403].includes(res.status)) return null;
  if (!res.ok) throw new Error(`refresh unavailable (${res.status})`);
  const auth = (await res.json()) as AuthResponse;
  return auth.user.roles?.includes("Admin") ? { access: auth.accessToken, refresh: auth.refreshToken } : null;
}

async function tryRefresh(refreshToken: string): Promise<string | null> {
  let pending = refreshing.get(refreshToken);
  if (!pending) {
    pending = askForSession(refreshToken);
    refreshing.set(refreshToken, pending);
    pending.then(() => setTimeout(() => refreshing.delete(refreshToken), 30_000), () => refreshing.delete(refreshToken));
  }
  const session = await pending;
  if (!session) await clearAuthCookies();
  else await setAuthCookies(session.access, session.refresh);
  return session?.access ?? null;
}

const unreachable = () => NextResponse.json({ title: "SERVER_UNREACHABLE" }, { status: 502 });

async function handleProxy(request: Request, context: { params: Promise<{ path: string[] }> }) {
  try {
    return await forwardToApi(request, context);
  } catch (error) {
    console.error("proxy", error instanceof Error ? error.message : error);
    return unreachable();
  }
}

async function forwardToApi(request: Request, context: { params: Promise<{ path: string[] }> }) {
  const { path } = await context.params;
  const cookieStore = await cookies();
  let accessToken = cookieStore.get(ACCESS_TOKEN_COOKIE)?.value;
  const refreshToken = cookieStore.get(REFRESH_TOKEN_COOKIE)?.value;

  const incomingUrl = new URL(request.url);
  const targetPath = path.join("/");
  const targetUrl = `${getBackendApiBaseUrl()}/${targetPath}${incomingUrl.search}`;

  if (!accessToken && refreshToken) {
    accessToken = (await tryRefresh(refreshToken)) ?? undefined;
  }

  const bodyBytes =
    request.method !== "GET" && request.method !== "HEAD"
      ? await request.arrayBuffer()
      : undefined;

  const forward = async (token?: string) => {
    const headers = new Headers();
    const contentType = request.headers.get("content-type");
    if (contentType) headers.set("content-type", contentType);
    if (token) headers.set("authorization", `Bearer ${token}`);

    return fetch(targetUrl, {
      method: request.method,
      headers,
      body: bodyBytes && bodyBytes.byteLength > 0 ? bodyBytes : undefined,
      cache: "no-store",
    });
  };

  let backendRes = await forward(accessToken);

  // Tự động refresh token nếu hết hạn (401)
  if (backendRes.status === 401 && refreshToken) {
    const newAccess = await tryRefresh(refreshToken);
    if (newAccess) {
      backendRes = await forward(newAccess);
    }
  }

  if (backendRes.status === 204) {
    return new NextResponse(null, { status: 204 });
  }

  const resHeaders = new Headers();
  const resContentType = backendRes.headers.get("content-type");
  if (resContentType) resHeaders.set("content-type", resContentType);
  const attachment = backendRes.headers.get("content-disposition");
  if (attachment) resHeaders.set("content-disposition", attachment);

  const responseBuffer = await backendRes.arrayBuffer();
  return new NextResponse(responseBuffer, {
    status: backendRes.status,
    headers: resHeaders,
  });
}

export const GET = handleProxy;
export const POST = handleProxy;
export const PUT = handleProxy;
export const PATCH = handleProxy;
export const DELETE = handleProxy;
