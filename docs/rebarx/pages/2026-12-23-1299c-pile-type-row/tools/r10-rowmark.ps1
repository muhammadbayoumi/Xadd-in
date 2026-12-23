param([string]$Root, [string]$Out)
# Round 7's stage 4, the merge of main 4f2c125b (#1654, #1378 part 2): Cage's row and line tests, the row-mark test among
# them, on the merge in the working tree, on a hidden desktop. The whole output is kept beside the summary, so each red's message can be read.
Set-Location $Root
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$specs = @('tests/RebarX.UI.Tests::FullyQualifiedName~RebarXEditingTests.Cage_')
$lines = @("# Cage's row and line tests on the merge, at " + (git rev-parse --short=8 HEAD).Trim() + " with the test in the working tree, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
$all = @()
foreach ($s in $specs) {
    $lines += "=== $s"
    $text = & $runner -Spec $s *>&1 | Out-String
    $all += "=== $s"; $all += $text
    foreach ($l in ($text -split "`r?`n")) { if ($l -match '^(Passed!|Failed!)|^exit=|^\s+Failed |error CS') { $lines += $l } }
}
[System.IO.File]::WriteAllLines($Out, [string[]]$lines, (New-Object System.Text.UTF8Encoding $false))
[System.IO.File]::WriteAllLines($Out + '.full.txt', [string[]]$all, (New-Object System.Text.UTF8Encoding $false))
$lines
