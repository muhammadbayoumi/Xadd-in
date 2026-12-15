# SP-S window spike driver (#303 -7751214607, #131). Never merges.
# Registers SpSWindowSpike.Connect under HKCU with LoadBehavior 0 (the owner's Excel never loads it), starts a
# SEPARATE Excel through COM, connects the add-in, runs the scenarios inside Excel's process, quits that Excel only,
# and removes the registration. Windows PowerShell 5.1: powershell -NoProfile -File run-spike.ps1
param([string[]]$Scenarios = @('env','q1-active','q1-apphwnd','q1-newwindow','s3-userclose','s3-cancel','s3-focus','s2-pmv2','quit','quit-wmclose'))
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$dll = Join-Path $here 'bin\SpSWindowSpike.dll'
$out = Join-Path $here 'out'
New-Item -ItemType Directory -Force $out | Out-Null
$log = Join-Path $out 'spike.log'
$drv = Join-Path $out 'driver.log'
Remove-Item $log, $drv -ErrorAction SilentlyContinue
function D($m) { $l = "{0:HH:mm:ss.fff} {1}" -f (Get-Date), $m; Add-Content $drv $l; Write-Host $l }

Add-Type @'
using System; using System.Runtime.InteropServices;
public static class U {
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(uint pid);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
}
'@

$regLog = Join-Path $out 'reg.log'
Remove-Item $regLog -ErrorAction SilentlyContinue
# The Claude app's shells see a virtualised HKCU; a process created through WMI writes the real one.
function Outside([string]$mode) {
  $cmd = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $here 'reg-spike.ps1')`" -Mode $mode -Dll `"$dll`" -Log `"$regLog`""
  $r = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = $cmd }
  if ($r.ReturnValue -ne 0) { throw "WMI create failed $($r.ReturnValue)" }
  for ($i = 0; $i -lt 60 -and (Get-Process -Id $r.ProcessId -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 500 }
  D "outside $mode done"
}
function OutsideTraces() {
  $cmd = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $here 'traces.ps1')`" -Remove -Log `"$regLog`""
  $r = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = $cmd }
  for ($i = 0; $i -lt 120 -and (Get-Process -Id $r.ProcessId -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 500 }
  D "outside traces scan+remove done"
}
$progId = 'SpSWindowSpike.Connect'
$clsid = '{6B1C2D33-7A51-4C7E-9E0B-5F1A2B3C4D51}'
$preexisting = @(Get-Process EXCEL -ErrorAction SilentlyContinue | ForEach-Object Id)
D "pre-existing EXCEL pids: $($preexisting -join ',') (never touched)"

# One fresh Excel per scenario, so a scenario that ends Excel (or leaves it odd) cannot spoil the next one.
function Run-One([string]$s) {
  $app = $null; $ca = $null; $obj = $null; $mine = 0
  try {
    $app = New-Object -ComObject Excel.Application
    $app.Visible = $true
    [uint32]$p = 0; [void][U]::GetWindowThreadProcessId([IntPtr]$app.Hwnd, [ref]$p); $mine = [int]$p
    D "[$s] started my Excel pid=$mine"
    if ($preexisting -contains $mine) { $mine = 0; throw "COM attached to a pre-existing Excel; stopping without touching it" }
    $ca = $app.COMAddIns.Item($progId)
    $ca.Connect = $true
    $obj = $ca.Object
    [void][U]::AllowSetForegroundWindow([uint32]$mine)
    $fgOk = [U]::SetForegroundWindow([IntPtr]$app.Hwnd)
    D "[$s] connected; driver SetForegroundWindow(excel)=$fgOk; foreground pid now: $(([uint32]$q=0); [void][U]::GetWindowThreadProcessId([U]::GetForegroundWindow(), [ref]$q); $q)"
    $r = $obj.Run($s, $log); D "[$s] -> $r"
    $deadline = (Get-Date).AddSeconds(90)
    while ((Get-Date) -lt $deadline) {
      Start-Sleep -Milliseconds 300
      if ((Test-Path $log) -and (Select-String -Path $log -SimpleMatch "[$s] scenario-done" -Quiet)) { break }
      if ($s -like 'quit*' -and -not (Get-Process -Id $mine -ErrorAction SilentlyContinue)) { break }
    }
    if ((Get-Date) -ge $deadline) { D "[$s] TIMEOUT" }
  }
  catch { D "[$s] ERROR: $_" }
  finally {
    if ($s -like 'quit*') { Start-Sleep -Seconds 2 }  # let Quit run before the references go
    foreach ($o in @($obj, $ca)) { if ($o -ne $null) { try { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($o) } catch {} } }
    if ($app -ne $null) {
      if ($s -notlike 'quit*') { try { $app.DisplayAlerts = $false; $app.Quit() } catch {} }
      try { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($app) } catch {}
    }
    $app = $null; $obj = $null; $ca = $null; [GC]::Collect(); [GC]::WaitForPendingFinalizers(); [GC]::Collect()
    if ($mine -and $preexisting -notcontains $mine) {
      $gone = $false
      for ($i = 0; $i -lt 60; $i++) { if (-not (Get-Process -Id $mine -ErrorAction SilentlyContinue)) { $gone = $true; break }; Start-Sleep -Milliseconds 500 }
      if ($gone) { D "[$s] my Excel $mine exited by itself" } else { D "[$s] my Excel $mine lingered 30 s; killing pid $mine only"; Stop-Process -Id $mine -Force }
    }
  }
}

try {
  Outside 'register'
  foreach ($s in $Scenarios) { Run-One $s; Outside 'query' }
}
finally {
  Outside 'unregister'
  OutsideTraces
  D "EXCEL pids now: $(@(Get-Process EXCEL -ErrorAction SilentlyContinue | ForEach-Object Id) -join ',')"
}
