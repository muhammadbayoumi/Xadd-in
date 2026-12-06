# SP-E1 (#128): removes everything register.ps1 wrote, then every value or key Excel left under the spike
# add-in's name (load times, the ribbon validation cache, the disabled list), and lists what is left.
# Run it in a real terminal: a sandboxed shell's registry writes do not reach Windows.
$ErrorActionPreference = 'Continue'
. (Join-Path $PSScriptRoot 'traces.ps1')

$progId = 'mbiSpikeE1.Connect'
$clsid = '{5E1C7A20-8B4D-4E3B-9C61-2D7F0A6B9E14}'

foreach ($k in @("HKCU:\Software\Classes\$progId", "HKCU:\Software\Classes\CLSID\$clsid", "HKCU:\Software\Microsoft\Office\Excel\Addins\$progId")) {
    if (Test-Path $k) { Remove-Item $k -Recurse -Force; "removed key $k" } else { "absent  $k" }
}

foreach ($t in @(Find-SpikeTraces -Objects)) {
    if ($t.Kind -eq 'key') { Remove-Item $t.Path -Recurse -Force; "removed key $($t.Path)" }
    else { Remove-ItemProperty -Path $t.Path -Name $t.Name -Force; "removed value $($t.Path) :: $($t.Name)" }
}

$after = @(Find-SpikeTraces)
"Traces of the spike after unregistering: $($after.Count)"
$after | ForEach-Object { "  $_" }

$xl = @(Get-Process EXCEL -ErrorAction SilentlyContinue)
"Excel processes running now: $($xl.Count)" + $(if ($xl.Count) { ' (pids ' + (($xl | ForEach-Object Id) -join ', ') + ')' } else { '' })
