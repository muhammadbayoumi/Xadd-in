# after-merge.ps1 -- get a merge from GitHub into the Excel on this machine, in the only order that
# works, and refuse to continue when a step cannot be proven.
#
#   powershell.exe -ExecutionPolicy Bypass -File tools\after-merge.ps1 -Plan
#   powershell.exe -ExecutionPolicy Bypass -File tools\after-merge.ps1 -Merge <merge-commit-sha>
#   ... open Excel once ...
#   powershell.exe -ExecutionPolicy Bypass -File tools\after-merge.ps1 -Verify
#
# WHY A SCRIPT AND NOT A CHECKLIST
# Six agents mapped this chain and found 49 steps and 45 ways for it to go wrong, 34 of which produce
# no error the owner would see. Three adversaries then found ten scenarios in which every step passes
# and Excel still runs pre-merge code. A procedure with that many silent failure modes is not
# something a person follows correctly at 8am; the order has to be enforced, not documented.
#
# THE TWO THAT ACTUALLY HAPPENED
#   2026-12-01 23:20  a build ran on a checkout 19 commits behind. It regenerated the manifests,
#                     recompiled nothing, and every timestamp afterwards looked fresh. Four Excel
#                     sessions then loaded a DLL built 1h40m earlier and logged the same version.
#   2026-12-02 08:02  pull, then build 20 seconds later, then Excel: it worked. The only difference
#                     was the order.
#
# ASCII-only: a .ps1 without a BOM is read as ANSI by Windows PowerShell, and non-ASCII inside a
# string literal turns into mojibake that breaks the parser with misleading errors.

