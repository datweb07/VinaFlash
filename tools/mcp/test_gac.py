"""Người gác, .mcp.json và luật chặn."""
import json
import re
import subprocess
import sys

import pytest

import gac

ROOT = gac.ROOT
CONFIG = json.loads((ROOT / ".mcp.json").read_text(encoding="utf-8"))["mcpServers"]
SETTINGS = json.loads((ROOT / ".claude/settings.json").read_text(encoding="utf-8"))
EMU, PHONE = {"device": "emulator-5554"}, {"device": "ABC123"}
HOME = str(gac.HOME)

BLOCKED = [
    ("mobile-mcp__mobile_take_screenshot", PHONE),
    ("mobile-mcp__mobile_take_screenshot", {}),
    ("mobile-mcp__mobile_launch_app", EMU | {"packageName": "com.vinaflash.mobile"}),
    ("mobile-mcp__mobile_open_url", EMU | {"url": "https://example.com"}),
    ("mobile-mcp__mobile_batch_commands", EMU | {"steps": [{"name": "mobile_uninstall_app", "arguments": {"packageName": "x"}}]}),
    ("mobile-mcp__mobile_batch_commands", EMU | {"steps": [{"name": "mobile_click_on_screen_at_coordinates", "arguments": PHONE}]}),
    ("maestro__run", {"device_id": "ABC123", "yaml": "appId: com.vinaflash.mobile.dev"}),
    ("maestro__run", {"device_id": "emulator-5554", "yaml": "appId: com.vinaflash.mobile\n---\n- launchApp"}),
    ("maestro__run_on_cloud", {}),
    ("winapp__launch_app", {"exePath": r"C:\Windows\System32\notepad.exe"}),
    ("winapp__attach_to_app", {"processName": "explorer"}),
    ("playwright__browser_navigate", {"url": "https://vinaflash.example/admin"}),
    ("playwright__browser_navigate", {"url": "http://localhost.evil.example"}),
    ("chrome-devtools__new_page", {"url": "file:///C:/Users"}),
    ("blender__execute_blender_code", {"code": "import subprocess"}),
    ("blender__execute_blender_code", {"code": r"bpy.ops.wm.save_as_mainfile(filepath='C:\\Users\\a.blend')"}),
    ("blender__execute_blender_code", {"code": f"open(r'{HOME}\\..\\VinaFlash\\x')"}),
    ("stitch__generate_screen_from_text", {"prompt": "data:image/png;base64,AAAA"}),
    ("stitch__edit_screens", {"screenshot": "x"}),
    ("lottiefiles__creator_exec", {"code": "export({format: 'mp4'})"}),
]
ALLOWED = [
    ("mobile-mcp__mobile_list_available_devices", {}),
    ("mobile-mcp__mobile_launch_app", EMU | {"packageName": "com.vinaflash.mobile.dev"}),
    ("mobile-mcp__mobile_batch_commands", EMU | {"steps": [{"name": "delay", "arguments": {"ms": 5}}, {"name": "mobile_type_keys", "arguments": {"text": "a"}}]}),
    ("maestro__run", {"device_id": "emulator-5554", "yaml": "appId: com.vinaflash.mobile.dev"}),
    ("maestro__cheat_sheet", {}),
    ("winapp__launch_app", {"exePath": str(ROOT / "src/VinaFlash.Mobile/obj/relcheck/w/VinaFlash.Mobile.exe")}),
    ("playwright__browser_navigate", {"url": "http://localhost:3000/admin"}),
    ("chrome-devtools__navigate_page", {"type": "reload"}),
    ("blender__execute_blender_code", {"code": f"bpy.context.scene.render.filepath = r'{HOME}\\anh\\cup.png'"}),
    ("stitch__generate_screen_from_text", {"prompt": "A calm streak page"}),
    ("lottiefiles__creator_exec", {"code": "createLayer()"}),
]


@pytest.mark.parametrize("name,args", BLOCKED, ids=lambda v: v if isinstance(v, str) else "")
def test_blocked(name, args):
    with pytest.raises(gac.No):
        gac.check("mcp__" + name, args)


