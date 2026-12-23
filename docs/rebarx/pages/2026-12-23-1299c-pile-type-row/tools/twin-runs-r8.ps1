param([string]$Root, [string]$Notes, [string]$Before)
# Round 8's copy of twin-runs-r6.ps1: the concept tests set aside with the look tests (make_r8_scripts.py).
# Stage 5 round 4's should fix 2: the row's ring and band follow the canvas's. For these runs the canvas's FocusRingDip and
# FocusHaloDip are made 3 (DrawingCanvas.cs), and the row's two ring tests run twice: with ChoiceRow.cs as it was before
# the row read them ($Before, its own typed 2s), then as it is at the head. Both files are put back after.
Set-Location $Root
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$sha = (git rev-parse --short=8 HEAD).Trim()
if ((git log -1 --format=%s $Before) -notmatch "^wip\(1299c\): the row's ring tests read the ring and the band from the canvas") { throw "$Before is not the commit that made the ring tests read the canvas" }
$canvas = Join-Path $Root 'platform/mbi.platform/Drawing/DrawingCanvas.cs'
$was = '        public const float FocusRingDip = 2f, FocusHaloDip = 2f;'
$lines = [System.IO.File]::ReadAllLines($canvas)
$at = [Array]::IndexOf($lines, $was)
if ($at -lt 0) { throw "no FocusRingDip = 2f, FocusHaloDip = 2f in DrawingCanvas.cs" }
$lines[$at] = '        public const float FocusRingDip = 3f, FocusHaloDip = 3f;'
$filter = 'tests/Platform.Tests::FullyQualifiedName~ChoiceRowEdgeTests.The_keyboards_ring'
$when = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ")
[System.IO.File]::WriteAllLines($canvas, $lines)
try {
    git checkout $Before -- platform/mbi.platform/Window/ChoiceRow.cs
    Remove-Item 'tests/Platform.Tests/Window/ChoiceRowLookTests.cs', 'tests/Platform.Tests/Window/ChoiceRowConceptTests.cs'
    $typed = & $runner -Spec $filter *>&1 | Out-String
    git checkout HEAD -- platform/mbi.platform/Window/ChoiceRow.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs
    $read = & $runner -Spec $filter *>&1 | Out-String
} finally {
    git checkout HEAD -- platform/mbi.platform/Window/ChoiceRow.cs platform/mbi.platform/Drawing/DrawingCanvas.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs
}
$pick = { param($text) ($text -split "`r?`n") | Where-Object { $_ -match '^(Passed!|Failed!)|^exit=|^\s+Failed |, not ' } }
$headT = "# #1299c twin run 1: DrawingCanvas.cs line $($at + 1), FocusRingDip and FocusHaloDip 2f made 3f, and ChoiceRow.cs as at $Before (the row's own typed 2s), then hidden-test.ps1 -Spec $filter, at $sha but for those two files, $when; both put back after; ChoiceRowLookTests.cs and ChoiceRowConceptTests.cs set aside for the run, as they test the line's looks and the row against concept v26, which that row lacks"
Set-Content -Path (Join-Path $Notes '1299c-twin-before.txt') -Value (@($headT) + (& $pick $typed)) -Encoding UTF8
$headR = "# #1299c twin run 2: DrawingCanvas.cs line $($at + 1), FocusRingDip and FocusHaloDip 2f made 3f, and ChoiceRow.cs at the head (it reads them), then hidden-test.ps1 -Spec $filter, at $sha but for that one change, $when; the file put back after"
Set-Content -Path (Join-Path $Notes '1299c-twin-after.txt') -Value (@($headR) + (& $pick $read)) -Encoding UTF8
git status --short platform/mbi.platform/Window/ChoiceRow.cs platform/mbi.platform/Drawing/DrawingCanvas.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs
Get-Content (Join-Path $Notes '1299c-twin-before.txt') | Select-Object -First 8
Get-Content (Join-Path $Notes '1299c-twin-after.txt') | Select-Object -First 8
