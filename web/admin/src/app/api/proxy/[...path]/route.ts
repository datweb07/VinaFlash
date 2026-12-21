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

async function tryRefresh(refreshToken: string): Promise<string | null> {
  const res = await fetch(`${getBackendApiBaseUrl()}/api/auth/refresh`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ refreshToken }),
    cache: "no-store",
  });

  if (!res.ok) {
    await clearAuthCookies();
    return null;
  }

  const auth = (await res.json()) as AuthResponse;
  if (!auth.user.roles?.includes("Admin")) {
    await clearAuthCookies();
    return null;
  }

  await setAuthCookies(auth.accessToken, auth.refreshToken);
  return auth.accessToken;
}

async function handleProxy(
  request: Request,
  context: { params: Promise<{ path: string[] }> }
) {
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
