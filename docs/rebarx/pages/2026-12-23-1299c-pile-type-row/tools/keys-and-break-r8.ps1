param([string]$Root, [string]$Notes, [switch]$KeysOnly)
# Round 8's copy of keys-and-break-r6.ps1 (make_r8_scripts.py says what changed in it).
# The row's tests at the branch's head, for the page's section 5, then the break run: the edges' fix taken out
# (the shapes' PixelOffsetMode.Half made Default), the edge test run, the file put back.
Set-Location $Root
$sha = (git rev-parse --short=8 HEAD).Trim()
$when = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ")
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'

$out = & $runner -Spec 'tests/Platform.Tests::FullyQualifiedName~ChoiceRow' *>&1 | Out-String
# Each failure's message is kept too, from "Error Message:" to "Stack Trace:", so a failure here says its cause.
$keep = @(); $inMessage = $false
foreach ($l in ($out -split "`r?`n")) {
    if ($l -match '^\s+Error Message:') { $inMessage = $true; continue }
    if ($l -match '^\s+Stack Trace:') { $inMessage = $false; continue }
    if ($inMessage -or $l -match '^(Passed!|Failed!)|^exit=|^\s+Failed ') { $keep += $l }
}
$head = "# #1299c the row's tests (keyboard, screen reader, edges, the shared glyph), hidden-test.ps1 -Spec tests/Platform.Tests::FullyQualifiedName~ChoiceRow, at $sha, $when"
Set-Content -Path (Join-Path $Notes '1299c-keys.txt') -Value (@($head) + $keep) -Encoding UTF8
if ($KeysOnly) { return }

$file = Join-Path $Root 'platform/mbi.platform/Window/ChoiceRow.cs'
$lines = [System.IO.File]::ReadAllLines($file)
# The shapes' half-pixel offset: the first one after PaintSegment begins (the ring's own comes later).
$paint = [Array]::FindIndex($lines, [Predicate[string]]{ param($l) $l -match 'private void PaintSegment\(' })
if ($paint -lt 0) { throw "no PaintSegment in ChoiceRow.cs" }
$half = -1
for ($i = $paint; $i -lt $lines.Length; $i++) { if ($lines[$i] -match 'graphics\.PixelOffsetMode = PixelOffsetMode\.Half;') { $half = $i; break } }
if ($half -lt 0) { throw "no half-pixel offset in PaintSegment" }
$lines[$half] = $lines[$half].Replace('PixelOffsetMode.Half', 'PixelOffsetMode.Default')
[System.IO.File]::WriteAllLines($file, $lines)
try {
    $broken = & $runner -Spec 'tests/Platform.Tests::FullyQualifiedName~ChoiceRowEdgeTests.Each_edge' *>&1 | Out-String
} finally {
    git checkout -- platform/mbi.platform/Window/ChoiceRow.cs
}
$keepB = ($broken -split "`r?`n") | Where-Object { $_ -match '^(Passed!|Failed!)|^exit=|^\s+Failed ' }
$headB = "# #1299c break run: ChoiceRow.cs line $($half + 1), PixelOffsetMode.Half made Default, then hidden-test.ps1 -Spec tests/Platform.Tests::FullyQualifiedName~ChoiceRowEdgeTests.Each_edge, at $sha plus that one change, $when; the file put back after"
Set-Content -Path (Join-Path $Notes '1299c-break.txt') -Value (@($headB) + $keepB) -Encoding UTF8

