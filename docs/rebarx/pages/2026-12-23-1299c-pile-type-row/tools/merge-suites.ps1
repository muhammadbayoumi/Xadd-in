param([string]$Root, [string]$Out)
# The merge of main 4f2c125b (#1654) into the 1299c mock: every test of the three projects main or this branch touched,
# each run whole on a hidden desktop by hidden-test.ps1, one after another. The whole output is kept beside the summary.
Set-Location $Root
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$specs = @('tests/RebarX.UI.Tests', 'tests/Platform.Tests', 'tests/Gallery.Tests')
$lines = @("# the merge's suites, in the working tree on " + (git rev-parse --short=8 HEAD).Trim() + " (merging 4f2c125b), " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
$all = @()
foreach ($s in $specs) {
    $lines += "=== $s " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
    $text = & $runner -Spec $s -TimeoutSec 1800 *>&1 | Out-String
    $all += "=== $s"; $all += $text
    foreach ($l in ($text -split "`r?`n")) { if ($l -match '^(Passed!|Failed!)|^exit=|^\s+Failed |error CS') { $lines += $l } }
    [System.IO.File]::WriteAllLines($Out, [string[]]$lines, (New-Object System.Text.UTF8Encoding $false))
    [System.IO.File]::WriteAllLines($Out + '.full.txt', [string[]]$all, (New-Object System.Text.UTF8Encoding $false))
}
$lines += "== done " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
[System.IO.File]::WriteAllLines($Out, [string[]]$lines, (New-Object System.Text.UTF8Encoding $false))
$lines
