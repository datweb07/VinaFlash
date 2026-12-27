/**
 * Luồng soạn → sửa → gửi duyệt → duyệt, làm bằng hai tài khoản quản trị.
 * Chỉ chạy với API và database ở máy vì có ghi dữ liệu. Khóa thử vẫn là bản nháp nên người học không thấy.
 *
 *   ADMIN_EMAIL, ADMIN_PASSWORD     người soạn
 *   ADMIN2_EMAIL, ADMIN2_PASSWORD   người duyệt (bắt buộc khác người soạn)
 */
import { test, expect, type Page } from "@playwright/test";
import { ADMIN_PAGES, author, BASE_URL, collectErrors, login, reviewer } from "./dung-chung";

test("sai mật khẩu thì ở lại trang đăng nhập và báo lỗi", async ({ page }) => {
  await page.goto(`${BASE_URL}/login`);
  await page.getByLabel(/email/i).fill("khong-co@example.test");
  await page.getByLabel("Mật khẩu", { exact: true }).fill("SaiMatKhau1");
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await expect(page.getByRole("main").getByRole("alert")).toBeVisible({ timeout: 30_000 });
  await expect(page).toHaveURL(/\/login/);
});

test("mọi trang quản trị mở được, không lỗi JavaScript", async ({ page }) => {
  test.skip(!author.email, "Cần ADMIN_EMAIL và ADMIN_PASSWORD.");
  test.setTimeout(240_000);
  const errors = collectErrors(page);
  page.on("response", (r) => {
    if (r.status() >= 400 && r.url().includes("/api/")) errors.push(`${r.status()} ${new URL(r.url()).pathname}`);
  });
  await login(page, author);
  for (const route of ADMIN_PAGES) {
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
  await page.goto(`${BASE_URL}/admin/content`);
  const create = async (button: string, field: string, value: string) => {
    await page.getByRole("button", { name: button, exact: true }).first().click();
    const box = page.getByRole("dialog");
    await box.getByLabel(field).fill(value);
    await box.getByRole("button", { name: button, exact: true }).click();
    await expect(box).toBeHidden();
  };
  await create("Thêm khóa học", "Tên khóa học", `Khóa ${slug}`);
  await expect(page.locator("select option:checked").first()).toContainText(slug, { timeout: 15_000 });
  await create("Thêm chương", "Tên chương", `Chương ${slug}`);
  await create("Thêm bài học", "Tên bài học", lessonTitle);
  await expect(page.getByRole("heading", { name: lessonTitle })).toBeVisible();

  await page.getByRole("button", { name: "Thêm câu hỏi", exact: true }).click();
  await page.getByLabel("Lời yêu cầu").fill("Chọn nghĩa của Hello");
  for (const [i, text] of ["Xin chào", "Tạm biệt", "Cảm ơn", "Xin lỗi"].entries()) {
    const option = page.getByLabel(`Lựa chọn ${i + 1}`, { exact: true });
    if (await option.count()) await option.fill(text);
  }
  await page.getByRole("button", { name: "Thêm vào bài học" }).click();
  // Bộ soạn có thể hỏi lại khi thấy chỗ nên xem lại
  await page.getByText("Đã lưu câu hỏi.").or(page.getByRole("button", { name: "Vẫn lưu" })).first().waitFor();
  if (await page.getByRole("button", { name: "Vẫn lưu" }).isVisible()) await page.getByRole("button", { name: "Vẫn lưu" }).click();
  await expect(page.getByText("Đã lưu câu hỏi.").first()).toBeVisible();

  await page.getByRole("button", { name: "Sửa câu", exact: true }).click();
  await page.getByLabel("Lời yêu cầu").fill("Chọn nghĩa của Goodbye");
  await page.getByRole("button", { name: "Lưu câu hỏi" }).click();
  await page.getByRole("button", { name: "Vẫn lưu" }).click({ timeout: 2_000 }).catch(() => undefined);
  await expect(page.getByRole("listitem").getByText("Chọn nghĩa của Goodbye")).toBeVisible();

  await page.goto(`${BASE_URL}/admin/workflow?status=0`);
  const row = (p: Page) => p.getByRole("row", { name: new RegExp(lessonTitle) });
  const submitted = page.waitForResponse((r) => r.url().includes("submit-review"));
  await row(page).getByRole("button", { name: "Gửi duyệt" }).click();
  const sent = await submitted;
  await expect(page.getByText("Đã gửi bài đi duyệt.").first()).toBeVisible();

  // Người soạn không được tự duyệt bài của mình: trang không cho bấm, máy chủ cũng từ chối
  await page.goto(`${BASE_URL}/admin/workflow`);
  await expect(row(page).getByText("Bài của bạn, cần người khác duyệt")).toBeVisible();
  const mine = await page.evaluate(async (url) => (await fetch(url, { method: "POST" })).status, sent.url().replace("submit-review", "approve-publish"));
  expect(mine).toBeGreaterThanOrEqual(400);

  const other = await (await browser.newContext()).newPage();
  await login(other, reviewer);
  await other.goto(`${BASE_URL}/admin/workflow`);
  const approved = other.waitForResponse((r) => r.url().includes("approve-publish"));
  await row(other).getByRole("button", { name: "Duyệt bài" }).click();
  await other.getByRole("dialog").getByRole("button", { name: "Duyệt bài" }).click();
  expect((await approved).status()).toBeLessThan(300);
});
