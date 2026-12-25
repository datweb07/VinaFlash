import { NextResponse } from "next/server";
import { getBackendApiBaseUrl, setAuthCookies } from "@/lib/auth-cookies";
import type { AuthResponse } from "@/lib/types";

export async function POST(request: Request) {
  try {
    const body = (await request.json()) as { email?: string; password?: string; humanToken?: string };
    const apiUrl = `${getBackendApiBaseUrl()}/api/auth/login`;

    const backendRes = await fetch(apiUrl, {
      method: "POST",
      // Luôn gửi tiêu đề này, kể cả khi rỗng: API đã bật chống bot thì mã rỗng bị từ chối
      headers: { "Content-Type": "application/json", "X-Turnstile-Token": body.humanToken ?? "" },
      body: JSON.stringify({ email: body.email, password: body.password }),
      cache: "no-store",
    });

    if (!backendRes.ok) {
      const errBody = await backendRes.json().catch(() => null);
      return NextResponse.json(
        { message: errBody?.detail ?? "Email hoặc mật khẩu không đúng." },
        { status: backendRes.status }
      );
    }

    const auth = (await backendRes.json()) as AuthResponse;

    // Bắt buộc kiểm tra role Admin phía BFF: tài khoản User thường bị từ chối rõ ràng
    if (!auth.user.roles?.includes("Admin")) {
      // Thu hồi refresh token vừa cấp cho tài khoản không phải Admin
      await fetch(`${getBackendApiBaseUrl()}/api/auth/logout`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          Authorization: `Bearer ${auth.accessToken}`,
        },
        body: JSON.stringify({ refreshToken: auth.refreshToken }),
      }).catch(() => {});

      return NextResponse.json(
        { message: "Tài khoản này không có quyền Quản trị viên (Admin). Truy cập bị từ chối." },
        { status: 403 }
      );
    }

    await setAuthCookies(auth.accessToken, auth.refreshToken);

    // Trình duyệt KHÔNG bao giờ nhận accessToken / refreshToken
    return NextResponse.json({ user: auth.user });
  } catch {
    return NextResponse.json(
      { message: "Không thể kết nối đến máy chủ API VinaFlash." },
      { status: 502 }
    );
  }
}
