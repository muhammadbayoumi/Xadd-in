# Round 7's captures of #1438's mock-up (round 6's, with the folders renamed): every Issues state, Clay light in one folder and the other packs in another,
# each with the gallery's log (MBI_MOCK_LOG) beside it. Run on a hidden desktop through the window audit's hidden-run.ps1,
# so no window opens on the owner's screen. Build the gallery first:
#   dotnet build tools/gallery/mbi.gallery.csproj -c Release -v q -nologo
param(
    [Parameter(Mandatory = $true)] [string] $Worktree,   # the checkout of mock/1438-issues
    [Parameter(Mandatory = $true)] [string] $Out,        # where the capture folders and logs go
    [string] $ClayLight = 'cap1438r7e',
    [string] $Others = 'cap1438r7f'
)
$ErrorActionPreference = 'Stop'
$run = Join-Path $Worktree 'docs\platform\pages\2026-12-18-window-audit\hidden-run.ps1'
$exe = Join-Path $Worktree 'tools\gallery\bin\Release\net48\mbi.gallery.exe'
foreach ($part in @(@($ClayLight, 'clay-light-issues'), @($Others, 'clay-dark-issues,mint-light-issues,mint-dark-issues,contrast-issues'))) {
    $folder = Join-Path $Out $part[0]
    if (Test-Path $folder) { Remove-Item -Recurse -Force $folder }
    New-Item -ItemType Directory -Force $folder | Out-Null
    $env:MBI_GALLERY_ONLY = $part[1]
    $env:MBI_MOCK_LOG = "$folder.log"
    if (Test-Path $env:MBI_MOCK_LOG) { Remove-Item -Force $env:MBI_MOCK_LOG }
    $started = Get-Date
    & $run -Exe $exe -Arguments "--capture `"$folder`"" -TimeoutSec 2400 -WorkingDirectory $Worktree 2>&1 | Select-Object -Last 3
    '{0}: {1:N0} s' -f $part[0], ((Get-Date) - $started).TotalSeconds
}
Remove-Item Env:MBI_GALLERY_ONLY, Env:MBI_MOCK_LOG -ErrorAction SilentlyContinue
