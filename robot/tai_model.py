"""Tải model nhận mặt của OpenCV (39 MB) và giọng đọc Piper (63 MB). Chỉ cần chạy một lần."""
import hashlib
import urllib.request

from config import THU_MUC

GOC = "https://huggingface.co/"
GIONG = "rhasspy/piper-voices/resolve/main/vi/vi_VN/vais1000/medium"
MODEL = {
    "face_detection_yunet_2023mar.onnx": (
        "opencv/face_detection_yunet/resolve/main",
        "8f2383e4dd3cfbb4553ea8718107fc0423210dc964f9f4280604804ed2552fa4",
    ),
    "face_recognition_sface_2021dec.onnx": (
        "opencv/face_recognition_sface/resolve/main",
        "0ba9fbfa01b5270c96627c4ef784da859931e02f04419c829e83484087c34e79",
    ),
    "vi_VN-vais1000-medium.onnx.json": (
        GIONG,
        "19240ab1eb13e5eb9c7dd00f9d1de5db08ff88d591c5008cbd24f1a25f51e13a",
    ),
    "vi_VN-vais1000-medium.onnx": (
        GIONG,
        "0567643f67b8329a46b3f0b549befc58e1e7e21ef558677768068d23a41d8471",
    ),
}


def main():
    thu_muc = THU_MUC / "models"
    thu_muc.mkdir(exist_ok=True)
    for ten, (kho, ma) in MODEL.items():
        dich = thu_muc / ten
        if dich.exists():
            print("Đã có", ten)
            continue
        print("Đang tải", ten, "...")
        with urllib.request.urlopen(f"{GOC}{kho}/{ten}") as r:
            du_lieu = r.read()
        if hashlib.sha256(du_lieu).hexdigest() != ma:
            raise SystemExit(f"{ten} tải về bị sai mã kiểm tra, hãy thử lại.")
        dich.write_bytes(du_lieu)
    print("Xong!")


if __name__ == "__main__":
    main()
