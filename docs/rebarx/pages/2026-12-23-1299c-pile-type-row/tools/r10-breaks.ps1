param([string]$Root, [string]$Out)
# Round 7's stage 4: the row's marks, as the merge of main 4f2c125b (#1654) left them, broken three ways (r10_break.py),
# each in RebarXContent.cs and run against Cage's row and line tests (the row-mark test 36399af4 among them), each on a
# hidden desktop, then the file checked out again. Each break's diff is shown first, so a red is trusted only where the
# break landed.
Set-Location $Root
$S = '<scratchpad>/1299c'
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$content = 'modules/rebarx/mbi.rebarx.ui/RebarXContent.cs'
$sha = (git rev-parse --short=8 HEAD).Trim()
if ((git status --short -- $content)) { throw 'RebarXContent.cs has changes: commit first' }
$cage = 'tests/RebarX.UI.Tests::FullyQualifiedName~RebarXEditingTests.Cage_'
$plan = @(@('R1', $content, $cage), @('R2', $content, $cage), @('R3', $content, $cage))
$lines = @("# the row's marks broken three ways at $sha, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
foreach ($p in $plan) {
    $made = python -I "$S/r10_break.py" $p[1] $p[0] 2>&1 | Out-String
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
