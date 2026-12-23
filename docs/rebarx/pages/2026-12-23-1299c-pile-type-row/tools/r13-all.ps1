param([string]$Root)
# Stage 4 round 9 (#1299, ruling 6: no row with no type to choose, and the Warning on Cage's page where Pile types was not
# read): everything r12-all.ps1 ran at 0980c1f6, run again at the head, since round 9 takes the note out of the row and
# shows the Warning: cost probe 14 first (cost-run14.ps1, which adds the line at the least page), then round 9's tests on
# the code before its change (r13-red.ps1), the row's tests and the six break runs (keys-and-break-r8.ps1), the two twin
# runs (twin-runs-r8.ps1), round 5's eleven breaks of the line (r8-breaks.ps1), the legend's four breaks (r7-breaks.ps1),
# round 6's ten breaks (r9-breaks.ps1), the row's marks' three (r10-breaks.ps1), round 8's nine (r12-breaks.ps1), round
# 9's own ten (r13-breaks.ps1) and its tests after the change (r13-green.ps1), the gallery's capture into cap27 with its
# pixel reads, the line's contrast from the pack tokens, every RebarX window test, then the row's tests 18 times
# (run-set.ps1), one after another (two builds of the same projects at once would fight over their obj folders). The
# results at 0980c1f6 are kept first under that commit's name.
$S = '<scratchpad>/1299c'
$N = '<notes>'
Set-Location $Root
if ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' })) { throw 'the worktree has changes: commit first' }
$sha = (git rev-parse --short=8 HEAD).Trim()
foreach ($f in '1299c-keys.txt', '1299c-break.txt', '1299c-break2.txt', '1299c-break3.txt', '1299c-break4.txt', '1299c-break5.txt',
               '1299c-break6.txt', '1299c-break7.txt', '1299c-break8.txt', '1299c-break9.txt', '1299c-break10.txt',
               '1299c-break11.txt', '1299c-twin-before.txt', '1299c-twin-after.txt') {
    $kept = Join-Path $N ($f -replace '\.txt$', '-0980c1f6.txt')
    if (-not (Test-Path $kept)) { Copy-Item (Join-Path $N $f) $kept }
}
"== head " + $sha + " " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
# The cost first: its probe is compiled into the RebarX tests for its run, so a probe that does not build stops the run here.
"== cost " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/cost-run14.ps1" -Root $Root -Sha $sha
if (Test-Path "$S/cost14.txt") {
    $when = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ")
    $header = (Get-Content "$S/cost14-header.txt" -Raw).TrimEnd().Replace('at SHA (', "at $sha (").Replace(', WHEN', ", $when") -split "`r?`n"
    [System.IO.File]::WriteAllLines("$N/1299c-cost14.txt", [string[]]($header + (Get-Content "$S/cost14.txt")), (New-Object System.Text.UTF8Encoding $false))
}
Set-Location $Root
"== round 9's tests before its change " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/r13-red.ps1" -Root $Root -Out "$N/1299c-red12.txt" | Out-Null
Get-Content "$N/1299c-red12.txt"
Set-Location $Root
"== keys and breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/keys-and-break-r8.ps1" -Root $Root -Notes $N
"== twin runs " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/twin-runs-r8.ps1" -Root $Root -Notes $N -Before cf26eb88
"== the line's eleven breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/r8-breaks.ps1" -Root $Root -Out "$N/1299c-break7.txt" | Out-Null
Get-Content "$N/1299c-break7.txt" | Select-String -Pattern '^#|^===|^diff:|Passed!|Failed!|error CS'
"== the legend's four breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/r7-breaks.ps1" -Root $Root -Out "$N/1299c-break8.txt" | Out-Null
Get-Content "$N/1299c-break8.txt" | Select-String -Pattern '^#|^===|^diff:|Passed!|Failed!|error CS'
"== round 6's ten breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/r9-breaks.ps1" -Root $Root -Out "$N/1299c-break9.txt" | Out-Null
Get-Content "$N/1299c-break9.txt" | Select-String -Pattern '^#|^===|^diff:|Passed!|Failed!|error CS'
"== the row's marks, three breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/r10-breaks.ps1" -Root $Root -Out "$N/1299c-break10.txt" | Out-Null
Get-Content "$N/1299c-break10.txt" | Select-String -Pattern '^#|^===|^diff:|Passed!|Failed!|error CS'
"== round 8's nine breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/r12-breaks.ps1" -Root $Root -Out "$N/1299c-break11.txt" | Out-Null
Get-Content "$N/1299c-break11.txt" | Select-String -Pattern '^#|^===|^diff:|Passed!|Failed!|error CS'
"== round 9's ten breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/r13-breaks.ps1" -Root $Root -Out "$N/1299c-break12.txt" | Out-Null
Get-Content "$N/1299c-break12.txt" | Select-String -Pattern '^#|^===|^diff:|Passed!|Failed!|error CS'
"== round 9's tests after the change " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/r13-green.ps1" -Root $Root -Out "$N/1299c-green12.txt" | Out-Null
Get-Content "$N/1299c-green12.txt"
"== capture " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
Set-Location $Root
$build = dotnet build tools/gallery/mbi.gallery.csproj -c Release -nologo -v q 2>&1 | Out-String
if ($build -notmatch 'Build succeeded') { $build; throw 'the gallery did not build' }
$exe = (Resolve-Path 'tools/gallery/bin/Release/net48/mbi.gallery.exe').Path
if (Test-Path "$S/cap27") { throw 'cap27 is already there' }
$env:MBI_GALLERY_ONLY = '-row-[abc]-'
& 'docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1' -Exe $exe -Arguments "--capture $S/cap27" -TimeoutSec 1200 *> "$S/cap27-run.txt"
Remove-Item Env:MBI_GALLERY_ONLY
"capture: " + (Get-Content "$S/cap27-run.txt" -Tail 1) + ", " + (Get-ChildItem "$S/cap27" -Filter *.png).Count + " pictures"
python -I "$N/1299c-c-pixels.py" "$S/cap27" "$N/1299c-c-contrast-cap27.json" *> "$S/c-pixels27.log"
"c_pixels exit $LASTEXITCODE"
python -I "$N/1299c-edges.py" "$S/cap27" "$N/1299c-edges27.json" *> "$S/edges27.log"
"edges exit $LASTEXITCODE"
python -I "$S/body_check.py" "$S/cap27" *> "$S/body27.log"
"body exit $LASTEXITCODE; " + (Get-Content "$S/body27.log" -Tail 1)
python -I "$N/1299c-line-contrast.py" (Join-Path $Root 'platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs') "$N/1299c-line-contrast.txt" *> "$S/line-contrast.log"
"line contrast exit $LASTEXITCODE; " + ((Get-Content "$N/1299c-line-contrast.txt" | Select-String -Pattern 'typed value') -join ' | ')
"== RebarX window tests " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
$when = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ")
$all = & 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1' -Spec 'tests/RebarX.UI.Tests' -TimeoutSec 1800 *>&1 | Out-String
$head = "# #1299c every RebarX window test (tests/RebarX.UI.Tests), run whole at $sha, on a hidden desktop by hidden-test.ps1 -Spec tests/RebarX.UI.Tests, $when (r13-all.ps1)"
[System.IO.File]::WriteAllLines("$N/1299c-rebarx-r13.txt", [string[]](@($head) + ($all -split "`r?`n")), (New-Object System.Text.UTF8Encoding $false))
Get-Content "$N/1299c-rebarx-r13.txt" | Select-String -Pattern '^\s+Failed |Passed!|Failed!|exit='
"== 18 runs " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/run-set.ps1" -Root $Root -Out "$N/1299c-runs-r13.txt" -Times 18 | Select-String -Pattern '^#|^(Passed!|Failed!)|^\s+Failed '
"== done " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
Set-Location $Root
"head " + (git rev-parse --short=8 HEAD) + "; status: " + ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' }) -join ' | ')
