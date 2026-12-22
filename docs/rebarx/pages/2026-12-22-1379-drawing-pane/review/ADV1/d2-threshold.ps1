# D2 laid out in memory at 96 DPI (DIP = px), never shown: the title in the font D2 really draws (the inherited default,
# Microsoft Sans Serif 8.25 pt, bold) and the 28-DIP menu button, padding 12/8 as SidePaneView.Draw sets it.
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$font = New-Object System.Drawing.Font([System.Windows.Forms.Control]::DefaultFont, [System.Drawing.FontStyle]::Bold)
"font: " + $font.Name + " " + $font.SizeInPoints + "pt bold"
foreach ($width in 280, 320) {
  $firstMenuHidden = $null; $firstTitleHidden = $null
  for ($n = 1; $n -le 40; $n++) {
    $mark = ('BP-1200-North-A-' * 4).Substring(0, $n)
    $strip = New-Object System.Windows.Forms.ToolStrip
    $strip.CanOverflow = $false; $strip.AutoSize = $false
    $strip.GripStyle = [System.Windows.Forms.ToolStripGripStyle]::Hidden
    $strip.Padding = New-Object System.Windows.Forms.Padding(12, 0, 8, 0)
    $strip.Size = New-Object System.Drawing.Size($width, 44)
    $title = New-Object System.Windows.Forms.ToolStripLabel
    $title.Text = 'Elevation and sections ' + [char]0x00B7 + ' ' + $mark
    $title.Font = $font
    $menu = New-Object System.Windows.Forms.ToolStripButton
    $menu.DisplayStyle = [System.Windows.Forms.ToolStripItemDisplayStyle]::Image
    $menu.AutoSize = $false; $menu.Size = New-Object System.Drawing.Size(28, 28)
    [void]$strip.Items.Add($title); [void]$strip.Items.Add($menu)
    $strip.PerformLayout()
    if ($firstMenuHidden -eq $null -and $menu.Placement -ne 'Main') { $firstMenuHidden = "$n chars ('$mark'), title width " + $title.Width }
    if ($firstTitleHidden -eq $null -and $title.Placement -ne 'Main') { $firstTitleHidden = "$n chars ('$mark')" }
    $strip.Dispose()
  }
  "pane $width DIP: the menu button first hidden at a mark of $firstMenuHidden; the heading first hidden at $firstTitleHidden"
}
