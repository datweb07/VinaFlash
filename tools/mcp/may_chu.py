"""MCP riêng của VinaFlash: điện thoại có hàng rào, công cụ dựng tài nguyên, tra khóa học.

Mở qua `python tools/mcp/mo.py vinaflash`. Luật nằm ở dien_thoai.py, test ở test_dien_thoai.py.
"""
import functools
import json
import os
import re
import subprocess
import sys
from pathlib import Path
from typing import Literal

from mcp.server import MCPServer
from mcp.server.mcpserver.exceptions import ToolError

import dien_thoai as phone

ROOT = Path(__file__).resolve().parents[2]
RAW = ROOT / "src" / "VinaFlash.Mobile" / "Resources" / "Raw"
COURSE = ROOT / "src" / "VinaFlash.Infrastructure.Server" / "Persistence" / "Seed" / "course-48-vi.json"
# Hai tệp ánh xạ do lượt 2 tạo: chữ tiếng Anh viết thường → tên tệp
VOICE, PICTURES = RAW / "voice" / "index.json", RAW / "pictures.json"
SHOTS = Path(os.environ.get("VF_MCP_HOME") or ROOT.parent / "vf-mcp") / "anh"

server = MCPServer("vinaflash", instructions="Điện thoại: chỉ com.vinaflash.mobile.dev. Bị từ chối thì dừng lại, đừng dùng adb để đi vòng.")


def tool(f):
    """SDK giấu nội dung lỗi thường; lý do từ chối thì phải tới được Claude, nếu không nó sẽ thử đường khác."""
    @functools.wraps(f)
    def run(*args, **kwargs):
        try:
            return f(*args, **kwargs)
        except (phone.Refused, LookupError, ValueError, AssertionError, subprocess.TimeoutExpired) as e:
            raise ToolError(str(e)) from e
    return server.tool()(run)


def script(*args, timeout=600):
    r = subprocess.run([os.environ.get("VF_PYTHON") or sys.executable, *map(str, args)], cwd=ROOT, stdin=subprocess.DEVNULL, capture_output=True,
                       timeout=timeout, env=os.environ | {"PYTHONIOENCODING": "utf-8"})
    out = (r.stdout + r.stderr).decode("utf-8", "replace").strip()
    return f"{'ĐẠT' if r.returncode == 0 else 'LỖI'} (mã thoát {r.returncode})\n{out[-6000:]}"


def names(items):
    if bad := [i for i in items if not re.fullmatch(r"[a-z0-9_]+", i)]:
        raise ValueError(f"Tên không hợp lệ: {bad}")
    return items


@tool
def mo_app() -> str:
    """Mở VinaFlash Dev trên máy Android đang nối."""
    return phone.open_app()


@tool
def xem_man_hinh() -> list[str]:
    """Đọc chữ, mã định danh và vị trí mọi thành phần trên màn VinaFlash Dev."""
    return phone.see()


@tool
def cham(muc: str, thu: int = 0) -> str:
    """Chạm vào chữ, hoặc vào mã định danh nếu viết `#ma`. `thu`: phần tử thứ mấy khi trùng, đếm từ 0."""
    return phone.tap(muc, thu)


@tool
def go_chu(chu: str) -> str:
    """Gõ chữ không dấu vào ô đang chọn."""
    return phone.type_text(chu)


@tool
def vuot(huong: Literal["len", "xuong", "trai", "phai"]) -> str:
    """Vuốt ở giữa màn hình. `len` là đẩy nội dung lên để xem phần dưới."""
    return phone.swipe(huong)


@tool
def quay_lai() -> str:
    """Bấm nút Quay lại của máy."""
    return phone.back()


@tool
def chup(ten: str) -> str:
    """Chụp màn VinaFlash Dev, trả về đường dẫn ảnh. App khác chen lên thì không lưu gì."""
    return str(phone.screenshot(ten, SHOTS))


@tool
def nhat_ky(so_dong: int = 80) -> str:
    """Nhật ký của riêng tiến trình VinaFlash Dev, đã che khóa và email."""
    return phone.app_log(so_dong)


@tool
def dung_am(ten: list[str] = []) -> str:
    """Dựng lại các hiệu ứng âm thanh nêu tên rồi kiểm. Không nêu tên thì chỉ kiểm, không ghi gì."""
    built = script("tools/audio/build.py", *names(ten)) + "\n" if ten else ""
    return built + script("tools/audio/build.py", "--check")


@tool
def dung_hoat_anh(chi_kiem: bool = True) -> str:
    """Hoạt ảnh Lottie: `chi_kiem` thì chỉ so tệp đã sinh với nguồn, không thì dựng lại tất cả."""
    return script("tools/animation/build.py", *(["--check"] if chi_kiem else [])) + "\n" + script("tools/animation/check.py")


@tool
def kiem_hinh() -> str:
    """Kiểm ảnh tĩnh SVG xuất từ các bộ xương có khớp nguồn không."""
    return script("tools/animation/still.py", "--check")


@tool
def dung_giong_doc(chi_kiem: bool = True) -> str:
    """Giọng đọc cho khóa học bằng tools/voice/build.py."""
    if not (ROOT / "tools/voice/build.py").exists():
        return "Chưa có tools/voice/build.py. Việc này thuộc lượt 2, mục 7."
    return script("tools/voice/build.py", *(["--check"] if chi_kiem else []))


def _mapping(path):
    return {k.lower(): v for k, v in json.loads(path.read_text(encoding="utf-8")).items()} if path.exists() else {}


@tool
def tra_khoa_hoc(tim: str, toi_da: int = 20) -> list[dict]:
    """Tìm từ, câu hoặc tên bài trong khóa 48 bài, kèm việc đã có giọng đọc và tranh chưa."""
    voice, pictures, low, found = _mapping(VOICE), _mapping(PICTURES), tim.lower(), []
    for unit in json.loads(COURSE.read_text(encoding="utf-8-sig"))["units"]:
        for lesson in unit["lessons"]:
            if low in lesson["title"].lower():
                found.append({"bài": lesson["title"], "chương": unit["title"], "từ": [w["frontText"] for w in lesson["vocabulary"]]})
            for w in lesson["vocabulary"]:
                if any(low in w[k].lower() for k in ("frontText", "backText", "exampleSentence")):
                    word = w["frontText"].lower()
                    found.append({"từ": w["frontText"], "nghĩa": w["backText"], "ví dụ": w["exampleSentence"], "bài": lesson["title"],
                                  "có giọng": word in voice, "có tranh": word in pictures})
            for e in lesson["exercises"]:
                p = e["payload"]
                for text in {p.get(k) for k in ("ttsText", "audioText", "targetSentence", "sourceText")} - {None}:
                    if low in text.lower():
                        found.append({"câu": text, "loại": e["type"], "bài": lesson["title"], "có giọng": text.lower() in voice})
    return found[:max(1, min(toi_da, 100))]


if __name__ == "__main__":
    server.run("stdio")
