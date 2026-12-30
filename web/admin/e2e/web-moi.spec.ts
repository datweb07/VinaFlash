/** Đường dẫn, ngôn ngữ, khung hai phần và trang công khai. Dùng cùng biến với admin-publish.spec.ts. */
import { test, expect, type Page } from "@playwright/test";
import { ADMIN_PAGES, author, BASE_URL, collectErrors, login } from "./dung-chung";

const bar = (page: Page) => page.getByRole("separator").first();
const width = async (page: Page) => Number(await bar(page).getAttribute("aria-valuenow"));
const needAdmin = () => test.skip(!author.email, "Cần ADMIN_EMAIL và ADMIN_PASSWORD.");

test("đường dẫn cũ chuyển đúng chỗ, giữ bộ lọc", async ({ request }) => {
  for (const [from, to] of [["/users?search=an", "/admin/users?search=an"], ["/en/payments", "/en/admin/payments"], ["/about", "/"], ["/health", "/admin/health"]]) {
    const res = await request.get(`${BASE_URL}${from}`, { maxRedirects: 0 });
    expect(res.status(), from).toBe(308);
    expect(new URL(res.headers().location!, BASE_URL).href).toBe(`${BASE_URL}${to}`);
  }
});

test("trang trở lại sau đăng nhập không dẫn ra web lạ", async ({ browser }) => {
  needAdmin();
  const inside = `${BASE_URL}/admin/payments?tab=transfers`;
  const cases = [["https://la.example/admin", `${BASE_URL}/admin`], ["//la.example/admin", `${BASE_URL}/admin`], ["/\\la.example", `${BASE_URL}/admin`], [null, inside]] as const;
  for (const [next, end] of cases) {
    const context = await browser.newContext();
    const page = await context.newPage();
    await page.goto(next ? `${BASE_URL}/login?next=${encodeURIComponent(next)}` : inside);
    await expect(page).toHaveURL(/\/login\?next=/);
    await page.getByLabel(/email/i).fill(author.email);
    await page.getByLabel("Mật khẩu", { exact: true }).fill(author.password);
    await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
    await expect(page).toHaveURL(end, { timeout: 30_000 });
    await context.close();
  }
});

test("bấm lần lượt mọi mục trong menu, không tải lại trang, không trang nào hỏng", async ({ page }) => {
  needAdmin();
  test.setTimeout(120_000);
  const errors = collectErrors(page);
  await login(page, author);
  const menu = page.getByRole("navigation").first();
  await expect(menu.getByRole("link").first()).toBeVisible();
  const paths = await menu.getByRole("link").evaluateAll((all) => all.map((a) => (a as HTMLAnchorElement).pathname).filter((p) => p.startsWith("/admin")));
  expect(paths.length).toBeGreaterThanOrEqual(ADMIN_PAGES.length - 1);
  for (const path of paths) {
    await menu.locator(`a[href="${path}"]`).click();
    await expect(page).toHaveURL(BASE_URL + path);
    await expect(menu.locator(`a[href="${path}"]`)).toHaveAttribute("aria-current", "page");
    await expect(page.locator("h1").first()).not.toHaveText("Trang này đang gặp lỗi");
    await page.waitForLoadState("networkidle");
  }
  expect(errors).toEqual([]);
});

test("đổi ngôn ngữ vẫn ở đúng trang và được nhớ cho lần sau", async ({ page }) => {
  needAdmin();
  await login(page, author);
  await page.goto(`${BASE_URL}/admin/payments?tab=transfers`);
  await page.getByRole("link", { name: "English" }).click();
  await expect(page).toHaveURL(`${BASE_URL}/en/admin/payments?tab=transfers`);
  await expect(page.locator("html")).toHaveAttribute("lang", "en");
  await page.goto(`${BASE_URL}/admin/users`);
  await expect(page).toHaveURL(`${BASE_URL}/en/admin/users`);
  // Trang công khai luôn theo địa chỉ
  await page.goto(`${BASE_URL}/download`);
  await expect(page.locator("html")).toHaveAttribute("lang", "vi");
});

