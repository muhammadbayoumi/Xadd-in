param([string]$OutDir)
Add-Type -AssemblyName System.Drawing
$text = "Section B-B`r`n20H25 " + [char]0x00B7 + "`r`nH12@150"
$cands = @(
  @('Microsoft Sans Serif', 8.0, 'Point'), @('Microsoft Sans Serif', 8.25, 'Point'), @('Tahoma', 8.0, 'Point'), @('Tahoma', 8.25, 'Point'),
  @('Segoe UI', 8.0, 'Point'), @('Segoe UI', 9.0, 'Point'), @('Segoe UI', 21.0, 'Pixel')
)
foreach ($c in $cands) {
  $bmp = New-Object System.Drawing.Bitmap 220, 120
  $bmp.SetResolution(144, 144)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.Clear([System.Drawing.Color]::FromArgb(250, 249, 245))
  $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::ClearTypeGridFit
  $unit = [System.Drawing.GraphicsUnit]::($c[2])
  $font = New-Object System.Drawing.Font($c[0], [single]$c[1], [System.Drawing.FontStyle]::Regular, $unit)
  $brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(20, 20, 19))
  $fmt = New-Object System.Drawing.StringFormat
  $g.DrawString($text, $font, $brush, (New-Object System.Drawing.RectangleF(4, 4, 210, 110)), $fmt)
  $name = ($c[0] -replace ' ', '') + '-' + $c[1] + $c[2] + '-gdip.png'
  $bmp.Save((Join-Path $OutDir $name), [System.Drawing.Imaging.ImageFormat]::Png)
  Write-Output ($name + ' lineSpacingPx=' + $font.GetHeight(144) + ' emPx=' + ($font.SizeInPoints * 2))
  $g.Dispose(); $bmp.Dispose(); $font.Dispose()
}
