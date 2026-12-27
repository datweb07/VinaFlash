import { expect, type Cookie, type Page } from "@playwright/test";

export const BASE_URL = process.env.ADMIN_BASE_URL ?? "http://localhost:3000";
export const author = { email: process.env.ADMIN_EMAIL ?? "", password: process.env.ADMIN_PASSWORD ?? "" };
export const reviewer = { email: process.env.ADMIN2_EMAIL ?? "", password: process.env.ADMIN2_PASSWORD ?? "" };

const signedIn = new Map<string, Cookie[]>();

/** Mỗi tài khoản chỉ đăng nhập bằng form một lần, các bài sau dùng lại phiên đó: API giới hạn số lần đăng nhập mỗi phút. */
export async function login(page: Page, who: { email: string; password: string }) {
  const kept = signedIn.get(who.email);
  if (kept) {
    await page.context().addCookies(kept);
    await page.goto(`${BASE_URL}/admin`);
    return;
  }
  await page.goto(`${BASE_URL}/login`);
  await page.getByLabel(/email/i).fill(who.email);
  await page.getByLabel("Mật khẩu", { exact: true }).fill(who.password);
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await expect(page).toHaveURL(/\/admin/, { timeout: 30_000 });
  await page.waitForLoadState();
  signedIn.set(who.email, (await page.context().cookies()).filter((c) => c.name.startsWith("vf_admin_")));
}

/** Gom lỗi của chính trang này. Ảnh thử trong kho tệp trỏ tới nơi không có thật nên không tính. */
export function collectErrors(page: Page) {
  const errors: string[] = [];
  page.on("pageerror", (e) => errors.push(e.message));
  page.on("console", (m) => { if (m.type() === "error" && (!m.location().url || m.location().url.startsWith(BASE_URL))) errors.push(`${m.text()} ${m.location().url}`); });
  return errors;
}

/** Mọi trang quản trị, không kèm tiền tố ngôn ngữ. */
export const ADMIN_PAGES = ["", "/users", "/content", "/workflow", "/events", "/economy", "/payments", "/plans", "/moderation", "/campaigns", "/support",
  "/media", "/achievements", "/audit-logs", "/health", "/releases", "/features", "/ai-tutor", "/settings"].map((p) => `/admin${p}`);
