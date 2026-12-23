param([string]$Root)
# The rest of r13-all.ps1, from round 9's ten breaks on: the app was quit at 05:02Z while r13-all.ps1 ran round 9's
# fourth break, and the break it left in RebarXContent.cs was checked out again. Every step before it had finished.
$S = '<scratchpad>/1299c'
$N = '<notes>'
Set-Location $Root
if ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' })) { throw 'the worktree has changes: commit first' }
$sha = (git rev-parse --short=8 HEAD).Trim()
"== head " + $sha + " " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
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
