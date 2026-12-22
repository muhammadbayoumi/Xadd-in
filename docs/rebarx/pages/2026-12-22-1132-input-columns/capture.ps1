# #1132 step 3: the mock-up's captures, on a hidden desktop, so no window opens on the owner's desktop.
# Run it from a checkout of mock/1132-step3-columns, after: dotnet build tools/gallery/mbi.gallery.csproj -c Release
# Each run gets a folder of its own under -Out. Never rebuild the gallery while a run is capturing.
param(
    [Parameter(Mandatory = $true)] [string] $Repo,
    [Parameter(Mandatory = $true)] [string] $Out
)
$ErrorActionPreference = 'Stop'
$exe = Join-Path $Repo 'tools\gallery\bin\Release\net48\mbi.gallery.exe'
$run = Join-Path $Repo 'docs\platform\pages\2026-12-18-window-audit\hidden-run.ps1'
# Q1's states: the Drawing sheet blank, picked and refused, and a new project's Design and code.
$q1 = '-1132-settings-blank-sheet|-1132-settings-new-design|-1132-settings-picked-sheet|-1132-settings-refused-sheet'
$runs = @(
    @{ Name = 'A';       Q1 = 'A'; Only = '-1132-';                   Before = $null;    Dump = '1' },
    @{ Name = 'B';       Q1 = 'B'; Only = $q1;                        Before = $null;    Dump = '1' },
    @{ Name = 'C';       Q1 = 'C'; Only = $q1;                        Before = $null;    Dump = '1' },
    @{ Name = 'Abefore'; Q1 = 'A'; Only = '-1132-settings-problems-'; Before = 'before'; Dump = $null },
    # Measurement only: the Sources B's wider Value cuts, at the top of Settings. On no page.
    @{ Name = 'Btop';    Q1 = 'B'; Only = '-1132-settings-loading';   Before = $null;    Dump = $null }
)
foreach ($r in $runs) {
    $folder = Join-Path $Out $r.Name
    if (Test-Path $folder) { Remove-Item -Recurse -Force $folder }
    New-Item -ItemType Directory -Force $folder | Out-Null
    $env:MBIX_Q1 = $r.Q1
    $env:MBIX_ONLY = $r.Only
    if ($r.Before) { $env:MBIX_1504 = $r.Before } else { Remove-Item Env:MBIX_1504 -ErrorAction SilentlyContinue }
    if ($r.Dump) { $env:MBIX_DUMP = $r.Dump } else { Remove-Item Env:MBIX_DUMP -ErrorAction SilentlyContinue }
    & $run -Exe $exe -Arguments "--capture `"$folder`"" -WorkingDirectory $Repo
    $count = (Get-ChildItem $folder -Filter *.png).Count
    Write-Output ("{0}: {1} pictures" -f $r.Name, $count)
}
