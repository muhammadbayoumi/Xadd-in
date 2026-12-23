param([string]$Root, [string]$Out)
# Round 9's tests after its change (#1299 stage 4 round 9): Cage's tests at the head, the Warning's among them, and the legend
# test that Cage draws no row where Pile types was not read, on a hidden desktop. The whole output is kept beside the summary.
Set-Location $Root
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$specs = @('tests/RebarX.UI.Tests::FullyQualifiedName~RebarXEditingTests.Cage',
           'tests/RebarX.UI.Tests::FullyQualifiedName~PageBodyTests.A_pages_legend_counts_every_table_on_the_page_not_only_the_first')
$lines = @("# round 9's tests after its change, at " + (git rev-parse --short=8 HEAD).Trim() + ", " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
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
