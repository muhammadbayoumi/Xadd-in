# The study's pictures, from a checkout of mock/project-file. Builds first, so an old build is never captured, then
# runs the parts at the same time, each on a hidden desktop of its own. -Parts are patterns on the state's number.
param([Parameter(Mandatory)] [string] $Repo, [Parameter(Mandatory)] [string] $Out, [string[]] $Parts = @('0[1-7]', '08|09|1[0-3]', '1[4-9]|2.'))
$ErrorActionPreference = 'Stop'
dotnet build "$Repo\tools\gallery\mbi.gallery.csproj" -c Release -v q -nologo
if ($LASTEXITCODE) { throw 'The build failed: nothing was captured.' }
New-Item -ItemType Directory -Force "$Out\all" | Out-Null
$jobs = foreach ($pack in 'light', 'dark') { foreach ($part in $Parts) {
    Start-ThreadJob -ThrottleLimit 6 -ArgumentList $Repo, "$Out\part-$pack-$($Parts.IndexOf($part))", "^ProjectFile/clay-$pack-($part)" {
        param($repo, $folder, $only)
        New-Item -ItemType Directory -Force $folder | Out-Null
        $env:MBIX_ONLY = $only
        pwsh -NoProfile -File "$repo\docs\platform\pages\2026-12-18-window-audit\hidden-run.ps1" -Exe "$repo\tools\gallery\bin\Release\net48\mbi.gallery.exe" -Arguments "--capture `"$folder`"" -WorkingDirectory $repo -TimeoutSec 110
    } } }
$jobs | Receive-Job -Wait -AutoRemoveJob
Get-ChildItem "$Out\part-*" -Recurse -Filter *.png | Copy-Item -Destination "$Out\all"
