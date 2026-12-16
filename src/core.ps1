# core.ps1 — 常數、路徑、登錄檔與系統呼叫的共用小工具
# 測試用環境變數：
#   IME_HELPER_DRYRUN=1        語言清單、系統指令只記錄不執行（登錄檔照寫，搭配 REGROOT 指到測試位置）
#   IME_HELPER_REGROOT=<path>  HKCU 底下設定改寫到這裡（例 HKCU:\Software\ImeHelperTest）
#   IME_HELPER_DATA=<dir>      備份、回報紀錄的資料夾
#   IME_HELPER_VERSION=<x.y.z> 假裝目前版本（測更新）

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$AppName = '輸入法小幫手 IME Helper'
$AppVersion = if ($env:IME_HELPER_VERSION) { $env:IME_HELPER_VERSION } else { '1.0.0' }
$Repo = 'AIXAI-tools/AIXAI-IME-helper'
$AssetName = 'IME-Helper.cmd'
$UserAgent = 'AIXAI-IME-helper'

$DryRun = $env:IME_HELPER_DRYRUN -eq '1'
$script:DryLog = New-Object System.Collections.ArrayList
$RegRoot = if ($env:IME_HELPER_REGROOT) { $env:IME_HELPER_REGROOT.TrimEnd('\') } else { 'HKCU:' }
$DataDir = if ($env:IME_HELPER_DATA) { $env:IME_HELPER_DATA } else { Join-Path $env:LOCALAPPDATA 'AIXAI-IME-helper' }
$script:ErrorLog = New-Object System.Collections.ArrayList

$BopomofoTip = '0404:{B115690A-EA02-48D5-A231-E3578D2FDF80}{B2F9C502-1742-11D4-9790-0080C882687E}'
$ZhTag = 'zh-Hant-TW'

function Write-Dry([string]$text) {
    [void]$script:DryLog.Add($text)
}

function Add-ErrorLog([string]$text) {
    # 錯誤訊息可能帶使用者資料夾路徑，先遮掉再記
    $clean = $text.Replace($env:USERPROFILE, '%USERPROFILE%')
    [void]$script:ErrorLog.Add(('{0} {1}' -f (Get-Date).ToString('HH:mm:ss'), $clean))
    while ($script:ErrorLog.Count -gt 20) { $script:ErrorLog.RemoveAt(0) }
}

function Get-RegPath([string]$sub) { return "$RegRoot\$sub" }

function Get-RegString([string]$sub, [string]$name, [string]$default = '') {
    $k = Get-Item -LiteralPath (Get-RegPath $sub) -ErrorAction SilentlyContinue
    if (-not $k) { return $default }
    $v = $k.GetValue($name, $null)
    if ($null -eq $v) { return $default }
    return [string]$v
}

function Get-RegRaw([string]$sub, [string]$name) {
    # 沒有這個值時回傳 $null（備份要分辨「沒設定」和「空字串」）
    $k = Get-Item -LiteralPath (Get-RegPath $sub) -ErrorAction SilentlyContinue
    if (-not $k) { return $null }
    return $k.GetValue($name, $null)
}

function Set-RegString([string]$sub, [string]$name, [string]$value) {
    # 微軟注音與切換鍵的設定值都是字串型別（REG_SZ），照原樣寫
    $p = Get-RegPath $sub
    if (-not (Test-Path -LiteralPath $p)) { New-Item -Path $p -Force | Out-Null }
    Set-ItemProperty -LiteralPath $p -Name $name -Value $value -Type String
}

if (-not ('ImeHelper.Native' -as [type])) {
    Add-Type -Namespace ImeHelper -Name Native -MemberDefinition @'
[DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
public static extern int SHLoadIndirectString(string src, System.Text.StringBuilder outBuf, int cch, IntPtr reserved);
[DllImport("user32.dll", SetLastError = true)]
public static extern bool SystemParametersInfo(uint action, uint param, IntPtr pv, uint winIni);
[DllImport("user32.dll")]
public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")]
public static extern bool ShowWindow(IntPtr hWnd, int cmd);
[DllImport("user32.dll")]
public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
'@
}

function Resolve-IndirectString([string]$s) {
    # 「@C:\WINDOWS\system32\input.dll,-5090」這種是系統語系的顯示名稱
    if (-not $s -or -not $s.StartsWith('@')) { return $s }
    $sb = New-Object System.Text.StringBuilder 512
    if ([ImeHelper.Native]::SHLoadIndirectString($s, $sb, 512, [IntPtr]::Zero) -eq 0) { return $sb.ToString() }
    return ''
}

function Test-IsAdmin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    return (New-Object Security.Principal.WindowsPrincipal $id).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
