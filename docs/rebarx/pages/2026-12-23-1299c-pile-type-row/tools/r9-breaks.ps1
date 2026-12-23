param([string]$Root, [string]$Out)
# Round 6's stage 4: its fix broken ten ways (r9_break.py), five in the row (ChoiceRow.cs, run against ChoiceRowLookTests,
# the description's break against the Cage_line tests too) and five in Cage's line (RebarXContent.cs, run against the
# Cage_line tests), each on a hidden desktop, then the file checked out again. Each break's diff is shown first, so a red is
# trusted only where the break landed.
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
    @('T1', $row, $looks), @('T2', $row, $looks), @('T3', $row, $looks), @('T4', $row, $looks), @('T4', $row, $line), @('T5', $row, $looks),
    @('T6', $content, $line), @('T7', $content, $line), @('T8', $content, $line), @('T9', $content, $line), @('T10', $content, $line)
)
$lines = @("# round 6's fix broken ten ways at $sha, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
foreach ($p in $plan) {
    $made = python -I "$S/r9_break.py" $p[1] $p[0] 2>&1 | Out-String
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
