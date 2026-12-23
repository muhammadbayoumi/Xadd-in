param([string]$Root, [string]$Out, [string]$Before = 'b37ac19e')
# Round 9's tests first (#1299 stage 4 round 9, ruling 6: no row with no type): Cage's tests as the head has them, the
# Warning's among them, and the legend test that Cage draws no row there, run on the code before round 9's change, ChoiceRow.cs, RebarXContent.cs and RebarXWords.cs checked
# out as $Before has them, on a hidden desktop; the files put back after. The whole output is kept beside the summary, so
# each red's message can be read.
Set-Location $Root
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$code = @('platform/mbi.platform/Window/ChoiceRow.cs', 'modules/rebarx/mbi.rebarx.ui/RebarXContent.cs', 'modules/rebarx/mbi.rebarx.ui/RebarXWords.cs')
if ((git status --short -- $code)) { throw 'ChoiceRow.cs, RebarXContent.cs or RebarXWords.cs has changes: commit first' }
$sha = (git rev-parse --short=8 HEAD).Trim()
$specs = @('tests/RebarX.UI.Tests::FullyQualifiedName~RebarXEditingTests.Cage',
           'tests/RebarX.UI.Tests::FullyQualifiedName~PageBodyTests.A_pages_legend_counts_every_table_on_the_page_not_only_the_first')
$lines = @("# round 9's tests before its change: the tests at $sha, ChoiceRow.cs, RebarXContent.cs and RebarXWords.cs as at $Before, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
$all = @()
git checkout $Before -- $code
try {
    $lines += "diff: " + ((git diff --numstat HEAD -- $code) -join ' | ')
    foreach ($s in $specs) {
        $lines += "=== $s"
        $text = & $runner -Spec $s *>&1 | Out-String
        $all += "=== $s"; $all += $text
        foreach ($l in ($text -split "`r?`n")) { if ($l -match '^(Passed!|Failed!)|^exit=|^\s+Failed |error CS') { $lines += $l } }
    }
} finally {
    git checkout HEAD -- $code
}
$lines += "status after: " + ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' }) -join ' | ')
[System.IO.File]::WriteAllLines($Out, [string[]]$lines, (New-Object System.Text.UTF8Encoding $false))
[System.IO.File]::WriteAllLines($Out + '.full.txt', [string[]]$all, (New-Object System.Text.UTF8Encoding $false))
$lines
