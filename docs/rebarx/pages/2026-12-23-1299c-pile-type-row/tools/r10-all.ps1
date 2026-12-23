param([string]$Root)
# Stage 5 round 7, after the merges of main 4f2c125b (#1654, #1378 part 2) and 699381c1 (#1668) into the mock, and the
# row-mark test (36399af4): everything r9-all.ps1 ran at b8fc3086, run again at the head, since the first merge changes the
# code the row reads (the content's one read) and Cage itself (#1654's result columns after each zone table), with the
# row's marks broken three ways (r10-breaks.ps1, after round 6's): the row's tests and the six break runs
# (keys-and-break-r6.ps1), the two twin runs (twin-runs-r6.ps1), round 5's eleven breaks of the line (r8-breaks.ps1), the
# legend's four breaks (r7-breaks.ps1), round 6's ten breaks of its own fix (r9-breaks.ps1), the gallery's capture into
# cap19 with its pixel reads, the line's contrast from the pack tokens, every RebarX window test, the row's tests 18 times
# (run-set.ps1), with cost probe 12 first (cost-run12.ps1), one after another (two builds of the same projects at once
# would fight over their obj folders). The results at b8fc3086 are kept first under that commit's name.
$S = '<scratchpad>/1299c'
$N = '<notes>'
Set-Location $Root
if ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' })) { throw 'the worktree has changes: commit first' }
$sha = (git rev-parse --short=8 HEAD).Trim()
foreach ($f in '1299c-keys.txt', '1299c-break.txt', '1299c-break2.txt', '1299c-break3.txt', '1299c-break4.txt', '1299c-break5.txt',
               '1299c-break6.txt', '1299c-break7.txt', '1299c-break8.txt', '1299c-break9.txt', '1299c-twin-before.txt',
               '1299c-twin-after.txt') {
    $kept = Join-Path $N ($f -replace '\.txt$', '-b8fc3086.txt')
    if (-not (Test-Path $kept)) { Copy-Item (Join-Path $N $f) $kept }
}
"== head " + $sha + " " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
# The cost first: its probe is compiled into the RebarX tests for its run, so a probe that does not build stops the run here.
"== cost " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/cost-run12.ps1" -Root $Root -Sha $sha
if (Test-Path "$S/cost12.txt") {
    $when = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ")
    $header = (Get-Content "$S/cost12-header.txt" -Raw).TrimEnd().Replace('at SHA (', "at $sha (").Replace(', WHEN', ", $when") -split "`r?`n"
    [System.IO.File]::WriteAllLines("$N/1299c-cost12.txt", [string[]]($header + (Get-Content "$S/cost12.txt")), (New-Object System.Text.UTF8Encoding $false))
}
Set-Location $Root
"== keys and breaks " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/keys-and-break-r6.ps1" -Root $Root -Notes $N
"== twin runs " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/twin-runs-r6.ps1" -Root $Root -Notes $N -Before cf26eb88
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
"== capture " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
Set-Location $Root
$build = dotnet build tools/gallery/mbi.gallery.csproj -c Release -nologo -v q 2>&1 | Out-String
if ($build -notmatch 'Build succeeded') { $build; throw 'the gallery did not build' }
$exe = (Resolve-Path 'tools/gallery/bin/Release/net48/mbi.gallery.exe').Path
if (Test-Path "$S/cap19") { throw 'cap19 is already there' }
$env:MBI_GALLERY_ONLY = '-row-[abc]-'
& 'docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1' -Exe $exe -Arguments "--capture $S/cap19" -TimeoutSec 1200 *> "$S/cap19-run.txt"
Remove-Item Env:MBI_GALLERY_ONLY
"capture: " + (Get-Content "$S/cap19-run.txt" -Tail 1) + ", " + (Get-ChildItem "$S/cap19" -Filter *.png).Count + " pictures"
python -I "$N/1299c-c-pixels.py" "$S/cap19" "$N/1299c-c-contrast-cap19.json" *> "$S/c-pixels19.log"
"c_pixels exit $LASTEXITCODE"
python -I "$N/1299c-edges.py" "$S/cap19" "$N/1299c-edges19.json" *> "$S/edges19.log"
"edges exit $LASTEXITCODE"
python -I "$S/body_check.py" "$S/cap19" *> "$S/body19.log"
"body exit $LASTEXITCODE; " + (Get-Content "$S/body19.log" -Tail 1)
python -I "$N/1299c-line-contrast.py" (Join-Path $Root 'platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs') "$N/1299c-line-contrast.txt" *> "$S/line-contrast.log"
"line contrast exit $LASTEXITCODE; " + ((Get-Content "$N/1299c-line-contrast.txt" | Select-String -Pattern 'typed value') -join ' | ')
"== RebarX window tests " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
$when = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ")
$all = & 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1' -Spec 'tests/RebarX.UI.Tests' -TimeoutSec 1800 *>&1 | Out-String
$head = "# #1299c every RebarX window test (tests/RebarX.UI.Tests), run whole at $sha, on a hidden desktop by hidden-test.ps1 -Spec tests/RebarX.UI.Tests, $when (r10-all.ps1)"
[System.IO.File]::WriteAllLines("$N/1299c-rebarx-r9.txt", [string[]](@($head) + ($all -split "`r?`n")), (New-Object System.Text.UTF8Encoding $false))
Get-Content "$N/1299c-rebarx-r9.txt" | Select-String -Pattern '^\s+Failed |Passed!|Failed!|exit='
"== 18 runs " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
& "$S/run-set.ps1" -Root $Root -Out "$N/1299c-runs-r9.txt" -Times 18 | Select-String -Pattern '^#|^(Passed!|Failed!)|^\s+Failed '
"== done " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
Set-Location $Root
"head " + (git rev-parse --short=8 HEAD) + "; status: " + ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' }) -join ' | ')
