/**
 * Luồng soạn → sửa → gửi duyệt → duyệt, làm bằng hai tài khoản quản trị.
 * Chỉ chạy với API và database ở máy vì có ghi dữ liệu. Khóa thử vẫn là bản nháp nên người học không thấy.
 *
 *   ADMIN_EMAIL, ADMIN_PASSWORD     người soạn
 *   ADMIN2_EMAIL, ADMIN2_PASSWORD   người duyệt (bắt buộc khác người soạn)
 */
import { test, expect, type Page } from "@playwright/test";

const BASE_URL = process.env.ADMIN_BASE_URL ?? "http://localhost:3000";
const author = { email: process.env.ADMIN_EMAIL ?? "", password: process.env.ADMIN_PASSWORD ?? "" };
const reviewer = { email: process.env.ADMIN2_EMAIL ?? "", password: process.env.ADMIN2_PASSWORD ?? "" };

async function login(page: Page, who: { email: string; password: string }) {
  await page.goto(`${BASE_URL}/login`);
  await page.getByLabel(/email/i).fill(who.email);
  await page.getByLabel(/mật khẩu/i).fill(who.password);
  await page.getByRole("button", { name: /đăng nhập/i }).click();
  await expect(page).not.toHaveURL(/\/login/, { timeout: 30_000 });
}

test("sai mật khẩu thì ở lại trang đăng nhập và báo lỗi", async ({ page }) => {
  await page.goto(`${BASE_URL}/login`);
  await page.getByLabel(/email/i).fill("khong-co@example.test");
  await page.getByLabel(/mật khẩu/i).fill("SaiMatKhau1");
  await page.getByRole("button", { name: /đăng nhập/i }).click();
  await expect(page.getByRole("button", { name: /đăng nhập/i })).toBeEnabled({ timeout: 30_000 });
  await expect(page).toHaveURL(/\/login/);
});

test("mọi trang quản trị mở được, không lỗi JavaScript", async ({ page }) => {
  test.skip(!author.email, "Cần ADMIN_EMAIL và ADMIN_PASSWORD.");
  test.setTimeout(240_000);
  const errors: string[] = [];
  page.on("pageerror", (e) => errors.push(e.message));
  page.on("response", (r) => {
    if (r.status() >= 400 && r.url().includes("/api/")) errors.push(`${r.status()} ${new URL(r.url()).pathname}`);
  });
  await login(page, author);
  for (const route of ["/", "/users", "/content", "/workflow", "/events", "/economy", "/moderation",
    "/campaigns", "/support", "/media", "/achievements", "/audit-logs", "/health"]) {
    await page.goto(`${BASE_URL}${route}`);
    await expect(page.locator("h1").first(), route).toBeVisible({ timeout: 30_000 });
    await page.waitForLoadState("networkidle");
  }
  expect(errors).toEqual([]);
});

test("soạn, sửa, gửi duyệt, người khác duyệt", async ({ browser }) => {
  test.skip(!author.email || !reviewer.email, "Cần hai tài khoản quản trị.");
  test.setTimeout(240_000);
  const slug = `e2e-${Date.now()}`;
  const lessonTitle = `Bài ${slug}`;

  const page = await (await browser.newContext()).newPage();
  await login(page, author);
  await page.goto(`${BASE_URL}/content`);
  // Tên chương và tên bài được hỏi bằng hộp thoại của trình duyệt
  page.on("dialog", (d) => d.accept(d.message().includes("chương") ? `Chương ${slug}` : lessonTitle));
  await page.getByRole("button", { name: "Khóa học mới" }).click();
  await page.getByPlaceholder(/^Tên khóa học/).fill(`Khóa ${slug}`);
  await page.getByPlaceholder(/^Slug/).fill(slug);
  await page.getByRole("button", { name: "Tạo khóa học (bản nháp)" }).click();
  await expect(page.locator("select option:checked")).toContainText(slug, { timeout: 15_000 });

  await page.getByRole("button", { name: "+ Chương" }).click();
  await page.getByRole("button", { name: /^\+ Bài/ }).click();
  await page.getByText(lessonTitle).first().click();

  await page.getByRole("button", { name: /Thêm (câu|bài tập)|Bài tập mới/ }).first().click();
  await page.getByPlaceholder(/Chọn nghĩa đúng của/).fill("Chọn nghĩa của Hello");
  await page.getByRole("button", { name: "Thêm bài tập", exact: true }).last().click();
  await expect(page.getByText("Đã lưu bài tập.")).toBeVisible();

  await page.getByRole("button", { name: "Sửa", exact: true }).click();
  await page.getByPlaceholder(/Chọn nghĩa đúng của/).fill("Chọn nghĩa của Goodbye");
  await page.getByRole("button", { name: "Cập nhật bài tập" }).click();
  await expect(page.getByText("Chọn nghĩa của Goodbye").first()).toBeVisible();

  await page.goto(`${BASE_URL}/workflow`);
  const row = (p: Page) => p.locator("div.rounded-xl", { hasText: lessonTitle });
  await row(page).getByRole("button", { name: "Gửi duyệt" }).click();

  // Người soạn không được tự duyệt bài của mình
  const denied = page.waitForResponse((r) => r.url().includes("approve-publish"));
  await row(page).getByRole("button", { name: /Duyệt/ }).click();
  expect((await denied).status()).toBeGreaterThanOrEqual(400);

  const other = await (await browser.newContext()).newPage();
  await login(other, reviewer);
  await other.goto(`${BASE_URL}/workflow`);
  const approved = other.waitForResponse((r) => r.url().includes("approve-publish"));
  await row(other).getByRole("button", { name: /Duyệt/ }).click();
  expect((await approved).status()).toBeLessThan(300);
});
