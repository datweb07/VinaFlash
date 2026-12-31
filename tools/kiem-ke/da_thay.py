"""Đổi sổ ghi của bản phòng thử (biến VF_SEEN, xem Services/LabSeen.cs) thành ca thử trong MA_TRAN.csv.

    python tools/kiem-ke/da_thay.py <tệp sổ ghi>

Mỗi dòng sổ là một trang, bảng, hộp, thông báo, tiếng hay hình mà app đã thật sự đưa ra trong lúc thử.
Ghi gộp vào docs/windows-200/DA_THAY.tsv (bằng chứng) rồi thêm một ca THAY-<mã mục> cho mỗi mục nhận ra được.
"""
import csv, html, re, sys
from pathlib import Path
import kiem_ke as kk

LOAI = {"Toast": {"Thông báo ngắn"}, "Dialog": {"Hộp hỏi", "Hộp báo", "Hộp nhập"}, "Sheet": {"Bảng đáy", "Hộp chọn"}, "Celebrate": {"Màn ăn mừng"}}


def khuon(chu):
    """Câu có chỗ trống {0} thành biểu thức khớp nguyên câu. Bản Windows đổi "chạm" thành "bấm"."""
    chu = html.unescape(chu).replace("chạm trần", "đạt trần").replace("chạm", "bấm").replace("Chạm", "Bấm")
    return re.compile(".*?".join(re.escape(p) for p in re.split(r"\{\d[^}]*\}", " ".join(chu.split()))), re.S)


def main():
    muc = list({m[0]: m for m in kk.muc()}.values())
    ma = {m[0] for m in muc}
    noi = {}
    for m in muc:
        if m[0].startswith("LP-"):
            _, tep, ten = m[0].split("-", 2)
            noi.setdefault(tep, []).append((m[0], m[1], khuon(kk.CHU[ten]) if ten in kk.CHU else None))
    gop, moi, thay = {}, {}, {}
    for f in (kk.RA / "DA_THAY.tsv", Path(sys.argv[1])):
        if not f.exists():
            continue
        for dong in f.read_text("utf-8").splitlines():
            o = (dong.split("\t") + ["", ""])[:4]
            if o[0] == "lần":
                continue
            so = int(o[0]) if o[0].isdigit() else 1
            khoa = tuple(re.sub(r"[0-9a-f]{8}-[0-9a-f-]{27}", "…", x)[:160] for x in o[1:])
            kho = gop if o[0].isdigit() else moi
            kho[khoa] = kho.get(khoa, 0) + so
    for khoa, so in moi.items():
        gop[khoa] = max(gop.get(khoa, 0), so)  # chạy lại trên cùng một sổ thì số lần không nhân đôi
    for (loai, chu, tu) in gop:
        nhan = []
        if loai == "Page":
            duong = chu.split(" ", 1)[-1].split("?")[0]
            nhan = [f"TR-{p}" for p in duong.split("/") if f"TR-{p}" in ma] + [f"TAB-{p}" for p in duong.split("/") if f"TAB-{p}" in ma]
        elif loai == "Sound":
            hieu, tep = chu.split()[:2]
            nhan = [f"AT-{hieu}", f"TEPAM-{tep}"]
        elif loai in ("Voice", "Anim", "Clay", "Key"):
            dau = {"Voice": "GI-", "Anim": "HH-", "Clay": "3D-", "Key": "PT-"}[loai]
            nhan = [dau + p for p in (chu.split() if loai == "Clay" else chu.split()[:1])]
        else:
            gon = " ".join(chu.split())
            for tep in tu.split("<"):
                for m, kieu, mau in noi.get(tep, []):
                    if kieu in LOAI[loai] and (mau is None and len([1 for x in noi[tep] if x[1] == kieu]) == 1 or mau is not None and (mau.match(gon) if len(mau.pattern) > 4 else False)):
                        nhan.append(m)
        for m in nhan:
            if m in ma:
                thay.setdefault(m, (loai, chu, tu))
    with open(kk.RA / "DA_THAY.tsv", "w", encoding="utf-8", newline="\n") as f:
        f.write("lần\tloại\tnội dung\tnơi gọi\n")
        for k in sorted(gop):
            f.write("\t".join([str(gop[k]), *k]) + "\n")
    bang = kk.RA / "MA_TRAN.csv"
    with open(bang, encoding="utf-8-sig", newline="") as f:
        dong = list(csv.DictReader(f))
    cot = list(dong[0])
    dong = [d for d in dong if not d["mã ca"].startswith("THAY-")]
    for m, (loai, chu, tu) in sorted(thay.items()):
        dong.append(dict(zip(cot, [f"THAY-{m}", m, "T", "Trong lúc chạy các ca khác", "Thao tác của các ca khác", "App đưa mục này ra, không văng", f"{loai}: {chu}"[:200], "DA_THAY.tsv", "ĐẠT", ""])))
    with open(bang, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, cot)
        w.writeheader()
        w.writerows(dong)
    print(len(gop), "dòng sổ khác nhau,", len(thay), "mục đã thấy")


if __name__ == "__main__":
    main()
