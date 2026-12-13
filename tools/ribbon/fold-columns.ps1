# fold-columns.ps1 -- for each pair of frames that sweep-fold-widths.ps1 saved (last width of a layout, first width
# of the next), prints the leftmost and rightmost columns that differ in the ribbon body (rows 60..200 of the
# frame), over their common width minus a right margin: where on the tab the layout changed, so which group folded.
#
#   powershell.exe -ExecutionPolicy Bypass -File tools\ribbon\fold-columns.ps1 -Dir <the sweep's -OutDir>
param([string]$Dir, [int]$Margin = 140)
Add-Type -AssemblyName System.Drawing
$rows = Get-Content (Join-Path $Dir 'widths.tsv') | Select-Object -Skip 1
foreach ($r in $rows) {
    $p = $r.Trim([char]0xFEFF) -split "`t"
    $a = [System.Drawing.Bitmap]::FromFile((Join-Path $Dir ("w-{0}.png" -f $p[0])))
    $b = [System.Drawing.Bitmap]::FromFile((Join-Path $Dir ("w-{0}.png" -f $p[1])))
    $w = [Math]::Min($a.Width, $b.Width) - $Margin
    $y1 = [Math]::Min(200, [Math]::Min($a.Height, $b.Height) - 1)
    $left = -1; $right = -1
    for ($x = 0; $x -lt $w; $x++) {
        for ($y = 60; $y -le $y1; $y += 2) {
            if ($a.GetPixel($x, $y).ToArgb() -ne $b.GetPixel($x, $y).ToArgb()) { if ($left -lt 0) { $left = $x }; $right = $x; break }
        }
    }
    "{0} -> {1}: columns differ from x={2} to x={3}" -f $p[0], $p[1], $left, $right
    $a.Dispose(); $b.Dispose()
}
