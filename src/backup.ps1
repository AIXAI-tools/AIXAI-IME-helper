# backup.ps1 — 第一次修改前備份全部相關設定；復原成備份、恢復 Windows 預設

$BackupFile = Join-Path $DataDir 'backup.json'
$RegItems = @(
    @{ Key = $ImetcKey; Name = 'Default Input Mode' },
    @{ Key = $ImetcKey; Name = 'Enable Simplified Chinese Output' },
    @{ Key = $ImetcKey; Name = 'Enable Switch Character Width Hotkey' },
    @{ Key = $ToggleKey; Name = 'Hotkey' },
    @{ Key = $ToggleKey; Name = 'Language Hotkey' },
    @{ Key = $ToggleKey; Name = 'Layout Hotkey' }
)

function Test-Backup { return Test-Path -LiteralPath $BackupFile }

function Save-Backup {
    # 只在第一次修改前備份，之後不覆蓋，確保能回到最原本的樣子
    if (Test-Backup) { return }
    $bar = Get-PerAppState
    $all = Get-WinUserLanguageList
    $data = [ordered]@{
        savedAt   = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
        version   = $AppVersion
        override  = [string](Get-WinDefaultInputMethodOverride).InputMethodTip
        # Get-WinUserLanguageList 會把整份清單當一個物件輸出，先存進變數才能逐筆列舉
        languages = @(foreach ($l in $all) { [ordered]@{ tag = $l.LanguageTag; tips = @($l.InputMethodTips) } })
        registry  = @($RegItems | ForEach-Object {
            [ordered]@{ key = $_.Key; name = $_.Name; value = (Get-RegRaw $_.Key $_.Name) }
        })
        perApp    = $bar.PerApp
        legacyBar = $bar.LegacyBar
    }
    New-Item -ItemType Directory -Force $DataDir | Out-Null
    $data | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $BackupFile -Encoding UTF8
}

function Restore-RegItem([string]$key, [string]$name, $value) {
    if ($null -ne $value) { Set-RegString $key $name ([string]$value); return }
    $p = Get-RegPath $key
    if (Test-Path -LiteralPath $p) { Remove-ItemProperty -LiteralPath $p -Name $name -ErrorAction SilentlyContinue }
}

function Restore-Backup {
    if (-not (Test-Backup)) { return 'NO_BACKUP' }
    $data = Get-Content -LiteralPath $BackupFile -Raw -Encoding UTF8 | ConvertFrom-Json
    $langs = @($data.languages)
    $list = New-WinUserLanguageList $langs[0].tag
    for ($i = 1; $i -lt $langs.Count; $i++) { $list.Add($langs[$i].tag) }
    foreach ($l in $langs) {
        $entry = $list | Where-Object { $_.LanguageTag -eq $l.tag } | Select-Object -First 1
        if (-not $entry -or @($l.tips).Count -eq 0) { continue }
        $entry.InputMethodTips.Clear()
        foreach ($t in $l.tips) { $entry.InputMethodTips.Add($t) }
    }
    Save-LanguageList $list
    Save-DefaultIme ([string]$data.override)
    foreach ($r in @($data.registry)) { Restore-RegItem $r.key $r.name $r.value }
    Set-PerAppState ([bool]$data.perApp) ([bool]$data.legacyBar)
    return 'OK'
}

function Restore-WindowsDefault {
    # 繁中只留微軟注音、不指定預設輸入法；注音選項、切換鍵、每個程式記住都回出廠值；其他語言不動
    Save-Backup
    $list = Get-WinUserLanguageList
    $zh = Get-ZhEntry $list
    if (-not $zh) {
        $list.Add($ZhTag)
        $zh = Get-ZhEntry $list
    }
    $zh.InputMethodTips.Clear()
    $zh.InputMethodTips.Add($BopomofoTip)
    Save-LanguageList $list
    Save-DefaultIme ''
    Set-BopomofoState $false $false $true
    Set-HotkeyState '1' '2'
    Set-PerAppState $false (Get-PerAppState).LegacyBar
    return 'OK'
}
