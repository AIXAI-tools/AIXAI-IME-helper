<# : IME Helper v1.1.0 transition launcher (batch part, keep ASCII only and on single lines)
@echo off
set "IME_HELPER_SELF=%~f0" & start "" powershell -NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -Command "iex ((Get-Content -LiteralPath $env:IME_HELPER_SELF -Encoding UTF8) -join [char]10)" & exit /b
#>
# IME Helper v1.1.0 過渡啟動器 — 從舊版 .cmd 自動移轉到新版 IME-Helper.exe
# 由 build-transition.ps1 組合產生，發版時作為 v1.1.0 的 IME-Helper.cmd 資產上傳。
