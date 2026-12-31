"""Kiểm kê mọi thứ có trong app Windows bằng cách đọc mã, rồi soi xem mục nào chưa có ca thử.

    python tools/kiem-ke/kiem_ke.py            ghi docs/windows-200/DANH_MUC.csv, báo đỏ mục chưa có ca (mã thoát 1)

Bảng ca thử: docs/windows-200/MA_TRAN.csv. Cột "mã mục" nhận nhiều mã cách nhau dấu cách, và dấu * ở cuối để chỉ cả nhóm;
nhóm lớn (giọng đọc) phải kèm bằng chứng là một tệp liệt kê từng mục.
"""
import csv, json, re, sys
from pathlib import Path

sys.stdout.reconfigure(encoding="utf-8")
GOC = Path(__file__).resolve().parents[2]
APP, LOI = GOC / "src/VinaFlash.Mobile", GOC / "src/VinaFlash.Application"
RA = GOC / "docs/windows-200"
CHU = dict(re.findall(r'<data name="(\w+)"[^>]*><value>(.*?)</value>', (APP / "Resources/Strings/AppStrings.resx").read_text("utf-8-sig"), re.S))


def ma(thu_muc, duoi="*.cs"):
    for p in sorted(thu_muc.rglob(duoi)):
        if not {"obj", "bin", "DevTools"} & set(p.parts):
            yield p, p.read_text("utf-8-sig")


def muc():
    shell = (APP / "AppShell.xaml.cs").read_text("utf-8-sig")
    # Hai trang phòng thử chỉ có trong bản dựng riêng, không tới tay người dùng
    for r in re.findall(r'RegisterRoute\((?:"([^"]+)"|nameof\((\w+)\))', shell):
        ten = r[0] or r[1]
        if ten not in ("reward-playground", "component-gallery", "effects-lab"):
            yield f"TR-{ten}", "Trang", ten, "AppShell.xaml.cs"
    for r in re.findall(r'Route="(\w+)"', (APP / "AppShell.xaml").read_text("utf-8-sig")):
        yield f"TAB-{r}", "Tab", r, "AppShell.xaml"

    goi = re.compile(r'\b(SheetAsync|ConfirmAsync|AlertAsync|ChooseAsync|PromptAsync|Toast|CelebrateAsync)(?:<[^>]*>)?\(')
    loai = {"SheetAsync": "Bảng đáy", "ConfirmAsync": "Hộp hỏi", "AlertAsync": "Hộp báo", "ChooseAsync": "Hộp chọn", "PromptAsync": "Hộp nhập", "Toast": "Thông báo ngắn", "CelebrateAsync": "Màn ăn mừng"}
    for p, s in ma(APP):
        dem = {}
        for m in goi.finditer(s):
            dong = s[s.rfind("\n", 0, m.start()) + 1:m.start()]
            if re.search(r"\b(Task(<[^>]*>)?|void|static|public)\s+(\w+\.)?$", dong) or dong.strip().startswith("//"):
                continue  # chỗ khai báo hàm, không phải chỗ mở
            # Nhún ô trả lời, chọn chỗ bắt đầu sau bài xếp lớp, hàm chuyển tiếp: trùng tên hàm chứ không mở hộp nào
            if re.search(r"(tiles\[i\]|BlankBox|_grid|_view)\.$", dong) or s[m.end():].startswith(("skipAhead", "message, tone", "cancellation")) or p.stem.startswith("AnswerOption"):
                continue
            khoa = re.search(r"AppStrings\.(\w+)", s[m.end():m.end() + 160])
            ten = khoa[1] if khoa else f"L{s.count(chr(10), 0, m.start()) + 1}"
            nhan = f"LP-{p.stem.split('.')[0]}-{ten}"
            dem[nhan] = dem.get(nhan, 0) + 1
            if dem[nhan] == 1:
                yield nhan, loai[m[1]], CHU.get(ten, ten)[:80], f"{p.name}:{s.count(chr(10), 0, m.start()) + 1}"

    for t in re.findall(r"^\s+(\w+) = \d+", (GOC / "src/VinaFlash.Domain/Enums/ExerciseType.cs").read_text("utf-8-sig"), re.M):
        yield f"BT-{t}", "Dạng bài", t, "ExerciseType.cs"
    am = (LOI / "Effects/SoundEffects.cs").read_text("utf-8-sig")
    for t, tep in re.findall(r'\[SoundEffect\.(\w+)\] = new\("(\w+)"', am):
        yield f"AT-{t}", "Hiệu ứng tiếng", tep, "SoundEffects.cs"
    for p in sorted((APP / "Resources/Raw/sfx").iterdir()):
        yield f"TEPAM-{p.stem}", "Tệp tiếng", p.name, "Raw/sfx"
    for p in sorted((APP / "Resources/Raw/voice").rglob("*")):
        if p.is_file() and p.suffix != ".json":
            yield f"GI-{p.stem}", "Giọng đọc", p.name, "Raw/voice"
    for p in sorted((APP / "Resources/Raw/anim").glob("*.json")):
        yield f"HH-{p.stem}", "Hoạt họa", p.name, "Raw/anim"
    for p in sorted((APP / "Resources/Raw/clay").iterdir()):
        yield f"3D-{p.stem}", "Hình 3D", p.name, "Raw/clay"
    for p, s in ma(LOI):
        for lop in ("LearnerFeatures",):
            if m := re.search(rf"static class {lop}\b.*?\n}}", s, re.S):
                for ten, code in re.findall(r'const string (\w+) = "([^"]+)"', m[0]):
                    yield f"CN-{code}", "Công tắc tính năng", ten, p.name
    catalog = (GOC / "src/VinaFlash.Infrastructure.Server/Features/FeatureCatalog.cs").read_text("utf-8-sig")
    for ten, code in re.findall(r'const string (\w+) = "([^"]+)"', re.search(r"static class FeatureCodes\b.*?\n}", catalog, re.S)[0]):
        yield f"CN-{code}", "Công tắc tính năng", ten, "FeatureCatalog.cs"
    phim = (LOI / "Exercises").glob("LessonKey*.cs")
    for p in phim:
        if m := re.search(r"enum LessonKey \{([^}]+)\}", p.read_text("utf-8-sig")):
            for k in m[1].split(","):
                yield f"PT-{k.strip()}", "Phím tắt", k.strip(), p.name
    for k, ten in (("Tab", "Tab, Shift+Tab, phím mũi tên"), ("BatChu", "Ctrl+Alt+phím chọn: tra chữ")):
        yield f"PT-{k}", "Phím tắt", ten, "Platforms/Windows"
    cd = (APP / "Services/AppExperienceServices.cs").read_text("utf-8-sig")
    for ten, khoa in re.findall(r"public \S+ (\w+)\s*\{\s*get[^}]*?set[^}]*?Preferences\.Default\.Set\(\"(\w+)\"", cd, re.S):
        yield f"CD-{khoa}", "Cài đặt", ten, "AppExperienceServices.cs"
    for p, s in ma(APP):
        if p.stem in ("SettingsPage", "NotificationSettingsPage", "PrivacyCompliancePage"):
            for t in sorted(set(re.findall(r"Command\w*=\"\{Binding (\w+)\}", s))):
                yield f"CD-{p.stem}-{t}", "Cài đặt", t, p.name
    for p, s in ma(LOI / "Common"):
        if p.stem == "UserMessageMapper":
            for ten, cau in re.findall(r'const string (\w+) = "([^"]+)"', s):
                yield f"LOI-{ten}", "Câu báo lỗi", cau, p.name


