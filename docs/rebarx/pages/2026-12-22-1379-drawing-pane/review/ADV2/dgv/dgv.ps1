# Windowless: does DataGridView raise CurrentCellChanged on Rows.Clear() and on re-adding rows? No Show(), no handle.
Add-Type -AssemblyName System.Windows.Forms
$g = New-Object System.Windows.Forms.DataGridView
$g.AllowUserToAddRows = $false
[void]$g.Columns.Add("Type", "Type")
foreach ($m in "P1","P2","P3") { [void]$g.Rows.Add($m) }
$log = New-Object System.Collections.Generic.List[string]
$g.add_CurrentCellChanged({ $c = $g.CurrentCell; if ($c -eq $null) { $log.Add("null") } else { $log.Add("row " + $c.RowIndex) } })
$log.Add("-- set current to row 1")
$g.CurrentCell = $g.Rows[1].Cells[0]
$log.Add("-- Rows.Clear()")
$g.Rows.Clear()
$log.Add("-- add three rows again")
foreach ($m in "P1","P4","P3") { [void]$g.Rows.Add($m) }
$log.Add("-- restore row 1")
$g.CurrentCell = $g.Rows[1].Cells[0]
$log.Add("handle created: " + $g.IsHandleCreated)
$log -join "`n"
$g.Dispose()
