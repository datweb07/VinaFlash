import assert from "node:assert/strict";
import { test } from "node:test";
import { legalEn } from "../src/content/legal.en.ts";
import { legalVi } from "../src/content/legal.vi.ts";
import { onlyChanges, readNotes } from "../src/lib/notes.ts";
import { isAdminPath, movedTo, safeNext, splitLocale, withLocale } from "../src/lib/paths.ts";
import { fromGitHub, guessPlatforms, latestOf, MICROSOFT_STORE, platformOf, siteReader, UPTODOWN_STORE, withDefaultStores } from "../src/lib/platforms.ts";

test("đường dẫn quản trị cũ chuyển sang /admin, giữ phần đuôi và ngôn ngữ", () => {
  assert.equal(movedTo("/users"), "/admin/users");
  assert.equal(movedTo("/en/users/abc"), "/en/admin/users/abc");
  assert.equal(movedTo("/about"), "/");
  assert.equal(movedTo("/en/about"), "/en");
  assert.equal(movedTo("/usersabc"), null);
  assert.equal(movedTo("/download"), null);
});

test("đường dẫn theo ngôn ngữ", () => {
  assert.deepEqual(splitLocale("/en/download"), { locale: "en", path: "/download" });
  assert.deepEqual(splitLocale("/english"), { locale: "vi", path: "/english" });
  assert.equal(withLocale("en", "/"), "/en");
  assert.equal(withLocale("vi", "/download"), "/download");
  assert.ok(isAdminPath("/admin/users") && !isAdminPath("/administrator"));
});

test("chỉ trở lại trang quản trị của chính web này sau khi đăng nhập", () => {
  for (const good of ["/admin", "/admin/users?page=2", "/en/admin/payments?tab=transfers"]) assert.equal(safeNext(good), good);
  for (const bad of ["https://la.example/admin", "//la.example/admin", "/\\la.example", "/admin/../download", "/administrator", "javascript:alert(1)", "/admin//la.example", "/admin\n/x", "", null])
    assert.equal(safeNext(bad), null, String(bad));
});

test("đoán hệ máy từ tên trình duyệt", () => {
  assert.equal(platformOf("Mozilla/5.0 (Windows NT 10.0; Win64; x64)"), "windows");
  assert.equal(platformOf("Mozilla/5.0 (Linux; Android 14; Pixel 8)"), "android");
  assert.equal(platformOf("Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X)"), "ios");
  assert.equal(platformOf("Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0)"), "macos");
  assert.equal(platformOf("Mozilla/5.0 (X11; Linux x86_64)"), "linux");
  assert.equal(platformOf(""), "android");
});

test("đọc bản phát hành từ GitHub khi không có máy chủ", () => {
  const asset = (name: string) => ({ name, browser_download_url: `https://github.com/x/${name}`, size: 10, digest: "sha256:abc" });
  const row = (tag: string, names: string[], more = {}) => ({ tag_name: tag, draft: false, prerelease: false, published_at: "2026-12-27T00:00:00Z", body: "x", html_url: "https://github.com/x", assets: names.map(asset), ...more });
  const list = fromGitHub([
    row("v2.0.0", ["a.apk"], { draft: true }),
    row("v1.4.1", ["VinaFlash-android-arm64-1.4.1.apk", "VinaFlash-android-universal-1.4.1.apk", "VinaFlash-ios-unsigned-1.4.1.ipa", "SHA256SUMS.txt"]),
    row("v1.4.0", ["VinaFlash-Setup-x64-1.4.0.exe"]),
  ]);
  assert.equal(latestOf(list, "android")?.version, "1.4.1");
  assert.equal(latestOf(list, "android")?.files.length, 2);
  assert.equal(latestOf(list, "android")?.files[0]?.sha256, "abc");
  assert.equal(latestOf(list, "windows")?.version, "1.4.0");
  assert.equal(latestOf(list, "macos"), undefined);
  assert.deepEqual(guessPlatforms(list).map((p) => p.stage), ["released", "released", "none", "beta", "none"]);
  assert.ok(guessPlatforms(null).every((p) => p.stage === "none"));
});

