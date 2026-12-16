# reports.ps1 — 本機記錄送出過、要接收回覆的回報編號；整理開發者的新回覆

$ReportsFile = Join-Path $DataDir 'reports.json'

function New-ReportId {
    $b = New-Object byte[] 12
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    return -join ($b | ForEach-Object { $_.ToString('x2') })
}

function Get-ReportRecords {
    if (-not (Test-Path -LiteralPath $ReportsFile)) { return @() }
    # PowerShell 5.1 的 ConvertFrom-Json 會把整個陣列當一個物件輸出，存進變數再列舉
    $all = Get-Content -LiteralPath $ReportsFile -Raw -Encoding UTF8 | ConvertFrom-Json
    # 回覆最多保留 90 天，超過就不再查
    $limit = (Get-Date).AddDays(-90)
    return @($all | Where-Object { [datetime]$_.at -gt $limit })
}

function Save-ReportRecords($records) {
    New-Item -ItemType Directory -Force $DataDir | Out-Null
    ConvertTo-Json -InputObject @($records) -Depth 4 | Set-Content -LiteralPath $ReportsFile -Encoding UTF8
}

function Add-ReportRecord([string]$id, [string]$title) {
    $records = @(Get-ReportRecords) + [pscustomobject]@{ id = $id; title = $title; at = (Get-Date).ToString('s'); seen = @() }
    Save-ReportRecords @($records | Select-Object -Last 20)
}

function Get-ReportIds { return @(Get-ReportRecords | ForEach-Object { $_.id }) }

function Get-NewReplies($replies) {
    # replies 是收件端回傳的 { <id>: [ {rid, kind, version, text, urls, created} ] }
    $out = New-Object System.Collections.ArrayList
    if (-not $replies) { return , $out }
    foreach ($r in Get-ReportRecords) {
        $list = $replies.PSObject.Properties[$r.id]
        if (-not $list) { continue }
        foreach ($x in @($list.Value)) {
            if (@($r.seen) -contains $x.rid) { continue }
            [void]$out.Add([pscustomobject]@{ Id = $r.id; Title = $r.title; Rid = $x.rid; Kind = $x.kind; Version = $x.version; Text = $x.text })
        }
    }
    return , $out
}

function Set-RepliesSeen($items) {
    $records = @(Get-ReportRecords)
    foreach ($r in $records) {
        $new = @($items | Where-Object { $_.Id -eq $r.id } | ForEach-Object { $_.Rid })
        if ($new.Count) { $r.seen = @(@($r.seen) + $new) }
    }
    Save-ReportRecords $records
}
