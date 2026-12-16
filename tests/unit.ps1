# unit.ps1 — 邏輯測試：不動真的設定（語言清單只記錄、登錄檔寫到測試位置、資料放暫存資料夾）
# 用法：powershell -NoProfile -ExecutionPolicy Bypass -File tests\unit.ps1   （先跑 build.ps1）
# 輸出資料夾預設 C:\Users\<你>\work-cache\...\IME-helper-test，可用 IME_HELPER_TESTOUT 覆寫

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out = if ($env:IME_HELPER_TESTOUT) { $env:IME_HELPER_TESTOUT } else { Join-Path $env:TEMP 'IME-helper-test' }
$env:IME_HELPER_DRYRUN = '1'
$env:IME_HELPER_NOUI = '1'
$env:IME_HELPER_REGROOT = 'HKCU:\Software\ImeHelperTest'
$env:IME_HELPER_DATA = Join-Path $out ("data-" + (Get-Date -Format 'HHmmss'))
if (Test-Path 'HKCU:\Software\ImeHelperTest') { Remove-Item 'HKCU:\Software\ImeHelperTest' -Recurse -Force }

iex ((Get-Content -LiteralPath (Join-Path $root 'dist\IME-Helper.cmd') -Encoding UTF8) -join [char]10)

$script:fail = 0; $script:pass = 0
function Check([string]$name, [bool]$ok, $detail = '') {
    if ($ok) { $script:pass++; Write-Host "  OK  $name" }
    else { $script:fail++; Write-Host "  NG  $name $detail" -ForegroundColor Red }
}
function Throws([scriptblock]$b) { try { & $b; return $false } catch { return $true } }

Write-Host '== 輸入法清單'
$ims = Get-InstalledImes
Check '找得到微軟注音' ([bool]($ims | Where-Object { $_.Tip -eq $BopomofoTip }))
Check '微軟注音顯示中文名稱' ([bool]($ims | Where-Object { $_.Tip -eq $BopomofoTip -and $_.Name -match '注音' })) (($ims | ForEach-Object Name) -join ',')
$liu = $ims | Where-Object { $_.Name -match '嘸蝦米' } | Select-Object -First 1
if ($liu) {
    $script:DryLog.Clear()
    Set-ImeList @($liu.Tip, $BopomofoTip) $liu.Tip
    $zhLine = $script:DryLog | Where-Object { $_ -like "語言清單 zh-Hant-TW*" }
    Check '預設排第一個' ($zhLine -like "*: $($liu.Tip), $BopomofoTip") $zhLine
    Check '寫入預設輸入法' (($script:DryLog -join '|') -like "*預設輸入法 => $($liu.Tip)*")
    Check '其他語言保留' ((@($script:DryLog | Where-Object { $_ -like '語言清單*' })).Count -eq (Get-WinUserLanguageList).Count)
}
Check '清單空的要擋' (Throws { Set-ImeList @() '' })
Check '預設不在清單要擋' (Throws { Set-ImeList @($BopomofoTip) '0404:{X}{Y}' })

Write-Host '== 微軟注音'
Set-BopomofoState $true $true $false
Check '寫成字串 0x00000001' ((Get-RegRaw $ImetcKey 'Default Input Mode') -eq '0x00000001')
$b = Get-BopomofoState
Check '讀回一致' ($b.EnglishDefault -and $b.Simplified -and -not $b.WidthHotkey)

Write-Host '== 切換鍵'
$script:DryLog.Clear()
Set-HotkeyState '2' '3'
$h = Get-HotkeyState
Check '寫入語言／輸入法切換鍵' ($h.Language -eq '2' -and $h.Layout -eq '3' -and (Get-RegRaw $ToggleKey 'Hotkey') -eq '2')
Check '同一組鍵要擋' (Throws { Set-HotkeyState '1' '1' })
Check '兩個都不使用可以' (-not (Throws { Set-HotkeyState '3' '3' }))
Check '通知系統重讀（DryRun 記錄）' (($script:DryLog -join '|') -like '*切換鍵*')

