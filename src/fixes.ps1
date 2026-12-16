# fixes.ps1 — 修復動作：重啟輸入法服務、套用到登入畫面

function Restart-TextInput {
    # ctfmon 是文字輸入服務；TextInputHost 是 Win11 的選字窗／表情符號面板，被關掉後系統會自動再開
    if ($DryRun) { Write-Dry '重新啟動 ctfmon、TextInputHost'; return }
    Get-Process -Name ctfmon, TextInputHost -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    Start-Process (Join-Path $env:windir 'System32\ctfmon.exe')
}

function Copy-ToLoginScreen {
    # 系統指令要系統管理員權限：另開一個提升權限的 PowerShell 只做這一件事
    # 回傳 'OK'、'CANCELED'、'UNSUPPORTED'
    if (-not (Get-Command Copy-UserInternationalSettingsToSystem -ErrorAction SilentlyContinue)) { return 'UNSUPPORTED' }
    if ($DryRun) { Write-Dry '以系統管理員執行 Copy-UserInternationalSettingsToSystem'; return 'OK' }
    $cmd = 'Copy-UserInternationalSettingsToSystem -WelcomeScreen $true -NewUser $true; exit $(if ($?) {0} else {1})'
    try {
        $p = Start-Process powershell -Verb RunAs -WindowStyle Hidden -Wait -PassThru `
            -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-Command', $cmd)
    } catch {
        return 'CANCELED'   # 使用者在 UAC 視窗按了「否」
    }
    if ($p.ExitCode -ne 0) { throw "系統指令失敗（代碼 $($p.ExitCode)）" }
    return 'OK'
}
