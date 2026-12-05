# Kiểm tra giao diện bằng ván mô phỏng (view uisim) ở nhiều cỡ màn hình — cần `npm run preview` đang chạy.
# Mỗi cỡ tối đa 30 giây; in 1 dòng kết quả / cỡ. Ví dụ: .\scripts\preview\uisim.ps1
param([string[]]$Sizes = @('390x844t', '390x660t', '844x390t', '820x1180t', '1180x820t', '1280x720', '1920x1080'), [string]$Query = '')
$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
foreach ($s in $Sizes) {
  $touch = $s.EndsWith('t'); $wh = $s.TrimEnd('t'); $w, $h = $wh -split 'x'
  # Hẹp hơn ~520px: Edge không cho cửa sổ nhỏ vậy → nhúng khung device.html; cảm ứng: giả lập như iOS/Android
  $url = if ([int]$w -lt 1000) { "http://localhost:3200/device.html?w=$w&h=$h#uisim" } else { "http://localhost:3200/preview.html$Query#uisim" }
  $win = "$([Math]::Max([int]$w, 520)),$h"
  $flag = if ($touch) { '--blink-settings=primaryPointerType=2,availablePointerTypes=2,primaryHoverType=1,availableHoverTypes=1' } else { '' }
  $j = Start-Job { param($edge, $url, $win, $flag)
    $a = @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--virtual-time-budget=20000', "--window-size=$win", '--dump-dom', $url)
    if ($flag) { $a = @($flag) + $a }
    $d = & $edge @a 2>$null | Out-String
    $m = [regex]::Match($d, '<title>(.*?)</title>')
    if ($m.Success) { [System.Net.WebUtility]::HtmlDecode($m.Groups[1].Value) } else { '(không có kết quả)' }
  } -ArgumentList $edge, $url, $win, $flag
  $ok = Wait-Job $j -Timeout 30
  Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object { $_.CommandLine -match 'headless' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
  "{0,-11} {1}" -f $s, $(if ($ok) { Receive-Job $j } else { Stop-Job $j; 'TIMEOUT (30s)' })
}