Write-Host '== 備份與還原'
Remove-Item 'HKCU:\Software\ImeHelperTest' -Recurse -Force
Set-RegString $ImetcKey 'Default Input Mode' '0x00000000'
Save-Backup
Check '建立備份檔' (Test-Backup)
$bk = Get-Content $BackupFile -Raw -Encoding UTF8 | ConvertFrom-Json
Check '備份記下原本沒有的值為 null' ($null -eq (@($bk.registry) | Where-Object { $_.name -eq 'Layout Hotkey' }).value)
Set-BopomofoState $true $true $false
Set-HotkeyState '2' '1'
Save-Backup   # 第二次不可覆蓋
$bk2 = Get-Content $BackupFile -Raw -Encoding UTF8 | ConvertFrom-Json
Check '備份不覆蓋' ($bk2.savedAt -eq $bk.savedAt)
$script:DryLog.Clear()
Check '復原回傳 OK' ((Restore-Backup) -eq 'OK')
Check '復原：原本有的值回原值' ((Get-RegRaw $ImetcKey 'Default Input Mode') -eq '0x00000000')
Check '復原：原本沒有的值移除' ($null -eq (Get-RegRaw $ToggleKey 'Layout Hotkey'))
Check '復原：語言清單照備份重建' ((@($script:DryLog | Where-Object { $_ -like '語言清單*' })).Count -eq @($bk.languages).Count)
$script:DryLog.Clear()
Restore-WindowsDefault | Out-Null
$b = Get-BopomofoState; $h = Get-HotkeyState
Check '預設：注音選項回出廠值' (-not $b.EnglishDefault -and -not $b.Simplified -and $b.WidthHotkey)
Check '預設：切換鍵 Alt+Shift／Ctrl+Shift' ($h.Language -eq '1' -and $h.Layout -eq '2')
Check '預設：繁中只留微軟注音' (($script:DryLog -join '|') -like "*zh-Hant-TW: $BopomofoTip|*")

Write-Host '== 修復'
$script:DryLog.Clear()
Restart-TextInput
Check '重啟輸入法（DryRun 記錄）' ($script:DryLog[0] -like '*ctfmon*')
Check '登入畫面（DryRun）' ((Copy-ToLoginScreen) -eq 'OK')

Write-Host '== 狀況報告'
Add-ErrorLog "測試錯誤 $env:USERPROFILE\x"
$rep = Get-DiagReport
Check '有版本與輸入法' ($rep -like "*IME Helper $AppVersion*" -and $rep -like '*微軟注音*' -or $rep -like '*Bopomofo*')
Check '不含使用者資料夾' ($rep -notlike "*$env:USERPROFILE*")
Check '不含使用者名稱' ($rep -notmatch [regex]::Escape($env:USERNAME))

Write-Host '== 回報紀錄與回覆'
$id = New-ReportId
Check '回報編號 24 位十六進位' ($id -match '^[0-9a-f]{24}$')
Add-ReportRecord $id '測試標題'
Check '記錄回報編號' ((Get-ReportIds) -contains $id)
$fake = [pscustomobject]@{ $id = @([pscustomobject]@{ rid = 'r1'; kind = 'fixed'; version = 'v1.0.1'; text = '修好了' }) }
$new = Get-NewReplies $fake
Check '找到新回覆' ($new.Count -eq 1 -and $new[0].Title -eq '測試標題')
Set-RepliesSeen $new
Check '看過就不再提醒' ((Get-NewReplies $fake).Count -eq 0)

Write-Host '== 版本比較'
Check '1.0.1 > 1.0.0' ((Compare-Version 'v1.0.1' '1.0.0') -eq 1)
Check '1.10.0 > 1.9.9' ((Compare-Version 'v1.10.0' '1.9.9') -eq 1)
Check '相同' ((Compare-Version 'v1.0.0' '1.0.0') -eq 0)
Check '舊版' ((Compare-Version 'v0.9.0' '1.0.0') -eq -1)

Write-Host '== 更新安全檢查'
$tgt = Join-Path $out 'target.cmd'; Set-Content $tgt 'original'
Check '非 GitHub 網址不下載' ((Save-UpdateNet ([pscustomobject]@{ Url = 'https://example.com/x.cmd'; Sha = 'ab'; Size = 1 }) $tgt) -like '*GitHub*')
Check '沒指紋不下載' ((Save-UpdateNet ([pscustomobject]@{ Url = 'https://github.com/x'; Sha = ''; Size = 1 }) $tgt) -like '*指紋*')
Check '原檔沒被動' ((Get-Content $tgt) -eq 'original')

Remove-Item 'HKCU:\Software\ImeHelperTest' -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "`n通過 $script:pass、失敗 $script:fail"
if ($script:fail) { exit 1 }
