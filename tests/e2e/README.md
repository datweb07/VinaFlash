# Kiểm thử đầu cuối

Kịch bản bấm app thật qua `adb` (Android), UI Automation (Windows) và trình duyệt (web quản trị), rồi đối chiếu database.
Chỉ chạy với API và database Docker ở máy. Gói `com.vinaflash.mobile` và API không phải localhost bị từ chối ngay từ đầu.

## Chuẩn bị

1. API ở máy: đặt `JWT_SECRET_KEY` (ít nhất 32 ký tự ngẫu nhiên) rồi `docker compose up -d --build api`.
2. Một máy ảo Android đang bật, ba thang hoạt ảnh đặt về 0 để `uiautomator` đọc được màn hình có Flashy.
3. Bản thử cài song song với bản đang dùng. Chép `Platforms/Android/AndroidManifest.xml` thành `obj/e2e.AndroidManifest.xml`
   và thêm `android:usesCleartextTraffic="true"` vào thẻ `application` (API ở máy chạy HTTP), rồi trong PowerShell ở thư mục gốc:

   ```powershell
   $env:API_BASE_URL='http://10.0.2.2:8080'
   dotnet build src/VinaFlash.Mobile -c Release -f net10.0-android -r android-x64 -p:MobileTargetFramework=net10.0-android -p:AndroidPackageFormat=apk -p:ApplicationId=com.vinaflash.e2e '-p:AndroidManifest=obj\e2e.AndroidManifest.xml' '-p:OutputPath=obj\relcheck\a\' '-p:IntermediateOutputPath=obj\relcheck\ia\'
   adb install -r src/VinaFlash.Mobile/obj/relcheck/a/com.vinaflash.e2e-Signed.apk
   ```
4. `pip install pillow` nếu muốn ảnh nhỏ (không có thì lưu PNG).

## Chạy

| Lệnh (trong `tests/e2e`) | Việc |
|---|---|
| `python tai_khoan.py` | Tạo tài khoản thử |
| `python chay.py` | Chạy mọi nhóm trên Android |
| `python chay.py cuahang banbe` | Chỉ chạy vài nhóm |
| `python windows.py` | Luồng chính trên app Windows (lệnh build ở đầu tệp) |
| `python muoi.py 3` | Chín kịch bản chính trên app Windows, mỗi cái ba lần liền, ghi `docs/mcp/MUOI_KICH_BAN.csv`. Điều kiện ở đầu tệp |
| `python them.py [mã …]` | Các ca lẻ trên app Windows, cùng điều kiện với `muoi.py` |
| `python web.py <thư mục có @playwright/test>` | Web quản trị, cần `npx next dev` với `VINAFLASH_API_URL=http://localhost:8080`; web chạy ở cổng khác 3000 thì đặt `ADMIN_BASE_URL` |
| `python vf.py ls` | Xem chữ trên màn hình hiện tại |

`khach` xóa dữ liệu app rồi đăng ký mới; `dangnhap` chuyển sang tài khoản `lau`; các nhóm sau dùng tài khoản đó.

Kết quả ghi vào `docs/kiem-thu/MA_TRAN.csv`, ảnh ở `docs/kiem-thu/anh/`. Mật khẩu thử nằm ở `%TEMP%\vinaflash-e2e.json`, ngoài repo.
