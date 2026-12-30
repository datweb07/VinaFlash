"""Mở MCP `vinaflash` bằng môi trường Python riêng của từng máy, để .mcp.json không phải ghi đường dẫn nào.

    python tools/mcp/mo.py vinaflash    .mcp.json gọi, nói chuyện qua stdio
    python tools/mcp/mo.py kiem         xem máy đã có đủ công cụ chưa

Môi trường nằm ở thư mục `vf-mcp` cạnh repo, đổi chỗ bằng biến VF_MCP_HOME. Cách cài: docs/mcp/CAI_DAT.md.
"""
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HOME = Path(os.environ.get("VF_MCP_HOME") or ROOT.parent / "vf-mcp")
PYTHON = HOME / "venv" / ("Scripts/python.exe" if os.name == "nt" else "bin/python")


def main(name):
    adb = shutil.which("adb")
    android = os.environ.get("ANDROID_HOME") or (str(Path(adb).resolve().parents[1]) if adb else None)
    if name == "kiem":
        print("vinaflash      ", "có" if PYTHON.exists() else "THIẾU", "" if android else "(thiếu ANDROID_HOME hoặc adb)")
        print("chrome-devtools", "có" if shutil.which("npx") else "THIẾU Node.js")
        print("stitch         ", "có khóa" if os.environ.get("STITCH_API_KEY") else "chưa đặt biến STITCH_API_KEY")
        return 0
    if name != "vinaflash":
        print(__doc__, file=sys.stderr)
        return 2
    if not PYTHON.exists():
        print(f"Chưa cài {name} trong {HOME}. Xem docs/mcp/CAI_DAT.md.", file=sys.stderr)
        return 1
    env = os.environ | {"VF_PYTHON": sys.executable} | ({"ANDROID_HOME": android} if android else {})
    return subprocess.run([str(PYTHON), str(ROOT / "tools/mcp/may_chu.py")], env=env, cwd=ROOT).returncode


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1] if len(sys.argv) > 1 else ""))
