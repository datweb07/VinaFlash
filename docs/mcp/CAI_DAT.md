# Cài MCP

Cập nhật 30/12/2026, sau lượt 2. Mười hai MCP đã thử, chỉ **ba** cái cho ra kết quả nên được giữ trong `.mcp.json`. Dùng ra sao: [DUNG_HANG_NGAY.md](DUNG_HANG_NGAY.md).

| MCP | Cần gì | Không có thì mất gì |
|---|---|---|
| `vinaflash` | Python ở `D:\vf-mcp\venv` và `adb` | Không có đường an toàn để Claude chạm điện thoại thật |
| `chrome-devtools` | Node.js và Chrome | Không có số đo tốc độ và điểm của web |
| `stitch` | Biến môi trường `STITCH_API_KEY` | Tự phác bố cục |

Mở lần đầu: khởi động lại Claude Code ở thư mục VinaFlash, gõ `/mcp`, duyệt ba MCP của dự án.

**Khóa Stitch** tạo ở `stitch.withgoogle.com` → Settings → API Keys, rồi thêm vào biến môi trường người dùng. Không dán vào chat hay `.mcp.json`.

```powershell
rundll32 sysdm.cpl,EditEnvironmentVariables
```

Xem máy còn thiếu gì:

```powershell
python tools/mcp/mo.py kiem
```

## Đã gỡ

| MCP | Vì sao |
|---|---|
| `playwright` | Bộ kiểm thử `web/admin/e2e` chạy thẳng bằng thư viện Playwright, không cần MCP |
| `blender` | Hình 3D dựng bằng mã `tools/3d/build.py`, chạy Blender không mở cửa sổ |
| `winapp` | `tests/e2e/win.ps1` làm được, và chỉ nhận cửa sổ dựng trong repo |
| `mobile-mcp`, `maestro` | Chỉ dùng cho máy ảo, đợt này không dùng máy ảo |
| `devflow` | Không đọc được cây giao diện khi màn có hoạt ảnh. Đã gỡ cả gói khỏi app |
| `microsoft-learn` | Chưa lần nào cần tới |
| `lottiefiles`, `sentry` | Bạn quyết định bỏ |

Muốn lắp lại cái nào thì xem phiên bản đã thử ở [QUYET_DINH.md](QUYET_DINH.md). Luật chặn trong `.claude/settings.json` và người gác `tools/mcp/gac.py` vẫn còn, nên lắp lại là có hàng rào ngay.

## Thư mục `D:\vf-mcp`

Nằm ngoài repo, xóa cả thư mục là gỡ sạch. Dựng lại được:

| Thư mục | Dùng cho |
|---|---|
| `venv` | MCP `vinaflash`: `pip install -r tools/mcp/requirements.txt` |
| `venv-giong`, `kokoro` | Giọng đọc và tranh: `kokoro-onnx` 0.7.0, `resvg_py` 0.6.0, `vosk` 0.3.45, mô hình Kokoro v1.0. Lệnh ở đầu `tools/voice/build.py` và `tools/pictures/build.py` |
| `blender-5.3.1` | Hình 3D |
| `pw` | Playwright cho `tests/e2e/web.py` và `tools/video/build.py` |
