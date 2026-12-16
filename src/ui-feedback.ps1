# ui-feedback.ps1 — 「回報問題」視窗與「開發者回覆」視窗

$FeedbackErrors = @{
    daily_limit = '今天的回報已經達到上限，請明天再試。'
    busy        = '回報服務忙碌中，請稍後再試。'
    network     = '連不上回報服務（可能是網路問題）。'
}

function Show-FeedbackDialog([string]$ref = '') {
    [void](New-FeedbackForm $ref).ShowDialog($script:MainForm)
}

function New-FeedbackForm([string]$ref = '') {
    $f = New-UiForm '回報問題' 480 470
    Add-Label $f '遇到什麼問題？（越詳細越好：做了什麼、看到什麼）' 14 12 450 22 | Out-Null
    $desc = New-Object System.Windows.Forms.TextBox
    $desc.Multiline = $true; $desc.ScrollBars = 'Vertical'
    $desc.SetBounds(14, 36, 452, 140)
    $f.Controls.Add($desc)
    Add-Label $f '聯絡方式（選填：Email 或 LINE ID）' 14 186 450 22 '只有開發者看得到，用來在需要時聯絡你。' | Out-Null
    $contact = New-Object System.Windows.Forms.TextBox
    $contact.SetBounds(14, 210, 452, 26)
    $f.Controls.Add($contact)
    $cDiag = Add-Check $f '附上輸入法狀況報告（不含個人資料）' 14 248 330 `
        '包含 Windows 版本、裝了哪些輸入法、目前的切換清單與設定。不含使用者名稱、資料夾路徑。'
    $cDiag.Checked = $true
    $see = Add-Link $f '看內容' 350 251 80
    $see.Add_LinkClicked({ Show-ReportDialog })
    $cReply = Add-Check $f '接收開發者的回覆（之後打開小幫手就看得到）' 14 280 450 `
        '勾選後，小幫手每次打開會用這份回報的編號查詢有沒有回覆（只送編號，不送其他資料），最多查 90 天。'
    $cReply.Checked = $true
    Add-Label $f '回報會寄給開發者，並保存一份在開發者的 Google 帳號（不公開）。' 14 316 452 40 '' (New-UiFont 9) $ColorGray | Out-Null
    $status = Add-Label $f '' 14 372 300 40 '' (New-UiFont 9.5) $ColorGray
    $send = Add-Button $f '送出' 258 420 100 '' -Primary
    $cancel = Add-Button $f '取消' 366 420 100
    $cancel.Add_Click({ $f.Close() }.GetNewClosure())

    $send.Add_Click({
        $text = $desc.Text.Trim()
        if (-not $text) { Show-Msg '請先寫一下遇到什麼問題。' 'Warning' $f; return }
        $body = "## 說明`n$text`n"
        if ($contact.Text.Trim()) { $body += "`n## 聯絡方式`n$($contact.Text.Trim())`n" }
        $fence = '```'
        # 報告是給文字框看的 CRLF，送出時統一成 LF，避免收件端每行多一個空行
        $diag = (Get-DiagReport) -replace "`r`n", "`n"
        if ($cDiag.Checked) { $body += "`n## 狀況報告`n$fence`n$diag`n$fence`n" } else { $body += "`n版本：IME Helper $AppVersion`n" }
        $first = ($text -split "`n")[0]
        $title = '使用者回報：' + $first.Substring(0, [Math]::Min(30, $first.Length))
        $id = New-ReportId
        $want = $cReply.Checked
        $send.Enabled = $false
        $status.Text = '送出中…（可能要等幾十秒）'
        $ctx = @{ Form = $f; Status = $status; Send = $send; Id = $id; Title = $title; Body = $body; Want = $want }
        Start-Bg 'Send-FeedbackNet $A[0] $A[1] $A[2] $A[3] $A[4]' @($id, $title, $body, $want, $ref) {
            param($res, $err)
            $c = $ctx
            if ($res -eq 'OK') {
                if ($c.Want) { Add-ReportRecord $c.Id $c.Title }
                Show-Msg '已送出，謝謝你的回報！' 'Information' $c.Form
                $c.Form.Close()
                return
            }
            $code = if ($err) { 'network' } else { [string]$res }
            $msg = $FeedbackErrors[$code]
            if (-not $msg) { $msg = "送出失敗（$code）。" }
            [System.Windows.Forms.Clipboard]::SetText("$($c.Title)`r`n`r`n$($c.Body)")
            Add-ErrorLog "回報送出失敗：$code $err"
            $c.Status.Text = ''
            $c.Send.Enabled = $true
            Show-Msg "$msg`n`n回報內容已經複製到剪貼簿，也可以貼到 GitHub 的 Issues 頁面。" 'Warning' $c.Form
        }.GetNewClosure()
    }.GetNewClosure())

    Complete-UiForm $f
    return $f
}

$ReplyKinds = @{ fixed = '已經修好了'; test = '請幫忙測試'; info = '需要你補充一些資訊'; wontfix = '這個問題沒辦法處理' }

function Show-RepliesDialog($items) {
    $text = foreach ($r in $items) {
        $head = $ReplyKinds[[string]$r.Kind]
        if (-not $head) { $head = '開發者回覆' }
        if ($r.Version) { $head += "（$($r.Version)）" }
        "【$head】你回報的「$($r.Title)」`r`n$($r.Text)`r`n"
    }
    $f = New-UiForm '開發者的回覆' 480 360
    $box = New-Object System.Windows.Forms.TextBox
    $box.Multiline = $true; $box.ReadOnly = $true; $box.ScrollBars = 'Vertical'
    $box.SetBounds(14, 14, 452, 280)
    $box.Text = ($text -join "`r`n")
    $f.Controls.Add($box)
    $info = @($items | Where-Object { $_.Kind -eq 'info' } | Select-Object -Last 1)
    if ($info.Count) {
        $reply = Add-Button $f '回覆開發者' 250 308 110 '補充資訊給開發者，會接在原本那份回報後面。'
        $ref = $info[0].Id
        $reply.Add_Click({ $f.Close(); Show-FeedbackDialog $ref }.GetNewClosure())
    }
    $close = Add-Button $f '知道了' 366 308 100 '' -Primary
    $close.Add_Click({ $f.Close() }.GetNewClosure())
    Complete-UiForm $f
    [void]$f.ShowDialog($script:MainForm)
}
