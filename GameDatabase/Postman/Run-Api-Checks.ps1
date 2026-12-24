$ErrorActionPreference = 'Stop'
$base = 'http://127.0.0.1:5000'
$checks = [System.Collections.Generic.List[object]]::new()

function Check-Api($name, $method, $path, $body, $validate) {
    $response = Invoke-WebRequest -Uri ($base + $path) -Method $method -ContentType 'application/json' -Body $(if ($null -eq $body) { $null } else { $body | ConvertTo-Json -Compress }) -TimeoutSec 10
    $data = $response.Content | ConvertFrom-Json
    $ok = & $validate $data
    $checks.Add([pscustomobject]@{ name=$name; method=$method; path=$path; status=[int]$response.StatusCode; passed=[bool]$ok; response=$data })
    if (-not $ok) { throw "Validation failed: $name" }
    return $data
}

$player = Check-Api 'GET player' 'GET' '/players/1' $null { param($d) $d.id -eq 1 -and $d.name -eq 'Survivor' }
$items = Check-Api 'GET items' 'GET' '/items' $null { param($d) $null -ne $d.items -and $d.items.Count -gt 0 }
$name = 'Postman-' + [guid]::NewGuid().ToString('N')
$newPlayer = Check-Api 'POST create player' 'POST' '/players' @{ name=$name; health=100; coins=0 } { param($d) $d.id -gt 0 -and $d.name.StartsWith('Postman-') }
$score = Check-Api 'POST save score' 'POST' '/scores' @{ player_id=$newPlayer.id; score=250 } { param($d) $d.message -eq 'Score saved' -and $d.score -eq 250 -and $d.player_id -eq $newPlayer.id }
$inventoryAdd = Check-Api 'POST add inventory' 'POST' '/inventory' @{ player_id=$newPlayer.id; item_id=3; quantity=1 } { param($d) $d.name -eq 'Bandage' -and $d.quantity -eq 1 }
$inventory = Check-Api 'GET player inventory' 'GET' ("/players/{0}/inventory" -f $newPlayer.id) $null { param($d) $d.player_id -eq $newPlayer.id -and @($d.items | Where-Object { $_.item_id -eq 3 -and $_.quantity -eq 1 }).Count -eq 1 }

$stamp = Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz'
$report = [ordered]@{ tested_at=$stamp; base_url=$base; total=$checks.Count; passed=@($checks | Where-Object passed).Count; failed=@($checks | Where-Object { -not $_.passed }).Count; results=$checks }
$report | ConvertTo-Json -Depth 8 | Set-Content -Encoding utf8 'Postman\results.json'
$lines = @('# ผลทดสอบ Survival Game API', '', "เวลาทดสอบ: $stamp", "เซิร์ฟเวอร์: $base", '', '| # | Request | ผล | HTTP |', '|---:|---|---|---:|')
for ($i=0; $i -lt $checks.Count; $i++) { $c=$checks[$i]; $mark=if($c.passed){'ผ่าน'}else{'ไม่ผ่าน'}; $lines += "| $($i+1) | ``$($c.method) $($c.path)`` — $($c.name) | $mark | $($c.status) |" }
$lines += @('', "สรุป: $($report.passed)/$($report.total) ผ่าน.", '', 'ผลตอบกลับแต่ละรายการ:', '')
foreach ($c in $checks) { $lines += "## $($c.method) $($c.path) — $($c.name)"; $lines += ''; $lines += '```json'; $lines += ($c.response | ConvertTo-Json -Depth 6); $lines += '```'; $lines += '' }
$lines | Set-Content -Encoding utf8 'Postman\results.md'
Write-Output "API checks: $($report.passed)/$($report.total) passed"
if ($report.failed -gt 0) { exit 1 }
