import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { test } from "node:test";

type Tree = { [key: string]: string | Tree };
const root = join(import.meta.dirname, "..");
const read = (path: string) => readFileSync(join(root, path), "utf8");
const flat = (tree: Tree, at = ""): [string, string][] =>
  Object.entries(tree).flatMap(([k, v]) => (typeof v === "string" ? [[at + k, v] as [string, string]] : flat(v, `${at}${k}.`)));
const files = (dir: string, end: string): string[] => readdirSync(join(root, dir), { recursive: true }).map(String).filter((f) => f.endsWith(end)).map((f) => join(dir, f));

const vi = new Map(flat(JSON.parse(read("messages/vi.json"))));
const en = new Map(flat(JSON.parse(read("messages/en.json"))));
const VIETNAMESE = /[À-ÃÈ-ÊÌÍÒ-ÕÙÚÝà-ãè-êìíò-õùúýĂăĐđĨĩŨũƠơƯưẠ-ỹ]/;
/** Tên biến và tên thẻ trong một câu: {count, plural, ...} tính là count, <b>...</b> tính là b. */
const names = (text: string) => [...new Set([...text.matchAll(/\{\s*(\w+)\s*(?=[,}])|<(\w+)>/g)].map((m) => m[1] ?? `<${m[2]}>`))].sort();

test("hai tệp lời có đúng cùng bộ khóa", () => {
  assert.deepEqual([...vi.keys()].filter((k) => !en.has(k)), []);
  assert.deepEqual([...en.keys()].filter((k) => !vi.has(k)), []);
});

test("mỗi câu có cùng biến ở cả hai ngôn ngữ", () => {
  assert.deepEqual([...vi].filter(([k, v]) => names(v).join() !== names(en.get(k) ?? "").join()).map(([k]) => k), []);
});

test("không câu nào trống", () => {
  assert.deepEqual([...vi, ...en].filter(([, v]) => !v.trim()).map(([k]) => k), []);
});

test("tệp tiếng Anh không còn chữ tiếng Việt", () => {
  // Tên nút trong app, vì app chỉ có tiếng Việt
  const allowed = ["site.remove.intro"];
  assert.deepEqual([...en].filter(([k, v]) => VIETNAMESE.test(v) && !allowed.includes(k)), []);
});

test("lời không viết hoa cả chữ, không biểu tượng cảm xúc, không gạch dài, không dấu và kiểu &", () => {
  const caps = /(?<![\p{L}\d_])\p{Lu}{4,}(?![\p{L}\d_])/u;
  // Tên riêng và định dạng tệp
  const known = /JSON|HTTPS?|VinaFlash|XOA TAI KHOAN|WEBP|JPEG|SHA-256/g;
  assert.deepEqual([...vi, ...en].filter(([, v]) => caps.test(v.replace(known, "")) || /[—–&]|\p{Extended_Pictographic}/u.test(v)), []);
});

test("không còn chữ tiếng Việt nằm thẳng trong .tsx", () => {
  const left = files("src", ".tsx").flatMap((file) => {
    const code = read(file).replace(/\{?\/\*[\s\S]*?\*\/\}?/g, "").replace(/(^|[^:"'`])\/\/.*$/gm, "$1");
    // Tên ngôn ngữ trên nút đổi ngôn ngữ viết bằng chính ngôn ngữ đó
    return code.split("\n").filter((line) => VIETNAMESE.test(line.replaceAll("Tiếng Việt", ""))).map((line) => `${file}: ${line.trim().slice(0, 120)}`);
  });
  assert.deepEqual(left, []);
});

test("mọi mã lỗi của phần quản trị trên máy chủ đều có lời dịch", () => {
  const server = join("..", "..", "src");
  const sources = ["VinaFlash.Api/Controllers/Admin", "VinaFlash.Infrastructure.Server/Features", "VinaFlash.Infrastructure.Server/Releases"]
    .flatMap((dir) => files(join(server, dir), ".cs"));
  assert.ok(sources.length > 10, "không thấy mã máy chủ");
  const codes = new Set(sources.flatMap((f) => [...read(f).matchAll(/"([A-Z][A-Z0-9]*(?:_[A-Z0-9]+)+)"\s*,\s*(?:detail:\s*)?\$?"[^"]*[^\x00-\x7F]/g)].map((m) => m[1]!)));
  assert.ok(codes.size > 10, "không đọc được mã lỗi nào");
  assert.deepEqual([...codes].filter((c) => !vi.has(`errors.${c}`)), []);
});
