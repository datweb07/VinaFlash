# Thử đúng nội dung gói nộp Store dưới một định danh khác, tách khỏi VinaFlash đang cài.
#   .\docs\windows-170\thu-goi.ps1        đăng ký, rồi mở "VinaFlash (thử)" từ Start
#   .\docs\windows-170\thu-goi.ps1 -Go    gỡ sạch
# Cần Chế độ nhà phát triển của Windows (máy này đang bật sẵn). Không cần quyền quản trị.
param([switch]$Go)
$ErrorActionPreference = 'Stop'
$goc = (Resolve-Path "$PSScriptRoot\..\..").Path
$goi = "$goc\dist\store\VinaFlash-store-1.7.0.msix"
$thu = "$goc\dist\goi-thu"

Get-AppxPackage VinaFlash.Thu170 | Remove-AppxPackage
if (Test-Path -LiteralPath $thu) { Remove-Item -LiteralPath $thu -Recurse -Force }
if ($Go) { 'Đã gỡ gói thử.'; return }

Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory($goi, $thu)
foreach ($ten in 'AppxBlockMap.xml', '[Content_Types].xml', 'AppxSignature.p7x') {
    if (Test-Path -LiteralPath "$thu\$ten") { Remove-Item -LiteralPath "$thu\$ten" }
}
Get-ChildItem $thu -Recurse -File | Where-Object Name -match '%' |
    ForEach-Object { Rename-Item -LiteralPath $_.FullName ([Uri]::UnescapeDataString($_.Name)) }
$ke = "$thu\AppxManifest.xml"
$chu = [IO.File]::ReadAllText($ke) -replace '(<Identity[^>]*?\bName=")[^"]*', '${1}VinaFlash.Thu170' `
    -replace '(<Identity[^>]*?\bPublisher=")[^"]*', '${1}CN=VinaFlash Thu' `
    -replace 'DisplayName="VinaFlash"', 'DisplayName="VinaFlash (thử)"' -replace '<DisplayName>[^<]*', '<DisplayName>VinaFlash (thử)'
[IO.File]::WriteAllText($ke, $chu)
Add-AppxPackage -Register $ke
'Xong. Mở "VinaFlash (thử)" từ Start.'
