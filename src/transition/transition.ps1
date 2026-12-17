# transition.ps1 — v1.0.x -> v1.1.0 過渡腳本：下載 IME-Helper.exe、驗證 SHA256、啟動並引導刪除舊 .cmd
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$AppName      = '輸入法小幫手 IME Helper'
$Repo         = 'AIXAI-tools/AIXAI-IME-helper'
$AssetName    = 'IME-Helper.exe'
$UserAgent    = 'AIXAI-IME-helper'
$ApiUrl       = "https://api.github.com/repos/$Repo/releases/latest"
$DownloadUrl  = "https://github.com/$Repo/releases/latest/download/$AssetName"
$ReleasesPage = "https://github.com/$Repo/releases/latest"
$AllowedHosts = @('github.com', 'objects.githubusercontent.com', 'release-assets.githubusercontent.com')

$DryRun   = ($env:IME_HELPER_DRYRUN -eq '1')
$Headless = ($DryRun -and $env:IME_HELPER_TRANSITION_HEADLESS -eq '1')
$TestLog  = if ($Headless) { $env:IME_HELPER_TRANSITION_LOG } else { '' }

function Write-TransitionLog([string]$msg) {
    if ($Headless) {
        Write-Host $msg
        if ($TestLog) {
            [IO.File]::AppendAllText($TestLog, $msg + "`r`n", (New-Object Text.UTF8Encoding $false))
        }
    }
}

if (-not $Headless) {
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing
    [System.Windows.Forms.Application]::EnableVisualStyles()
}

function Show-Notice([string]$text, [string]$icon = 'Information') {
    Write-TransitionLog "NOTICE[$icon]: $text"
    if (-not $Headless) {
        [void][System.Windows.Forms.MessageBox]::Show($text, $AppName, 'OK', $icon)
    }
}

function Open-ReleasesPage([string]$url) {
    $targetUrl = if ($url) { $url } else { $ReleasesPage }
    Write-TransitionLog "OPEN_URL: $targetUrl"
    if (-not $Headless) {
        try { Start-Process $targetUrl } catch { }
    }
}

function Test-AllowedUrl([string]$url) {
    try {
        $u = [Uri]$url
        return ($u.Scheme -eq 'https' -and ($AllowedHosts -contains $u.Host))
    } catch {
        return $false
    }
}

$selfPath = $env:IME_HELPER_SELF
$selfDir = if ($selfPath) { Split-Path -Parent $selfPath } else { (Get-Location).Path }
$targetExe = Join-Path $selfDir $AssetName
$tmpExe = "$targetExe.new"

$statusForm = $null
if (-not $Headless) {
    $statusForm = New-Object System.Windows.Forms.Form
    $statusForm.Text = $AppName
    $statusForm.FormBorderStyle = 'FixedDialog'
    $statusForm.MaximizeBox = $false
    $statusForm.MinimizeBox = $false
    $statusForm.StartPosition = 'CenterScreen'
    $statusForm.ClientSize = New-Object System.Drawing.Size(420, 110)
    $statusForm.BackColor = [System.Drawing.Color]::White
    $lbl = New-Object System.Windows.Forms.Label
    $lbl.Text = "輸入法小幫手已升級成更快的版本！`r`n正在下載新版程式（IME-Helper.exe）並核對安全指紋，請稍候…"
    $lbl.Font = New-Object System.Drawing.Font('Microsoft JhengHei UI', 10)
    $lbl.SetBounds(20, 22, 380, 66)
    $statusForm.Controls.Add($lbl)
    $statusForm.Show()
    [System.Windows.Forms.Application]::DoEvents()
} else {
    Write-TransitionLog 'INFO: 輸入法小幫手已升級成更快的版本，正在下載新版程式（IME-Helper.exe）並核對安全指紋…'
}

