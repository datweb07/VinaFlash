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
    "mọi trang": ("N02", "19 trang quản trị", "mở lần lượt", "Đều có tiêu đề, không lỗi JavaScript, không API nào trả lỗi"),
    "soạn, sửa": ("N03", "Khóa, chương, bài, bài tập", "tạo, sửa, gửi duyệt, tự duyệt, người khác duyệt", "Tự duyệt bị chặn, người khác duyệt được"),
    "đường dẫn cũ": ("N06", "Đường dẫn cũ", "mở /users, /en/payments, /about, /health", "Chuyển hẳn sang địa chỉ mới, giữ bộ lọc"),
    "trang trở lại": ("N07", "Đăng nhập", "kèm địa chỉ trở lại của web lạ", "Bỏ địa chỉ lạ, về trang Tổng quan"),
    "bấm lần lượt": ("N08", "Menu bên trái", "bấm từng mục", "Mở đúng trang, không tải lại, không lỗi"),
    "đổi ngôn ngữ": ("N09", "Nút đổi ngôn ngữ", "đổi sang tiếng Anh rồi mở trang khác", "Ở đúng trang, lần sau vẫn tiếng Anh"),
    "mọi trang quản trị bản tiếng Anh": ("N10", "19 trang quản trị bản tiếng Anh", "mở lần lượt", "Đều có tiêu đề, không lỗi JavaScript"),
    "kéo thanh": ("N11", "Thanh chia hai phần", "kéo, tải lại, bàn phím, nháy đúp", "Đúng giới hạn, nhớ độ rộng, cookie hỏng thì về mặc định"),
    "cuộn phần": ("N12", "Khung quản trị", "cuộn phần phải, sang trang khác, quay lại", "Phần trái đứng yên, trang mới về đầu, quay lại về chỗ cũ"),
    "web mới gặp": ("N13", "Phiên bản và Tính năng", "máy chủ cũ trả 404", "Báo máy chủ đang cập nhật, không trắng trang"),
    "tắt rồi bật": ("N14", "Tính năng", "tắt rồi bật Tặng quà", "Công tắc đổi theo, nhật ký có ghi"),
    "trang công khai": ("N15", "Trang công khai", "học thử, trang tải, 404, thẻ tìm kiếm", "Đạt ở cả hai ngôn ngữ"),
    "giữ lại một bản": ("N16", "Phiên bản", "giữ lại bản Windows rồi báo lại", "Chỉ Windows đổi, hệ khác không đổi"),
    "dải tin lưu": ("N17", "Cài đặt, dải tin", "lưu rồi mở trang công khai", "Hiện đúng chữ, không chạy mã lạ"),
    "đi bằng phím Tab": ("N18", "Bàn phím", "Tab qua các trang", "Chỗ nào cũng thấy đang đứng ở đâu"),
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
        code, part, action, expect = max((k, v) for k, v in ROWS_OF.items() if spec["title"].startswith(k))[1]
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
