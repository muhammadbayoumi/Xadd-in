param([string]$Root, [string]$Out, [int]$Times = 6, [string]$Filter = 'FullyQualifiedName~ChoiceRow')
# The row's tests run $Times times on hidden desktops, each failure's message kept (from "Error Message:" to "Stack Trace:"),
# to see whether a key test fails while the edge tests run beside it (round 3c's run lost one, its message not kept).
Set-Location $Root
$runner = Join-Path $Root 'docs/platform/pages/2026-12-18-window-audit/hidden-test.ps1'
$sha = (git rev-parse --short=8 HEAD).Trim()
$lines = @("# tests/Platform.Tests::$Filter run $Times times at $sha, " + (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mmZ"))
for ($i = 1; $i -le $Times; $i++) {
    $lines += "=== run $i"
    $text = & $runner -Spec "tests/Platform.Tests::$Filter" *>&1 | Out-String
    $inMessage = $false
    foreach ($l in ($text -split "`r?`n")) {
        if ($l -match '^\s+Error Message:') { $inMessage = $true; continue }
        if ($l -match '^\s+Stack Trace:') { $inMessage = $false; continue }
        if ($inMessage -or $l -match '^(Passed!|Failed!)|^exit=|^\s+Failed ') { $lines += $l }
    }
}
[System.IO.File]::WriteAllLines($Out, [string[]]$lines, (New-Object System.Text.UTF8Encoding $false))
$lines
