param([string]$Root)
# Stage 5 round 6's checks, run again at the head that makes the row a part of the page's legend line (b8ca0f4c or later; main
# 0e05b212 merged in, with #1630 919c1127): the row's tests and the six break runs (keys-and-break-r6.ps1), the two twin
# runs (twin-runs-r6.ps1), the line's eleven breaks (r6-breaks.ps1), the legend's four breaks (r7-breaks.ps1), the
# gallery's capture into cap17 with its pixel reads, every RebarX window test, the row's tests 18 times (run-set.ps1), then
# the cost probe with the legend's share timed (cost-run10.ps1), one after another (two builds of the same projects at once
# would fight over their obj folders). Round 6's first results are kept first under the name of the commit they ran at.
$S = '<scratchpad>/1299c'
$N = '<notes>'
Set-Location $Root
if ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' })) { throw 'the worktree has changes: commit first' }
$sha = (git rev-parse --short=8 HEAD).Trim()
foreach ($f in '1299c-keys.txt', '1299c-break.txt', '1299c-break2.txt', '1299c-break3.txt', '1299c-break4.txt', '1299c-break5.txt',
               '1299c-break6.txt', '1299c-break7.txt', '1299c-twin-before.txt', '1299c-twin-after.txt') {
    $kept = Join-Path $N ($f -replace '\.txt$', '-583b917e.txt')
    if (-not (Test-Path $kept)) { Copy-Item (Join-Path $N $f) $kept }
}
"== head " + $sha + " " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
"== keys and breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/keys-and-break-r6.ps1" -Root $Root -Notes $N
"== twin runs " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/twin-runs-r6.ps1" -Root $Root -Notes $N -Before cf26eb88
"== the line's eleven breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/r6-breaks.ps1" -Root $Root -Out "$N/1299c-break7.txt" | Out-Null
Get-Content "$N/1299c-break7.txt" | Select-String -Pattern '^#|^===|^diff:|Passed!|Failed!|error CS'
"== the legend's four breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/r7-breaks.ps1" -Root $Root -Out "$N/1299c-break8.txt" | Out-Null
Get-Content "$N/1299c-break8.txt" | Select-String -Pattern '^#|^===|^diff:|Passed!|Failed!|error CS'
"== capture " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
Set-Location $Root
$build = dotnet build tools/gallery/mbi.gallery.csproj -c Release -nologo -v q 2>&1 | Out-String
if ($build -notmatch 'Build succeeded') { $build; throw 'the gallery did not build' }
$exe = (Resolve-Path 'tools/gallery/bin/Release/net48/mbi.gallery.exe').Path
if (Test-Path "$S/cap17") { throw 'cap17 is already there' }
$env:MBI_GALLERY_ONLY = '-row-[abc]-'
& 'docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1' -Exe $exe -Arguments "--capture $S/cap17" -TimeoutSec 1200 *> "$S/cap17-run.txt"
Remove-Item Env:MBI_GALLERY_ONLY
"capture: " + (Get-Content "$S/cap17-run.txt" -Tail 1) + ", " + (Get-ChildItem "$S/cap17" -Filter *.png).Count + " pictures"
python -I "$N/1299c-c-pixels.py" "$S/cap17" "$N/1299c-c-contrast-cap17.json" *> "$S/c-pixels17.log"
"c_pixels exit $LASTEXITCODE"
python -I "$N/1299c-edges.py" "$S/cap17" "$N/1299c-edges17.json" *> "$S/edges17.log"
"edges exit $LASTEXITCODE"
python -I "$S/body_check.py" "$S/cap17" *> "$S/body17.log"
"body exit $LASTEXITCODE; " + (Get-Content "$S/body17.log" -Tail 1)
"== RebarX window tests " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
$when = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ")
$all = & 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1' -Spec 'tests/RebarX.UI.Tests' -TimeoutSec 1800 *>&1 | Out-String
$head = "# #1299c every RebarX window test (tests/RebarX.UI.Tests), run whole at $sha, on a hidden desktop by hidden-test.ps1 -Spec tests/RebarX.UI.Tests, $when (r7-all.ps1)"
[System.IO.File]::WriteAllLines("$N/1299c-rebarx-r7.txt", [string[]](@($head) + ($all -split "`r?`n")), (New-Object System.Text.UTF8Encoding $false))
Get-Content "$N/1299c-rebarx-r7.txt" | Select-String -Pattern '^\s+Failed |Passed!|Failed!|exit='
"== 18 runs " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/run-set.ps1" -Root $Root -Out "$N/1299c-runs-r7.txt" -Times 18 | Select-String -Pattern '^#|^(Passed!|Failed!)|^\s+Failed '
"== cost " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/cost-run10.ps1" -Root $Root -Sha $sha
if (Test-Path "$S/cost10.txt") {
    $when = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ")
    $header = (Get-Content "$S/cost10-header.txt" -Raw).TrimEnd().Replace('at SHA (', "at $sha (").Replace(', WHEN', ", $when") -split "`r?`n"
    [System.IO.File]::WriteAllLines("$N/1299c-cost10.txt", [string[]]($header + (Get-Content "$S/cost10.txt")), (New-Object System.Text.UTF8Encoding $false))
}
"== done " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
Set-Location $Root
"head " + (git rev-parse --short=8 HEAD) + "; status: " + ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' }) -join ' | ')
