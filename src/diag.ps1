# diag.ps1 — 輸入法狀況報告（回報問題時附上；不含使用者名稱、路徑等個人資料）

function Get-ImeName([string]$tip, $installed) {
    $hit = $installed | Where-Object { $_.Tip -eq $tip } | Select-Object -First 1
    if ($hit) { return $hit.Name }
    return $tip
}

function Get-DiagReport {
    $lines = New-Object System.Collections.ArrayList
    $add = { param($s) [void]$lines.Add($s) }
    & $add "IME Helper $AppVersion"
    try {
        $os = Get-CimInstance Win32_OperatingSystem
        & $add ("Windows：{0}（{1}）" -f $os.Caption, $os.Version)
    } catch { & $add "Windows：$([Environment]::OSVersion.Version)" }
    & $add "PowerShell：$($PSVersionTable.PSVersion)；系統管理員：$(Test-IsAdmin)"
    $installed = Get-InstalledImes
    & $add ''
    & $add '已安裝的繁中輸入法：'
    foreach ($i in $installed) { & $add "  - $($i.Name)  $($i.Tip)" }
    & $add ''
    & $add '語言清單：'
    $all = Get-WinUserLanguageList   # 整份清單是一個物件，存進變數才能逐筆列舉
    foreach ($l in $all) {
        $names = @($l.InputMethodTips | ForEach-Object { Get-ImeName $_.ToUpper() $installed }) -join '、'
        & $add "  - $($l.LanguageTag)：$names"
    }
    $st = Get-ImeListState
    & $add "預設輸入法：$(if ($st.Default) { Get-ImeName $st.Default $installed } else { '（未指定）' })"
    $b = Get-BopomofoState
    & $add "微軟注音：預設英文=$($b.EnglishDefault)、簡體輸出=$($b.Simplified)、Shift+空白切全半形=$($b.WidthHotkey)"
    $h = Get-HotkeyState
    & $add "切換鍵：語言=$($HotkeyChoices[$h.Language])($($h.Language))、輸入法=$($HotkeyChoices[$h.Layout])($($h.Layout))"
    $pa = Get-PerAppState
    & $add "每個程式各自記住=$($pa.PerApp)、桌面語言列=$($pa.LegacyBar)"
    $running = @(Get-Process -Name ctfmon, TextInputHost -ErrorAction SilentlyContinue | ForEach-Object { $_.ProcessName }) -join '、'
    & $add "輸入法服務：$(if ($running) { $running } else { '沒有在執行' })"
    & $add "已備份：$(Test-Backup)"
    if ($script:ErrorLog.Count) {
        & $add ''
        & $add '最近的錯誤：'
        foreach ($e in $script:ErrorLog) { & $add "  $e" }
    }
    return ($lines -join "`r`n")
}
