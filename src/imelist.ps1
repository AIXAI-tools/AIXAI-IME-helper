# imelist.ps1 — 繁中（台灣）輸入法切換清單：列出已安裝的、讀目前清單、寫入清單與預設

function Get-InstalledImes {
    # 從系統登錄的文字服務（TSF）找繁中輸入法，回傳 @{ Tip; Name }
    $result = New-Object System.Collections.ArrayList
    $seen = @{}
    foreach ($tip in Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\CTF\TIP' -ErrorAction SilentlyContinue) {
        $langKey = Join-Path $tip.PSPath 'LanguageProfile\0x00000404'
        foreach ($prof in Get-ChildItem $langKey -ErrorAction SilentlyContinue) {
            $p = Get-ItemProperty $prof.PSPath -ErrorAction SilentlyContinue
            $id = ('0404:{0}{1}' -f $tip.PSChildName, $prof.PSChildName).ToUpper()
            if ($seen[$id]) { continue }
            $seen[$id] = $true
            $name = Resolve-IndirectString $p.'Display Description'
            if (-not $name) { $name = $p.Description }
            if (-not $name) { $name = $id }
            [void]$result.Add([pscustomobject]@{ Tip = $id; Name = $name })
        }
    }
    return , $result
}

function Get-ZhEntry($list) {
    return $list | Where-Object { $_.LanguageTag -eq $ZhTag } | Select-Object -First 1
}

function Test-SimplifiedTag([string]$tag) {
    if (-not $tag) { return $false }
    return ($tag -ilike 'zh-Hans*' -or $tag -ieq 'zh-CN' -or $tag -ieq 'zh-SG')
}

function Get-SimplifiedZhEntries($list) {
    return @($list | Where-Object { Test-SimplifiedTag $_.LanguageTag })
}

function Test-SimplifiedIsDisplayLanguage {
    # 測試用：IME_HELPER_TEST_UI_LANG 可模擬 Windows 顯示語言（例 zh-Hans-CN）
    $candidates = @()
    if ($env:IME_HELPER_TEST_UI_LANG) {
        $candidates += $env:IME_HELPER_TEST_UI_LANG
    } else {
        $ov = try { Get-WinUILanguageOverride } catch { $null }
        if ($ov) { $candidates += $ov.Name }
        $candidates += [Globalization.CultureInfo]::CurrentUICulture.Name
    }
    foreach ($c in $candidates) {
        if (Test-SimplifiedTag $c) { return $true }
    }
    return $false
}

function Get-ImeListState {
    $list = Get-WinUserLanguageList
    $zh = Get-ZhEntry $list
    $tips = if ($zh) { @($zh.InputMethodTips | ForEach-Object { $_.ToUpper() }) } else { @() }
    $ov = [string](Get-WinDefaultInputMethodOverride).InputMethodTip
    $simp = @(Get-SimplifiedZhEntries $list | ForEach-Object { $_.LanguageTag })
    return [pscustomobject]@{ Tips = $tips; Default = $ov.ToUpper(); Simplified = $simp }
}

function Save-LanguageList($list) {
    if ($DryRun) {
        foreach ($l in $list) { Write-Dry ("語言清單 {0}: {1}" -f $l.LanguageTag, (@($l.InputMethodTips) -join ', ')) }
        return
    }
    Set-WinUserLanguageList $list -Force
}

function Save-DefaultIme([string]$tip) {
    if ($DryRun) { Write-Dry "預設輸入法 => $(if ($tip) { $tip } else { '(清除)' })"; return }
    if ($tip) { Set-WinDefaultInputMethodOverride -InputTip $tip } else { Set-WinDefaultInputMethodOverride }
}

function Set-ImeList([string[]]$tips, [string]$defaultTip, [switch]$RemoveSimplified) {
    # 只改繁中（台灣）這一項，其他語言原樣保留；只有指定 -RemoveSimplified 時才移除簡體中文語言
    if (-not $tips -or $tips.Count -eq 0) { throw '至少要留一個輸入法。' }
    if ($defaultTip -and ($tips -notcontains $defaultTip)) { throw '預設輸入法必須在保留清單裡。' }
    if ($RemoveSimplified -and (Test-SimplifiedIsDisplayLanguage)) {
        throw 'Windows 介面是簡體中文，不能移除簡體中文語言；請先把顯示語言改成繁體中文。'
    }
    $ordered = @()
    if ($defaultTip) { $ordered += $defaultTip }
    $ordered += @($tips | Where-Object { $_ -ne $defaultTip })
    $list = Get-WinUserLanguageList
    if ($RemoveSimplified) {
        foreach ($s in (Get-SimplifiedZhEntries $list)) {
            [void]$list.Remove($s)
        }
    }
    $zh = Get-ZhEntry $list
    if (-not $zh) {
        $list.Add($ZhTag)
        $zh = Get-ZhEntry $list
    }
    $zh.InputMethodTips.Clear()
    foreach ($t in $ordered) { $zh.InputMethodTips.Add($t) }
    Save-LanguageList $list
    Save-DefaultIme $defaultTip
}
