param([string]$Root)
# Stage 5 round 7, after main 2cbdb4b7 (#1626, BS 8666's rounding) was merged into the mock at the head: what the merge
# can change, run again there. The merge changes none of the row's files, so the row's tests, breaks, twins and runs stay
# at the commit before it (r10-all.ps1); here, one after another: every RebarX window test (Cage's numbers round now),
# the row's own tests, the gallery's capture into cap20 with its pixel reads, and the open PRs measured again.
$S = '<scratchpad>/1299c'
$N = '<notes>'
Set-Location $Root
if ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' })) { throw 'the worktree has changes: commit first' }
$sha = (git rev-parse --short=8 HEAD).Trim()
"== head " + $sha + " " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
"== RebarX window tests " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
$when = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ")
$all = & 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1' -Spec 'tests/RebarX.UI.Tests' -TimeoutSec 1800 *>&1 | Out-String
$head = "# #1299c every RebarX window test (tests/RebarX.UI.Tests), run whole at $sha, on a hidden desktop by hidden-test.ps1 -Spec tests/RebarX.UI.Tests, $when, after main's #1626 was merged in (r11-runs.ps1)"
[System.IO.File]::WriteAllLines("$N/1299c-rebarx-r10.txt", [string[]](@($head) + ($all -split "`r?`n")), (New-Object System.Text.UTF8Encoding $false))
Get-Content "$N/1299c-rebarx-r10.txt" | Select-String -Pattern '^\s+Failed |Passed!|Failed!|exit='
"== the row's own tests " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
$when = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ")
$row = & 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1' -Spec 'tests/Platform.Tests::FullyQualifiedName~ChoiceRow' *>&1 | Out-String
$head = "# #1299c the row's tests (keyboard, screen reader, edges, the shared glyph, the line's looks), run again after main's #1626 was merged in, hidden-test.ps1 -Spec tests/Platform.Tests::FullyQualifiedName~ChoiceRow, at $sha, $when (r11-runs.ps1)"
[System.IO.File]::WriteAllLines("$N/1299c-row-merge.txt", [string[]](@($head) + ($row -split "`r?`n")), (New-Object System.Text.UTF8Encoding $false))
Get-Content "$N/1299c-row-merge.txt" | Select-String -Pattern '^\s+Failed |Passed!|Failed!|exit='
"== capture " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
Set-Location $Root
$build = dotnet build tools/gallery/mbi.gallery.csproj -c Release -nologo -v q 2>&1 | Out-String
if ($build -notmatch 'Build succeeded') { $build; throw 'the gallery did not build' }
$exe = (Resolve-Path 'tools/gallery/bin/Release/net48/mbi.gallery.exe').Path
if (Test-Path "$S/cap20") { throw 'cap20 is already there' }
$env:MBI_GALLERY_ONLY = '-row-[abc]-'
& 'docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1' -Exe $exe -Arguments "--capture $S/cap20" -TimeoutSec 1200 *> "$S/cap20-run.txt"
Remove-Item Env:MBI_GALLERY_ONLY
"capture: " + (Get-Content "$S/cap20-run.txt" -Tail 1) + ", " + (Get-ChildItem "$S/cap20" -Filter *.png).Count + " pictures"
python -I "$N/1299c-c-pixels.py" "$S/cap20" "$N/1299c-c-contrast-cap20.json" *> "$S/c-pixels20.log"
"c_pixels exit $LASTEXITCODE"
python -I "$N/1299c-edges.py" "$S/cap20" "$N/1299c-edges20.json" *> "$S/edges20.log"
"edges exit $LASTEXITCODE"
python -I "$S/body_check.py" "$S/cap20" *> "$S/body20.log"
"body exit $LASTEXITCODE; " + (Get-Content "$S/body20.log" -Tail 1)
"== open PRs " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
python -I "$S/page/open_prs.py" $Root 2cbdb4b7 $sha "$N/1299c-open-prs-r11.txt"
"open PRs exit $LASTEXITCODE"
Get-Content "$N/1299c-open-prs-r11.txt" | ForEach-Object { if ($_.Length -gt 240) { $_.Substring(0, 240) } else { $_ } }
"== done " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
Set-Location $Root
"head " + (git rev-parse --short=8 HEAD) + "; status: " + ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' }) -join ' | ')
