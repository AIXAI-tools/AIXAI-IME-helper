# ui-tabs.ps1 — 五個分頁：輸入法清單、修復、微軟注音、切換方式、還原
# 每個分頁把自己的「重新讀取目前設定」登記到 $script:Refreshers，改完設定後統一刷新

$script:Refreshers = New-Object System.Collections.ArrayList

function New-Page([string]$title) {
    $p = New-Object System.Windows.Forms.TabPage
    $p.Text = $title
    $p.BackColor = [System.Drawing.Color]::White
    return $p
}

# ---------- 1. 輸入法清單 ----------
function New-ListTab {
    $p = New-Page '輸入法清單'
    Add-Label $p '勾選要出現在切換清單裡的輸入法：' 14 12 440 22 `
        '按 Windows 鍵＋空白鍵、或點工作列右下角的「中／英」時，會輪流出現的就是這份清單。沒勾的輸入法不會被解除安裝，之後隨時可以再勾回來。' | Out-Null
    $list = New-Object System.Windows.Forms.CheckedListBox
    $list.SetBounds(14, 36, 456, 122)
    $list.CheckOnClick = $true
    $list.IntegralHeight = $false   # 不然高分辨率螢幕會被放大兩次
    $list.DisplayMember = 'Name'
    Set-Tip $list '這裡列出這台電腦已經安裝的繁體中文輸入法。嘸蝦米等第三方輸入法要先自己安裝，才會出現在這裡。'
    $p.Controls.Add($list)

    Add-Label $p '預設輸入法：' 14 169 100 24 '每次打開新程式時，一開始用的輸入法。' | Out-Null
    $combo = New-Object System.Windows.Forms.ComboBox
    $combo.DropDownStyle = 'DropDownList'
    $combo.DisplayMember = 'Name'
    $combo.SetBounds(116, 166, 250, 26)
    Set-Tip $combo '只能從上面有勾的輸入法裡選。'
    $p.Controls.Add($combo)

    $rmSimp = Add-Check $p '同時移除「簡體中文（中國）」語言（拼音等簡體輸入法會一起從切換清單消失）' 14 200 456 `
        '如果這台電腦原本有簡體中文語言，勾選後會一併移除。移除後如果還需要，隨時可以到「還原」分頁復原。'
    $rmSimp.Height = 40
    $rmSimp.Visible = $false

    Add-Label $p '只會改「中文（台灣）」；英文、日文等其他語言不會動，簡體中文只有勾選上面那項才會移除。' 14 244 456 34 '' (New-UiFont 9) $ColorGray | Out-Null
    $apply = Add-Button $p '套用' 370 282 100 '第一次修改前會自動備份，隨時可以到「還原」分頁改回來。' -Primary

    $syncCombo = {
        $keep = $combo.SelectedItem
        $combo.Items.Clear()
        foreach ($i in $list.CheckedItems) { [void]$combo.Items.Add($i) }
        if ($keep -and $combo.Items.Contains($keep)) { $combo.SelectedItem = $keep }
        elseif ($combo.Items.Count) { $combo.SelectedIndex = 0 }
    }.GetNewClosure()
    # ItemCheck 發生在勾選狀態改變「之前」，延後一下再同步
    # 重新讀取設定時視窗可能還沒建立，那時由 Refresher 自己同步
    $list.Add_ItemCheck({ if ($list.IsHandleCreated) { [void]$list.BeginInvoke([Action]$syncCombo) } }.GetNewClosure())

    $apply.Add_Click({
        $tips = @($list.CheckedItems | ForEach-Object { $_.Tip })
        if ($tips.Count -eq 0) { Show-Msg '至少要勾一個輸入法。' 'Warning'; return }
        $def = if ($combo.SelectedItem) { $combo.SelectedItem.Tip } else { $tips[0] }
        $rm = $rmSimp.Visible -and $rmSimp.Enabled -and $rmSimp.Checked
        Invoke-UiAction { Set-ImeList $tips $def -RemoveSimplified:$rm } '完成！切換清單已更新。已經開著的程式，可能要關掉重開才會套用。' | Out-Null
    }.GetNewClosure())

    [void]$script:Refreshers.Add({
        $state = Get-ImeListState
        $list.Items.Clear()
        $ims = Get-InstalledImes   # 回傳整個清單物件，存進變數才能逐筆列舉
        foreach ($i in $ims) { [void]$list.Items.Add($i, ($state.Tips -contains $i.Tip)) }
        & $syncCombo
        $hit = @($combo.Items) | Where-Object { $_.Tip -eq $state.Default } | Select-Object -First 1
        if ($hit) { $combo.SelectedItem = $hit }

        $hasSimp = @($state.Simplified).Count -gt 0
        $isSimpUi = Test-SimplifiedIsDisplayLanguage
        $rmSimp.Visible = $hasSimp -or $isSimpUi
        if ($isSimpUi) {
            $rmSimp.Checked = $false
            $rmSimp.Enabled = $false
            $rmSimp.ForeColor = $ColorGray
            $rmSimp.Text = '無法移除簡體中文語言（目前 Windows 顯示語言是簡體中文，請先改為繁體中文）'
        } else {
            $rmSimp.Enabled = $true
            $rmSimp.ForeColor = [System.Drawing.SystemColors]::ControlText
            $rmSimp.Text = '同時移除「簡體中文（中國）」語言（拼音等簡體輸入法會一起從切換清單消失）'
            if (-not $hasSimp) { $rmSimp.Checked = $false }
        }
    }.GetNewClosure())
    return $p
}

