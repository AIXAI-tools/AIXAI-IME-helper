# net.ps1 — 連網：回報送出、查開發者回覆、檢查與下載更新
# 這些函式會被送進背景執行緒（Start-Bg），只能用參數與 $NetConfig，不可呼叫其他模組的函式。

$NetConfig = @{
    UserAgent = $UserAgent
    Endpoint  = 'https://script.google.com/macros/s/AKfycbwwgrA7unx2l2cNDO9h8YLX74Nu4OX1099WJAD-0OPEhAz8llSV1PS3YYESMXEXecRJ7Q/exec'
    Tool      = 'AIXAI-IME-helper'
    Pass      = 'aixai-ime-helper-feedback-1'   # 工具識別碼（公開在原始碼，用途是辨識與限流，不是機密）
    Repo      = $Repo
    Asset     = $AssetName
    Hosts     = @('github.com', 'objects.githubusercontent.com', 'release-assets.githubusercontent.com')
}
$NetFunctions = @('Invoke-HttpJson', 'Send-FeedbackNet', 'Get-RepliesNet', 'Get-LatestReleaseNet', 'Save-UpdateNet', 'Compare-Version')

function Invoke-HttpJson([string]$url, [string]$json = $null, [int]$timeout = 15) {
    # 統一用 UTF-8 解碼（PowerShell 5.1 預設會用錯編碼讀中文）
    $p = @{ Uri = $url; UseBasicParsing = $true; TimeoutSec = $timeout; Headers = @{ 'User-Agent' = $NetConfig.UserAgent } }
    if ($json) {
        $p.Method = 'Post'
        $p.ContentType = 'application/json; charset=utf-8'
        $p.Body = [Text.Encoding]::UTF8.GetBytes($json)
    }
    $r = Invoke-WebRequest @p
    return [Text.Encoding]::UTF8.GetString($r.RawContentStream.ToArray()) | ConvertFrom-Json
}

function Send-FeedbackNet([string]$id, [string]$title, [string]$body, [bool]$wantReply, [string]$ref = '') {
    # 回傳 'OK' 或錯誤碼；連線失敗、HTTP 5xx 用同一個 id 重試 3 次（收件端同一個 id 只收一次）
    $json = [ordered]@{ pass = $NetConfig.Pass; tool = $NetConfig.Tool; id = $id; title = $title; body = $body; files = @(); want_reply = $wantReply } |
        ForEach-Object { if ($ref) { $_.ref = $ref }; $_ } | ConvertTo-Json -Depth 4 -Compress
    for ($i = 0; $i -lt 3; $i++) {
        if ($i) { Start-Sleep -Seconds 2 }
        try {
            $res = Invoke-HttpJson $NetConfig.Endpoint $json 45
        } catch {
            $code = 0
            if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
            if ($code -ge 400 -and $code -lt 500) { return "http_$code" }
            continue
        }
        if ($res.ok) { return 'OK' }
        return [string]$res.error
    }
    return 'network'
}

function Get-RepliesNet([string[]]$ids) {
    if (-not $ids -or $ids.Count -eq 0) { return $null }
    $url = '{0}?action=replies&tool={1}&ids={2}' -f $NetConfig.Endpoint, $NetConfig.Tool, ($ids -join ',')
    $res = Invoke-HttpJson $url $null 15
    if ($res.ok) { return $res.replies }
    return $null
}

function Compare-Version([string]$a, [string]$b) {
    # a 比 b 新回傳 1、一樣 0、舊 -1
    $pa = @($a.TrimStart('vV').Split('.-') | Select-Object -First 3 | ForEach-Object { [int]('0' + ($_ -replace '\D', '')) })
    $pb = @($b.TrimStart('vV').Split('.-') | Select-Object -First 3 | ForEach-Object { [int]('0' + ($_ -replace '\D', '')) })
    for ($i = 0; $i -lt 3; $i++) {
        $x = if ($i -lt $pa.Count) { $pa[$i] } else { 0 }
        $y = if ($i -lt $pb.Count) { $pb[$i] } else { 0 }
        if ($x -gt $y) { return 1 }
        if ($x -lt $y) { return -1 }
    }
    return 0
}

function Get-LatestReleaseNet {
    $r = Invoke-HttpJson "https://api.github.com/repos/$($NetConfig.Repo)/releases/latest" $null 10
    $a = @($r.assets) | Where-Object { $_.name -eq $NetConfig.Asset } | Select-Object -First 1
    $sha = ''
    if ($a -and $a.digest) { $sha = ([string]$a.digest) -replace '^sha256:', '' }
    if (-not $sha -and $r.body -match '\b[0-9a-fA-F]{64}\b') { $sha = $Matches[0] }
    return [pscustomobject]@{
        Tag = [string]$r.tag_name; Page = [string]$r.html_url
        Url = $(if ($a) { [string]$a.browser_download_url } else { '' })
        Size = $(if ($a) { [long]$a.size } else { 0 }); Sha = $sha.ToLower()
    }
}

function Save-UpdateNet($info, [string]$target) {
    # 下載到 target.new → 核對大小與 SHA256 → 覆蓋 target。任何不符都不動原檔，回傳錯誤訊息；成功回傳 'OK'
    if (-not $info.Url -or -not $info.Sha) { return '這個版本沒有提供自動更新需要的檔案或指紋，請到下載頁手動更新。' }
    $u = [Uri]$info.Url
    if ($u.Scheme -ne 'https' -or $NetConfig.Hosts -notcontains $u.Host) { return '下載網址不在 GitHub 範圍內，為了安全不更新。' }
    $tmp = "$target.new"
    try {
        $r = Invoke-WebRequest -Uri $info.Url -UseBasicParsing -TimeoutSec 60 -OutFile $tmp -PassThru -Headers @{ 'User-Agent' = $NetConfig.UserAgent }
        $final = $r.BaseResponse.ResponseUri
        if ($final -and ($final.Scheme -ne 'https' -or $NetConfig.Hosts -notcontains $final.Host)) { return '下載被轉到不明網站，為了安全不更新。' }
        $len = (Get-Item -LiteralPath $tmp).Length
        if ($info.Size -and $len -ne $info.Size) { return '下載的檔案大小不對，原程式沒有被改動。' }
        $hash = (Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash.ToLower()
        if ($hash -ne $info.Sha) { return '下載檔案的指紋（SHA256）不符，原程式沒有被改動。' }
        [IO.File]::Copy($tmp, $target, $true)
        return 'OK'
    } catch {
        return "下載失敗：$($_.Exception.Message)"
    } finally {
        Remove-Item -LiteralPath $tmp -ErrorAction SilentlyContinue
    }
}
