# settings.ps1 — 微軟注音選項、切換快捷鍵、每個程式各自記住輸入法

$ImetcKey = 'Software\Microsoft\IME\15.0\IMETC'
$ToggleKey = 'Keyboard Layout\Toggle'

function ConvertTo-ImeFlag([bool]$on) { if ($on) { '0x00000001' } else { '0x00000000' } }
function Test-ImeFlag([string]$v) { return [Convert]::ToInt32(($v -replace '^0x', ''), 16) -ne 0 }

# ---------- 微軟注音 ----------
function Get-BopomofoState {
    return [pscustomobject]@{
        EnglishDefault = Test-ImeFlag (Get-RegString $ImetcKey 'Default Input Mode' '0x00000000')
        Simplified     = Test-ImeFlag (Get-RegString $ImetcKey 'Enable Simplified Chinese Output' '0x00000000')
        WidthHotkey    = Test-ImeFlag (Get-RegString $ImetcKey 'Enable Switch Character Width Hotkey' '0x00000001')
    }
}

function Set-BopomofoState([bool]$englishDefault, [bool]$simplified, [bool]$widthHotkey) {
    Set-RegString $ImetcKey 'Default Input Mode' (ConvertTo-ImeFlag $englishDefault)
    Set-RegString $ImetcKey 'Enable Simplified Chinese Output' (ConvertTo-ImeFlag $simplified)
    Set-RegString $ImetcKey 'Enable Switch Character Width Hotkey' (ConvertTo-ImeFlag $widthHotkey)
}

# ---------- 切換快捷鍵 ----------
# 值：1 = 左 Alt+Shift、2 = Ctrl+Shift、3 = 不使用、4 = 重音符號鍵（`）
$HotkeyChoices = [ordered]@{ '1' = 'Alt + Shift'; '2' = 'Ctrl + Shift'; '3' = '不使用' }

function Get-HotkeyState {
    return [pscustomobject]@{
        Language = Get-RegString $ToggleKey 'Language Hotkey' '1'
        Layout   = Get-RegString $ToggleKey 'Layout Hotkey' '2'
    }
}

function Set-HotkeyState([string]$language, [string]$layout) {
    if ($language -ne '3' -and $language -eq $layout) { throw '「切換語言」和「切換輸入法」不能用同一組按鍵。' }
    Set-RegString $ToggleKey 'Language Hotkey' $language
    Set-RegString $ToggleKey 'Hotkey' $language
    Set-RegString $ToggleKey 'Layout Hotkey' $layout
    if ($DryRun) { Write-Dry '通知系統重新讀取切換鍵'; return }
    # SPI_SETLANGTOGGLE：叫系統重新讀切換鍵設定，不用登出
    [void][ImeHelper.Native]::SystemParametersInfo(0x5B, 0, [IntPtr]::Zero, 2)
}

# ---------- 每個程式各自記住輸入法 ----------
function Get-PerAppState {
    $o = Get-WinLanguageBarOption
    return [pscustomobject]@{ PerApp = [bool]$o.IsLegacySwitchingMode; LegacyBar = [bool]$o.IsLegacyLanguageBar }
}

function Set-PerAppState([bool]$perApp, [bool]$legacyBar) {
    # 兩個開關要一起給，沒給的會被關掉
    if ($DryRun) { Write-Dry "每個程式各自記住=$perApp、桌面語言列=$legacyBar"; return }
    Set-WinLanguageBarOption -UseLegacySwitchMode:$perApp -UseLegacyLanguageBar:$legacyBar
}
