# Test helper for the #30 first-run runs. Test tooling only.
#   excel_ui.ps1 -Shot <name>            screenshot of the Excel window -> shots\<name>.png
#   excel_ui.ps1 -Select <tab name>      selects a ribbon tab (UI Automation)
#   excel_ui.ps1 -Invoke <button name>   clicks a ribbon button (UI Automation)
#   excel_ui.ps1 -Dump                   lists ribbon element names under the RateX tab
param([string]$Shot, [string]$Select, [string]$Invoke, [switch]$Dump)

$ErrorActionPreference = 'Stop'
$scr = Split-Path -Parent $MyInvocation.MyCommand.Path
Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class W { [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c); }
"@

$xl = Get-Process EXCEL -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $xl) { throw "Excel has no main window yet." }
$h = $xl.MainWindowHandle
[W]::ShowWindow($h, 3) | Out-Null          # maximise, so every capture has the same geometry
[W]::SetForegroundWindow($h) | Out-Null
Start-Sleep -Milliseconds 400

$root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
function Find-ByName([string]$name) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

if ($Select) {
    $el = Find-ByName $Select
    if (-not $el) { throw "No element named '$Select'." }
    $sel = $el.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    $sel.Select()
    "selected $Select"
}

if ($Invoke) {
    $el = Find-ByName $Invoke
    if (-not $el) { throw "No element named '$Invoke'." }
    $inv = $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $inv.Invoke()
    "invoked $Invoke"
}

if ($Dump) {
    $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($e in $all) {
        $n = $e.Current.Name; $t = $e.Current.ControlType.ProgrammaticName
        if ($n -and ($t -match 'Button|TabItem|Group|Text|ToolBar')) { "$t | $n | enabled=$($e.Current.IsEnabled)" }
    }
}

if ($Shot) {
    $r = New-Object W+R
    [W]::GetWindowRect($h, [ref]$r) | Out-Null
    $w = $r.Rt - $r.L; $ht = $r.B - $r.T
    $bmp = New-Object System.Drawing.Bitmap $w, $ht
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
    New-Item -ItemType Directory -Force -Path "$scr\shots" | Out-Null
    $bmp.Save("$scr\shots\$Shot.png", [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    "shot $scr\shots\$Shot.png ($w x $ht)"
}