test("mọi trang quản trị bản tiếng Anh mở được, không lỗi", async ({ page }) => {
  needAdmin();
  test.setTimeout(240_000);
  const errors = collectErrors(page);
  await login(page, author);
  for (const route of ADMIN_PAGES) {
    await page.goto(`${BASE_URL}/en${route}`);
    await expect(page.locator("h1").first(), route).toBeVisible({ timeout: 30_000 });
    await page.waitForLoadState("networkidle");
  }
  expect(errors).toEqual([]);
});

test("kéo thanh giữa, tải lại vẫn giữ độ rộng, bàn phím và nháy đúp", async ({ page }) => {
  needAdmin();
  await page.setViewportSize({ width: 1366, height: 768 });
  await login(page, author);
  await expect(bar(page)).toBeVisible();
  expect(await width(page)).toBe(256);
  const box = (await bar(page).boundingBox())!;
  const drag = async (from: number, to: number) => { await page.mouse.move(from, 400); await page.mouse.down(); await page.mouse.move(to, 400, { steps: 8 }); await page.mouse.up(); };

  await drag(box.x + 5, 340);
  const wide = await width(page);
  expect(Math.abs(wide - 340)).toBeLessThanOrEqual(6);
  await page.reload();
  expect(await width(page)).toBe(wide);
  expect(Math.abs((await bar(page).boundingBox())!.x + 5 - wide)).toBeLessThanOrEqual(6);

  // Kéo quá hai đầu, kể cả ra ngoài cửa sổ
  await drag(wide, 1500);
  expect(await width(page)).toBe(420);
  await drag(420, -50);
  expect(await width(page)).toBe(72);
  await bar(page).dblclick();
  expect(await width(page)).toBe(256);

  await bar(page).focus();
  await page.keyboard.press("ArrowRight"); expect(await width(page)).toBe(272);
  await page.keyboard.press("Home"); expect(await width(page)).toBe(208);
  await page.keyboard.press("End"); expect(await width(page)).toBe(420);
  await page.keyboard.press("Enter"); expect(await width(page)).toBe(72);
  await page.keyboard.press("Control+b"); expect(await width(page)).toBe(420);

  // Giá trị cookie hỏng thì về mặc định
  await page.context().addCookies([{ name: "vf_shell", value: "hong", url: BASE_URL }]);
  await page.reload();
  expect(await width(page)).toBe(256);
});

test("cuộn phần phải thì phần trái đứng yên, sang trang mới về đầu, quay lại về chỗ cũ", async ({ page }) => {
  needAdmin();
  await page.setViewportSize({ width: 1366, height: 600 });
  await login(page, author);
  // Danh sách chờ duyệt luôn dài nhờ dữ liệu gốc; danh sách người dùng của kho mới thì quá ngắn để cuộn
  await page.goto(`${BASE_URL}/admin/workflow`);
  await page.waitForLoadState("networkidle");
  const scrollers = () => page.evaluate(() => [...document.querySelectorAll<HTMLElement>("nav, main, div")].filter((e) => /auto|scroll/.test(getComputedStyle(e).overflowY) && e.scrollHeight > e.clientHeight + 4).map((e) => ({ left: e.getBoundingClientRect().left, top: e.scrollTop })));
  const right = async () => Math.max(...(await scrollers()).filter((s) => s.left > 100).map((s) => s.top));
  await page.mouse.move(900, 400);
  await page.mouse.wheel(0, 500);
  await expect.poll(right).toBeGreaterThan(200);
  expect(await page.evaluate(() => window.scrollY)).toBe(0);
  const at = await right();

  await page.getByRole("link", { name: "Cài đặt", exact: true }).click();
  await expect(page.getByRole("heading", { level: 1, name: "Cài đặt" })).toBeVisible();
  await expect.poll(right).toBe(0);
  await page.goBack();
  await expect(page.getByRole("heading", { level: 1, name: "Duyệt bài" })).toBeVisible();
  await expect.poll(async () => Math.abs((await right()) - at)).toBeLessThan(30);
});

