param([string]$Root, [string]$Out)
# Round 6's stage 4: the new tests on the code before the change (the API added, nothing using it), each project on a hidden
# desktop. The whole output is kept beside the summary, so each red's message can be read.
Set-Location $Root
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$specs = @('tests/Platform.Tests::FullyQualifiedName~ChoiceRowLook',
           'tests/RebarX.UI.Tests::FullyQualifiedName~RebarXEditingTests.Cage_line')
$lines = @("# round 6's tests before the change, at " + (git rev-parse --short=8 HEAD).Trim() + " with the working tree's API, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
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
