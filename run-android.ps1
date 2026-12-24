$sdk = "D:\Sdk"
$adb = "$sdk\platform-tools\adb.exe"
$csproj = "src\VinaFlash.Mobile\VinaFlash.Mobile.csproj"

$pkg = ("$(dotnet msbuild $csproj -p:TargetFramework=net10.0-android -p:AndroidSdkDirectory="$sdk" -getProperty:ApplicationId 2>$null)").Trim()
if (-not $pkg) {
    Write-Error "Không đọc được ApplicationId. Hãy gán trực tiếp `$pkg = '<id_trong_csproj>'."
    return
}

dotnet build $csproj -t:Run -f net10.0-android -p:AndroidSdkDirectory="$sdk"
if ($LASTEXITCODE -ne 0) { return }

$appPid = $null
for ($i = 0; $i -lt 15; $i++) {
    $rawPid = & $adb shell pidof $pkg 2>$null
    $appPid = ("$rawPid" -split '\s+' | Where-Object { $_ -match '^\d+$' } | Select-Object -First 1)
    if ($appPid) { break }
    Start-Sleep -Seconds 1
}

if (-not $appPid) {
    Write-Warning "Không lấy được PID của $pkg (có thể app chưa mở kịp hoặc bị văng khi khởi động)."
    return
}

Write-Host "App đang chạy: $pkg (PID: $appPid). Nhấn Ctrl+C để dừng app." -ForegroundColor Green

try {
    & $adb logcat --pid=$appPid -v time
}
finally {
    Write-Host "`nĐang dừng app $pkg..." -ForegroundColor Yellow
    & $adb shell am force-stop $pkg
    Write-Host "Đã dừng app." -ForegroundColor Green
}