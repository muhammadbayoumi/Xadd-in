# explore-undo.ps1 -- SP-E1 (#128) feasibility probe, NOT a measurement.
# Can a hidden Excel instance get undo entries without a keyboard, and can we see and use the undo list?
# Starts its own hidden Excel (automation instance), touches only the workbook it creates, quits it.
param([string]$Out = (Join-Path $PSScriptRoot 'out\explore-undo.txt'))

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Out) | Out-Null
$log = New-Object System.Collections.Generic.List[string]
function L([string]$s) { $log.Add(('{0:HH:mm:ss.fff} {1}' -f (Get-Date), $s)); Write-Host $s }

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class W32 {
    [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
}
'@

function Undo-State($xl) {
    $s = 'enabledMso=' + $xl.CommandBars.GetEnabledMso('Undo')
    try {
        $c = $xl.CommandBars.FindControl(1, 128)
        if ($c) { $s += (' ctl128 type={0} enabled={1} listCount={2}' -f $c.Type, $c.Enabled, $c.ListCount)
            if ($c.ListCount -gt 0) { $s += ' first="' + $c.List(1) + '"' } } else { $s += ' ctl128=null' }
    } catch { $s += ' ctl128 error: ' + $_.Exception.Message }
    return $s
}

$xl = $null; $wb = $null; $ws = $null; $pid0 = 0
try {
    $xl = New-Object -ComObject Excel.Application
    [uint32]$p = 0; [void][W32]::GetWindowThreadProcessId([IntPtr]$xl.Hwnd, [ref]$p); $pid0 = $p
    L ('Excel pid {0} version {1} build {2} visible {3} os "{4}"' -f $pid0, $xl.Version, $xl.Build, $xl.Visible, $xl.OperatingSystem)
    Start-Sleep -Seconds 12   # let the add-ins that load at startup finish booting
    $names = @(); foreach ($a in $xl.COMAddIns) { if ($a.Connect) { $names += $a.ProgId } }
    L ('connected COM add-ins: ' + ($names -join ', '))
    $wb = $xl.Workbooks.Add()
    $ws = $wb.Worksheets.Item(1)
    $ws.Range('B2').Select()
    L ('start: ' + (Undo-State $xl))

    L '--- ExecuteMso Bold as an edit'
    try { $xl.CommandBars.ExecuteMso('Bold'); Start-Sleep -Milliseconds 300; L ('after Bold: ' + (Undo-State $xl)) } catch { L ('Bold failed: ' + $_.Exception.Message) }
    try { $xl.CommandBars.ExecuteMso('Undo'); Start-Sleep -Milliseconds 300; L ('after Undo: bold=' + $ws.Range('B2').Font.Bold + ' ' + (Undo-State $xl)) } catch { L ('Undo failed: ' + $_.Exception.Message) }

    L '--- Posted keystrokes to the grid window'
    $desk = [W32]::FindWindowEx([IntPtr]$xl.Hwnd, [IntPtr]::Zero, 'XLDESK', $null)
    $grid = [W32]::FindWindowEx($desk, [IntPtr]::Zero, 'EXCEL7', $null)
    L ('XLDESK {0} EXCEL7 {1}' -f $desk, $grid)
    if ($grid -ne [IntPtr]::Zero) {
        $ws.Range('B4').Select()
        foreach ($ch in 'q', '7') { [void][W32]::PostMessage($grid, 0x0102, [IntPtr][int][char]$ch, [IntPtr]1) }
        [void][W32]::PostMessage($grid, 0x0100, [IntPtr]0x0D, [IntPtr]0x001C0001)
        [void][W32]::PostMessage($grid, 0x0101, [IntPtr]0x0D, [IntPtr]0xC01C0001)
        Start-Sleep -Milliseconds 800
        L ('after posted q7+Enter: ' + (Undo-State $xl))
        L ('B4="' + $ws.Range('B4').Value2 + '" active=' + $xl.ActiveCell.Address(0, 0))
        try { $xl.CommandBars.ExecuteMso('Undo'); Start-Sleep -Milliseconds 300; L ('after Undo: B4="' + $ws.Range('B4').Value2 + '" ' + (Undo-State $xl)) } catch { L ('Undo failed: ' + $_.Exception.Message) }
    }
}
catch { L ('ERROR ' + $_.Exception.Message) }
finally {
    if ($wb) { try { $wb.Saved = $true; $wb.Close($false) } catch { L ('close: ' + $_.Exception.Message) } }
    if ($xl) {
        $foreign = 0; try { $foreign = $xl.Workbooks.Count } catch { }
        if ($foreign -eq 0) { try { $xl.Quit() } catch { L ('quit: ' + $_.Exception.Message) } }
        else { L ('NOT quitting: {0} workbook(s) in this instance are not mine' -f $foreign); $xl.Visible = $true }
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($xl)
    }
    $ws = $null; $wb = $null; $xl = $null
    [GC]::Collect(); [GC]::WaitForPendingFinalizers()
    if ($pid0) {
        $proc = Get-Process -Id $pid0 -ErrorAction SilentlyContinue
        if ($proc) { if (-not $proc.WaitForExit(15000)) { L ('Excel {0} still running after 15 s' -f $pid0) } else { L 'Excel exited' } } else { L 'Excel exited' }
    }
    $log | Set-Content -Path $Out -Encoding UTF8
}