# ---------- 2. 修復 ----------
function New-FixTab {
    $p = New-Page '修復'
    $bold = New-UiFont 10.5 -Bold
    Add-Label $p '打不出中文、輸入法卡住、選字窗不見' 14 14 330 24 `
        '常見狀況：切不到中文、按了沒反應、選字窗不出現、工作列的「中／英」圖示不見。重新啟動輸入法服務通常就會好，不用重開機。' $bold | Out-Null
    $b1 = Add-Button $p '重新啟動輸入法' 330 10 140 '重新啟動 Windows 的文字輸入服務（ctfmon）和選字窗。正在選字的字會消失，已經打好的字不受影響。'
    $b1.Add_Click({ Invoke-UiAction { Restart-TextInput } '已重新啟動輸入法，請再試試看能不能打字。' -NoBackup | Out-Null })

    Add-Label $p '登入畫面、新帳號也用這套輸入法' 14 74 330 24 `
        '把目前帳號的語言與輸入法設定，複製到 Windows 登入畫面（輸入密碼的地方）和之後新增的帳號。' $bold | Out-Null
    $b2 = Add-Button $p '套用到登入畫面' 330 70 140 '需要系統管理員權限，會跳出確認視窗按「是」。這一項不能用「還原」復原：要改回來，先把設定改好再按一次。'
    $b2.Add_Click({
        $r = Invoke-UiAction { Copy-ToLoginScreen } '已套用到登入畫面和新帳號。' -NoBackup
        if ($r -eq 'CANCELED') { Show-Msg '沒有套用（系統管理員確認視窗被取消了）。' }
        if ($r -eq 'UNSUPPORTED') { Show-Msg '這台電腦的 Windows 版本不支援這個功能，請到「設定 → 時間與語言 → 語言與地區 → 系統管理語言設定」手動複製。' 'Warning' }
    })

    Add-Label $p '輸入法狀況報告' 14 134 330 24 '把這台電腦目前的輸入法設定整理成一份文字，方便問別人或回報問題。不含使用者名稱、資料夾路徑等個人資料。' $bold | Out-Null
    $b3 = Add-Button $p '看報告' 330 130 140 '可以複製下來貼給幫你看電腦的人。'
    $b3.Add_Click({ Show-ReportDialog })

    Add-Label $p '小提示：字變得很寬（全形）多半是不小心按到 Shift＋空白鍵，再按一次就會恢復；用微軟注音的人可到「微軟注音」分頁關掉這組鍵。' 14 196 456 60 '' (New-UiFont 9.5) $ColorGray | Out-Null
    return $p
}

