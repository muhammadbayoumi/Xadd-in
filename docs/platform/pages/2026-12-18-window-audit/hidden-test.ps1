param([string]$Spec, [int]$TimeoutSec = 900)
# Runs `dotnet test` for "<project>::<filter>" (or "<project>" alone) on a desktop of its own, through hidden-run.ps1, so no
# window a test shows reaches the user's screen, and prints dotnet's output, then hidden-run's exit line. It is a window
# test's runner, and mutants.py's --cmd (each mutant's "test" is "<project>::<filter>"):
#   python -I <mbi-review>/mutants.py <mutants.json> --cmd "powershell -NoProfile -ExecutionPolicy Bypass -File
#     docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1 -Spec {test}" --root .
# dotnet builds first, so a mutant is compiled in. hidden-run.ps1 is called in this process: a second powershell.exe loses
# the inner quotes, and cmd's /s keeps them.
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..\..")).Path
$parts = $Spec -split "::", 2
$project = $parts[0]
$filter = if ($parts.Count -gt 1) { $parts[1] } else { "" }
$log = Join-Path $env:TEMP ("hidden-test-" + [Guid]::NewGuid().ToString("N").Substring(0, 8) + ".log")
$dotnet = (Get-Command dotnet).Source
$inner = '"' + $dotnet + '" test "' + $project + '" -c Debug -nologo'
if ($filter) { $inner += ' --filter "' + $filter + '"' }
$inner += ' > "' + $log + '" 2>&1'
$run = & "$PSScriptRoot\hidden-run.ps1" -Exe "$env:SystemRoot\System32\cmd.exe" -Arguments ('/s /c "' + $inner + '"') -TimeoutSec $TimeoutSec -WorkingDirectory $root
$code = $LASTEXITCODE
if (Test-Path $log) { Get-Content $log; Remove-Item $log } else { "no log written" }
$run
exit $code