test("web mới gặp máy chủ cũ: Phiên bản và Tính năng báo đang cập nhật, không trắng trang", async ({ page }) => {
  needAdmin();
  await login(page, author);
  // Máy chủ cũ trả 404 không kèm nội dung cho địa chỉ nó chưa có
  await page.route(/\/api\/proxy\/api\/admin\/(releases|features|todo)/, (r) => r.fulfill({ status: 404, body: "" }));
  for (const name of ["releases", "features"]) {
    await page.goto(`${BASE_URL}/admin/${name}`);
    await expect(page.getByText("Máy chủ đang cập nhật").first(), name).toBeVisible();
    await expect(page.locator("h1").first()).toBeVisible();
  }
});

test("tắt rồi bật một tính năng, lịch sử có ghi", async ({ page }) => {
  needAdmin();
  await login(page, author);
  await page.goto(`${BASE_URL}/admin/features`);
  const toggle = page.getByRole("switch", { name: "Công tắc Tặng quà" });
  const flip = async (button: string) => {
    await toggle.click();
    const box = page.getByRole("dialog");
    await box.getByLabel("Lý do").fill("Kiểm thử công tắc");
    await box.getByRole("button", { name: button }).click();
    await expect(box).toBeHidden();
  };
  await expect(toggle).toHaveAttribute("aria-checked", "true");
  await flip("Tắt chức năng");
  await expect(toggle).toHaveAttribute("aria-checked", "false");
  await flip("Bật chức năng");
  await expect(toggle).toHaveAttribute("aria-checked", "true");
  await page.goto(`${BASE_URL}/admin/audit-logs`);
  await expect(page.getByRole("row", { name: /Đổi công tắc tính năng/ }).first()).toBeVisible();
});

test("giữ lại một bản trên Windows rồi báo lại, hệ khác không đổi", async ({ page, request }) => {
  needAdmin();
  await login(page, author);
  await page.goto(`${BASE_URL}/admin/releases`);
  const data = await (await page.request.get(`${BASE_URL}/api/proxy/api/admin/releases`)).json();
  const live = data.releases.find((r: { platform: string; isCurrent: boolean }) => r.platform.toLowerCase() === "windows" && r.isCurrent);
  test.skip(!live, "Database thử chưa có bản Windows nào đang báo.");
  const latest = async (platform: string) => (await (await page.request.get(`${BASE_URL}/api/proxy/api/app/latest?platform=${platform}&version=0.0.1`)).json()).version;
  const android = await latest("android");

  await page.getByRole("button", { name: `Windows ${live.version}` }).click();
  await page.getByRole("menuitem", { name: "Giữ lại bản này" }).click();
  const box = page.getByRole("dialog");
  await box.getByLabel("Lý do").fill("Kiểm thử giữ lại");
  await box.getByRole("button", { name: "Giữ lại bản này" }).click();
  await expect(box).toBeHidden();
  await expect.poll(() => latest("windows")).not.toBe(live.version);
  expect(await latest("android")).toBe(android);

  await page.getByRole("listitem").filter({ has: page.getByRole("button", { name: `Windows ${live.version}` }) }).getByRole("button", { name: "Báo cho người dùng" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "Báo cho người dùng" }).click();
  await expect.poll(() => latest("windows")).toBe(live.version);
});

test("dải tin lưu ở Cài đặt hiện trên trang công khai, chữ lạ chỉ là chữ", async ({ page }) => {
  needAdmin();
  test.setTimeout(150_000);
  await login(page, author);
  const save = async (on: boolean, text: string) => {
    await page.goto(`${BASE_URL}/admin/settings`);
    await page.getByLabel("Hiện dải tin").setChecked(on);
    await page.getByLabel("Nội dung tiếng Việt").fill(text);
    await page.getByLabel("Nội dung tiếng Anh").fill(`${text} en`);
    await page.getByRole("button", { name: "Lưu dải tin" }).click();
    const box = page.getByRole("dialog");
    await box.getByLabel("Lý do").fill("Kiểm thử dải tin");
    await box.getByRole("button", { name: "Lưu dải tin" }).click();
    await expect(box).toBeHidden();
  };
  const text = `Tin thử ${Date.now()} <b>đậm</b>`;
  await save(true, text);
  // Trang công khai giữ dữ liệu cũ tối đa một phút
  await expect.poll(async () => { await page.goto(BASE_URL); return page.getByText(text, { exact: true }).count(); }, { timeout: 100_000, intervals: [5_000] }).toBe(1);
  await page.goto(`${BASE_URL}/en`);
  await expect(page.getByText(`${text} en`, { exact: true })).toBeVisible();
  await save(false, text);
});

