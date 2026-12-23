param([string]$Root, [string]$Out)
# Round 7: the row's part in the page's legend line (#1630's contract, #1596) broken four ways (r7_break.py), three in the
# row (ChoiceRow.cs) and one in Cage's body (RebarXContent.cs), each run on a hidden desktop against the tests that should
# catch it, then the file checked out again. Each break's diff is shown first, so a red is trusted only where the break
# landed.
Set-Location $Root
$S = '<scratchpad>/1299c'
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$row = 'platform/mbi.platform/Window/ChoiceRow.cs'
$content = 'modules/rebarx/mbi.rebarx.ui/RebarXContent.cs'
$sha = (git rev-parse --short=8 HEAD).Trim()
if ((git status --short -- $row $content)) { throw 'ChoiceRow.cs or RebarXContent.cs has changes: commit first' }
$looks = 'tests/Platform.Tests::FullyQualifiedName~ChoiceRowLook'
$cage = 'tests/RebarX.UI.Tests::FullyQualifiedName~Cage_legend|FullyQualifiedName~PageBodyTests.A_pages_legend'
$plan = @(
    @('M1', $row, $looks), @('M1', $row, $cage), @('M2', $row, $looks), @('M3', $row, $looks), @('M4', $content, $cage)
)
$lines = @("# the row's part in the page's legend line broken four ways at $sha, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
foreach ($p in $plan) {
    $made = python -I "$S/r7_break.py" $p[1] $p[0] 2>&1 | Out-String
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
