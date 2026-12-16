param([string]$In, [string]$Out, [string]$Title, [string]$Spec, [string]$Name, [string]$Widths = '320,600,720,960')
# One comparison image for the owner: options side by side, one row per theme and width, each option captioned.
# $Spec is a file: blocks separated by a line '---'; each block's first line is the state (file stem after TableEditor-),
# its second the option's heading, the rest its caption lines.
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null
$font = New-Object System.Drawing.Font('Segoe UI Semibold', 16)
$small = New-Object System.Drawing.Font('Segoe UI', 12)
$cap = New-Object System.Drawing.Font('Consolas', 11)
$blocks = ((Get-Content $Spec -Raw -Encoding UTF8) -split "(?m)^---\s*$") | Where-Object { $_.Trim().Length -gt 0 }
$opts = @()
foreach ($b in $blocks) { $lines = $b.Trim() -split "`r?`n"; $opts += ,@($lines[0].Trim(), $lines[1].Trim(), ($lines | Select-Object -Skip 2)) }
$rows = @(); foreach ($theme in 'light','dark') { foreach ($w in ($Widths -split ',')) { $rows += "$theme-$w" } }
$imgs = @{}
for ($i = 0; $i -lt $opts.Count; $i++) { foreach ($r in $rows) { $imgs["$i-$r"] = [System.Drawing.Image]::FromFile((Join-Path $In ("TableEditor-" + $opts[$i][0] + "-$r.png"))) } }
$gap = 16; $label = 36
$colW = ($imgs.Values | Measure-Object Width -Maximum).Maximum
$capLines = ($opts | ForEach-Object { $_[2].Count } | Measure-Object -Maximum).Maximum
$head = 100 + 20 * $capLines + 20
$height = $head
foreach ($r in $rows) { $h = 0; for ($i = 0; $i -lt $opts.Count; $i++) { $h = [Math]::Max($h, $imgs["$i-$r"].Height) }; $height += $label + $h + $gap }
$width = ($opts.Count + 1) * $gap + $opts.Count * $colW
$bmp = New-Object System.Drawing.Bitmap ([int]$width), ([int]$height)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.Color]::White)
$g.TextRenderingHint = 'ClearTypeGridFit'
$g.DrawString($Title, $font, [System.Drawing.Brushes]::Black, $gap, 10)
$g.DrawString('150 % display; Clay packs; the window frame is not built yet (W-S6 held): the grid is drawn alone in a plain form. Not picked: the owner chooses.', $small, [System.Drawing.Brushes]::DimGray, $gap, 42)
for ($i = 0; $i -lt $opts.Count; $i++) {
  $x = $gap + $i * ($colW + $gap)
  $g.DrawString($opts[$i][1], $font, [System.Drawing.Brushes]::Black, $x, 70)
  $yy = 100
  foreach ($l in $opts[$i][2]) { $g.DrawString($l, $cap, [System.Drawing.Brushes]::Black, $x, $yy); $yy += 20 }
}
$y = $head
foreach ($r in $rows) {
  $parts = $r -split '-'
  $h = 0
  for ($i = 0; $i -lt $opts.Count; $i++) {
    $x = $gap + $i * ($colW + $gap)
    $g.DrawString("$($parts[0]), page $($parts[1]) (logical px)", $small, [System.Drawing.Brushes]::Black, $x, $y + 6)
    $img = $imgs["$i-$r"]; $g.DrawImage($img, $x, $y + $label, $img.Width, $img.Height); $h = [Math]::Max($h, $img.Height)
  }
  $y += $label + $h + $gap
}
$g.Dispose()
$bmp.Save((Join-Path $Out $Name), [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
$imgs.Values | ForEach-Object { $_.Dispose() }
Write-Output $Name
