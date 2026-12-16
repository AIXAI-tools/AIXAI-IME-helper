# ui-common.ps1 — 視窗共用：字型、控制項小工具、說明提示（tooltip）、背景工作、統一的動作包裝

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
[void][ImeHelper.Native]::SetProcessDPIAware()
[System.Windows.Forms.Application]::EnableVisualStyles()

$UiFontName = 'Microsoft JhengHei UI'
function New-UiFont([float]$size, [switch]$Bold) {
    $style = if ($Bold) { [System.Drawing.FontStyle]::Bold } else { [System.Drawing.FontStyle]::Regular }
    return New-Object System.Drawing.Font($UiFontName, $size, $style)
}
$ColorGreen = [System.Drawing.Color]::FromArgb(34, 139, 87)
$ColorGray = [System.Drawing.Color]::FromArgb(110, 110, 110)

$Tips = New-Object System.Windows.Forms.ToolTip
$Tips.AutoPopDelay = 30000
$Tips.InitialDelay = 300
$Tips.ReshowDelay = 100

function Set-Tip($control, [string]$text) { if ($text) { $Tips.SetToolTip($control, $text) } }

function New-UiForm([string]$title, [int]$w, [int]$h) {
    $f = New-Object System.Windows.Forms.Form
    $f.SuspendLayout()
    # 座標都用 96 DPI 寫，Complete-UiForm 再依螢幕縮放一次（WinForms 自動縮放會重複套用，不用它）
    $f.AutoScaleMode = 'None'
    $f.Text = $title
    $f.ClientSize = New-Object System.Drawing.Size($w, $h)
    $f.StartPosition = 'CenterScreen'
    $f.FormBorderStyle = 'FixedDialog'
    $f.MaximizeBox = $false
    $f.Font = New-UiFont 10.5
    $f.BackColor = [System.Drawing.Color]::White
    return $f
}

$UiScale = 1.0
$g = [System.Drawing.Graphics]::FromHwnd([IntPtr]::Zero)
$UiScale = $g.DpiX / 96.0
$g.Dispose()

function Resize-Tree($parent) {
    foreach ($c in $parent.Controls) {
        # 分頁的大小由 TabControl 決定，只縮放它裡面的東西
        if (-not ($c -is [System.Windows.Forms.TabPage])) {
            $c.SetBounds([int]($c.Left * $UiScale), [int]($c.Top * $UiScale), [int]($c.Width * $UiScale), [int]($c.Height * $UiScale))
        }
        Resize-Tree $c
    }
}

function Complete-UiForm($f) {
    $cs = $f.ClientSize
    $f.ClientSize = New-Object System.Drawing.Size([int]($cs.Width * $UiScale), [int]($cs.Height * $UiScale))
    Resize-Tree $f
    $f.ResumeLayout($false)
}

function Add-Label($parent, [string]$text, [int]$x, [int]$y, [int]$w, [int]$h, [string]$tip = '', $font = $null, $color = $null) {
    $l = New-Object System.Windows.Forms.Label
    $l.Text = $text
    $l.SetBounds($x, $y, $w, $h)
    if ($font) { $l.Font = $font }
    if ($color) { $l.ForeColor = $color }
    Set-Tip $l $tip
    $parent.Controls.Add($l)
    return $l
}

function Add-Button($parent, [string]$text, [int]$x, [int]$y, [int]$w, [string]$tip = '', [switch]$Primary) {
    $b = New-Object System.Windows.Forms.Button
    $b.Text = $text
    $b.SetBounds($x, $y, $w, 34)
    $b.Cursor = 'Hand'
    if ($Primary) {
        $b.FlatStyle = 'Flat'
        $b.FlatAppearance.BorderSize = 0
        $b.BackColor = $ColorGreen
        $b.ForeColor = [System.Drawing.Color]::White
        $b.Font = New-UiFont 10.5 -Bold
    }
    Set-Tip $b $tip
    $parent.Controls.Add($b)
    return $b
}

function Add-Check($parent, [string]$text, [int]$x, [int]$y, [int]$w, [string]$tip = '') {
    $c = New-Object System.Windows.Forms.CheckBox
    $c.Text = $text
    $c.SetBounds($x, $y, $w, 26)
    Set-Tip $c $tip
    $parent.Controls.Add($c)
    return $c
}

function Add-Link($parent, [string]$text, [int]$x, [int]$y, [int]$w, [string]$tip = '') {
    $l = New-Object System.Windows.Forms.LinkLabel
    $l.Text = $text
    $l.SetBounds($x, $y, $w, 22)
    Set-Tip $l $tip
    $parent.Controls.Add($l)
    return $l
}

function Show-Msg([string]$text, [string]$icon = 'Information', $owner = $null) {
    if (-not $owner) { $owner = $script:MainForm }
    [void][System.Windows.Forms.MessageBox]::Show($owner, $text, $AppName, 'OK', $icon)
}

function Confirm-Msg([string]$text) {
    return [System.Windows.Forms.MessageBox]::Show($script:MainForm, $text, $AppName, 'YesNo', 'Question') -eq 'Yes'
}

function Invoke-UiAction([scriptblock]$action, [string]$okText, [switch]$NoBackup) {
    # 所有會改設定的按鈕都走這裡：先備份 → 執行 → 成功訊息；失敗記錯誤並提示可復原
    $script:MainForm.Cursor = 'WaitCursor'
    try {
        if (-not $NoBackup) { Save-Backup }
        $r = & $action
        $script:MainForm.Cursor = 'Default'
        if ($r -is [string] -and $r -and $r -ne 'OK') { return $r }
        if ($okText) { Show-Msg $okText }
        return 'OK'
    } catch {
        $script:MainForm.Cursor = 'Default'
        Add-ErrorLog $_.Exception.Message
        Show-Msg "沒有完成：$($_.Exception.Message)`n`n可以到「還原」分頁回到原本的樣子；也可以按左下角「回報問題」告訴開發者。" 'Error'
        return 'ERROR'
    } finally {
        Update-AllViews
    }
}

function Start-Bg([string]$code, [object[]]$argList, [scriptblock]$done) {
    # 在背景執行緒跑連網工作，不卡住畫面；完成後在畫面執行緒呼叫 $done($result, $error)
    $defs = ($NetFunctions | ForEach-Object { "function $_ {`n$((Get-Item "function:$_").Definition)`n}" }) -join "`n"
    $src = "param(`$NetConfig, `$A)`n`$ErrorActionPreference = 'Stop'`n" +
        "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12`n$defs`n$code"
    $ps = [powershell]::Create()
    [void]$ps.AddScript($src).AddArgument($NetConfig).AddArgument($argList)
    $timer = New-Object System.Windows.Forms.Timer
    $timer.Interval = 250
    $timer.Tag = @{ Ps = $ps; Handle = $ps.BeginInvoke(); Done = $done }
    $timer.Add_Tick({
        param($sender, $e)
        $st = $sender.Tag
        if (-not $st.Handle.IsCompleted) { return }
        $sender.Stop()
        $res = $null; $err = $null
        try {
            $out = $st.Ps.EndInvoke($st.Handle)
            if ($out.Count) { $res = $out[0] }
        } catch {
            $inner = $_.Exception.InnerException
            $err = if ($inner) { $inner.Message } else { $_.Exception.Message }
        }
        $st.Ps.Dispose()
        $sender.Dispose()
        & $st.Done $res $err
    })
    $timer.Start()
}
