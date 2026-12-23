param([string]$Root)
# The line's mass's cost on a choice, measured against the same tree without it, under the same load: the cost probe
# (cost-run8.ps1) six times, alternating the head (b39db2b0) and the head with RebarXContent.cs and RebarXDrawingTab.cs as
# at 82757ba3, the commit before the mass (main c0ea9182 merged, which holds BbsMasses.KgPerPile). Each run's lines are
# kept as cost8-new-<i>.txt and cost8-old-<i>.txt; the two files are restored after each old run, whatever happens.
$S = '<scratchpad>/1299c'
Set-Location $Root
if ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' })) { throw 'the worktree has changes: commit first' }
$sha = git rev-parse --short=8 HEAD
$files = 'modules/rebarx/mbi.rebarx.ui/RebarXContent.cs', 'modules/rebarx/mbi.rebarx.ui/RebarXDrawingTab.cs'
"== head " + $sha + " " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
foreach ($i in 1..3) {
    foreach ($side in 'new', 'old') {
        "== " + $side + " " + $i + " " + (Get-Date).ToUniversalTime().ToString("HH:mm:ssZ") + " load " + [int](Get-CimInstance Win32_Processor | Measure-Object -Property LoadPercentage -Average).Average + "%"
        try {
            if ($side -eq 'old') { git checkout 82757ba3 -- $files; git diff --stat HEAD -- $files | Select-Object -Last 1 }
            & "$S/cost-run8.ps1" -Root $Root -Sha $sha | Select-String -Pattern 'Passed!|Failed!|^types=' | ForEach-Object { $_.Line.Substring(0, [Math]::Min(160, $_.Line.Length)) }
            Copy-Item "$S/cost8.txt" "$S/cost8-$side-$i.txt"
        } finally {
            if ($side -eq 'old') { git checkout HEAD -- $files }
        }
    }
}
"== done " + (Get-Date).ToUniversalTime().ToString("HH:mmZ")
"head " + (git rev-parse --short=8 HEAD) + "; status: " + ((git status --short | Where-Object { $_ -notmatch '^\?\? (\.codex/|AGENTS\.md)' }) -join ' | ')