test("nội dung có gì mới chỉ thành chữ, danh sách và link an toàn", () => {
  const blocks = readNotes("## Có gì mới\n- **Sửa** lỗi\n  dòng hai\n- Xem [ở đây](https://a.example)\n\n<script>alert(1)</script>\n[xấu](javascript:alert(1)) và [lạ](//b.example)\n| a | b |\n1. Một\n2. Hai");
  assert.deepEqual(blocks.map((b) => b.kind), ["heading", "list", "text", "list"]);
  const links = JSON.stringify(blocks).match(/"href":"[^"]*"/g);
  assert.deepEqual(links, ['"href":"https://a.example"']);
  assert.ok(!JSON.stringify(blocks).includes("<script"));
  assert.equal(blocks[1]?.kind === "list" && blocks[1].items.length, 2);
  assert.equal(blocks[3]?.kind === "list" && blocks[3].ordered, true);
  assert.equal(onlyChanges("## Có gì mới\n- A\n\n## Tải về\n| tệp |"), "## Có gì mới\n- A");
});

test("ba trang chính sách bản tiếng Anh đủ mục, đủ ý như bản tiếng Việt", () => {
  const shape = (body: string) => readNotes(body).map((b) => (b.kind === "list" ? `list ${b.items.length}` : b.kind));
  for (const key of ["privacy", "terms", "refund"] as const) {
    assert.equal(legalEn[key].updated, legalVi[key].updated, key);
    assert.deepEqual(shape(legalEn[key].body), shape(legalVi[key].body), key);
    assert.ok(legalVi[key].body.includes("{contact}") && legalEn[key].body.includes("{contact}"), key);
  }
});

test("web mới gặp máy chủ cũ hoặc đang ngủ: trang tải vẫn có tệp, lấy từ GitHub", async () => {
  const github = [{ tag_name: "v1.4.1", draft: false, prerelease: false, published_at: "2026-12-27T00:00:00Z", body: "", html_url: "https://github.com/x", assets: [{ name: "a.apk", browser_download_url: "https://github.com/x/a.apk", size: 1 }] }];
  const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status });
  let clock = 0, asked = 0;
  for (const server of [() => new Response("", { status: 404 }), () => { throw new DOMException("", "TimeoutError"); }, () => json({}, 503)]) {
    clock = asked = 0;
    const read = siteReader("http://api", "x/y", async (url) => (url.startsWith("http://api") ? (asked++, server()) : json(github)), () => clock);
    const site = await read();
    assert.equal(latestOf(site.releases, "android")?.version, "1.4.1");
    assert.ok(site.feedbackOpen && site.trialOpen && site.banner === null);
    clock = 30_000; await read();
    assert.equal(asked, 1, "trong một phút không hỏi lại máy chủ");
    clock = 61_000; await read();
    assert.equal(asked, 2);
  }
});

test("máy chủ trả lời thì dùng đúng danh sách của máy chủ, kể cả khi mọi bản đã bị giữ lại", async () => {
  let github = 0;
  const body = { releases: [], platforms: [], stores: [], banner: null, feedbackOpen: false, trialOpen: false };
  const read = siteReader("http://api", "x/y", async (url) => { if (!url.startsWith("http://api")) github++; return new Response(JSON.stringify(body)); });
  assert.deepEqual(await read(), body);
  assert.equal(github, 0);
});

test("nút Microsoft Store và Uptodown luôn có, quản trị viên tự thêm thì không bị trùng", () => {
  const other = { name: "Khác", platform: "android", link: "https://a.example/x" };
  const ownMs = { name: "Store", platform: "windows", link: "https://apps.microsoft.com/detail/9p0m94cdcj6q" };
  const ownUtd = { name: "Uptodown", platform: "android", link: "https://vinaflash-h-c-ti-ng-anh.vi.uptodown.com/android" };
  assert.deepEqual(withDefaultStores([]), [MICROSOFT_STORE, UPTODOWN_STORE]);
  assert.deepEqual(withDefaultStores([other]), [MICROSOFT_STORE, UPTODOWN_STORE, other]);
  assert.deepEqual(withDefaultStores([ownMs]), [UPTODOWN_STORE, ownMs]);
  assert.deepEqual(withDefaultStores([ownUtd]), [MICROSOFT_STORE, ownUtd]);
  assert.deepEqual(withDefaultStores([ownMs, ownUtd]), [ownMs, ownUtd]);
});

test("cả máy chủ lẫn GitHub đều lỗi thì trang vẫn mở được", async () => {
  const site = await siteReader("http://api", "x/y", async () => { throw new TypeError("mất mạng"); })();
  assert.equal(site.releases, null);
  assert.ok(site.platforms.every((p) => p.stage === "none"));
});
