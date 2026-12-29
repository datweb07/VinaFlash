# Đóng gói MSIX cho Microsoft Store. Store tự ký miễn phí khi nộp nên gói ở đây chưa ký.
# Cần 3 biến môi trường, chép từ Partner Center → Product management → Product identity:
#   MSIX_IDENTITY_NAME   (Package/Identity/Name)
#   MSIX_PUBLISHER       (Package/Identity/Publisher, dạng CN=...)
#   MSIX_PUBLISHER_NAME  (Package/Properties/PublisherDisplayName)
param([string]$OutputDir = "./dist/store")
$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot/../.."
$project = "$root/src/VinaFlash.Mobile/VinaFlash.Mobile.csproj"
$manifest = "$root/src/VinaFlash.Mobile/Platforms/Windows/Package.appxmanifest"
foreach ($name in "MSIX_IDENTITY_NAME", "MSIX_PUBLISHER") {
    if (-not [Environment]::GetEnvironmentVariable($name)) { throw "Thiếu biến $name. Xem docs/BIEN_MOI_TRUONG.md." }
}

$version = ([xml](Get-Content $project -Raw)).SelectSingleNode("//ApplicationDisplayVersion").InnerText
$original = [IO.File]::ReadAllText($manifest)
try {
    $xml = New-Object Xml.XmlDocument
    $xml.PreserveWhitespace = $true
    $xml.LoadXml($original)
    $xml.Package.Identity.SetAttribute("Name", $env:MSIX_IDENTITY_NAME)
    $xml.Package.Identity.SetAttribute("Publisher", $env:MSIX_PUBLISHER)
    # Store yêu cầu số cuối luôn là 0
    $xml.Package.Identity.SetAttribute("Version", "$version.0")
    if ($env:MSIX_PUBLISHER_NAME) { $xml.Package.Properties.PublisherDisplayName = $env:MSIX_PUBLISHER_NAME }
    $xml.Save($manifest)

    # Dựng sạch: thư mục tạm cũ có thể giữ biểu tượng app của bản trước và đưa nhầm vào gói
    foreach ($stale in "obj/Release/net10.0-windows10.0.19041.0", "obj/x64/Release") {
        $stale = "$root/src/VinaFlash.Mobile/$stale"
        if (Test-Path $stale) { Remove-Item $stale -Recurse -Force }
    }
    $temp = Join-Path ([IO.Path]::GetTempPath()) "vinaflash-msix-$PID"
    dotnet publish $project -p:MobileTargetFramework=net10.0-windows10.0.19041.0 -f net10.0-windows10.0.19041.0 -c Release `
        -r win-x64 --self-contained true -p:VfMsix=true -p:WindowsAppSDKSelfContained=true `
        -p:GenerateAppxPackageOnBuild=true -p:AppxPackageSigningEnabled=false "-p:AppxPackageDir=$temp/" -v q -nologo
    if ($LASTEXITCODE -ne 0) { throw "Đóng gói MSIX thất bại." }

    New-Item -ItemType Directory -Force $OutputDir | Out-Null
    $package = Get-ChildItem $temp -Recurse -Filter "VinaFlash*.msix" | Select-Object -First 1
    if (-not $package) { throw "Không tìm thấy tệp .msix sau khi đóng gói." }
    $target = Join-Path $OutputDir "VinaFlash-store-$version.msix"
    Copy-Item $package.FullName $target -Force
    Get-Item $target | Select-Object Name, Length
}
finally {
    [IO.File]::WriteAllText($manifest, $original)
}
