/**
 * Kiểm thử nhanh trang quản trị (Playwright).
 *
 * Cách chạy (sau khi bật API + web/admin):
 *   ADMIN_EMAIL=... ADMIN_PASSWORD=... npx playwright test web/admin/e2e/admin-smoke.spec.ts
 */
import { test, expect } from "@playwright/test";
import { author, BASE_URL, login } from "./dung-chung";

test.describe("VinaFlash Admin 2.0 Smoke E2E", () => {
  test("redirects unauthenticated user to /login", async ({ page }) => {
    await page.goto(`${BASE_URL}/admin/economy`);
    await expect(page).toHaveURL(/\/login/);
  });

  test("logs in via BFF httpOnly cookie and loads Admin 2.0 modules without console errors", async ({ page }) => {
    test.skip(!author.email || !author.password, "Set ADMIN_EMAIL and ADMIN_PASSWORD to run authenticated E2E.");
    const errors: string[] = [];
    page.on("pageerror", (err) => errors.push(err.message));

    await login(page, author);
    expect(await page.evaluate(() => document.cookie)).not.toContain("vf_admin_access");
    for (const route of ["/events", "/economy", "/moderation", "/campaigns", "/workflow", "/support"]) {
      await page.goto(`${BASE_URL}/admin${route}`);
      await expect(page.locator("h1").first()).toBeVisible();
    }
    expect(errors).toEqual([]);
  });
});