$pageUrl = $ReleasesPage
try {
    # 1. 向 GitHub API 取得最新版資產資訊與 SHA256 digest（比照 src/net.ps1）
    $testApi = if ($DryRun) { $env:IME_HELPER_TRANSITION_TEST_API } else { '' }
    if ($testApi) {
        $rel = [IO.File]::ReadAllText($testApi, [Text.Encoding]::UTF8) | ConvertFrom-Json
    } else {
        $r = Invoke-WebRequest -Uri $ApiUrl -UseBasicParsing -TimeoutSec 15 -Headers @{ 'User-Agent' = $UserAgent }
        $rel = [Text.Encoding]::UTF8.GetString($r.RawContentStream.ToArray()) | ConvertFrom-Json
    }

    if ($rel.html_url) { $pageUrl = [string]$rel.html_url }
    $asset = @($rel.assets) | Where-Object { $_.name -eq $AssetName } | Select-Object -First 1
    $sha = ''
    if ($asset -and $asset.digest) {
        $sha = ([string]$asset.digest) -replace '^sha256:', ''
    }
    if (-not $sha -and $rel.body -match '\b[0-9a-fA-F]{64}\b') {
        $sha = $Matches[0]
    }
    $sha = $sha.Trim().ToLower()
    $expectedSize = if ($asset -and $asset.size) { [long]$asset.size } else { 0 }

    if (-not $asset -or -not $sha) {
        throw '這個版本沒有提供新版程式或安全指紋（SHA256），無法自動升級。'
    }

    # 2. 檢查下載網址白名單（與 src/net.ps1 一致）
    $dlUrl = $DownloadUrl
    if ($DryRun -and $env:IME_HELPER_TRANSITION_TEST_URL) {
        $dlUrl = $env:IME_HELPER_TRANSITION_TEST_URL
    }
    if (-not (Test-AllowedUrl $dlUrl)) {
        throw '下載網址不在 GitHub 範圍內，為了安全已中止下載。'
    }

    # 3. 下載到暫存檔 IME-Helper.exe.new（避免留下寫一半的 exe）
    $testBin = if ($DryRun) { $env:IME_HELPER_TRANSITION_TEST_BIN } else { '' }
    if ($testBin) {
        if (-not (Test-Path -LiteralPath $testBin)) { throw "找不到本機測試檔：$testBin" }
        [IO.File]::Copy($testBin, $tmpExe, $true)
    } else {
        $dlResp = Invoke-WebRequest -Uri $dlUrl -UseBasicParsing -TimeoutSec 60 -OutFile $tmpExe -PassThru -Headers @{ 'User-Agent' = $UserAgent }
        $finalUri = $dlResp.BaseResponse.ResponseUri
        if ($finalUri -and -not (Test-AllowedUrl $finalUri.AbsoluteUri)) {
            throw '下載被轉到不明網站，為了安全已中止升級。'
        }
    }

    # 4. 核對檔案大小與 SHA256 指紋
    $actualSize = (Get-Item -LiteralPath $tmpExe).Length
    if ($expectedSize -gt 0 -and $actualSize -ne $expectedSize) {
        throw '下載的檔案大小不對，已中止升級。'
    }
    $actualSha = (Get-FileHash -LiteralPath $tmpExe -Algorithm SHA256).Hash.ToLower()
    if ($actualSha -ne $sha) {
        throw '下載檔案的指紋（SHA256）不符，為了安全已中止升級。'
    }

    # 5. 全部通過才搬到定位
    [IO.File]::Copy($tmpExe, $targetExe, $true)
    Remove-Item -LiteralPath $tmpExe -ErrorAction SilentlyContinue

    if ($statusForm) { $statusForm.Close(); $statusForm.Dispose(); $statusForm = $null }

    # 6. 啟動新版 IME-Helper.exe 並提醒使用者可刪除舊 .cmd
    Write-TransitionLog "LAUNCH: $targetExe"
    if (-not $Headless) {
        # 別讓新 exe 繼承指向這個 .cmd 的 IME_HELPER_SELF
        [Environment]::SetEnvironmentVariable('IME_HELPER_SELF', $null, 'Process')
        Start-Process -FilePath $targetExe
    }
    Show-Notice ("輸入法小幫手已升級並搬家到更快的版本（IME-Helper.exe），新版程式已為你開啟。`r`n`r`n新版檔案就放在同一個資料夾裡，之後請改點 IME-Helper.exe；舊的 IME-Helper.cmd 可以直接刪除了。") 'Information'
} catch {
    if ($statusForm) { $statusForm.Close(); $statusForm.Dispose(); $statusForm = $null }
    $errMsg = $_.Exception.Message
    Show-Notice ("輸入法小幫手已改版成更快的版本（IME-Helper.exe），但自動下載失敗：`r`n$errMsg`r`n`r`n接下來會為你打開下載頁面，請手動下載 IME-Helper.exe。") 'Warning'
    Open-ReleasesPage $pageUrl
} finally {
    if ($statusForm) { $statusForm.Close(); $statusForm.Dispose() }
    # 任何情況都不留下寫一半的 .new 暫存檔
    Remove-Item -LiteralPath $tmpExe -ErrorAction SilentlyContinue
}
