param([string]$Root, [string]$Sha)
# Times a choice and a change at the branch's head: the throwaway probe goes into the RebarX window tests for one Release run
# on a hidden desktop, and is deleted after, whatever happens. Writes cost14.txt (the probe's lines) and cost14-run.txt (round 9, ruling 6, with the line at the least page).
Set-Location $Root
$S = '<scratchpad>/1299c'
$probe = Join-Path $Root 'tests/RebarX.UI.Tests/Probe1299cCost.cs'
(Get-Content "$S/CostProbe14.cs.txt" -Raw) | Set-Content -Path $probe -Encoding UTF8 -NoNewline
Remove-Item "$S/cost14.txt" -ErrorAction SilentlyContinue
try {
  $dotnet = (Get-Command dotnet).Source
  & 'docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1' -Exe $env:ComSpec -Arguments ('/c ""' + $dotnet + '" test tests/RebarX.UI.Tests -c Release -nologo --filter FullyQualifiedName~Probe_1299c_cost > "' + $S + '/cost14-run.txt" 2>&1"') -TimeoutSec 1200
} finally {
  Remove-Item $probe -Force
}
git status --short -- tests
if (-not (Test-Path "$S/cost14.txt")) { Get-Content "$S/cost14-run.txt" -Tail 30; throw 'the probe wrote nothing' }
Get-Content "$S/cost14-run.txt" | Select-String -Pattern 'Passed!|Failed!'
Get-Content "$S/cost14.txt"
