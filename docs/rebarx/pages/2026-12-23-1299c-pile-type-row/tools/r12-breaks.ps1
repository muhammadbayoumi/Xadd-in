param([string]$Root, [string]$Out)
# Round 8's fix broken nine ways (r12_break.py): seven in the row (ChoiceRow.cs, each run against every test of the row, so
# the run says which tests catch it), two in Cage's line (RebarXContent.cs, run against Cage's tests), each on a hidden
# desktop, then the file checked out again. Each break's diff is shown first, so a red is trusted only where the break
# landed.
Set-Location $Root
$S = '<scratchpad>/1299c'
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$row = 'platform/mbi.platform/Window/ChoiceRow.cs'
$content = 'modules/rebarx/mbi.rebarx.ui/RebarXContent.cs'
$sha = (git rev-parse --short=8 HEAD).Trim()
if ((git status --short -- $row $content)) { throw 'ChoiceRow.cs or RebarXContent.cs has changes: commit first' }
$rowTests = 'tests/Platform.Tests::FullyQualifiedName~ChoiceRow'
$cage = 'tests/RebarX.UI.Tests::FullyQualifiedName~RebarXEditingTests.Cage_'
$plan = @(
    @('V1', $row, $rowTests), @('V2', $row, $rowTests), @('V3', $row, $rowTests), @('V4', $row, $rowTests),
    @('V5', $row, $rowTests), @('V6', $row, $rowTests), @('V7', $row, $rowTests),
    @('V8', $content, $cage), @('V9', $content, $cage)
)
$lines = @("# round 8's fix broken nine ways at $sha, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
foreach ($p in $plan) {
    $made = python -I "$S/r12_break.py" $p[1] $p[0] 2>&1 | Out-String
    $lines += "=== " + $made.Trim() + "  [" + $p[2] + "]"
    $lines += "diff: " + ((git diff --numstat -- $p[1]) -join ' ')
    try {
        $text = & $runner -Spec $p[2] *>&1 | Out-String
    } finally {
        git checkout -- $p[1]
    }
    foreach ($l in ($text -split "`r?`n")) {
        if ($l -match '^(Passed!|Failed!)|^exit=|^\s+Failed |error CS') { $lines += $l }
    }
}
$lines += "status after: " + ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' }) -join ' | ')
[System.IO.File]::WriteAllLines($Out, [string[]]$lines, (New-Object System.Text.UTF8Encoding $false))
$lines
