param([string]$Root, [string]$Out, [string]$Before = '92f554c6')
# Round 8's tests first (#1299 stage 5 round 8, the row against concept v26): the row's concept tests and Cage's line tests,
# as the head has them, run on the code before round 8's change, ChoiceRow.cs and RebarXContent.cs checked out as $Before has
# them, each project on a hidden desktop; both files put back after. The whole output is kept beside the summary, so each
# red's message can be read.
Set-Location $Root
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$code = @('platform/mbi.platform/Window/ChoiceRow.cs', 'modules/rebarx/mbi.rebarx.ui/RebarXContent.cs')
if ((git status --short -- $code)) { throw 'ChoiceRow.cs or RebarXContent.cs has changes: commit first' }
$sha = (git rev-parse --short=8 HEAD).Trim()
$specs = @('tests/Platform.Tests::FullyQualifiedName~ChoiceRowConcept',
           'tests/RebarX.UI.Tests::FullyQualifiedName~RebarXEditingTests.Cage_line')
$lines = @("# round 8's tests before its change: the tests at $sha, ChoiceRow.cs and RebarXContent.cs as at $Before, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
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
