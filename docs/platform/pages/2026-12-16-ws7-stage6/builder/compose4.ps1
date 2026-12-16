param([string]$In, [string]$Out)
# Round 4 (themes a state lacks are skipped): one image per state, light on top and dark below, every page width side by side (read from the file names).
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null
$files = Get-ChildItem $In -Filter 'TableEditor-*.png'
$states = $files | ForEach-Object { $_.BaseName -replace '-(light|dark)-(\d+)$','' } | Sort-Object -Unique
$font = New-Object System.Drawing.Font('Segoe UI Semibold', 16)
$small = New-Object System.Drawing.Font('Segoe UI', 12)
foreach ($state in $states) {
  $widths = $files | Where-Object { $_.BaseName -match ('^' + [regex]::Escape($state) + '-light-(\d+)$') } | ForEach-Object { [int]$Matches[1] } | Sort-Object
  $grid = @{}
  foreach ($theme in 'light','dark') { if (-not (Test-Path (Join-Path $In "$state-$theme-$($widths[0]).png"))) { continue }; foreach ($w in $widths) {
    $grid["$theme-$w"] = [System.Drawing.Image]::FromFile((Join-Path $In "$state-$theme-$w.png")) } }
  $gap = 16; $label = 40
  $width = $gap; foreach ($w in $widths) { $width += $grid["light-$w"].Width + $gap }
  $rowH = ($grid.Values | Measure-Object Height -Maximum).Maximum
  $themes = @('light','dark') | Where-Object { $grid.ContainsKey("$_-$($widths[0])") }
  $height = 60 + $themes.Count * ($label + $rowH + $gap)
  $bmp = New-Object System.Drawing.Bitmap $width, $height
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.Clear([System.Drawing.Color]::White)
  $g.TextRenderingHint = 'ClearTypeGridFit'
  $g.DrawString(($state -replace '^TableEditor-','TableEditor / ' -replace '-',' '), $font, [System.Drawing.Brushes]::Black, $gap, 14)
  $g.DrawString('150 % display; Clay; page widths by WidthShare (320 = window 600 with the side pane open; 600, 720, 960 = windows 600, 1040, 1280); row roles drawn in (A) only unless named; no window frame yet (W-S6 held)', $small, [System.Drawing.Brushes]::DimGray, 620, 20)
  $y = 60
  foreach ($theme in $themes) {
    $x = $gap
    foreach ($w in $widths) {
      $img = $grid["$theme-$w"]
      $g.DrawString("$theme, page $w (logical px)", $small, [System.Drawing.Brushes]::Black, $x, $y + 8)
      $g.DrawImage($img, $x, $y + $label, $img.Width, $img.Height)
      $x += $img.Width + $gap
    }
    $y += $label + $rowH + $gap
  }
  $g.Dispose()
  $name = ($state -replace '^TableEditor-','') + '.png'
  $bmp.Save((Join-Path $Out $name), [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  $grid.Values | ForEach-Object { $_.Dispose() }
  Write-Output $name
}