[CmdletBinding(DefaultParameterSetName = 'Run')]
param(
    # The merge commit SHA, from: gh pr view <N> --json mergeCommit -q .mergeCommit.oid
    # Optional, but without it the run can only prove "up to date with origin/main", not "contains
    # the merge I care about" - and those differ while a newer merge is landing.
    [Parameter(ParameterSetName = 'Run')][string]$Merge,

    # Print the ordered plan and the live state it would act on. Changes nothing.
    [Parameter(ParameterSetName = 'Plan')][switch]$Plan,

    # Run only the verification, after Excel has been opened once.
    [Parameter(ParameterSetName = 'Verify')][switch]$Verify,

    # Skip the MSBuild call (for when Visual Studio did the build).
    [Parameter(ParameterSetName = 'Run')][switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'

$AddinKey = 'HKCU:\Software\Microsoft\Office\Excel\Addins\mbiXaddin'
$StateFile = Join-Path $env:TEMP 'mbix-after-merge.json'
$PatchFile = Join-Path $env:TEMP 'mbix-local-csproj.patch'
$Tools = $PSScriptRoot

$step = 0
function Step([string]$t) { $script:step++; Write-Host ''; Write-Host ("  [$script:step] " + $t) -ForegroundColor Cyan }
function Info([string]$t) { Write-Host ('      ' + $t) }
function Ok([string]$t) { Write-Host ('      OK   ' + $t) -ForegroundColor Green }
function Note([string]$t) { Write-Host ('      note ' + $t) -ForegroundColor Yellow }
function Die([string]$t, [string]$fix) {
    Write-Host ''
    Write-Host ('      STOP  ' + $t) -ForegroundColor Red
    if ($fix) { Write-Host ('      fix   ' + $fix) -ForegroundColor Yellow }
    Write-Host ''
    Write-Host '      Nothing further ran. The chain is ordered, so continuing past this would' -ForegroundColor Yellow
    Write-Host '      produce a build you cannot trust rather than no build at all.' -ForegroundColor Yellow
    Write-Host ''
    exit 1
}

# ---------------------------------------------------------------- where Excel loads from

# Never assume the checkout. This repo has several worktrees sharing one .git, and the registration is
# the only authority on which of them Excel builds from. Building the wrong one is the quietest
# failure in the whole chain: fetch, merge and build all succeed and Excel loads the old DLL.
if (-not (Test-Path $AddinKey)) { Die 'Excel has no mbiXaddin registration.' 'tools\use-addin.ps1 -Dev' }
$reg = Get-ItemProperty $AddinKey
$vsto = $reg.Manifest -replace '^file:///', '' -replace '\|vstolocal$', '' -replace '/', '\'
$binDir = Split-Path -Parent $vsto
if ($binDir -notmatch '^(.*)\\mbiXaddin\\bin\\(Debug|Release)$') {
    Die ('The registration does not point at a checkout build folder: ' + $binDir) 'tools\use-addin.ps1 -Dev'
}
$R = $Matches[1]
$Config = $Matches[2]
$Dll = Join-Path $binDir 'mbiXaddin.dll'
$Csproj = Join-Path $R 'mbiXaddin\mbiXaddin.csproj'
if (-not (Test-Path (Join-Path $R '.git'))) { Die ($R + ' is not a git checkout.') '' }

# ---------------------------------------------------------------- -Verify

if ($Verify) {
    Write-Host ''
    Write-Host '  Verifying what Excel loaded' -ForegroundColor Cyan
    $baseline = $null
    if (Test-Path $StateFile) {
        $s = Get-Content $StateFile -Raw | ConvertFrom-Json
        $baseline = $s.baselineHead
        Info ('baseline from the run at ' + $s.startedAt + ': ' + $baseline)
    }
    else {
        Note 'No state file from a previous run, so the markers cannot be harvested. Checks 1, 2,'
        Note '4 and 5 still apply; only the marker check is skipped.'
    }
    $wb = Join-Path $Tools 'which-build.ps1'
    if (-not (Test-Path $wb)) { Die ('which-build.ps1 is not beside this script: ' + $wb) '' }
    if ($baseline) { & powershell.exe -ExecutionPolicy Bypass -File $wb -Baseline $baseline }
    else { & powershell.exe -ExecutionPolicy Bypass -File $wb }
    exit $LASTEXITCODE
}

# ---------------------------------------------------------------- -Plan

if ($Plan) {
    Write-Host ''
    Write-Host '  THE ORDER, AND WHY EACH EDGE EXISTS' -ForegroundColor Cyan
    Write-Host ''
    @(
        '  1  Excel closed, proven by process list    a process loads the assembly ONCE; a reopened',
        '                                            workbook in a live Excel keeps the old code',
        '  2  record the baseline HEAD and DLL time   taken AFTER the pull it can prove nothing',
        '  3  park the local csproj delta as a PATCH  never a whole-file copy: the legacy csproj IS the',
        '                                            compile manifest, so restoring the pre-merge copy',
        '                                            silently drops every file the merge ADDED',
        '  4  fetch                                  every later comparison reads origin/main, which',
        '                                            only a fetch moves',
        '  5  merge --ff-only                        an assertion, not a convenience: it refuses rather',
        '                                            than inventing a merge commit on main',
        '  6  re-apply the patch (--3way)            the signing override is machine-local and is NOT',
        '                                            in git; losing it breaks the next build',
        '  7  prove the tree                          merge-base --is-ancestor <merge>, and HEAD...@{u}',
        '                                            must be 0 0',
        '  8  fingerprint the tree                    so step 10 can tell whether anything wrote to it',
        '                                            WHILE the build ran (Visual Studio flushing a',
        '                                            buffer is a real second writer)',
        '  9  build /t:Build, Debug, this csproj      /t:Compile leaves the manifests stale; /t:Rebuild',
        '                                            tears down the registration first and restamps the',
        '                                            DLL unconditionally, destroying the signal in 11',
        ' 10  re-assert the fingerprint               a tree that changed around the build voids the run',
        ' 11  prove the DLL moved                     against the step-2 baseline, not against the clock',
        ' 12  re-fetch and re-assert 0 0              closes the interval: a merge that landed during the',
        '                                            run would otherwise pass every earlier proof',
        ' 13  clear the render cache IF icons moved   its key is the icon manifest version, not the',
        '                                            build, so it can mask a merged icon fix',
        ' 14  open Excel once, then -Verify           nothing before the reopen says anything about what',
        '                                            is running'
    ) | ForEach-Object { Write-Host $_ }
    Write-Host ''
    Write-Host '  LIVE STATE IT WOULD ACT ON' -ForegroundColor Cyan
    Info ('checkout      ' + $R + '   (' + $Config + ')')
    Info ('branch        ' + (git -C $R rev-parse --abbrev-ref HEAD 2>$null) + '  ' + (git -C $R rev-parse --short HEAD 2>$null))
    Info ('dirty         ' + (@(git -C $R status --porcelain 2>$null) -join ' | '))
    if (Test-Path $Dll) { Info ('dll           ' + (Get-Item $Dll).LastWriteTime) } else { Info 'dll           (not built)' }
    Info ('EXCEL procs   ' + (@(Get-Process EXCEL -ErrorAction SilentlyContinue).Count))
    Write-Host ''
    Write-Host '  RULED OUT - do not do these, they cost time and some are harmful' -ForegroundColor Cyan
    @(
        '  git stash                 the stash stack is shared by every worktree of this .git and other',
        '                            sessions can pop it',
        '  git reset --hard / clean  destroys the machine-local signing override, which is gitignored',
        '  delete bin and obj        the failure here was stale SOURCE, never stale intermediates',
        '  /t:Rebuild                slow, and it restamps the DLL whether or not anything compiled',
        '  build the .slnx           a failing test project then blocks the add-in build',
        '  nuget restore every time  packages.config was untouched; restore only when it changes',
        '  use-addin.ps1 -Dev        a successful full build writes that registration itself',
        '  use-addin.ps1 -Repair     LoadBehavior 2 is a symptom; repairing a 3 trains you to skip it',
        '  clear %LOCALAPPDATA%\Apps\2.0   nothing is there: |vstolocal loads in place',
        '  bump addinVersion         it does not identify a build and it must move in two files at once',
        '  delete the SQLite db      it self-invalidates on a DDL fingerprint',
        '  reboot / repair Office    destroys the evidence that would name the cause'
    ) | ForEach-Object { Write-Host $_ }
    Write-Host ''
    exit 0
}

# ---------------------------------------------------------------- the run

Write-Host ''
Write-Host ('  Getting a merge into Excel. Checkout: ' + $R) -ForegroundColor Cyan

Step 'Excel closed - proven by the process list, not by looking at windows'
$procs = @(Get-Process EXCEL -ErrorAction SilentlyContinue)
if ($procs.Count -gt 0) {
    $procs | ForEach-Object { Info ('pid ' + $_.Id + '  started ' + $_.StartTime) }
    Die ([string]$procs.Count + ' EXCEL process(es) are running.') 'Close every Excel window, then re-run. A hidden or crashed process counts.'
}
Ok 'no EXCEL process'

Step 'Record the baseline, before anything moves'
$baseHead = (git -C $R rev-parse HEAD).Trim()
$baseDllTime = $null
$baseDllHash = $null
if (Test-Path $Dll) {
    $baseDllTime = (Get-Item $Dll).LastWriteTime
    $baseDllHash = (Get-FileHash $Dll -Algorithm SHA256).Hash
    Info ('dll   ' + $baseDllTime + '  ' + $baseDllHash.Substring(0, 16) + '...')
}
else { Note 'no dll yet - first build' }
Info ('HEAD  ' + $baseHead.Substring(0, 7))

Step 'Park the machine-local csproj delta as a patch'
$dirty = @(git -C $R diff --name-only)
$incoming = @(git -C $R diff --name-only HEAD '@{u}' 2>$null)
$blocking = @($dirty | Where-Object { $incoming -contains $_ })
$parked = $false
if ($dirty -contains 'mbiXaddin/mbiXaddin.csproj') {
    git -C $R diff -- mbiXaddin/mbiXaddin.csproj | Out-File -FilePath $PatchFile -Encoding utf8
    Info ('saved to ' + $PatchFile)
    Note 'That delta repoints ManifestKeyFile and ManifestCertificateThumbprint at this machine.'
    Note 'It is gitignored (*.pfx) and can never arrive from git, so it must survive the pull.'
    git -C $R checkout -- mbiXaddin/mbiXaddin.csproj
    $parked = $true
    Ok 'parked and tree restored'
}
elseif ($dirty.Count -gt 0) {
    Info ('dirty: ' + ($dirty -join ', '))
    if ($blocking.Count -gt 0) { Die ('these dirty files would block the fast-forward: ' + ($blocking -join ', ')) 'Commit them on a branch, or save and restore them the way step 3 does for the csproj.' }
    Ok 'dirty, but nothing the merge touches - the fast-forward will pass'
}
else { Ok 'clean tree' }

Step 'Fetch - and only fetch'
git -C $R fetch origin
if ($LASTEXITCODE -ne 0) { Die 'git fetch failed.' 'Check the network, then re-run. Nothing has changed yet.' }
Ok 'origin/main is current'

Step 'Fast-forward with --ff-only'
$branch = (git -C $R symbolic-ref --short -q HEAD)
if (-not $branch) { Die 'the checkout is on a detached HEAD.' 'git -C "' + $R + '" checkout main' }
Info ('on branch ' + $branch)
$behind = (git -C $R rev-list --count 'HEAD..@{u}')
if ([int]$behind -eq 0) { Ok 'already at the upstream - nothing to pull' }
else {
    Info ($behind + ' commit(s) incoming')
    git -C $R merge --ff-only '@{u}'
    if ($LASTEXITCODE -ne 0) { Die 'the fast-forward failed.' 'Read the real git error above. Do NOT reset --hard; the signing override is not in git.' }
    Ok ('fast-forwarded to ' + (git -C $R rev-parse --short HEAD))
}

if ($parked) {
    Step 'Re-apply the parked csproj delta, three-way'
    git -C $R apply --3way $PatchFile
    if ($LASTEXITCODE -ne 0) { Die 'the parked csproj delta did not re-apply.' ('Resolve it by hand: edit only <ManifestKeyFile> and <ManifestCertificateThumbprint> in ' + $Csproj + '. The patch is at ' + $PatchFile + '. Never copy a whole csproj over the pulled one.') }
    git -C $R restore --staged mbiXaddin/mbiXaddin.csproj 2>$null
    $still = @(git -C $R diff --name-only)
    if ($still -notcontains 'mbiXaddin/mbiXaddin.csproj') { Die 'the csproj delta is gone after re-applying.' 'The signing override is lost. Restore it by hand before building.' }
    Ok 'signing override is back'
}

Step 'Prove the tree is what you meant to build'
if ($Merge) {
    git -C $R merge-base --is-ancestor $Merge HEAD 2>$null
    if ($LASTEXITCODE -ne 0) { Die ('HEAD does not contain ' + $Merge + '.') 'Either that is not a commit on origin/main, or the fast-forward did not land. Re-run.' }
    Ok ($Merge.Substring(0, [Math]::Min(7, $Merge.Length)) + ' is an ancestor of HEAD')
}
else { Note 'no -Merge given, so this run can only prove "level with origin/main"' }
$lr = (git -C $R rev-list --left-right --count 'HEAD...@{u}')
if ($lr -notmatch '^0\s+0$') { Die ('HEAD and the upstream differ: ' + $lr + '  (ahead / behind)') 'main should carry no local commits and be level with origin/main.' }
Ok 'HEAD is level with the upstream (0 0)'

Step 'Fingerprint the tree, so a writer during the build cannot hide'
$fpBefore = (@((git -C $R rev-parse HEAD), (@(git -C $R status --porcelain) -join "`n"), (@(git -C $R diff) -join "`n")) -join "`n")
Ok 'fingerprint taken'

if ($SkipBuild) { Step 'Build SKIPPED (-SkipBuild)'; Note 'Make sure the build you rely on happened AFTER the pull above.' }
else {
    Step ('Build ' + $Config + ', full Build target, this csproj only')
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (-not (Test-Path $vswhere)) { Die 'vswhere.exe not found, so MSBuild cannot be located.' 'Build in Visual Studio instead, then re-run with -SkipBuild.' }
    $msbuild = (& $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1)
    if (-not $msbuild) { Die 'MSBuild not found by vswhere.' 'Install the Office/SharePoint development workload (docs\SETUP-NEW-MACHINE.md).' }
    Info ('msbuild ' + $msbuild)
    $buildLog = Join-Path $env:TEMP 'mbix-build.log'
    & $msbuild $Csproj /t:Build "/p:Configuration=$Config" /p:Platform=AnyCPU /nologo /v:m "/flp:Verbosity=normal;LogFile=$buildLog"
    if ($LASTEXITCODE -ne 0) { Die 'the build FAILED.' ('Read ' + $buildLog + '. A signing failure here usually means the csproj override above was lost.') }
    Ok ('build succeeded; log at ' + $buildLog)
}

Step 'Re-assert the fingerprint - did anything write to the tree while the build ran'
$fpAfter = (@((git -C $R rev-parse HEAD), (@(git -C $R status --porcelain) -join "`n"), (@(git -C $R diff) -join "`n")) -join "`n")
if ($fpBefore -ne $fpAfter) { Die 'the working tree CHANGED around the build.' 'Something else is writing to this checkout - close Visual Studio and any other session, then re-run. This build is void.' }
Ok 'the tree is unchanged - the build compiled what was proven'

Step 'Prove the DLL actually moved'
if (-not (Test-Path $Dll)) { Die ('no DLL at ' + $Dll) 'The build reported success but produced nothing at the registered path.' }
$newDll = Get-Item $Dll
$newHash = (Get-FileHash $Dll -Algorithm SHA256).Hash
Info ('dll   ' + $newDll.LastWriteTime + '  ' + $newHash.Substring(0, 16) + '...')
if ($baseDllHash -and ($newHash -eq $baseDllHash)) {
    if ([int]$behind -eq 0 -and -not $Merge) { Note 'byte-identical to the baseline, and nothing was pulled - so this is expected.' }
    else { Die 'the DLL is BYTE-IDENTICAL to the one from before the pull.' 'Commits came in and the compiler produced the same bytes: the build did not compile them. This is the 23:20 failure. Check the build log for "skipping target" on CoreCompile.' }
}
else { Ok 'the DLL changed' }

Step 'Re-fetch and re-assert - close the interval'
git -C $R fetch origin --quiet
$lr2 = (git -C $R rev-list --left-right --count 'HEAD...@{u}')
if ($lr2 -notmatch '^0\s+0$') {
    Note ('a merge landed while this run was going: ' + $lr2)
    Die 'the upstream moved during the run, so this build is already not the latest.' 'Re-run from the top. Nothing is broken - the build is simply one merge behind again.'
}
Ok 'still level with the upstream - no merge landed during the run'

Step 'Caches that could mask a merged fix'
$surface = @(git -C $R diff --name-only "$baseHead..HEAD" -- 'mbiXaddin/Infrastructure/Icon' 'mbiXaddin/UI' 2>$null)
$renders = Join-Path $env:LOCALAPPDATA 'MBI\mbiXaddin\Cache\Renders'
if ($surface.Count -gt 0 -and (Test-Path $renders)) {
    Info ([string]$surface.Count + ' file(s) in the icon/ribbon surface changed')
    Note 'The render cache is keyed on the icon manifest version, NOT on the build, so a merged'
    Note 'icon fix can be masked by bitmaps rendered from the old code.'
    Remove-Item $renders -Recurse -Force -ErrorAction SilentlyContinue
    Ok 'render cache cleared (it regenerates on the next start)'
}
else { Ok 'nothing in the icon/ribbon surface changed - no cache to clear' }

@{
    startedAt    = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
    checkout     = $R
    baselineHead = $baseHead
    head         = (git -C $R rev-parse HEAD).Trim()
    merge        = $Merge
    dllTime      = $newDll.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')
    dllSha256    = $newHash
} | ConvertTo-Json | Out-File -FilePath $StateFile -Encoding utf8

Write-Host ''
Write-Host '  The build is in place and proven to contain the merge.' -ForegroundColor Green
Write-Host '  Two things left, and neither can be done for you:' -ForegroundColor Cyan
Write-Host ''
Write-Host '    1.  Open Excel ONCE and let the add-in finish loading.'
Write-Host '    2.  Then run:'
Write-Host ''
Write-Host ('        powershell.exe -ExecutionPolicy Bypass -File ' + (Join-Path $Tools 'after-merge.ps1') + ' -Verify') -ForegroundColor White
Write-Host ''
Write-Host '  That reads what Excel actually loaded and dates the session against this build.' -ForegroundColor DarkGray
Write-Host ''
