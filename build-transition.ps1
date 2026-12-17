# build-transition.ps1 — 把 src/transition/ 組成 v1.1.0 過渡用 dist/transition/IME-Helper.cmd（CRLF、UTF-8 無 BOM）
# 用法：powershell -NoProfile -ExecutionPolicy Bypass -File build-transition.ps1

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$srcDir = Join-Path $root 'src\transition'
$headerPath = Join-Path $srcDir 'header.cmd'
$scriptPath = Join-Path $srcDir 'transition.ps1'

$header = [IO.File]::ReadAllText($headerPath)
foreach ($line in ($header -split "`r?`n" | Select-Object -First 4)) {
    if ($line -match '[^\x00-\x7F]') { throw 'src\transition\header.cmd 前四行只能有英文（cmd 會用 Big5 讀它）' }
}

$body = [IO.File]::ReadAllText($scriptPath)
$out = (($header.TrimEnd() + "`n`n" + $body.TrimEnd()) + "`n") -replace "`r?`n", "`r`n"

$outDir = Join-Path $root 'dist\transition'
New-Item -ItemType Directory -Force $outDir | Out-Null
$target = Join-Path $outDir 'IME-Helper.cmd'
[IO.File]::WriteAllText($target, $out, (New-Object Text.UTF8Encoding $false))

# 建置後檢查 PowerShell 語法
$errors = $null
[void][System.Management.Automation.Language.Parser]::ParseInput($out, [ref]$null, [ref]$errors)
if ($errors.Count) {
    $errors | ForEach-Object { Write-Host "語法錯誤：$($_.Extent.StartLineNumber) $($_.Message)" }
    exit 1
}

$hash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLower()
$lineCount = ($out -split "`r`n").Count
Write-Host ("Built " + $target + " (" + $lineCount + " lines, SHA256 " + $hash + ")")
