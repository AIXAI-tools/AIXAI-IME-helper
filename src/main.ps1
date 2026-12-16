# main.ps1 — 進入點（放在最後）
# 測試用：IME_HELPER_RENDER=<資料夾> 把主視窗每個分頁畫成 PNG，不顯示視窗、不連網

function Initialize-Handles($c) {
    $null = $c.Handle
    foreach ($child in $c.Controls) { Initialize-Handles $child }
}

function Save-WindowShot($form, [string]$path) {
    # PrintWindow 擷取真實畫面（下拉選單文字也拍得到）；視窗放在螢幕外、不取得焦點
    [System.Windows.Forms.Application]::DoEvents()
    $bmp = New-Object System.Drawing.Bitmap($form.Width, $form.Height)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    [void][ImeHelper.Native]::PrintWindow($form.Handle, $hdc, 2)
    $g.ReleaseHdc($hdc); $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

function Show-OffScreen($form) {
    $form.StartPosition = 'Manual'
    $form.Location = New-Object System.Drawing.Point(-5000, -5000)
    $form.ShowInTaskbar = $false
    Initialize-Handles $form
    [void][ImeHelper.Native]::ShowWindow($form.Handle, 4)   # SW_SHOWNOACTIVATE：顯示但不搶焦點
}

function Save-Screens([string]$dir) {
    New-Item -ItemType Directory -Force $dir | Out-Null
    $f = New-MainForm
    Show-OffScreen $f
    for ($i = 0; $i -lt $script:Tabs.TabCount; $i++) {
        $script:Tabs.SelectedIndex = $i
        Save-WindowShot $f (Join-Path $dir ('tab{0}.png' -f ($i + 1)))
    }
    # 回報視窗也拍一張
    $fb = New-FeedbackForm
    Show-OffScreen $fb
    Save-WindowShot $fb (Join-Path $dir 'feedback.png')
    $fb.Close()
    $f.Close()
}

if ($env:IME_HELPER_RENDER) {
    Save-Screens $env:IME_HELPER_RENDER
} elseif (-not $env:IME_HELPER_NOUI) {
    try {
        [void](New-MainForm).ShowDialog()
    } catch {
        [void][System.Windows.Forms.MessageBox]::Show("小幫手發生錯誤，沒有改動任何設定：`n$($_.Exception.Message)", $AppName, 'OK', 'Error')
    }
}
