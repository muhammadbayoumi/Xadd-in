# #1377 task 3's pictures (a copy of task 2's capture.ps1): one capture of the states in states.txt, on a desktop of its own (hidden-run.ps1), from the
# gallery built in the checkout. Run from the checkout's root, after capture_patch.py and the Release build.
param([Parameter(Mandatory = $true)][string]$Out)
$ErrorActionPreference = 'Stop'
$states = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'states.txt') -Encoding UTF8 | Where-Object { $_.Trim() -ne '' }
$env:MBI_GALLERY_ONLY = ($states -join '|')
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$exe = (Resolve-Path 'tools\gallery\bin\Release\net48\mbi.gallery.exe').Path
& 'docs\platform\pages\2026-12-18-window-audit\hidden-run.ps1' -Exe $exe -Arguments ('--capture "' + $Out + '"') -TimeoutSec 900
"hidden-run exit: $LASTEXITCODE"
$log = Join-Path $Out 'capture.json'
if (Test-Path -LiteralPath $log) { "capture.json: " + (Get-Content -LiteralPath $log -Raw | ConvertFrom-Json).scenarios.Count + " pictures" } else { "no capture.json" }