test("đi bằng phím Tab: chỗ nào cũng thấy đang đứng ở đâu", async ({ page }) => {
  needAdmin();
  test.setTimeout(120_000);
  await login(page, author);
  for (const path of ["/", "/download", "/feedback", "/admin/users", "/admin/features", "/admin/content", "/admin/releases"]) {
    await page.goto(BASE_URL + path);
    await page.waitForLoadState("networkidle");
    const lost: string[] = [];
    let steps = 0;
    for (; steps < 45; steps++) {
      await page.keyboard.press("Tab");
      const now = await page.evaluate(() => {
        const el = document.activeElement as HTMLElement | null;
        if (!el || el === document.body) return null;
        const css = getComputedStyle(el), box = el.getBoundingClientRect();
        // Ô nhập không dùng viền ngoài mà đổi màu viền của chính nó
        const probe = document.body.appendChild(document.createElement("i"));
        probe.style.color = "var(--web-focus)";
        const focusColor = getComputedStyle(probe).color;
        probe.remove();
        const field = parseFloat(css.borderTopWidth) >= 2 && css.borderTopColor === focusColor;
        const child = [...el.children].some((c) => getComputedStyle(c).backgroundColor !== "rgba(0, 0, 0, 0)");
        const seen = (css.outlineStyle !== "none" && parseFloat(css.outlineWidth) >= 2) || css.boxShadow !== "none" || field || (el.getAttribute("role") === "separator" && child);
        const inView = box.bottom > 0 && box.top < innerHeight && box.width > 0;
        return seen && inView ? "" : `${el.tagName} ${el.getAttribute("aria-label") ?? el.textContent?.trim().slice(0, 40)} ${seen ? "ngoài màn hình" : "không có viền"}`;
      });
      if (now === null) break;
      if (now) lost.push(now);
    }
    expect(steps, path).toBeGreaterThan(5);
    expect([...new Set(lost)], path).toEqual([]);
  }
});

test("trang công khai: học thử bằng bàn phím, trang tải, 404, thẻ cho máy tìm kiếm", async ({ page, request }) => {
  const errors: string[] = [];
  page.on("pageerror", (e) => errors.push(e.message));
  await page.goto(BASE_URL);
  await page.getByRole("button", { name: "drink", exact: true }).focus();
  await page.keyboard.press("Enter");
  await expect(page.getByText("Chưa đúng")).toBeVisible();
  await page.getByRole("button", { name: "Thử lại" }).click();
  await page.getByRole("button", { name: "drinks", exact: true }).click();
  await expect(page.getByText("Đúng rồi!")).toBeVisible();

  await page.goto(`${BASE_URL}/download`);
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  await expect(page.getByRole("tab", { selected: true })).toBeVisible();
  for (const [path, title] of [["/khong-co-trang-nay", "Không có trang này"], ["/en/khong-co-trang-nay", "This page does not exist"]]) {
    expect((await page.goto(BASE_URL + path))!.status()).toBe(404);
    await expect(page.getByRole("heading", { level: 1, name: title })).toBeVisible();
  }
  expect(errors).toEqual([]);

  const html = await (await request.get(`${BASE_URL}/en/privacy`)).text();
  for (const part of ['rel="canonical"', 'hrefLang="vi"', 'hrefLang="en"', 'hrefLang="x-default"', "/share/en.png"]) expect(html).toContain(part);
  expect(await (await request.get(`${BASE_URL}/login`)).text()).toContain("noindex");
  expect(await (await request.get(`${BASE_URL}/sitemap.xml`)).text()).toContain("/en/download");
});
