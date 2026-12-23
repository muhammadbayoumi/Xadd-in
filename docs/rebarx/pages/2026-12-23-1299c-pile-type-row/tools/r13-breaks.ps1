param([string]$Root, [string]$Out)
# Round 9's change broken ten ways (r13_break.py), all in RebarXContent.cs, each run against every Cage test on a hidden
# desktop, so the run says which tests catch it, then the file checked out again. Each break's diff is shown first, so a
# red is trusted only where the break landed.
Set-Location $Root
$S = '<scratchpad>/1299c'
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$content = 'modules/rebarx/mbi.rebarx.ui/RebarXContent.cs'
$sha = (git rev-parse --short=8 HEAD).Trim()
if ((git status --short -- $content)) { throw 'RebarXContent.cs has changes: commit first' }
$cage = 'tests/RebarX.UI.Tests::FullyQualifiedName~RebarXEditingTests.Cage'
$plan = @(
    @('W1', $content, $cage), @('W2', $content, $cage), @('W3', $content, $cage), @('W4', $content, $cage),
    @('W5', $content, $cage), @('W6', $content, $cage), @('W7', $content, $cage), @('W8', $content, $cage),
    @('W9', $content, $cage), @('W10', $content, $cage)
)
$lines = @("# round 9's change broken ten ways at $sha, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
foreach ($p in $plan) {
    $made = python -I "$S/r13_break.py" $p[1] $p[0] 2>&1 | Out-String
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