@pytest.mark.parametrize("name,args", ALLOWED, ids=lambda v: v if isinstance(v, str) else "")
def test_allowed(name, args):
    gac.check("mcp__" + name, args)


@pytest.mark.parametrize("tool", sorted(gac.WIN_BLIND))
def test_no_blind_keys_into_other_windows(tool, monkeypatch):
    monkeypatch.setattr(gac, "foreground_exe", lambda: r"C:\Program Files\Google\Chrome\Application\chrome.exe")
    with pytest.raises(gac.No):
        gac.check(f"mcp__winapp__{tool}", {})
    monkeypatch.setattr(gac, "foreground_exe", lambda: str(ROOT / "src/VinaFlash.Mobile/obj/relcheck/w/VinaFlash.Mobile.exe"))
    gac.check(f"mcp__winapp__{tool}", {})


def test_attach_refused_while_the_real_app_is_open(monkeypatch):
    ours = str(ROOT / "src/VinaFlash.Mobile/obj/relcheck/w/VinaFlash.Mobile.exe")
    for copies, ok in (([ours], True), ([ours, r"C:\Program Files\VinaFlash\VinaFlash.Mobile.exe"], False), ([], False)):
        monkeypatch.setattr(gac, "running_copies", lambda: copies)
        if ok:
            gac.check("mcp__winapp__attach_to_app", {"processName": "VinaFlash.Mobile"})
        else:
            with pytest.raises(gac.No):
                gac.check("mcp__winapp__attach_to_app", {"processName": "VinaFlash.Mobile"})


@pytest.mark.parametrize("raw,code", [('{"tool_name":"mcp__mobile-mcp__mobile_press_button","tool_input":{"device":"ABC","button":"HOME"}}', 2), ("hỏng", 2),
                                      ('{"tool_name":"mcp__maestro__list_devices","tool_input":{}}', 0)])
def test_the_hook_itself(raw, code):
    r = subprocess.run([sys.executable, str(ROOT / "tools/mcp/gac.py")], input=raw.encode(), capture_output=True)
    assert r.returncode == code and bool(r.stderr) == (code == 2)


def test_config_is_pinned_and_public_safe():
    text = (ROOT / ".mcp.json").read_text(encoding="utf-8")
    assert "@latest" not in text and not re.search(r"[A-Za-z]:[\\/](?!/)|/home/|Users", text)
    for name, s in CONFIG.items():
        packages = [a for a in s.get("args", []) if a.startswith("@") or "-mcp@" in a]
        assert all(re.search(r"@\d+\.\d+\.\d+$", p) for p in packages), name
        if "npx" in s.get("args", []):
            assert packages, name
        assert all(re.fullmatch(r"\$\{\w+(:-)?\}", v) for v in s.get("headers", {}).values()), name


def test_every_rule_names_a_real_server():
    # Các MCP này đã bỏ khỏi cấu hình; luật chặn vẫn để lại phòng khi có ai nối lại
    known = set(CONFIG) | {"sentry", "lottiefiles", "blender", "maestro", "mobile-mcp", "playwright", "winapp"}
    guarded = set(re.search(r"\((.*)\)", SETTINGS["hooks"]["PreToolUse"][0]["matcher"])[1].split("|"))
    assert guarded == set(gac.GUARDS) <= known
    assert {r.split("__")[1] for r in SETTINGS["permissions"]["deny"]} <= known
    assert gac.MOBILE_BANNED == {r.split("__")[2] for r in SETTINGS["permissions"]["deny"] if "mobile-mcp" in r}


def test_our_server_stays_small_and_says_why_it_refuses(monkeypatch):
    import asyncio
    import may_chu
    from mcp.server.mcpserver.exceptions import ToolError
    assert len(asyncio.run(may_chu.server.list_tools())) <= 14
    monkeypatch.setattr(may_chu.phone.vf, "adb", lambda *a, **k: "List of devices attached\n")
    with pytest.raises(ToolError, match="Cần đúng một máy"):
        may_chu.xem_man_hinh()
    with pytest.raises(ToolError, match="Tên không hợp lệ"):
        may_chu.dung_am(["../x"])
