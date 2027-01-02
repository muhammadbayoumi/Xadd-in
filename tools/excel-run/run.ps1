# Runs one step of the list, or all, on a desktop that nobody sees, and shows the result: see README.md.
#   run.ps1 -Step all -Copies <the folder that prepare gave> -Build <the folder of mbiXaddin.dll>
#   run.ps1 -Step check ...   tries all that needs no Excel
#   -ClearTraces    takes the lines of its own copies, and no other, from Excel's files to recover (README.md, "What it leaves")
# It ends only what it started itself. The exit code: 0 as expected, 1 something is not, 2 a wrong command, 3 stopped, 99 out of time.
param([Parameter(Mandatory)][string]$Step, [Parameter(Mandatory)][string]$Copies, [Parameter(Mandatory)][string]$Build, [int]$TimeoutSec = 4500, [switch]$ClearTraces)
$exe = Join-Path $PSScriptRoot 'bin\Release\net48\excel-run.exe'
if (-not (Test-Path $exe)) { Write-Error "Build it first: dotnet build tools/excel-run -c Release"; exit 2 }
$hidden = Join-Path $PSScriptRoot '..\..\docs\platform\pages\2026-12-18-window-audit\hidden-run.ps1'
$Copies = (Resolve-Path $Copies).Path.TrimEnd('\'); $Build = (Resolve-Path $Build).Path.TrimEnd('\')
$words = if ($Step -eq 'check') { "check `"$Copies`" `"$Build`"" } else { "run $Step `"$Copies`" `"$Build`"" + $(if ($ClearTraces) { " --clear-traces" }) }
$from = Get-Date
& $hidden -Exe $exe -Arguments $words -TimeoutSec $TimeoutSec -WorkingDirectory $Copies
$code = $LASTEXITCODE
Get-ChildItem $Copies -File | Where-Object { $_.Name -match '^(result|check)-' -and $_.LastWriteTime -ge $from } | ForEach-Object { $_.FullName }
if ($code -eq 3) { "STOPPED: the reason is near the end of the file above." }
exit $code
