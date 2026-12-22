# Lays out a ToolStrip like D2 (CanOverflow false, AutoSize false, a ToolStripLabel title, a 32-px button)
# in memory, never shown: no window opens. Reports the title's Placement and Bounds for short and long titles.
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$results = @()
foreach ($width in 280, 320) {
  foreach ($mark in 'P1', 'P-1200-A', 'BP-1200-North-A', 'Bored pile 1200 north wing A') {
    $strip = New-Object System.Windows.Forms.ToolStrip
    $strip.CanOverflow = $false
    $strip.AutoSize = $false
    $strip.GripStyle = [System.Windows.Forms.ToolStripGripStyle]::Hidden
    $strip.Dock = [System.Windows.Forms.DockStyle]::None
    $strip.Padding = New-Object System.Windows.Forms.Padding(12, 0, 8, 0)
    $strip.Size = New-Object System.Drawing.Size($width, 40)
    $title = New-Object System.Windows.Forms.ToolStripLabel
    $title.Text = 'Elevation and sections ' + [char]0x00B7 + ' ' + $mark
    $title.Font = New-Object System.Drawing.Font('Segoe UI', 9, [System.Drawing.FontStyle]::Bold)
    $menu = New-Object System.Windows.Forms.ToolStripButton
    $menu.DisplayStyle = [System.Windows.Forms.ToolStripItemDisplayStyle]::Image
    $menu.AutoSize = $false
    $menu.Size = New-Object System.Drawing.Size(32, 32)
    [void]$strip.Items.Add($title)
    [void]$strip.Items.Add($menu)
    $strip.PerformLayout()
    $results += [pscustomobject]@{ Strip = $width; Mark = $mark; TitleWidth = $title.Width; Placement = $title.Placement; Bounds = $title.Bounds.ToString(); MenuPlacement = $menu.Placement }
    $strip.Dispose()
  }
}
$results | Format-Table -AutoSize | Out-String -Width 200
