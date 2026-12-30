"""python -m pytest tools/mcp   (không cần điện thoại: máy Android ở đây là giả)"""
import io
import re
import shlex

import pytest

import dien_thoai as phone

OURS, OTHER = phone.APP, "com.zing.zalo"


def focus(pkg, resumed=None):
    return (f"  mCurrentFocus=Window{{a1 u0 {pkg}/{pkg}.MainActivity}}\n  mFocusedApp=ActivityRecord{{b2 u0 {pkg}/.MainActivity t9}}\n"
            f"  topResumedActivity=ActivityRecord{{b2 u0 {resumed or pkg}/.MainActivity t9}}\n")


class Fake:
    """`tops`: app ở trên cùng ở từng lần hỏi; hết danh sách thì giữ giá trị cuối."""

    def __init__(self, *tops, at_touch=None, text="Tiếp tục", node_pkg=OURS):
        self.tops, self.at_touch, self.touched, self.asked = list(tops), at_touch, [], 0
        self.xml = (f'<?xml version="1.0"?><hierarchy><node text="{text}" resource-id="{OURS}:id/lesson_next" class="android.widget.Button" package="{node_pkg}" '
                    f'enabled="true" bounds="[0,0][100,60]"/><node text="" resource-id="lesson_close" class="android.view.View" package="{node_pkg}" enabled="true" bounds="[0,80][40,120]"/></hierarchy>')

    def top(self):
        self.asked += 1
        return self.tops.pop(0) if len(self.tops) > 1 else self.tops[0]

    def adb(self, *args, raw=False, timeout=60):
        if args[0] == "devices":
            return "List of devices attached\nABC123\tdevice\n"
        if args[:2] == ("exec-out", "screencap"):
            from PIL import Image
            out = io.BytesIO()
            Image.new("RGB", (90, 160)).save(out, "PNG")
            return out.getvalue()
        if args[0] == "exec-out":
            return self.xml
        cmd = args[1]
        if cmd == phone.ASK:
            top = self.top()
            return focus(top) if re.fullmatch(r"[\w.]+", top) else top
        if cmd.startswith("f=$("):
            if (self.at_touch or OURS) != OURS:
                return phone.REFUSED
            self.touched.append(re.search(r"\) (input .*?);;", cmd)[1])
        if cmd == "wm size":
            return "Physical size: 1080x2400"
        return ""


@pytest.fixture
def machine(monkeypatch):
    monkeypatch.delenv("VF_SERIAL", raising=False)
    monkeypatch.setenv("ANDROID_SERIAL", "")
    monkeypatch.setattr(phone.time, "sleep", lambda _: None)

    def use(*tops, **options):
        fake = Fake(*tops, **options)
        monkeypatch.setattr(phone.vf, "adb", fake.adb)
        return fake
    return use


def test_only_the_dev_package():
    assert phone.vf.APP == "com.vinaflash.mobile.dev"


def test_reads_and_taps_by_text_or_id(machine):
    m = machine(OURS)
    assert any("#lesson_next" in line for line in phone.see()) and any("#lesson_close" in line for line in phone.see())
    phone.tap("Tiếp tục")
    phone.tap("#lesson_close")
    assert m.touched == ["input tap 50 30", "input tap 20 100"]


@pytest.mark.parametrize("top", [
    OTHER, "com.vinaflash.mobile", "com.android.intentresolver", OURS + ".other",
    "  mCurrentFocus=null\n", "", "  mCurrentFocus=Window{a u0 NotificationShade}\n" + focus(OURS).split("\n", 1)[1],
    focus(OURS, resumed=OTHER),  # chia đôi màn hình
], ids=["app khác", "bản đang dùng", "bảng chia sẻ", "tên gần giống", "chưa có cửa sổ", "máy không trả lời", "bảng thông báo", "chia đôi màn hình"])
@pytest.mark.parametrize("act", [phone.see, phone.back, lambda: phone.tap("Tiếp tục"), lambda: phone.type_text("a"), lambda: phone.swipe("len")])
def test_refuses_when_not_on_top(machine, top, act):
    m = machine(top)
    with pytest.raises(phone.Refused):
        act()
    assert not m.touched


def test_asks_again_for_every_step(machine):
    m = machine(OURS)
    phone.tap("Tiếp tục")
    assert m.asked == 4  # đọc màn: trước, sau; chạm: trước, sau


def test_other_app_slips_in_between_reading_and_tapping(machine):
    m = machine(OURS, OURS, OTHER)
    with pytest.raises(phone.Refused):
        phone.tap("Tiếp tục")
    assert not m.touched


def test_other_app_slips_in_at_the_very_moment_of_tapping(machine):
    m = machine(OURS, at_touch=OTHER)
    with pytest.raises(phone.Refused):
        phone.tap("Tiếp tục")
    assert not m.touched


def test_text_read_while_another_app_appears_is_thrown_away(machine):
    machine(OURS, OTHER)
    with pytest.raises(phone.Refused) as e:
        phone.see()
    assert "Tiếp tục" not in str(e.value) and OTHER not in str(e.value)
    machine(OURS, text="Tên người quen", node_pkg=OTHER)
    with pytest.raises(phone.Refused) as e:
        phone.see()
    assert "Tên người quen" not in str(e.value)


def test_screenshot_is_never_kept_when_another_app_appears(machine, tmp_path):
    machine(OURS, OTHER)
    with pytest.raises(phone.Refused):
        phone.screenshot("thu", tmp_path)
    assert not list(tmp_path.iterdir())
    machine(OURS)
    assert phone.screenshot("thu", tmp_path).exists()
    with pytest.raises(ValueError):
        phone.screenshot("../ra-ngoai", tmp_path)


def test_swipe_stays_away_from_the_edges(machine):
    m = machine(OURS)
    for way in ("len", "xuong", "trai", "phai"):
        phone.swipe(way)
    for move in m.touched:
        x1, y1, x2, y2 = map(int, move.split()[2:6])
        assert all(1080 * .2 <= x <= 1080 * .8 for x in (x1, x2)) and all(2400 * .25 <= y <= 2400 * .75 for y in (y1, y2))


def test_typing_cannot_break_out_of_the_quotes(machine):
    m = machine(OURS)
    phone.type_text("a'; reboot; 'b")
    assert shlex.split(m.touched[0]) == ["input", "text", "a';%sreboot;%s'b"]
    for bad in ("xin chào", "a\nb"):
        with pytest.raises(ValueError):
            phone.type_text(bad)


def test_needs_exactly_one_device(machine, monkeypatch):
    machine(OURS)
    monkeypatch.setattr(phone.vf, "adb", lambda *a, **k: "List of devices attached\nA\tdevice\nemulator-5554\tdevice\n")
    with pytest.raises(phone.Refused):
        phone.see()


def test_log_hides_secrets():
    text = phone.SECRETS.sub("[đã che]", "Authorization: Bearer abc.def user@example.com token=xyz123")
    assert not any(s in text for s in ("abc.def", "user@example.com", "xyz123"))


def test_log_returns_no_more_lines_than_asked(monkeypatch):
    monkeypatch.setattr(phone, "choose_device", lambda: None)
    monkeypatch.setattr(phone.vf, "sh", lambda cmd: "123" if cmd.startswith("pidof") else "\r\n".join(f"dòng {i} " + "x" * 900 for i in range(200)))
    log = phone.app_log(15).splitlines()
    assert len(log) == 15 and log[-1].startswith("dòng 199") and max(map(len, log)) <= 300