# The second break run (stage 5 round 3): the ring's corners all rounded again, as before the fix, and the corner test run.
# Since round 8 the corners are chosen once, as first and last, which the words' centring reads too: the break rounds
# the ring's two frames at every corner, and leaves the centring as it is.
$frames = @('Frame(whole, radius, ring, first, last))', 'Math.Max(1, radius - ring), band, first, last))')
$lines = [System.IO.File]::ReadAllLines($file)
$ats = @()
foreach ($f in $frames) {
    $found = @(0..($lines.Length - 1) | Where-Object { $lines[$_].Contains($f) })
    if ($found.Count -ne 1) { throw "the ring's frame '$f' is in ChoiceRow.cs $($found.Count) times, not once" }
    $lines[$found[0]] = $lines[$found[0]].Replace($f, $f.Replace('first, last))', 'true, true))'))
    $ats += $found[0] + 1
}
[System.IO.File]::WriteAllLines($file, $lines)
try {
    $broken2 = & $runner -Spec 'tests/Platform.Tests::FullyQualifiedName~ChoiceRowEdgeTests.The_keyboards_ring_follows' *>&1 | Out-String
} finally {
    git checkout -- platform/mbi.platform/Window/ChoiceRow.cs
}
$keepC = ($broken2 -split "`r?`n") | Where-Object { $_ -match '^(Passed!|Failed!)|^exit=|^\s+Failed |corner \{' }
$headC = "# #1299c break run 2: ChoiceRow.cs lines $($ats -join ' and '), the ring's two frames rounded at every corner (first, last made true, true), then hidden-test.ps1 -Spec tests/Platform.Tests::FullyQualifiedName~ChoiceRowEdgeTests.The_keyboards_ring_follows, at $sha plus that one change, $when; the file put back after"
Set-Content -Path (Join-Path $Notes '1299c-break2.txt') -Value (@($headC) + $keepC) -Encoding UTF8

# The third break run (stage 5 round 3): ChoiceRow.cs as it was before the edges' corners were fixed, the commit that
# added their tests, and those two tests run: the tests first, failing on the code they were written against.
$before = (git log -1 --format=%h --abbrev=8 --fixed-strings --grep "wip(1299c): tests that the edges" HEAD).Trim()
if ((git log -1 --format=%s $before) -notmatch '^wip\(1299c\): tests that the edges') { throw "$before is not the commit that added the edges' tests" }
git checkout $before -- platform/mbi.platform/Window/ChoiceRow.cs
Remove-Item 'tests/Platform.Tests/Window/ChoiceRowLookTests.cs', 'tests/Platform.Tests/Window/ChoiceRowConceptTests.cs'
try {
    $broken3 = & $runner -Spec 'tests/Platform.Tests::FullyQualifiedName~ChoiceRowEdgeTests.In_' *>&1 | Out-String
} finally {
    git checkout HEAD -- platform/mbi.platform/Window/ChoiceRow.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs
}
$keepD = ($broken3 -split "`r?`n") | Where-Object { $_ -match '^(Passed!|Failed!)|^exit=|^\s+Failed |, not ' }
$headD = "# #1299c break run 3: ChoiceRow.cs as before the edges' fix ($before, the commit that added their tests), then hidden-test.ps1 -Spec tests/Platform.Tests::FullyQualifiedName~ChoiceRowEdgeTests.In_, at $sha but for that file, $when; the file put back after; ChoiceRowLookTests.cs and ChoiceRowConceptTests.cs set aside for the run, as they test the line's looks and the row against concept v26, which that row lacks"
Set-Content -Path (Join-Path $Notes '1299c-break3.txt') -Value (@($headD) + $keepD) -Encoding UTF8

# The fourth break run (stage 5 round 3): ChoiceRow.cs as it was before the shared error glyph took a lock, the commit that
# added its test, and that test run: rows made at once on several threads.
$before4 = (git log -1 --format=%h --abbrev=8 --fixed-strings --grep "wip(1299c): a test that rows made at once" HEAD).Trim()
if ((git log -1 --format=%s $before4) -notmatch '^wip\(1299c\): a test that rows made at once') { throw "$before4 is not the commit that added the glyph's test" }
git checkout $before4 -- platform/mbi.platform/Window/ChoiceRow.cs
Remove-Item 'tests/Platform.Tests/Window/ChoiceRowLookTests.cs', 'tests/Platform.Tests/Window/ChoiceRowConceptTests.cs'
try {
    $broken4 = & $runner -Spec 'tests/Platform.Tests::FullyQualifiedName~ChoiceRowGlyphTests' *>&1 | Out-String
} finally {
    git checkout HEAD -- platform/mbi.platform/Window/ChoiceRow.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs
}
$keepE = ($broken4 -split "`r?`n") | Where-Object { $_ -match '^(Passed!|Failed!)|^exit=|^\s+Failed |^\s*Collection:' }
$headE = "# #1299c break run 4: ChoiceRow.cs as before the glyph's fix ($before4, the commit that added its test), then hidden-test.ps1 -Spec tests/Platform.Tests::FullyQualifiedName~ChoiceRowGlyphTests, at $sha but for that file, $when; the file put back after; ChoiceRowLookTests.cs and ChoiceRowConceptTests.cs set aside for the run, as they test the line's looks and the row against concept v26, which that row lacks"
Set-Content -Path (Join-Path $Notes '1299c-break4.txt') -Value (@($headE) + $keepE) -Encoding UTF8

