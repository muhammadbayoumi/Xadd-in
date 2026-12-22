# Does a WinForms AutoScroll panel raise Resize when its vertical scroll bar appears?
# A form is created with a handle but never shown (no window opens on screen).
Add-Type -AssemblyName System.Windows.Forms
$form = New-Object System.Windows.Forms.Form
$form.ClientSize = New-Object System.Drawing.Size(500, 400)
$panel = New-Object System.Windows.Forms.Panel
$panel.AutoScroll = $true
$panel.Bounds = New-Object System.Drawing.Rectangle(0, 0, 418, 300)
$form.Controls.Add($panel)
$null = $form.Handle
$null = $panel.Handle
$log = New-Object System.Collections.Generic.List[string]
$script:laying = $false
$panel.add_Resize({ $log.Add("Resize: client " + $panel.ClientSize.Width + " laying=" + $script:laying) })
$child = New-Object System.Windows.Forms.Panel
$child.Dock = [System.Windows.Forms.DockStyle]::Top
$child.Height = 100
$panel.Controls.Add($child)
$log.Add("before: client " + $panel.ClientSize.Width + " vscroll=" + $panel.VerticalScroll.Visible)
$script:laying = $true
$child.Height = 1000
$script:laying = $false
$log.Add("after: client " + $panel.ClientSize.Width + " vscroll=" + $panel.VerticalScroll.Visible + " visibleForm=" + $form.Visible)
$log | ForEach-Object { $_ }
$form.Dispose()
