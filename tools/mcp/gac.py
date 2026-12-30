"""Người gác: Claude Code gọi tệp này trước mỗi lần dùng MCP (hook PreToolUse trong .claude/settings.json).

Luật `deny` chỉ chặn được theo tên công cụ. Tệp này chặn theo nội dung: máy nào, gói nào, cửa sổ nào, địa chỉ nào.
Thoát mã 2 là từ chối. Gặp lỗi bất ngờ cũng từ chối.
"""
import json
import os
import re
import subprocess
import sys
from pathlib import Path
from urllib.parse import urlsplit

ROOT = Path(__file__).resolve().parents[2]
HOME = Path(os.environ.get("VF_MCP_HOME") or ROOT.parent / "vf-mcp")
REAL_APP = re.compile(r"com\.vinaflash\.mobile(?![\w.])")
MOBILE_BANNED = {"mobile_login_to_cloud_provider", "mobile_list_remote_devices", "mobile_allocate_remote_device",
                 "mobile_release_remote_device", "mobile_open_url", "mobile_uninstall_app"}
# Công cụ gửi phím, chuột tới bất cứ cửa sổ nào đang ở trên cùng
WIN_BLIND = {"press_key", "press_key_combo", "type_text", "click_at_coordinates", "drag_element"}
# Mã chạy trong Blender: chỉ chặn được đường ra ngoài thường gặp, không phải lớp bảo vệ tuyệt đối
BLENDER_BANNED = re.compile(r"\b(subprocess|socket|ctypes|shutil|urllib|requests|http\.client|winreg|importlib|__import__|os\.(system|popen|remove|unlink|rmdir|environ|startfile|exec\w*|spawn\w*))\b")
DRIVE_PATH = re.compile(r"(?<![A-Za-z])[A-Za-z]:[\\/][^\"'\n]*|\\\\[\w.]+\\[^\"'\n]*")


class No(Exception):
    pass


def strings(value):
    if isinstance(value, str):
        yield value
    elif isinstance(value, dict):
        for k, v in value.items():
            yield from strings(v)
    elif isinstance(value, list):
        for v in value:
            yield from strings(v)


def inside(path, folder):
    try:
        return Path(os.path.abspath(path)).is_relative_to(Path(os.path.abspath(folder)))
    except ValueError:
        return False


def emulator(serial):
    if not re.fullmatch(r"emulator-\d+", str(serial or "")):
        raise No("Chỉ được dùng trên máy ảo (emulator-…). Điện thoại thật chỉ đi qua MCP vinaflash.")


def no_real_app(value):
    if any(REAL_APP.search(s) for s in strings(value)):
        raise No("Không được chạm com.vinaflash.mobile. Dùng com.vinaflash.mobile.dev hoặc com.vinaflash.e2e.")


def mobile(tool, args):
    if tool in MOBILE_BANNED:
        raise No(f"{tool} bị cấm trong dự án.")
    if tool == "mobile_list_available_devices":
        return
    emulator(args.get("device"))
    no_real_app(args)
    for step in args.get("steps") or []:  # công cụ gộp nhiều bước không được là đường vòng
        if step.get("name") != "delay":
            mobile(step.get("name"), {"device": args.get("device")} | (step.get("arguments") or {}))


def maestro(tool, args):
    if "cloud" in tool:
        raise No("Không dùng Maestro Cloud.")
    if tool in ("run", "take_screenshot", "inspect_screen"):
        emulator(args.get("device_id"))
    no_real_app(args)
    files = [ROOT / f for f in args.get("files") or []]
    if args.get("dir"):
        files += [f for f in (ROOT / args["dir"]).rglob("*") if f.suffix in (".yaml", ".yml")]
    for f in files:
        no_real_app(f.read_text(encoding="utf-8"))


