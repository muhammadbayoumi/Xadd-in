# The remaining checks in one go, then the removal of the test add-in. ASCII only.
# Every step is listed here: nothing is read from anywhere else. Touches only Excels that the driver starts.
param([string[]]$Checks = @('open','typing','clicks','flow1','flow2','two','paste','paste-formatted','others','close','crash-page','crash-browser','quit','quit-control','args','timing'), [switch]$Build)
$here = $PSScriptRoot; $out = Join-Path $here 'out'; $driver = Join-Path $here 'driver\bin\Debug\net48\Driver.exe'
$own = 'args','timing','quit','quit-5','quit-control'      # these start and end their own Excel
$running = $false
function Test-Mine { $l = Get-Content (Join-Path $out 'started.txt') | Select-Object -Last 1; $p = Get-Process -Id ([int]($l -split "`t")[0]) -ErrorAction SilentlyContinue; return $p -and $p.ProcessName -eq 'EXCEL' }
if ($Build) { if (Test-Mine) { & $driver end }; & (Join-Path $here 'build.ps1') | Out-Null }
foreach ($check in $Checks) {
    for ($try = 1; $try -le 2; $try++) {
        if ($own -contains $check) { if (Test-Mine) { & $driver end } } elseif (-not (Test-Mine)) { & $driver start }
        & $driver $check
        $result = Join-Path $out "result-$check.json"
        $text = Get-Content $result -Raw -Encoding utf8
        if ($text -notmatch '"name":"stopped"') { break }
        # Stopped half way: begin again from a fresh Excel. Tried twice only when another program was in the way.
        Copy-Item $result (Join-Path $out "stopped-$check-$try.json")
        if (Test-Mine) { & $driver end }
        if ($text -notmatch 'another program') { break }
    }
}
if (Test-Mine) { & $driver end }
& (Join-Path $here 'unregister.ps1')
'finished' | Set-Content (Join-Path $out 'rest-done.txt')
