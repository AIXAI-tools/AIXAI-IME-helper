# build-exe.ps1 — 用 Windows 內建 csc.exe (4.8) 編譯 src-cs/*.cs 成 dist/IME-Helper.exe
# 用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File build-exe.ps1 -Fake   （使用 FakeBackend）
#   powershell -NoProfile -ExecutionPolicy Bypass -File build-exe.ps1         （使用正式 Backend）

param(
    [switch]$Fake
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$srcDir = Join-Path $root 'src-cs'
$distDir = Join-Path $root 'dist'
$outExe = Join-Path $distDir 'IME-Helper.exe'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$smaDll = 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL\System.Management.Automation\v4.0_3.0.0.0__31bf3856ad364e35\System.Management.Automation.dll'

if (-not (Test-Path -LiteralPath $csc)) { throw "csc.exe not found: $csc" }
if (-not (Test-Path -LiteralPath $smaDll)) { throw "System.Management.Automation.dll not found: $smaDll" }

$allCs = @(Get-ChildItem -LiteralPath $srcDir -Filter '*.cs' | Sort-Object Name)
if ($allCs.Count -eq 0) { throw "No .cs files found in $srcDir" }

# Check line limit (<= 1000 lines per .cs file)
foreach ($f in $allCs) {
    $lines = ([IO.File]::ReadAllText($f.FullName) -split "`r?`n").Count
    if ($lines -gt 1000) { throw "$($f.Name) exceeds 1000 lines ($lines lines)" }
}

# -Fake 編進 FakeBackend 並排除 Backend*.cs；正式版排除 FakeBackend.cs
if ($Fake) {
    $csFiles = @($allCs | Where-Object { $_.Name -notlike 'Backend*.cs' })
} else {
    $csFiles = @($allCs | Where-Object { $_.Name -ne 'FakeBackend.cs' })
}

New-Item -ItemType Directory -Force $distDir | Out-Null

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/utf8output',
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Drawing.dll',
    '/r:System.Web.Extensions.dll',
    "/r:$smaDll",
    "/out:$outExe"
)

if ($Fake) {
    $cscArgs += '/define:USE_FAKE_BACKEND'
}

$manifest = Join-Path $srcDir 'app.manifest'
if (Test-Path -LiteralPath $manifest) {
    $cscArgs += "/win32manifest:$manifest"
}

$assetsDir = Join-Path $root 'assets'
if (Test-Path -LiteralPath $assetsDir) {
    $ico = Get-ChildItem -LiteralPath $assetsDir -Filter '*.ico' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($ico) {
        $cscArgs += "/win32icon:$($ico.FullName)"
    }
}

foreach ($f in $csFiles) {
    $cscArgs += $f.FullName
}

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed (exit code $LASTEXITCODE)" }

$info = Get-Item -LiteralPath $outExe
$hash = (Get-FileHash -LiteralPath $outExe -Algorithm SHA256).Hash.ToLower()
$mode = if ($Fake) { 'FakeBackend' } else { 'Backend' }
Write-Host ("Built " + $outExe + " (" + $mode + ", " + $csFiles.Count + " files, " + $info.Length + " bytes, SHA256 " + $hash + ")")
