# ui-main.ps1 — 主視窗：標題與目前狀態、分頁、底部（回報問題、更新、開發者回覆、版本）

function Update-AllViews {
    foreach ($r in $script:Refreshers) {
        try { & $r } catch { Add-ErrorLog "畫面更新失敗：$($_.Exception.Message)" }
    }
    try {
        $st = Get-ImeListState
        $installed = Get-InstalledImes
        $def = if ($st.Default) { Get-ImeName $st.Default $installed } elseif ($st.Tips.Count) { Get-ImeName $st.Tips[0] $installed } else { '（無）' }
        $script:StatusLabel.Text = "目前預設：$def　・　切換清單裡有 $($st.Tips.Count) 個中文輸入法"
    } catch { $script:StatusLabel.Text = '' }
}

function New-MainForm {
    $f = New-UiForm $AppName 520 486
    $script:MainForm = $f
    Add-Label $f '輸入法小幫手' 16 10 300 30 '專門解決 Windows 輸入法的各種疑難。滑鼠移到文字或按鈕上，會出現更詳細的說明。' (New-UiFont 15 -Bold) | Out-Null
    $script:StatusLabel = Add-Label $f '' 18 44 490 22 '這台電腦目前的輸入法狀態。' (New-UiFont 9.5) $ColorGray

    $tabs = New-Object System.Windows.Forms.TabControl
    $tabs.SetBounds(12, 72, 496, 360)
    foreach ($page in @((New-ListTab), (New-FixTab), (New-BopomofoTab), (New-SwitchTab), (New-RestoreTab))) { $tabs.TabPages.Add($page) }
    $f.Controls.Add($tabs)
    $script:Tabs = $tabs

    $report = Add-Link $f '回報問題' 16 448 110 '有問題或建議，直接寄給開發者。可以選擇附上輸入法狀況報告。'
    $report.Add_LinkClicked({ Show-FeedbackDialog })
    $script:ReplyLink = Add-Link $f '' 130 448 150 '開發者回覆了你之前送出的回報，點這裡看。'
    $script:ReplyLink.Visible = $false
    $script:ReplyLink.Add_LinkClicked({
        Show-RepliesDialog $script:NewReplies
        Set-RepliesSeen $script:NewReplies
        $script:ReplyLink.Visible = $false
    })
    $script:UpdateLink = Add-Link $f '' 284 448 150 '有新版本，點這裡自動下載並更新（會核對檔案指紋，確保是官方版本）。'
    $script:UpdateLink.Visible = $false
    $script:UpdateLink.LinkColor = [System.Drawing.Color]::FromArgb(217, 72, 15)
    $script:UpdateLink.Add_LinkClicked({ Invoke-SelfUpdate })
    $ver = Add-Label $f "v$AppVersion" 440 450 68 20 '目前版本。' (New-UiFont 9) $ColorGray
    $ver.TextAlign = 'TopRight'

    Complete-UiForm $f
    Update-AllViews
    $f.Add_Shown({ Start-StartupCheck })
    return $f
}

function Start-StartupCheck {
    # 打開時在背景查：有沒有新版、有沒有開發者回覆。連不上就安靜略過
    $code = '@{ Rel = $(try { Get-LatestReleaseNet } catch { $null }); Rep = $(try { Get-RepliesNet $A[0] } catch { $null }) }'
    Start-Bg $code @(, [string[]](Get-ReportIds)) {
        param($res, $err)
        if (-not $res) { return }
        if ($res.Rel -and $res.Rel.Tag -and (Compare-Version $res.Rel.Tag $AppVersion) -gt 0) {
            $script:LatestRelease = $res.Rel
            $script:UpdateLink.Text = "↑ 有新版 $($res.Rel.Tag)"
            $script:UpdateLink.Visible = $true
        }
        $new = Get-NewReplies $res.Rep
        if ($new.Count) {
            $script:NewReplies = $new
            $script:ReplyLink.Text = "開發者回覆了你（$($new.Count)）"
            $script:ReplyLink.Visible = $true
        }
    }
}

function Invoke-SelfUpdate {
    $rel = $script:LatestRelease
    $self = $env:IME_HELPER_SELF
    if (-not $self -or -not (Test-Path -LiteralPath $self)) { Start-Process $rel.Page; return }
    if (-not (Confirm-Msg "有新版 $($rel.Tag)（目前 v$AppVersion）。`n要現在更新嗎？更新完會自動重新開啟。")) { return }
    $script:UpdateLink.Text = '下載中…'
    $script:UpdateLink.Enabled = $false
    Start-Bg 'Save-UpdateNet $A[0] $A[1]' @($rel, $self) {
        param($res, $err)
        if ($res -eq 'OK') {
            Start-Process -FilePath $env:IME_HELPER_SELF
            $script:MainForm.Close()
            return
        }
        $msg = if ($err) { $err } else { $res }
        Add-ErrorLog "更新失敗：$msg"
        $script:UpdateLink.Text = "↑ 有新版 $($script:LatestRelease.Tag)"
        $script:UpdateLink.Enabled = $true
        if (Confirm-Msg "$msg`n`n要打開下載頁手動更新嗎？") { Start-Process $script:LatestRelease.Page }
    }
}