function Show-ReportDialog {
    $f = New-UiForm '輸入法狀況報告' 520 420
    $box = New-Object System.Windows.Forms.TextBox
    $box.Multiline = $true; $box.ReadOnly = $true; $box.ScrollBars = 'Vertical'
    $box.Font = New-Object System.Drawing.Font('Consolas', 9.5)
    $box.SetBounds(12, 12, 496, 348)
    $box.Text = Get-DiagReport
    $f.Controls.Add($box)
    $copy = Add-Button $f '複製' 300 370 100 '' -Primary
    $copy.Add_Click({ [System.Windows.Forms.Clipboard]::SetText($box.Text); $copy.Text = '已複製' }.GetNewClosure())
    $close = Add-Button $f '關閉' 408 370 100
    $close.Add_Click({ $f.Close() }.GetNewClosure())
    Complete-UiForm $f
    [void]$f.ShowDialog($script:MainForm)
}

# ---------- 3. 微軟注音 ----------
function New-BopomofoTab {
    $p = New-Page '微軟注音'
    Add-Label $p '這一頁只對「微軟注音」有效；沒有用微軟注音可以略過。' 14 12 456 22 '' (New-UiFont 9.5) $ColorGray | Out-Null
    $c1 = Add-Check $p '一開始是英文模式（不勾＝一開始是中文）' 14 44 456 `
        '打開新程式時，注音預設是中文還是英文。常見抱怨「每次都要先按 Shift 才能打中文」就是這個被勾起來了。'
    $c2 = Add-Check $p '打出簡體字（不勾＝繁體字）' 14 80 456 `
        '注音突然打出簡體字，通常是這個被打開了。取消勾選再按「套用」就會回到繁體。'
    $c3 = Add-Check $p '可以用 Shift＋空白鍵 切換全形／半形' 14 116 456 `
        '字突然變很寬（全形）就是不小心按到這組鍵。取消勾選之後就不會再誤按。'
    Add-Label $p '按「套用」後會自動重新啟動輸入法，讓設定馬上生效。' 14 160 456 22 '' (New-UiFont 9) $ColorGray | Out-Null
    $apply = Add-Button $p '套用' 370 270 100 '第一次修改前會自動備份。' -Primary
    $apply.Add_Click({
        Invoke-UiAction { Set-BopomofoState $c1.Checked $c2.Checked $c3.Checked; Restart-TextInput } '微軟注音設定已套用。' | Out-Null
    }.GetNewClosure())
    [void]$script:Refreshers.Add({
        $b = Get-BopomofoState
        $c1.Checked = $b.EnglishDefault; $c2.Checked = $b.Simplified; $c3.Checked = $b.WidthHotkey
    }.GetNewClosure())
    return $p
}

# ---------- 4. 切換方式 ----------
function New-SwitchTab {
    $p = New-Page '切換方式'
    $mk = {
        param($y)
        $c = New-Object System.Windows.Forms.ComboBox
        $c.DropDownStyle = 'DropDownList'
        $c.SetBounds(300, $y, 170, 26)
        foreach ($k in $HotkeyChoices.Keys) { [void]$c.Items.Add($HotkeyChoices[$k]) }
        $p.Controls.Add($c)
        return $c
    }
    Add-Label $p '切換語言（例：中文 ↔ 英文鍵盤）' 14 16 280 24 '電腦裝了不只一種語言時（例如中文和英文），用這組鍵切換語言。' | Out-Null
    $cLang = & $mk 13
    Add-Label $p '切換輸入法（例：嘸蝦米 ↔ 注音）' 14 56 280 24 '同一個語言裡裝了好幾個輸入法時，用這組鍵切換。' | Out-Null
    $cLayout = & $mk 53
    Add-Label $p 'Windows 鍵＋空白鍵 永遠可以切換，不受上面設定影響。' 14 92 456 22 '' (New-UiFont 9) $ColorGray | Out-Null
    $cPer = Add-Check $p '每個程式各自記住輸入法' 14 130 456 `
        '打開後：在 LINE 切成中文、在瀏覽器切成英文，兩邊會各自記住，切回來不用重選。關閉（Windows 預設）＝所有程式共用同一個輸入法。'
    $apply = Add-Button $p '套用' 370 270 100 '第一次修改前會自動備份。' -Primary
    $apply.Add_Click({
        $keys = @($HotkeyChoices.Keys)
        $lang = $keys[$cLang.SelectedIndex]; $layout = $keys[$cLayout.SelectedIndex]
        Invoke-UiAction { Set-HotkeyState $lang $layout; Set-PerAppState $cPer.Checked (Get-PerAppState).LegacyBar } '切換方式已套用。' | Out-Null
    }.GetNewClosure())
    [void]$script:Refreshers.Add({
        $keys = @($HotkeyChoices.Keys)
        $h = Get-HotkeyState
        # 不在選項裡的值（例如重音符號鍵）先顯示成「不使用」
        $cLang.SelectedIndex = [Math]::Max(0, [array]::IndexOf($keys, $h.Language))
        if ([array]::IndexOf($keys, $h.Language) -lt 0) { $cLang.SelectedIndex = 2 }
        $cLayout.SelectedIndex = [Math]::Max(0, [array]::IndexOf($keys, $h.Layout))
        if ([array]::IndexOf($keys, $h.Layout) -lt 0) { $cLayout.SelectedIndex = 2 }
        $cPer.Checked = (Get-PerAppState).PerApp
    }.GetNewClosure())
    return $p
}

