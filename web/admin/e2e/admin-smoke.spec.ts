/**
 * VinaFlash Web Admin 2.0 E2E Smoke Spec (Playwright) — Giai đoạn 18
 *
 * Cách chạy (sau khi bật API + web/admin):
 *   ADMIN_EMAIL=admin@vinaflash.vn ADMIN_PASSWORD=... npx playwright test web/admin/e2e/admin-smoke.spec.ts
 */
import { test, expect } from "@playwright/test";

const BASE_URL = process.env.ADMIN_BASE_URL ?? "http://localhost:3000";
const ADMIN_EMAIL = process.env.ADMIN_EMAIL ?? "";
const ADMIN_PASSWORD = process.env.ADMIN_PASSWORD ?? "";

test.describe("VinaFlash Admin 2.0 Smoke E2E", () => {
  test("redirects unauthenticated user to /login", async ({ page }) => {
    await page.goto(`${BASE_URL}/economy`);
    await expect(page).toHaveURL(/\/login/);
  });

  test("logs in via BFF httpOnly cookie and loads Admin 2.0 modules without console errors", async ({
    page,
  }) => {
    test.skip(!ADMIN_EMAIL || !ADMIN_PASSWORD, "Set ADMIN_EMAIL and ADMIN_PASSWORD to run authenticated E2E.");

    const consoleErrors: string[] = [];
    page.on("pageerror", (err) => consoleErrors.push(err.message));

    await page.goto(`${BASE_URL}/login`);
    await page.getByLabel(/email/i).fill(ADMIN_EMAIL);
    await page.getByLabel(/mật khẩu|password/i).fill(ADMIN_PASSWORD);
    await page.getByRole("button", { name: /đăng nhập/i }).click();

    await expect(page).not.toHaveURL(/\/login/);

    const routes = [
      "/events",
      "/economy",
      "/moderation",
      "/campaigns",
      "/workflow",
      "/support",
    ];

    for (const route of routes) {
      await page.goto(`${BASE_URL}${route}`);
      await expect(page.locator("h1").first()).toBeVisible();
    }

    expect(consoleErrors).toEqual([]);
  });
});