# The fifth break run (stage 5 round 3): the key tests as they were before the walk started from a key state with nothing
# down, the commit that added the held-key test, and that test run: the thread begins with the left button or Shift down.
$before5 = (git log -1 --format=%h --abbrev=8 --fixed-strings --grep "wip(1299c): a test that the arrows still choose" HEAD).Trim()
if ((git log -1 --format=%s $before5) -notmatch '^wip\(1299c\): a test that the arrows still choose') { throw "$before5 is not the commit that added the held-key test" }
git checkout $before5 -- tests/Platform.Tests/Window/ChoiceRowKeyTests.cs
try {
    $broken5 = & $runner -Spec 'tests/Platform.Tests::FullyQualifiedName~The_arrows_choose_though' *>&1 | Out-String
} finally {
    git checkout HEAD -- tests/Platform.Tests/Window/ChoiceRowKeyTests.cs
}
$keepF = ($broken5 -split "`r?`n") | Where-Object { $_ -match '^(Passed!|Failed!)|^exit=|^\s+Failed |^\s*(Expected|Actual):' }
$headF = "# #1299c break run 5: ChoiceRowKeyTests.cs as before the walk started from a key state with nothing down ($before5, the commit that added the held-key test), then hidden-test.ps1 -Spec tests/Platform.Tests::FullyQualifiedName~The_arrows_choose_though, at $sha but for that file, $when; the file put back after"
Set-Content -Path (Join-Path $Notes '1299c-break5.txt') -Value (@($headF) + $keepF) -Encoding UTF8
# The sixth break run (stage 5 round 3; its line since round 4 reads the canvas's halo): the band put back to 1 DIP, as
# before Supabase's ring offset was taken, and the band's test run.
$band = '        private const int FocusOffset = (int)DrawingCanvas.FocusHaloDip;'
$lines = [System.IO.File]::ReadAllLines($file)
$at6 = [Array]::IndexOf($lines, $band)
if ($at6 -lt 0) { throw "no FocusOffset read from the canvas's halo in ChoiceRow.cs" }
$lines[$at6] = '        private const int FocusOffset = 1;'
[System.IO.File]::WriteAllLines($file, $lines)
try {
    $broken6 = & $runner -Spec 'tests/Platform.Tests::FullyQualifiedName~ChoiceRowEdgeTests.The_keyboards_ring_has_the_canvas_halo' *>&1 | Out-String
} finally {
    git checkout -- platform/mbi.platform/Window/ChoiceRow.cs
}
$keepG = ($broken6 -split "`r?`n") | Where-Object { $_ -match '^(Passed!|Failed!)|^exit=|^\s+Failed |, not ' }
$headG = "# #1299c break run 6: ChoiceRow.cs line $($at6 + 1), FocusOffset (the canvas's halo, 2) made 1 (the band as it was), then hidden-test.ps1 -Spec tests/Platform.Tests::FullyQualifiedName~ChoiceRowEdgeTests.The_keyboards_ring_has_the_canvas_halo, at $sha plus that one change, $when; the file put back after"
Set-Content -Path (Join-Path $Notes '1299c-break6.txt') -Value (@($headG) + $keepG) -Encoding UTF8
git status --short platform/mbi.platform/Window/ChoiceRow.cs tests/Platform.Tests/Window/ChoiceRowKeyTests.cs tests/Platform.Tests/Window/ChoiceRowLookTests.cs tests/Platform.Tests/Window/ChoiceRowConceptTests.cs
Get-Content (Join-Path $Notes '1299c-keys.txt')
Get-Content (Join-Path $Notes '1299c-break.txt')
Get-Content (Join-Path $Notes '1299c-break2.txt')
Get-Content (Join-Path $Notes '1299c-break3.txt') | Select-Object -First 14
Get-Content (Join-Path $Notes '1299c-break4.txt')
Get-Content (Join-Path $Notes '1299c-break5.txt')
Get-Content (Join-Path $Notes '1299c-break6.txt') | Select-Object -First 6
