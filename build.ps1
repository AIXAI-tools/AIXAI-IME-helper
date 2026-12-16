# build.ps1 — 把 src/ 的模組依序接成單一檔 dist/IME-Helper.cmd（CRLF、UTF-8 無 BOM）
# 用法：powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$Modules = @('core', 'imelist', 'settings', 'fixes', 'backup', 'diag', 'net', 'reports',
    'ui-common', 'ui-tabs', 'ui-feedback', 'ui-main', 'main')

$header = [IO.File]::ReadAllText((Join-Path $root 'src\header.cmd'))
foreach ($line in ($header -split "`r?`n" | Select-Object -First 4)) {
    if ($line -match '[^\x00-\x7F]') { throw 'header.cmd 前四行只能有英文（cmd 會用 Big5 讀它）' }
}
$parts = @($header.TrimEnd())
foreach ($m in $Modules) {
    $path = Join-Path $root "src\$m.ps1"
    $text = [IO.File]::ReadAllText($path)
    $lines = ($text -split "`r?`n").Count
    if ($lines -gt 1000) { throw "$m.ps1 超過 1000 行（$lines），請拆檔" }
    $parts += "`n# ===== $m.ps1 =====`n" + $text.TrimEnd()
}
$out = (($parts -join "`n") + "`n") -replace "`r?`n", "`r`n"
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$target = Join-Path $dist 'IME-Helper.cmd'
[IO.File]::WriteAllText($target, $out, (New-Object Text.UTF8Encoding $false))

# 建置後檢查語法：整份當 PowerShell 解析一次
$errors = $null
[void][System.Management.Automation.Language.Parser]::ParseInput($out, [ref]$null, [ref]$errors)
if ($errors.Count) { $errors | ForEach-Object { Write-Host "語法錯誤：$($_.Extent.StartLineNumber) $($_.Message)" }; exit 1 }
$hash = (Get-FileHash $target -Algorithm SHA256).Hash.ToLower()
Write-Host "已建置 $target（$(($out -split "`r`n").Count) 行，SHA256 $hash）"
