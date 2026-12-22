param([string]$OutDir, [string]$Text, [string]$Prefix)
Add-Type -AssemblyName System.Drawing
$cands = @(@('Microsoft Sans Serif', 8.0, 'Point'), @('Tahoma', 8.0, 'Point'), @('Segoe UI', 8.0, 'Point'), @('Segoe UI', 9.0, 'Point'), @('Segoe UI', 21.0, 'Pixel'))
foreach ($c in $cands) {
  $bmp = New-Object System.Drawing.Bitmap 320, 60
  $bmp.SetResolution(144, 144)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.Clear([System.Drawing.Color]::FromArgb(250, 249, 245))
  $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::ClearTypeGridFit
  $font = New-Object System.Drawing.Font($c[0], [single]$c[1], [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::($c[2]))
  $brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(20, 20, 19))
  $g.DrawString($Text, $font, $brush, 4, 4)
  $bmp.Save((Join-Path $OutDir ($Prefix + '-' + ($c[0] -replace ' ', '') + '-' + $c[1] + $c[2] + '.png')), [System.Drawing.Imaging.ImageFormat]::Png)
  $g.Dispose(); $bmp.Dispose(); $font.Dispose()
}
'ok'
