<# : IME Helper launcher (batch part, keep ASCII only and on single lines)
@echo off
set "IME_HELPER_SELF=%~f0" & start "" powershell -NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -Command "iex ((Get-Content -LiteralPath $env:IME_HELPER_SELF -Encoding UTF8) -join [char]10)" & exit /b
#>
# IME Helper（輸入法小幫手）— https://github.com/AIXAI-tools/AIXAI-IME-helper
# 這個檔由 src/ 的模組組合而成（build.ps1），要修改請改 src/ 再重新建置。