# ---------- 5. 還原 ----------
function New-RestoreTab {
    $p = New-Page '還原'
    $bold = New-UiFont 10.5 -Bold
    Add-Label $p '回到第一次使用小幫手之前的樣子' 14 14 310 24 '' $bold | Out-Null
    $info = Add-Label $p '' 14 40 310 40 '' (New-UiFont 9) $ColorGray
    $b1 = Add-Button $p '復原' 330 12 140 '把小幫手改過的輸入法清單、預設、微軟注音、切換方式，全部改回第一次修改前的樣子。'
    $b1.Add_Click({
        if (-not (Confirm-Msg '要把輸入法設定復原成第一次使用小幫手之前的樣子嗎？')) { return }
        Invoke-UiAction { Restore-Backup } '已復原。已經開著的程式可能要關掉重開才會套用。' -NoBackup | Out-Null
    })
    Add-Label $p '恢復 Windows 原廠設定' 14 100 310 24 '' $bold | Out-Null
    Add-Label $p '繁中只留微軟注音、注音選項和切換鍵回到出廠值。' 14 126 310 40 '' (New-UiFont 9) $ColorGray | Out-Null
    $b2 = Add-Button $p '恢復預設' 330 98 140 '其他語言不會動。恢復前會先備份，之後還能用上面的「復原」改回來。'
    $b2.Add_Click({
        if (-not (Confirm-Msg '要恢復成 Windows 原廠的輸入法設定（微軟注音）嗎？')) { return }
        Invoke-UiAction { Restore-WindowsDefault } '已恢復 Windows 預設。' -NoBackup | Out-Null
    })
    [void]$script:Refreshers.Add({
        $b1.Enabled = Test-Backup
        $info.Text = if (Test-Backup) {
            $d = Get-Content -LiteralPath $BackupFile -Raw -Encoding UTF8 | ConvertFrom-Json
            "備份時間：$($d.savedAt)"
        } else { '還沒有修改過，不需要復原。' }
    }.GetNewClosure())
    return $p
}
