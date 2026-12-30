// Chụp một phần khung hình. Do build.py gọi: node frames.mjs <thư mục playwright> <ra> <doc|ngang> <phần> <số phần> <số khung> <fps> [khung lẻ, khung lẻ]
import { createRequire } from "module";
import path from "path";
import { pathToFileURL } from "url";
const [, , pw, out, shape, part, parts, total, fps, only] = process.argv;
const { chromium } = createRequire(pathToFileURL(path.join(pw, "x.js")))("@playwright/test");
const browser = await chromium.launch({ channel: "msedge" });
const size = shape === "doc" ? { width: 1080, height: 1920 } : { width: 1920, height: 1080 };
const page = await browser.newPage({ viewport: size });
await page.goto(pathToFileURL(path.join(import.meta.dirname, "scene.html")).href + "#" + shape);
await page.evaluate(() => Promise.all([document.fonts.ready, ...[...document.images].map((i) => i.decode())]));
const list = only ? only.split(",").map(Number) : Array.from({ length: +total }, (_, i) => i).filter((i) => i % parts == part);
for (const i of list) {
  await page.evaluate((t) => window.at(t), i / fps);
  await page.screenshot({ path: path.join(out, String(i).padStart(4, "0") + ".jpg"), type: "jpeg", quality: 94 });
}
await browser.close();