def foreground_exe():
    import ctypes
    from ctypes import wintypes
    user, kernel = ctypes.WinDLL("user32"), ctypes.WinDLL("kernel32")
    user.GetForegroundWindow.restype, kernel.OpenProcess.restype = wintypes.HWND, wintypes.HANDLE
    user.GetWindowThreadProcessId.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.DWORD)]
    kernel.QueryFullProcessImageNameW.argtypes = [wintypes.HANDLE, wintypes.DWORD, wintypes.LPWSTR, ctypes.POINTER(wintypes.DWORD)]
    kernel.CloseHandle.argtypes = [wintypes.HANDLE]
    pid = wintypes.DWORD()
    user.GetWindowThreadProcessId(user.GetForegroundWindow(), ctypes.byref(pid))
    handle = kernel.OpenProcess(0x1000, False, pid.value)
    if not handle:
        return ""
    name, size = ctypes.create_unicode_buffer(1024), wintypes.DWORD(1024)
    kernel.QueryFullProcessImageNameW(handle, 0, name, ctypes.byref(size))
    kernel.CloseHandle(handle)
    return name.value


def running_copies():
    out = subprocess.run(["powershell", "-NoProfile", "-Command", "[Console]::OutputEncoding=[Text.Encoding]::UTF8; (Get-Process VinaFlash.Mobile -EA SilentlyContinue).Path"],
                         stdin=subprocess.DEVNULL, capture_output=True, timeout=20).stdout
    return out.decode("utf-8", "replace").split("\n")


def test_build(path):
    path = (path or "").strip()
    return Path(path).name.lower() == "vinaflash.mobile.exe" and inside(path, ROOT / "src" / "VinaFlash.Mobile")


def winapp(tool, args):
    if tool == "launch_app" and not test_build(args.get("exePath")):
        raise No("Chỉ được mở VinaFlash.Mobile.exe dựng trong repo.")
    if tool == "attach_to_app":
        copies = [p for p in running_copies() if p.strip()]
        if args.get("processName") != "VinaFlash.Mobile" or not copies or not all(test_build(p) for p in copies):
            raise No("Chỉ được nối vào VinaFlash bản thử, và khi không có bản VinaFlash nào khác đang mở.")
    if tool in WIN_BLIND and not test_build(foreground_exe()):
        raise No("Cửa sổ trên cùng không phải VinaFlash bản thử, phím hay chuột sẽ rơi vào app khác.")


def browser(tool, args):
    url = args.get("url")
    if url and url != "about:blank" and (urlsplit(url).scheme not in ("http", "https") or urlsplit(url).hostname not in ("localhost", "127.0.0.1")):
        raise No("Trình duyệt kiểm thử chỉ được mở web chạy ở máy (localhost).")


def blender(tool, args):
    for text in strings(args):
        if hit := BLENDER_BANNED.search(text):
            raise No(f"Mã chạy trong Blender không được dùng {hit.group()}.")
        for path in DRIVE_PATH.findall(text.replace("\\\\", "\\")):
            if not inside(path, HOME):
                raise No(f"Blender chỉ được đọc và ghi trong {HOME}.")


def stitch(tool, args):
    if any("base64" in s or DRIVE_PATH.search(s) for s in strings(args)) or any(re.search("image|screenshot|file", k, re.I) for k in args if tool != "download_file"):
        raise No("Chỉ mô tả bằng lời cho Stitch, không gửi ảnh chụp hay tệp.")


def lottiefiles(tool, args):
    if any(re.search(r"\b(mp4|webm|video/)", s, re.I) for s in strings(args)):
        raise No("Không kết xuất video ở LottieFiles vì tốn điểm.")


GUARDS = {"mobile-mcp": mobile, "maestro": maestro, "winapp": winapp, "playwright": browser, "chrome-devtools": browser,
          "blender": blender, "stitch": stitch, "lottiefiles": lottiefiles}


def check(full_name, args):
    _, server, tool = full_name.split("__", 2)
    if server in GUARDS:
        GUARDS[server](tool, args or {})


if __name__ == "__main__":
    sys.stderr.reconfigure(encoding="utf-8")
    try:
        call = json.loads(sys.stdin.buffer.read().decode("utf-8"))
        check(call["tool_name"], call.get("tool_input"))
    except No as e:
        print(e, file=sys.stderr)
        sys.exit(2)
    except Exception as e:
        print(f"Người gác gặp lỗi nên từ chối: {type(e).__name__}: {e}", file=sys.stderr)
        sys.exit(2)
