# inspect-machine.ps1 -- read-only: what Excel is installed, what is running, what add-ins are registered.
# SP-E1 (#128). Changes nothing. Run in the real shell (the sandboxed tools see a virtualized registry).
param([string]$Out = (Join-Path $PSScriptRoot 'out\inspect-machine.txt'))

$ErrorActionPreference = 'Continue'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Out) | Out-Null
$lines = New-Object System.Collections.Generic.List[string]
function Add-Line([string]$s) { $lines.Add($s) }

Add-Line ('Inspected: ' + (Get-Date).ToString('o'))
Add-Line ''
Add-Line '== Office install configuration'
$c2r = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Office\ClickToRun\Configuration' -ErrorAction SilentlyContinue
if ($c2r) {
    foreach ($n in 'Platform', 'VersionToReport', 'ProductReleaseIds', 'CDNBaseUrl', 'UpdateChannel', 'AudienceId') {
        Add-Line ('  {0} = {1}' -f $n, $c2r.$n)
    }
}
Add-Line ''
Add-Line '== EXCEL.EXE files'
foreach ($p in 'C:\Program Files\Microsoft Office\root\Office16\EXCEL.EXE', 'C:\Program Files (x86)\Microsoft Office\root\Office16\EXCEL.EXE',
               'C:\Program Files\Microsoft Office\Office16\EXCEL.EXE', 'C:\Program Files (x86)\Microsoft Office\Office16\EXCEL.EXE') {
    if (Test-Path $p) { Add-Line ('  {0}  file {1}' -f $p, (Get-Item $p).VersionInfo.FileVersion) } else { Add-Line ('  {0}  (absent)' -f $p) }
}
Add-Line ''
Add-Line '== Running EXCEL processes'
$procs = Get-CimInstance Win32_Process -Filter "Name = 'EXCEL.EXE'" -ErrorAction SilentlyContinue
if (-not $procs) { Add-Line '  none' }
foreach ($p in $procs) { Add-Line ('  pid {0} started {1} cmd {2}' -f $p.ProcessId, $p.CreationDate, $p.CommandLine) }
Add-Line ''
Add-Line '== Excel COM add-in registrations (HKCU, HKLM, HKLM WOW6432Node)'
foreach ($root in 'HKCU:\Software\Microsoft\Office\Excel\Addins', 'HKLM:\SOFTWARE\Microsoft\Office\Excel\Addins', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Office\Excel\Addins') {
    Add-Line ('  ' + $root)
    if (-not (Test-Path $root)) { Add-Line '    (absent)'; continue }
    foreach ($k in Get-ChildItem $root) {
        $v = Get-ItemProperty $k.PSPath
        Add-Line ('    {0}  LoadBehavior={1}  Manifest={2}' -f $k.PSChildName, $v.LoadBehavior, $v.Manifest)
    }
}
Add-Line ''
Add-Line '== Office Resiliency (disabled items), names only'
foreach ($root in 'HKCU:\Software\Microsoft\Office\16.0\Excel\Resiliency\DisabledItems', 'HKCU:\Software\Microsoft\Office\16.0\Excel\Resiliency\DoNotDisableAddinList') {
    if (Test-Path $root) {
        $props = (Get-Item $root).Property
        Add-Line ('  {0}: {1} value(s): {2}' -f $root, @($props).Count, (@($props) -join ', '))
    } else { Add-Line ('  {0}: (absent)' -f $root) }
}
Add-Line ''
Add-Line '== Excel undo limit override (UndoHistory), if any'
$opt = Get-ItemProperty 'HKCU:\Software\Microsoft\Office\16.0\Excel\Options' -ErrorAction SilentlyContinue
Add-Line ('  UndoHistory = {0}' -f $opt.UndoHistory)
Add-Line ''
Add-Line '== Regional format'
$c = Get-Culture
Add-Line ('  culture {0}, decimal "{1}", list "{2}"' -f $c.Name, $c.NumberFormat.NumberDecimalSeparator, $c.TextInfo.ListSeparator)

$lines | Set-Content -Path $Out -Encoding UTF8
Write-Host ('Wrote ' + $Out)
