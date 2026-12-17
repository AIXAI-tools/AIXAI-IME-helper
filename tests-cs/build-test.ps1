# build-test.ps1 — 用 Windows 內建 csc.exe (C# 5 / .NET 4.8) 編譯並執行後端自我測試
# 用法：powershell -NoProfile -ExecutionPolicy Bypass -File tests-cs\build-test.ps1
# 選項：-BenchOnly 只跑 GetImeListState 冷／暖時間量測；-NoRun 只編譯不執行

param(
    [switch]$BenchOnly,
    [switch]$NoRun
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    throw "找不到 csc.exe：$csc"
}

$smaDll = [System.Management.Automation.PowerShell].Assembly.Location
if (-not $smaDll -or -not (Test-Path -LiteralPath $smaDll)) {
    throw '找不到 System.Management.Automation.dll'
}

$outDir = if ($env:IME_HELPER_TESTOUT) { $env:IME_HELPER_TESTOUT } else { Join-Path $env:TEMP 'IME-helper-test' }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$exePath = Join-Path $outDir 'SelfTest.exe'

$sources = @(
    (Join-Path $root 'src-cs\Contract.cs')
) + @(Get-ChildItem -Path (Join-Path $root 'src-cs') -Filter 'Backend*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }) + @(
    (Join-Path $PSScriptRoot 'SelfTest.cs')
)

# 檢查每個 .cs 檔 < 1000 行
foreach ($f in $sources) {
    $lineCount = (Get-Content -LiteralPath $f).Count
    if ($lineCount -ge 1000) {
        throw "檔案行數超過上限（>= 1000）：$f ($lineCount 行)"
    }
}

$argsList = @(
    '/nologo',
    '/target:exe',
    '/utf8output',
    '/optimize+',
    "/out:$exePath",
    '/reference:System.Web.Extensions.dll',
    "/reference:$smaDll"
) + $sources

Write-Host "編譯 SelfTest.exe -> $exePath"
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "csc 編譯失敗（代碼 $LASTEXITCODE）"
}

if ($NoRun) {
    exit 0
}

if ($BenchOnly) {
    & $exePath --bench
    exit $LASTEXITCODE
}

& $exePath
exit $LASTEXITCODE
