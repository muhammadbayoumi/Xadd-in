param([string]$Root, [string]$Out)
# Round 5's eleven breaks of the line's value looks, with their texts as they stand after round 6's stage 4 (r8_break.py):
# six in the row (ChoiceRow.cs, run against ChoiceRowLookTests) and five in Cage's line (RebarXContent.cs, run against the
# Cage_line tests), each on a hidden desktop, then the file checked out again. Each break's diff is shown first, so a red
# is trusted only where the break landed.
Set-Location $Root
$S = '<scratchpad>/1299c'
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$row = 'platform/mbi.platform/Window/ChoiceRow.cs'
$content = 'modules/rebarx/mbi.rebarx.ui/RebarXContent.cs'
$sha = (git rev-parse --short=8 HEAD).Trim()
if ((git status --short -- $row $content)) { throw 'ChoiceRow.cs or RebarXContent.cs has changes: commit first' }
$looks = 'tests/Platform.Tests::FullyQualifiedName~ChoiceRowLook'
$line = 'tests/RebarX.UI.Tests::FullyQualifiedName~Cage_line'
$plan = @(
    @('K1', $row, $looks), @('K2', $row, $looks), @('K3', $row, $looks), @('K4', $row, $looks), @('K5', $row, $looks), @('K6', $row, $looks),
    @('L1', $content, $line), @('L2', $content, $line), @('L3', $content, $line), @('L4', $content, $line), @('L5', $content, $line)
)
$lines = @("# the line's value looks broken eleven ways at $sha, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
foreach ($p in $plan) {
    $made = python -I "$S/r8_break.py" $p[1] $p[0] 2>&1 | Out-String
    $lines += "=== " + $made.Trim() + "  [" + $p[2] + "]"
    $lines += "diff: " + ((git diff --numstat -- $p[1]) -join ' ')
    $text = & $runner -Spec $p[2] *>&1 | Out-String
    foreach ($l in ($text -split "`r?`n")) {
        if ($l -match '^(Passed!|Failed!)|^exit=|^\s+Failed |error CS') { $lines += $l }
    }
    git checkout -- $p[1]
}
$lines += "status after: " + ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' }) -join ' | ')
[System.IO.File]::WriteAllLines($Out, [string[]]$lines, (New-Object System.Text.UTF8Encoding $false))
$lines