def main():
    RA.mkdir(parents=True, exist_ok=True)
    tat_ca, thay = [], set()
    for m in muc():
        if m[0] not in thay:
            thay.add(m[0])
            tat_ca.append(m)
    ca = []
    if (RA / "MA_TRAN.csv").exists():
        with open(RA / "MA_TRAN.csv", encoding="utf-8-sig", newline="") as f:
            ca = list(csv.DictReader(f))
    dung = {"ĐẠT", "LỖI", "ĐÃ SỬA", "CHƯA THỬ", "KHÔNG ÁP DỤNG"}
    xau = [c["mã ca"] for c in ca if c["kết quả"] not in dung or c["kết quả"] in ("ĐẠT", "ĐÃ SỬA") and not c["bằng chứng"].strip()]
    theo = {}
    for c in ca:
        for khoa in c["mã mục"].split():
            theo.setdefault(khoa, []).append(c)
    nhom = [(k[:-1], v) for k, v in theo.items() if k.endswith("*") and len(k) > 2]
    trong = []
    with open(RA / "DANH_MUC.csv", "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(["mã mục", "loại", "tên", "chỗ khai báo", "ca thử"])
        for m in tat_ca:
            cua = theo.get(m[0], []) + [c for dau, v in nhom if m[0].startswith(dau) for c in v]
            that = [c for c in cua if c["kết quả"] != "CHƯA THỬ"]
            if not that:
                trong.append(m)
            w.writerow([*m, " ".join(c["mã ca"] for c in cua)])
    dem = {}
    for m in tat_ca:
        dem[m[1]] = dem.get(m[1], 0) + 1
    print(len(tat_ca), "mục:", ", ".join(f"{k} {v}" for k, v in dem.items()))
    print(len(ca), "ca:", {k: sum(c["kết quả"] == k for c in ca) for k in dung})
    lac = [k for k in theo if k != "*" and not (k in thay or k.endswith("*") and any(t.startswith(k[:-1]) for t in thay))]
    for ten, ds in (("Ca sai khuôn hoặc thiếu bằng chứng", xau), ("Mã mục không có trong mã nguồn", lac)):
        if ds:
            print("ĐỎ:", ten, ds[:20])
    if trong:
        print(f"ĐỎ: {len(trong)} mục chưa có ca thử:")
        for m in trong[: 400 if "-v" in sys.argv else 15]:
            print("  ", m[0], "|", m[2])
    if xau or trong or lac:
        sys.exit(1)
    print("XANH: mục nào cũng có ca thử")


if __name__ == "__main__":
    main()
