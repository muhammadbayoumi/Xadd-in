param([string]$In, [string]$Out)
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null
$states = @(
  @{ n='normal'; sizes=@('600x400','1040x640') },
  @{ n='more-open'; sizes=@('600x400','1040x640') },
  @{ n='waiting-for-Excel'; sizes=@('600x400','1040x640') },
  @{ n='BBS-written'; sizes=@('600x400','1040x640') },
  @{ n='a-main-action'; sizes=@('600x400','1040x640') },
  @{ n='close-under-the-pointer'; sizes=@('600x400','1040x640') },
  @{ n='inactive'; sizes=@('600x400','1040x640') },
  @{ n='keyboard-focus'; sizes=@('600x400','1040x640') },
  @{ n='no-further-actions'; sizes=@('600x400','1040x640') },
  @{ n='activity-panel-open'; sizes=@('1040x640') },
  @{ n='sidebar-collapsed'; sizes=@('1040x640') },
  @{ n='maximised'; sizes=@('screen') }
)
$scale = 0.5
$font = New-Object System.Drawing.Font('Segoe UI', 14, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$i = 0
foreach ($s in $states) {
  $i++
  $cells = @()
  foreach ($theme in 'light','dark') {
    $row = @()
    foreach ($size in $s.sizes) {
      $f = Join-Path $In ("mbi-window-{0}-{1}-{2}.png" -f $s.n, $size, $theme)
      $row += ,@{ img = [System.Drawing.Image]::FromFile($f); label = "$theme · $size" }
    }
    $cells += ,$row
  }
  $colW = @(); for ($c=0; $c -lt $s.sizes.Count; $c++) { $colW += [int]([math]::Max($cells[0][$c].img.Width, $cells[1][$c].img.Width) * $scale) }
  $rowH = @(); foreach ($r in $cells) { $rowH += [int](($r | ForEach-Object { $_.img.Height } | Measure-Object -Maximum).Maximum * $scale) + 24 }
  $W = ($colW | Measure-Object -Sum).Sum + 16 * ($s.sizes.Count + 1)
  $H = ($rowH | Measure-Object -Sum).Sum + 16 * 3 + 30
  $W=[int]$W; $H=[int]$H; Write-Host "$($s.n) $W x $H"; $bmp = New-Object System.Drawing.Bitmap -ArgumentList $W, $H
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.InterpolationMode = 'HighQualityBicubic'
  $g.Clear([System.Drawing.Color]::White)
  $g.DrawString(("{0:00} · {1}" -f $i, $s.n), $font, [System.Drawing.Brushes]::Black, 16, 8)
  $y = 38
  for ($r=0; $r -lt 2; $r++) {
    $x = 16
    for ($c=0; $c -lt $s.sizes.Count; $c++) {
      $cell = $cells[$r][$c]
      $g.DrawString($cell.label, $font, [System.Drawing.Brushes]::DimGray, $x, $y)
      $g.DrawImage($cell.img, $x, $y + 22, [int]($cell.img.Width * $scale), [int]($cell.img.Height * $scale))
      $x += $colW[$c] + 16
    }
    $y += $rowH[$r] + 16
  }
  $g.Dispose()
  $bmp.Save((Join-Path $Out ("{0:00}-{1}.png" -f $i, $s.n)), [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  foreach ($r in $cells) { foreach ($c in $r) { $c.img.Dispose() } }
}

