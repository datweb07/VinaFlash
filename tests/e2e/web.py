"""Chạy kiểm thử web quản trị bằng hai tài khoản thử trên API ở máy.

    python web.py <thư mục có cài @playwright/test>
"""
import shutil
from vf import *


def admin(key, name):
    acc = account(key, name)
    sql(f'''insert into "AspNetUserRoles"("UserId","RoleId") select '{acc["id"]}', "Id" from "AspNetRoles"
            where "Name"='Admin' on conflict do nothing''')
    return acc


CONFIG = """import { defineConfig } from "@playwright/test";
export default defineConfig({ testDir: "./e2e", workers: 1, timeout: 90000,
  use: { channel: process.env.VF_BROWSER ?? "msedge", screenshot: "on", actionTimeout: 15000 } });
"""

ROWS_OF = {
    "sai mật khẩu": ("N01", "Đăng nhập", "sai mật khẩu", "Ở lại trang, báo lỗi"),
    "mọi trang": ("N02", "13 trang quản trị", "mở lần lượt", "Đều có tiêu đề, không lỗi JavaScript, không API nào trả lỗi"),
    "soạn, sửa": ("N03", "Khóa, chương, bài, bài tập", "tạo, sửa, gửi duyệt, tự duyệt, người khác duyệt", "Tự duyệt bị chặn, người khác duyệt được"),
    "redirects": ("N04", "Trang quản trị", "mở khi chưa đăng nhập", "Chuyển về trang đăng nhập"),
    "logs in": ("N05", "Đăng nhập và các module", "chạy bộ kiểm thử có sẵn", "Đạt"),
}

if __name__ == "__main__":
    here = Path(sys.argv[1])
    (here / "e2e").mkdir(exist_ok=True)
    (here / "playwright.config.ts").write_text(CONFIG)
    for f in (ROOT / "web" / "admin" / "e2e").glob("*.ts"):
        shutil.copy(f, here / "e2e")
    a, b = admin("quantri", "Quan Tri Thu"), admin("duyet", "Nguoi Duyet Thu")
    env = os.environ | {"ADMIN_EMAIL": a["email"], "ADMIN_PASSWORD": a["password"], "ADMIN2_EMAIL": b["email"], "ADMIN2_PASSWORD": b["password"]}
    out = subprocess.run("npx playwright test --reporter=json", shell=True, cwd=here, env=env, capture_output=True).stdout

    def specs(suite):
        yield from suite.get("specs", [])
        for s in suite.get("suites", []):
            yield from specs(s)

    failed = 0
    for spec in (x for s in json.loads(out)["suites"] for x in specs(s)):
        code, part, action, expect = next(v for k, v in ROWS_OF.items() if spec["title"].startswith(k))
        run = spec["tests"][0]["results"][-1]
        ok = run["status"] == "passed"
        failed += not ok
        picture = next((p["path"] for p in run["attachments"] if p["name"] == "screenshot"), "")
        if picture:
            from PIL import Image
            img = Image.open(picture).convert("RGB")
            img.thumbnail((900, 900))
            img.save(OUT / "anh" / f"{code}.jpg", quality=72)
        actual = f"Qua sau {run['duration'] / 1000:.0f} giây" if ok else run["error"]["message"][:300]
        save_row(dict(zip(HEAD, [code, "Web quản trị", "API ở máy", part, action, expect, actual, "ĐẠT" if ok else "LỖI",
                                 f"anh/{code}.jpg" if picture else "", ""])))
        print("ĐẠT " if ok else "LỖI ", code, part, "" if ok else actual)
    sys.exit(bool(failed))
