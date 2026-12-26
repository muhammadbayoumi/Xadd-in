# after-merge.ps1 -- get a merge from GitHub into the Excel on this machine, in the only order that
# works, and refuse to continue where a step cannot be proven.
#
#   powershell.exe -ExecutionPolicy Bypass -File tools\after-merge.ps1 -Plan
#   powershell.exe -ExecutionPolicy Bypass -File tools\after-merge.ps1 -Merge <merge-commit-sha>
#   ... open Excel once ...
#   powershell.exe -ExecutionPolicy Bypass -File tools\after-merge.ps1 -Verify
#
# WHY A SCRIPT AND NOT A CHECKLIST
# Six agents mapped this chain and found 49 steps and 45 ways for it to go wrong, 34 of which produce
# no error the owner would see. Three adversaries then found ten scenarios in which every step passes
# and Excel still runs pre-merge code. The order has to be enforced, not documented.
#
# THE TWO THAT ACTUALLY HAPPENED
#   2026-12-01 23:20  a build ran on a checkout 19 commits behind. It regenerated the manifests,
#                     recompiled nothing, and every timestamp afterwards looked fresh. Four Excel
#                     sessions then loaded a DLL built 1h40m earlier and logged the same version.
#   2026-12-02 08:02  pull, then build 20 seconds later, then Excel: it worked. The only difference
#                     was the order.
#
# THE PARK, AND WHY IT IS BUILT THE WAY IT IS
# On this machine mbiXaddin.csproj is permanently dirty: it carries this machine's temporary signing
# identity, the .pfx is gitignored, and that delta exists nowhere else (issue #32). It is also the one
# file the incoming commits touch, so it blocks every fast-forward. The first version of this script
# parked it and lost it, four ways, all found by the merge gate on PR #59:
#   - `Out-File -Encoding utf8` writes a BOM and CRLF in PS 5.1, and `git apply` then refuses the
#     patch. Measured on the real delta: git's own output 1214 bytes / no BOM / LF; through the
#     pipeline 1242 bytes / BOM / CRLF, and the apply fails. So EVERY run took the failing path.
#   - the revert ran before anything proved the patch could be re-applied.
#   - no abort path restored it, and the fetch-failure message even said "Nothing has changed yet".
#   - a second run saw a clean tree, skipped the restore, and built with the RELEASE identity.
# Hence: git writes the patch itself, `apply --check` gates the revert, a `finally` restores on every
# exit, and the patch file's existence is the resume flag.
#
# ONE DEPARTURE FROM .claude/mbi-review-profile.md, DELIBERATE
# The profile says `/t:Compile`, never `/t:Build`, because a full build rewrites the HKCU registration
# and can disturb an open Excel. That rule is written for a reviewer proving a change compiles. This
# script's whole purpose is the opposite: to get the build into Excel, which needs the manifests
# regenerated and the registration pointing at this checkout. Both of the profile's stated reasons are
# handled rather than ignored - Excel is proven closed before the build and re-proven after, and the
# registration is read back. Issue #65 is filed against the profile to scope that rule's wording.
#
# ASCII-only: a .ps1 without a BOM is read as ANSI by Windows PowerShell, and non-ASCII inside a
# string literal turns into mojibake that breaks the parser with misleading errors.

[CmdletBinding(DefaultParameterSetName = 'Run')]
param(
    # The merge commit SHA: gh pr view <N> --json mergeCommit -q .mergeCommit.oid
    # Without it the run can prove "level with origin/main" but not "contains the merge I care about".
    [Parameter(ParameterSetName = 'Run')][string]$Merge,

    # Print the ordered plan and the live state it would act on. Changes nothing.
    [Parameter(ParameterSetName = 'Plan')][switch]$Plan,

    # Run only the verification, after Excel has been opened once.
    [Parameter(ParameterSetName = 'Verify')][switch]$Verify,

    # Skip the MSBuild call, for when Visual Studio did the build. The DLL proof holds the DLL against
    # a baseline taken before the pull, so it does not pass judgment on a build that was skipped: when
    # compiled files came in and the bytes did not move, it stops and says to build in Visual Studio,
    # then run this again with -SkipBuild. The first version ended that remedy with -Verify, which
    # never reaches the cache step the stop leaves unreached.
    [Parameter(ParameterSetName = 'Run')][switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '_mbix.ps1')

$Tools = $PSScriptRoot
$step = 0
$script:Parked = $false
$script:ParkConflicted = $false
$script:PatchFile = $null
$script:Repo = $null
# Every path below is derived from the ONE literal _mbix.ps1 holds - the copy Test-MbixLiterals
# checks against Identity.cs - so nothing here spells the project's name a second time, unchecked.
$script:ProjectDir = $script:MbixStorageKeyLiteral        # the project folder, as git names it
$script:CsprojRel = $script:ProjectDir + '/' + $script:MbixStorageKeyLiteral + '.csproj'
# The `git status --porcelain` states of an UNMERGED path: UU, AA, DU, UD, DD, AU, UA.
$script:Unmerged = '^(U.|.U|AA|DD)'

function Step([string]$t) { $script:step++; Write-Host ''; Write-Host ("  [$script:step] " + $t) -ForegroundColor Cyan }
function Info([string]$t) { Write-Host ('      ' + $t) }
function Ok([string]$t) { Write-Host ('      OK   ' + $t) -ForegroundColor Green }
function Note([string]$t) { Write-Host ('      note ' + $t) -ForegroundColor Yellow }

# Die THROWS rather than exits, so the finally that restores the signing override always runs. Both
# arguments are wrapped in parentheses at every call site: in a command invocation PowerShell parses
# arguments in argument mode, where `+` is not an operator - it becomes extra positional arguments,
# which a simple function swallows into $args in silence. That defect shipped in the first version of
# this file and printed the detached-HEAD remedy as the fragment `git -C "`.
function Die([string]$what, [string]$fix) {
    throw (New-Object System.Management.Automation.RuntimeException ("MBIXSTOP`n" + $what + "`n" + $fix))
}

# MSBuild cannot restore a packages.config by itself (docs/SETUP-NEW-MACHINE.md), so a merge that adds a package would
# stop the build on a type it cannot find, which looks like a code fault (#2251). Nothing runs while every package it
# names has its folder.
function Restore-MissingPackages([string]$root) {
    $config = Join-Path $root 'mbiXaddin\packages.config'
    $folder = Join-Path $root 'packages'
    $named = @(([xml](Get-Content -LiteralPath $config -Raw)).packages.package)
    $missing = { @($named | Where-Object { -not (Test-Path -LiteralPath (Join-Path $folder ($_.id + '.' + $_.version))) } | ForEach-Object { $_.id + ' ' + $_.version }) }
    $before = @(& $missing)
    if ($before.Count -eq 0) { Ok ([string]$named.Count + ' packages, all in packages\'); return }

    Info ('not in packages\ yet: ' + ($before -join ', '))
    $byHand = 'Run this from the repository folder, then run this script again:  nuget restore mbiXaddin\packages.config -PackagesDirectory packages'
    $nuget = Get-Command nuget.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $nuget) { Die 'nuget.exe is not on the PATH, so the new packages cannot be restored.' ('Step 3 of docs\SETUP-NEW-MACHINE.md puts it there. ' + $byHand) }
    & $nuget.Source restore $config -PackagesDirectory $folder -NonInteractive | ForEach-Object { Info $_ }
    if ($LASTEXITCODE -ne 0) { Die ('nuget could not restore ' + ($before -join ', ') + '.') ('Its own words are above. ' + $byHand) }
    $after = @(& $missing)
    if ($after.Count -gt 0) { Die ('nuget ended well, and these are still not in packages\: ' + ($after -join ', ') + '.') $byHand }
    Ok ('restored ' + ($before -join ', '))
}

# A patch and state file per checkout, not per machine: several worktrees share one %TEMP%, and a
# fixed name lets one run read another's state.
function Get-Tag([string]$path) {
    $sha = New-Object System.Security.Cryptography.SHA256Managed
    $h = $sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($path.ToLowerInvariant()))
    return ([System.BitConverter]::ToString($h).Replace('-', '').Substring(0, 8))
}

# The baseline a previous run left, or $null when there is no file or no reading it. One that exists
# and cannot be read is reported by step 3 as unusable, not quietly replaced: what it held may have
# been the pre-pull baseline, and that is not this run's to throw away.
function Get-KeptBaseline {
    if (-not (Test-Path $BaselineFile)) { return $null }
    try { return (Get-Content $BaselineFile -Raw | ConvertFrom-Json) } catch { return $null }
}

# Did the run that wrote the baseline file FINISH? A finished run writes the state file at its
# success line - which names the baseline its run used - and deletes the baseline file there. When
# that deletion fails (the run prints a note) the file is still here for the next run, but it is no
# resume: that run's pull was built and proven, so its baseline is from before no pending pull.
# Resumed, it lets a later -SkipBuild run pass on any DLL that differs from an old one: its own
# pull is never compared against anything. The state file was written to ANOTHER file, so it still
# says so when this one is locked.
function Test-BaselineFinished {
    if (-not (Test-Path $BaselineFile) -or -not (Test-Path $StateFile)) { return $false }
    $b = Get-KeptBaseline
    if (-not $b -or -not $b.run) { return $false }
    $st = $null
    try { $st = Get-Content $StateFile -Raw | ConvertFrom-Json } catch { return $false }
    return [bool]($st -and $st.baselineRun -and $st.baselineRun -eq $b.run)
}

# ---------------------------------------------------------------- where Excel loads from

$reg = Get-MbixRegistration
if (-not $reg) {
    Write-Host ''
    Write-Host ('      STOP  Excel has no ' + $script:MbixStorageKeyLiteral + ' registration.') -ForegroundColor Red
    Write-Host '      fix   tools\use-addin.ps1 -Dev' -ForegroundColor Yellow
    Write-Host ''
    exit 1
}
if (-not $reg.IsDevBuild) {
    Write-Host ''
    Write-Host ('      STOP  The registration does not point at a checkout build folder: ' + $reg.BinDir) -ForegroundColor Red
    Write-Host '      fix   This is not a development build - an installed release loads from the' -ForegroundColor Yellow
    Write-Host '            ClickOnce store. Run tools\use-addin.ps1 -Dev to point Excel at a build.' -ForegroundColor Yellow
    Write-Host ''
    exit 1
}

$R = $reg.Checkout
$script:Repo = $R
$Config = $reg.Config
$Dll = $reg.DllPath
$Csproj = Join-Path $R ($script:CsprojRel.Replace('/', '\'))
$tag = Get-Tag $R
$StateFile = Join-Path $env:TEMP ('mbix-after-merge-' + $tag + '.json')
$script:PatchFile = Join-Path $env:TEMP ('mbix-local-csproj-' + $tag + '.patch')
# The baseline step 3 records, keyed like the patch. The state file above is written only at the END
# of a run, for -Verify; this one is written at the START, so that a run which stops in between
# leaves the baseline for the next one. It is deleted only where the success line is printed.
$BaselineFile = Join-Path $env:TEMP ('mbix-after-merge-baseline-' + $tag + '.json')

# ---------------------------------------------------------------- the restore, from anywhere

# The csproj's two status columns from `git status --porcelain` - ' M' unstaged, 'M ' staged, 'MM'
# both, 'UU' unmerged - or '' when it holds nothing against HEAD. Every place that asks whether the
# csproj holds a local change asks it HERE, staged and unstaged together. The first version asked
# `git diff --name-only`, which answers about unstaged changes only: a resolved conflict that had
# been `git add`ed read as clean, and an UNMERGED file was listed like any dirty one (PR #64).
# The columns are read from Lines, never from Out: Out is trimmed, the trim eats the leading space,
# and ` M`, UNSTAGED, then reads back as `M `, staged. Measured: step 2 printed "(M )" for a file
# that was not staged.
function Get-CsprojState {
    $s = Invoke-Git $script:Repo @('status','--porcelain','--',$script:CsprojRel)
    if ($s.Lines.Count -eq 0) { return '' }
    return ([string]$s.Lines[0]).Substring(0, 2)
}

# Does the csproj ON DISK still carry conflict markers? The status columns say whether git lists the
# path as unmerged; this says whether the file itself is whole. The two disagree in both directions.
# An owner who has edited the two lines but not yet run the command that records the resolution has
# a file with no markers and a path git still lists as UU. And `restore --staged` turns UU into ` M`
# whether or not the markers were edited out: read the status alone and that ` M` says "the override,
# whole". The first version did, deleted the patch - the only good copy - and ended "The build is in
# place". So this is asked wherever a ` M` is about to be trusted.
# git is asked rather than a text search: `git diff --check HEAD` reads the file as git sees it, line
# endings normalised, and knows a marker by its own rule. Measured on git 2.55 for a file that holds
# three markers, with the path UU and again after `restore --staged` (exit 2, stdout, nothing else):
#     mbiXaddin/mbiXaddin.csproj:7: leftover conflict marker
# The same command flags trailing whitespace with the same exit code on the same stream:
#     mbiXaddin/mbiXaddin.csproj:4: trailing whitespace.
# So neither the exit code nor a count of lines is the answer; only the lines that say so are. And
# the text is matched without a full stop, because this git prints none after "marker".
function Test-CsprojHasMarkers {
    $c = Invoke-Git $script:Repo @('diff','--check','HEAD','--',$script:CsprojRel)
    return [bool](@($c.Lines | Where-Object { $_ -like '*leftover conflict marker*' }).Count)
}

# How to end a conflicted re-apply, printed wherever one is met: by the run that produced it
# (Restore-Park) and by the next run if the csproj is still unmerged (step 2). The remedy leaves the
# resolved file UNSTAGED. The first version said `git add`; the next run then saw no unstaged change,
# called that "could not be restored", and stopped on a file that was in fact resolved.
# What it says about the file is read from the file, not inferred from the status: markers still
# there, or edited and not yet recorded. To an owner who has just resolved it by hand, "resolve it by
# hand" reads as the script not looking, which is how a STOP comes to be ignored.
# With markers in the file the two steps are numbered, in the order that works. The command came
# last and unnumbered in the first version, and run FIRST it turns UU into ` M` with every marker
# still in the file: nothing in the old text said it would not.
function Show-ConflictRemedy {
    $markers = Test-CsprojHasMarkers
    if ($markers) {
        Write-Host '      The csproj holds CONFLICT MARKERS, not a working file. Two steps, in this order:' -ForegroundColor Yellow
        Write-Host '      1. Edit the markers out: keep the pulled version of the file and set only' -ForegroundColor Yellow
        Write-Host '         <ManifestKeyFile> and <ManifestCertificateThumbprint> back to this machine''s values.' -ForegroundColor Yellow
        Write-Host '      2. Only then record the resolution:' -ForegroundColor Yellow
    }
    else {
        Write-Host ('      The csproj holds no conflict markers, but git still lists it as ' + (Get-CsprojState) + ': the') -ForegroundColor Yellow
        Write-Host '      resolution is not recorded. Check that <ManifestKeyFile> and' -ForegroundColor Yellow
        Write-Host '      <ManifestCertificateThumbprint> hold this machine''s values, then record it:' -ForegroundColor Yellow
    }
    Write-Host ('      git -C "' + $script:Repo + '" restore --staged -- ' + $script:CsprojRel) -ForegroundColor Yellow
    if ($markers) {
        Write-Host '      That command records a resolution; it does not make one. Run before step 1, it' -ForegroundColor Yellow
        Write-Host '      leaves the markers where they are, and the next run stops at step 2 again.' -ForegroundColor Yellow
    }
    Write-Host '      It leaves the file unstaged, which is what the next run expects.' -ForegroundColor Yellow
    Write-Host '      Then run this script again: step 2 reads the file for markers, and only a file' -ForegroundColor Yellow
    Write-Host '      without them goes on and clears the patch.' -ForegroundColor Yellow
    Write-Host ('      The patch is kept at ' + $script:PatchFile + '. See issue #32.') -ForegroundColor Yellow
}

function Restore-Park {
    if (-not $script:Parked) { return }
    if (-not (Test-Path $script:PatchFile)) { return }
    # Already back? Look at BOTH staged and unstaged - a previous apply stages its result. An unmerged
    # csproj lands here too, on the second pass: it was never reverted, and applying the patch onto
    # conflict markers would only fail again.
    if (Get-CsprojState) { return }
    Write-Host ''
    Write-Host '      restoring the parked signing override...' -ForegroundColor Yellow
    $a = Invoke-Git $script:Repo @('apply','--3way',$script:PatchFile)

    # A --3way apply that conflicts exits non-zero AND leaves conflict markers in the file, which
    # still reads as "the override is present" to a text search - the markers contain it. Measured:
    # the file came back as `UU mbiXaddin/mbiXaddin.csproj`, and a csproj with conflict markers
    # fails the build with an error that says nothing about this. Detect it and stop.
    $cs = Get-CsprojState
    if ($cs -match $script:Unmerged) {
        Write-Host '      CONFLICT re-applying the signing override.' -ForegroundColor Red
        Write-Host ('      ' + $cs + ' ' + $script:CsprojRel) -ForegroundColor Red
        Show-ConflictRemedy
        $script:ParkConflicted = $true
        return
    }

    # `git apply --3way` writes the INDEX as well as the working tree, so the restored delta is
    # staged. Unstage it, so the tree is in exactly the state it was parked from - an unstaged
    # modification, the ` M` that step 2 of a later run reads as "the override is here". Measured:
    # without this, a clean apply left `M  mbiXaddin/mbiXaddin.csproj`, and a check that read
    # unstaged changes alone then called the delta "gone after re-applying".
    Invoke-Git $script:Repo @('restore','--staged','--',$script:CsprojRel) | Out-Null

    if (Get-CsprojState) {
        Write-Host '      OK   the signing override is back in the working tree' -ForegroundColor Green
    }
    else {
        Write-Host '      COULD NOT RESTORE the signing override.' -ForegroundColor Red
        Write-Host ('      The patch is kept at ' + $script:PatchFile) -ForegroundColor Yellow
        Write-Host '      Re-apply it by hand, or edit <ManifestKeyFile> and' -ForegroundColor Yellow
        Write-Host '      <ManifestCertificateThumbprint> in the csproj. See issue #32.' -ForegroundColor Yellow
        if (Get-GitSaid $a) { Write-Host ('      git said: ' + (Get-GitSaid $a)) -ForegroundColor DarkGray }
    }
}

# ---------------------------------------------------------------- -Verify

if ($Verify) {
    Write-Host ''
    Write-Host '  Verifying what Excel loaded' -ForegroundColor Cyan
    $baseline = $null
    if (Test-Path $StateFile) {
        $s = Get-Content $StateFile -Raw | ConvertFrom-Json
        if ($s.checkout -ne $R) {
            Note ('the saved state is for ' + $s.checkout + ', not this checkout - ignoring it')
        }
        else {
            $baseline = $s.baselineHead
            Info ('baseline from the run at ' + $s.startedAt + ': ' + $baseline)
            # The hash was recorded and never compared in the first version. Compare it: if bin\Debug
            # has moved since the run, the run's proof is void whatever Excel loaded.
            if (Test-Path $Dll) {
                $now = (Get-FileHash $Dll -Algorithm SHA256).Hash
                if ($now -ne $s.dllSha256) {
                    Note 'bin\Debug has CHANGED since that run - something rebuilt it afterwards.'
                    Note ('run: ' + $s.dllSha256.Substring(0, 16) + '...   now: ' + $now.Substring(0, 16) + '...')
                    Note 'The checks below still apply to what is there NOW, but this run no longer'
                    Note 'proves the merge is in it. Re-run from the top.'
                }
                else { Ok 'bin\Debug is byte-identical to what that run produced' }
            }
        }
    }
    else { Note 'no state file for this checkout, so the markers cannot be harvested' }

    $wb = Join-Path $Tools 'which-build.ps1'
    if (-not (Test-Path $wb)) {
        Write-Host ('      STOP  which-build.ps1 is not beside this script: ' + $wb) -ForegroundColor Red
        exit 1
    }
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
        '  2  resume an interrupted run               a parked patch still on disk means a previous run',
        '                                            stopped holding the signing override. The csproj',
        '                                            decides what happens: unmerged (UU), stop and KEEP',
        '                                            the patch; a local change, the patch is stale;',
        '                                            clean, re-apply the patch first. The file is read',
        '                                            for markers before any patch is deleted',
        '  3  record the baseline HEAD and DLL        taken after the pull it can prove nothing, so it',
        '                                            is written to a file and deleted only at the',
        '                                            success line: a run resumed after a stop compares',
        '                                            against the pre-pull DLL, not the one the pull left',
'                                            A resumed run also checks the DLL against its own start',
        '  4  fetch                                   BEFORE the park: every comparison below reads',
        '                                            origin/main, and only a fetch moves it. Then the',
        '                                            branch must BE main, tracking origin/main',
        '  5  name the files that would block         computed from the FETCHED ref, or it affirms a',
        '                                            fast-forward that then fails',
        '  6  park the csproj delta as a PATCH        git writes it; apply --check proves it will come',
        '                                            back BEFORE the revert destroys the original',
        '  7  merge --ff-only                        an assertion, not a convenience: it refuses rather',
        '                                            than inventing a merge commit on main',
        '  8  re-apply the patch                     and a finally re-applies it on every abort too. Then',
        '                                            the file is read for markers: a patch parked from',
        '                                            a file that held them comes back clean, with them',
        '  9  prove the tree                          merge-base --is-ancestor <merge>, and HEAD...@{u}',
        '                                            must be 0 0',
        ' 10  fingerprint the tree                    so step 13 can tell whether anything wrote to it',
        '                                            WHILE the build ran',
        ' 11  Excel still closed                      re-asserted: the build rewrites the registration',
        ' 12  build /t:Build, registered config       /t:Compile leaves the manifests stale; /t:Rebuild',
        '                                            tears down the registration and restamps the DLL',
        '                                            unconditionally, destroying the signal in 14. Then',
        '                                            Excel closed again, the registration read back',
        ' 13  re-assert the fingerprint               a tree that changed around the build voids the run',
        ' 14  prove the DLL moved                     only when the range touched compiled source - a',
        '                                            docs-only merge legitimately produces the same bytes.',
        '                                            Under -SkipBuild, compiled changes in and the same',
        '                                            bytes means "build in Visual Studio, then run this',
        '                                            again with -SkipBuild", not a failed build. That',
        '                                            re-run reaches step 16. -Verify reaches nothing',
'                                            A resumed run also checks the DLL against its own start',
        ' 15  re-fetch and re-assert 0 0              closes the interval: a merge that landed during the',
        '                                            run would otherwise pass every earlier proof',
        ' 16  clear the render cache IF icons moved   its key is the icon manifest version, not the',
        '                                            build, so it can mask a merged icon fix (#63)',
        ' 17  open Excel once, then -Verify           nothing before the reopen says anything about what',
        '                                            is running'
    ) | ForEach-Object { Write-Host $_ }
    Write-Host ''
    Write-Host '  LIVE STATE IT WOULD ACT ON' -ForegroundColor Cyan
    Info ('checkout      ' + $R + '   (' + $Config + ')')
    # The run stops unless this is main tracking origin/main, so the plan says what it is.
    $planUp = Get-GitValue $R @('rev-parse','--abbrev-ref','@{u}')
    Info ('branch        ' + (Get-GitValue $R @('rev-parse','--abbrev-ref','HEAD')) + '  ' + (Get-GitValue $R @('rev-parse','--short','HEAD')) + $(if ($planUp -eq 'origin/main') { '  -> origin/main' } elseif ($planUp) { '  -> ' + $planUp + '   (the run requires origin/main)' } else { '  (no upstream; the run requires origin/main)' }))
    # --no-optional-locks: a plain `git status` refreshes .git/index as a side effect, and this view
    # changes nothing.
    # Lines, not Out, as in Get-CsprojState: the leading space of ` M` is what makes a change
    # unstaged, and Out is trimmed.
    Info ('dirty         ' + ((Invoke-Git $R @('--no-optional-locks','status','--porcelain')).Lines -join ' | '))
    if (Test-Path $Dll) { Info ('dll           ' + (Get-Item $Dll).LastWriteTime) } else { Info 'dll           (not built)' }
    Info ('EXCEL procs   ' + (@(Get-Process EXCEL -ErrorAction SilentlyContinue).Count))
    Info ('patch parked  ' + $(if (Test-Path $script:PatchFile) { 'YES - ' + $script:PatchFile + '  (step 2 would resume it)' } else { 'no' }))
    Info ('state file    ' + $(if (Test-Path $StateFile) { $StateFile } else { '(none)' }))
    # Read with the function step 3 reads it with. -Plan changes nothing, so it is not written here.
    if (Test-Path $BaselineFile) {
        $kb = Get-KeptBaseline
        $kbText = 'UNREADABLE - step 3 would stop and say so'
        if ($kb -and $kb.baselineHead) {
            $kbHead = [string]$kb.baselineHead
            if ($kbHead.Length -gt 7) { $kbHead = $kbHead.Substring(0, 7) }
            $kbText = 'kept from the run started at ' + $kb.startedAt + ' - step 3 would use it, not take a new one: HEAD ' + $kbHead
        }
        if (Test-BaselineFinished) { $kbText = 'from a run that FINISHED and could not delete it - step 3 would record a new one, not resume it' }
        Info ('baseline file ' + $BaselineFile + '  (' + $kbText + ')')
    }
    else { Info 'baseline file (none) - step 3 would record one and keep it until the success line' }
    Write-Host ''
    Write-Host '  RULED OUT - do not do these, they cost time and some are harmful' -ForegroundColor Cyan
    @(
        '  git stash                 the stash stack is shared by every worktree of this .git and other',
        '                            sessions can pop it',
        '  git reset --hard / clean  destroys the machine-local signing override, which is gitignored',
        '  delete bin and obj        the failure here was stale SOURCE, never stale intermediates',
        '  /t:Rebuild                slow, and it restamps the DLL whether or not anything compiled',
        '  build the .slnx           a failing test project then blocks the add-in build',
        '  nuget restore every time  packages.config was untouched; the build step restores only what is missing',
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

$exitCode = 0
try {
    Write-Host ''
    Write-Host ('  Getting a merge into Excel. Checkout: ' + $R) -ForegroundColor Cyan

    foreach ($d in (Test-MbixLiterals -Checkout $R)) { Note $d }

    Step 'Excel closed - proven by the process list, not by looking at windows'
    $procs = @(Get-Process EXCEL -ErrorAction SilentlyContinue)
    if ($procs.Count -gt 0) {
        $procs | ForEach-Object { Info ('pid ' + $_.Id + '  started ' + $_.StartTime) }
        Die ([string]$procs.Count + ' EXCEL process(es) are running.') ('Close every Excel window, then re-run. A hidden or crashed process counts.')
    }
    Ok 'no EXCEL process'

    Step 'Resume - is a patch from an interrupted run still parked'
    if (Test-Path $script:PatchFile) {
        Info ('found ' + $script:PatchFile)
        $cs = Get-CsprojState
        if ($cs -match $script:Unmerged) {
            # A previous run stopped on a conflicting re-apply and the csproj is STILL unmerged: git
            # lists it as such, whether or not the file still holds the markers. The first version read
            # an unmerged file as "already dirty, so nothing was lost" and deleted the patch - the only
            # good copy. Keep it, and say which of the two states the file is in.
            Write-Host ''
            Write-Host '      STILL UNRESOLVED: a previous run stopped on a conflicting re-apply.' -ForegroundColor Red
            Write-Host ('      ' + $cs + ' ' + $script:CsprojRel) -ForegroundColor Red
            Show-ConflictRemedy
            $what = 'the csproj is still unmerged: it holds conflict markers, not a working file.'
            if (-not (Test-CsprojHasMarkers)) {
                $what = 'the csproj is still unmerged: its conflict markers are gone, but the resolution is not recorded.'
            }
            Die $what ('Resolve it as printed above, then run this script again. The patch is kept at ' + $script:PatchFile + '.')
        }
        if ($cs) {
            # ` M` or `M `: a plain local change as far as git lists it. That is not proof of a whole
            # file. The remedy above ends in `restore --staged`, which turns UU into ` M` whether or
            # not the markers were edited out, and the first version read that ` M` as "the override,
            # whole", deleted the patch - the only good copy - and ran on to "The build is in place".
            # So the file itself is read before the patch goes.
            if (Test-CsprojHasMarkers) {
                Write-Host ''
                Write-Host ('      STILL HOLDING CONFLICT MARKERS: ' + $cs + ' ' + $script:CsprojRel) -ForegroundColor Red
                Write-Host '      Git no longer lists the path as unmerged, but the file is not whole.' -ForegroundColor Red
                Show-ConflictRemedy
                Die 'the csproj holds conflict markers, not a working file.' ('Edit them out as printed above, then run this script again. The patch is kept at ' + $script:PatchFile + '.')
            }
            # Unstaged (` M`) after the remedy above, staged (`M `) if it was `git add`ed instead.
            # No markers in it: a whole file with a local change, which is as much as this step can
            # see. The patch on disk describes a tree that no longer exists.
            Ok ('the csproj already holds the override as a local change (' + $cs + '), so nothing was lost - the stale patch is removed')
            Remove-Item $script:PatchFile -Force
        }
        else {
            Note 'a previous run stopped while holding the signing override. Restoring it first.'
            $script:Parked = $true
            Restore-Park
            if ($script:ParkConflicted) { Die 'the parked override came back as a CONFLICT, not a file.' 'Resolve it as printed above, then run this script again. Do NOT build with conflict markers in the project file.' }
            $cs2 = Get-CsprojState
            if (-not $cs2) {
                Die ('the parked override could not be restored from ' + $script:PatchFile + '.') ('Re-apply it by hand before running again - without it the build signs with the release identity. See issue #32.')
            }
            Remove-Item $script:PatchFile -Force
            $script:Parked = $false
            Ok 'recovered'
        }
    }
    else { Ok 'nothing parked' }

    Step 'Record the baseline, before anything moves'
    $baseDllHash = $null
    $finished = Test-BaselineFinished
    if ((Test-Path $BaselineFile) -and -not $finished) {
        # A previous run wrote this file and did not reach its success line, the only place that
        # deletes it. (One that reached it and could not delete it is told apart by
        # Test-BaselineFinished, and falls through to a new baseline below.) So that run stopped
        # after step 3, and perhaps after step 7, the pull: HEAD and the DLL on disk may already be
        # the pulled ones, and a baseline taken HERE would be too.
        # The first version took one on every run. A run resumed after a stop past the pull then
        # read "0 compiled files changed" and passed with a DLL that did not contain the compiled
        # change. Measured: a conflict, resolved, then -SkipBuild: exit 0 at the new HEAD, nothing
        # built. So the values are the file's: they are from before that run moved anything.
        $b = Get-KeptBaseline
        $keptHead = $null
        if ($b -and $b.baselineHead) { $keptHead = Get-GitValue $R @('rev-parse','--verify',([string]$b.baselineHead + '^{commit}')) }
        if (-not $keptHead) {
            # A baseline this repository cannot resolve is worse than none. Every range below is
            # named from it, and a range git cannot name comes back EMPTY, which reads as "nothing
            # compiled changed".
            Die ('the baseline file cannot be used: ' + $BaselineFile) ('It is unreadable, or holds no commit this repository has. Nothing has moved yet. Delete that file and run again from the top.')
        }
        $baseHead = $keptHead
        $baseDllHash = $b.dllSha256
        $baseRun = $b.run
        # This run's OWN starting point, before anything moves (#483). The kept baseline proves the
        # DLL moved against the run that stopped. It cannot prove the DLL was built again after
        # THAT run: one rebuilt in the meantime already differs from the baseline, so step 14 read
        # "the DLL changed" of a DLL that held nothing this run pulled. The bytes are held against
        # these two as well, there. Kept in memory only, never in the file: the file stays the
        # stopped run's.
        $runHead = Get-GitValue $R @('rev-parse','HEAD')
        $runDllHash = $null
        $nowHash = '(no dll)'
        if (Test-Path $Dll) {
            $runDllHash = (Get-FileHash $Dll -Algorithm SHA256).Hash
            $nowHash = $runDllHash.Substring(0, 16) + '...'
        }
        Note ('baseline KEPT from the run started at ' + $b.startedAt + ', which stopped before its success line')
        Info ('HEAD  ' + $baseHead.Substring(0, 7) + '  as it was when that run began; this checkout is now at ' + $runHead.Substring(0, 7))
        Info ('HEAD  ' + $runHead.Substring(0, 7) + '  is also where THIS run begins: step 14 proves the DLL against it as well')
        if ($baseDllHash) { Info ('dll   ' + $baseDllHash.Substring(0, 16) + '...  as it was when that run began; on disk now: ' + $nowHash) }
        else { Note 'no dll when that run began - that run was a first build' }
    }
    else {
        $baseHead = (Get-GitValue $R @('rev-parse','HEAD'))
        if (Test-Path $Dll) {
            $baseDllHash = (Get-FileHash $Dll -Algorithm SHA256).Hash
            Info ('dll   ' + (Get-Item $Dll).LastWriteTime + '  ' + $baseDllHash.Substring(0, 16) + '...')
        }
        else { Note 'no dll yet - first build' }
        Info ('HEAD  ' + $baseHead.Substring(0, 7))
        # A fresh baseline IS this run's starting point, so step 14's second proof, which runs only
        # where the two differ, needs no case for a first run.
        $runHead = $baseHead
        $runDllHash = $baseDllHash
        if ($finished) {
            Note 'the baseline file is from a run that FINISHED and could not delete it. Its pull was'
            Note 'built, so it is no resume: a new baseline is recorded in its place.'
        }
        # Written before anything moves, and kept: a stop anywhere after this leaves the pre-pull
        # values for the next run. `run` names this run to the state file, which is written only if
        # the run finishes.
        $baseRun = [guid]::NewGuid().ToString('N')
        @{
            run          = $baseRun
            startedAt    = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
            baselineHead = $baseHead
            dllSha256    = $baseDllHash
        } | ConvertTo-Json | Out-File -FilePath $BaselineFile -Encoding ascii
    }

    Step 'Fetch - and only fetch. Before the park, so every comparison below is against the real ref'
    $f = Invoke-Git $R @('fetch','origin')
    if ($f.Code -ne 0) { Die 'git fetch failed.' ('Check the network, then re-run. Nothing has changed yet: ' + (Get-GitSaid $f)) }
    Ok 'origin/main is current'

    # Every comparison from here on reads @{u}, a ref that only `fetch origin` moves. That is a proof
    # about main only if this IS main, tracking origin/main. The first version checked nothing but a
    # detached HEAD: on another branch it fast-forwarded THAT branch, proved it level with ITS
    # upstream, built it, and said the build was in place.
    $branch = (Get-GitValue $R @('symbolic-ref','--short','-q','HEAD'))
    if (-not $branch) { Die 'the checkout is on a detached HEAD.' ('git -C "' + $R + '" switch main') }
    if ($branch -ne 'main') { Die ('this checkout is on branch ' + $branch + ', not main.') ('git -C "' + $R + '" switch main') }
    $upstream = Get-GitValue $R @('rev-parse','--abbrev-ref','@{u}')
    if ($upstream -ne 'origin/main') {
        Die ('main ' + $(if ($upstream) { 'tracks ' + $upstream } else { 'has no upstream' }) + ', not origin/main, so every upstream comparison below would read the wrong ref.') ('Point main at it: git -C "' + $R + '" branch --set-upstream-to=origin/main main')
    }
    Info ('on branch ' + $branch + ', tracking ' + $upstream)

    Step 'Name the files that would block a fast-forward'
    # Staged and unstaged together: `git diff --name-only` alone answers about unstaged changes only,
    # and the csproj can arrive here staged (a conflict resolved, then `git add`ed). A staged change
    # blocks a fast-forward just the same.
    $dirty = @((Invoke-Git $R @('diff','--name-only','HEAD')).Lines | Where-Object { $_ })
    $incoming = @((Invoke-Git $R @('diff','--name-only','HEAD','@{u}')).Lines | Where-Object { $_ })
    $blocking = @($dirty | Where-Object { $incoming -contains $_ })
    Info ('dirty: ' + $(if ($dirty.Count) { $dirty -join ', ' } else { '(clean)' }))
    Info ('incoming touches ' + $incoming.Count + ' file(s); blocking: ' + $(if ($blocking.Count) { $blocking -join ', ' } else { '(none)' }))
    $otherBlocking = @($blocking | Where-Object { $_ -ne $script:CsprojRel })
    if ($otherBlocking.Count -gt 0) {
        Die ('these dirty files would block the fast-forward: ' + ($otherBlocking -join ', ')) ('Commit them on a branch, or save and restore them the way step 6 does for the csproj. Do NOT reset --hard.')
    }
    Ok 'nothing but the csproj can block'

    Step 'Park the machine-local csproj delta as a patch'
    $parkNeeded = ($dirty -contains $script:CsprojRel)
    if (-not $parkNeeded) { Ok 'the csproj is clean - nothing to park' }
    else {
        # git writes the file itself: LF, no BOM, and a non-zero exit on failure. A PowerShell pipe
        # through Out-File -Encoding utf8 adds a BOM and CRLF, and git apply then refuses it.
        # Against HEAD, like the dirty list in step 5: for a change that is only staged, a plain
        # `git diff` writes an empty patch.
        $w = Invoke-Git $R @('diff','HEAD',('--output=' + $script:PatchFile),'--',$script:CsprojRel)
        if ($w.Code -ne 0) { Die 'could not write the csproj patch.' ('git said: ' + (Get-GitSaid $w)) }
        if (-not (Test-Path $script:PatchFile) -or (Get-Item $script:PatchFile).Length -eq 0) {
            Die 'the csproj patch came out empty.' 'Nothing was parked, so nothing was lost. Investigate before re-running.'
        }
        $bytes = [System.IO.File]::ReadAllBytes($script:PatchFile)
        $hasBom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
        $hasCr = ($bytes -contains 13)
        Info ('patch ' + $bytes.Length + ' bytes, BOM=' + $hasBom + ', CR=' + $hasCr)
        if ($hasBom -or $hasCr) { Die 'the patch has a BOM or CRLF, which git apply will refuse.' 'That should be impossible now that git writes it. Do not continue - the override would be lost.' }

        # Prove the capture is faithful BEFORE destroying the original - and prove it in the only
        # direction that is meaningful here. A forward `apply --check` against a tree that still
        # holds the delta always fails ("does not match index"), because the patch is already
        # applied; measured in the scratch repo. A REVERSE check succeeds only if the patch describes
        # exactly what is in the tree, which is the property worth having before reverting.
        $chk = Invoke-Git $R @('apply','--check','--reverse',$script:PatchFile)
        if ($chk.Code -ne 0) { Die 'the parked patch does not describe the tree it was taken from.' ('Nothing was reverted, so the override is still safe. git said: ' + (Get-GitSaid $chk)) }
        Ok 'apply --check --reverse passes, so the patch is a faithful capture and the revert is safe'

        # From HEAD, not from the index: that is what takes a STAGED delta out of the tree as well,
        # so the fast-forward is not refused over it.
        $rv = Invoke-Git $R @('checkout','HEAD','--',$script:CsprojRel)
        if ($rv.Code -ne 0) { Die 'could not revert the csproj.' ('git said: ' + (Get-GitSaid $rv)) }
        $script:Parked = $true
        Note 'The override is now only in the patch file. Every exit from here restores it.'
        Ok 'parked'
    }

    Step 'Fast-forward with --ff-only'
    $behind = [int](Get-GitValue $R @('rev-list','--count','HEAD..@{u}'))
    if ($behind -eq 0) { Ok 'already at the upstream - nothing to pull' }
    else {
        Info ([string]$behind + ' commit(s) incoming')
        $m = Invoke-Git $R @('merge','--ff-only','@{u}')
        if ($m.Code -ne 0) { Die 'the fast-forward failed.' ('Do NOT reset --hard; the signing override is not in git. git said: ' + (Get-GitSaid $m)) }
        Ok ('fast-forwarded to ' + (Get-GitValue $R @('rev-parse','--short','HEAD')))
    }

    if ($script:Parked) {
        Step 'Re-apply the parked csproj delta, three-way'
        Restore-Park
        if ($script:ParkConflicted) { Die 'the signing override came back as a CONFLICT, not a file.' 'Resolve it as printed above, then run this script again. Do NOT build with conflict markers in the project file.' }
        $still = Get-CsprojState
        if (-not $still) { Die 'the csproj delta is gone after re-applying.' ('The patch is kept at ' + $script:PatchFile + '. Restore it by hand before building.') }
        # Not `UU`, and still not proof of a whole file. The patch itself can carry markers: when no
        # patch was on disk at step 2 nothing there read the csproj, so one that already held them
        # was parked as it stood, and here it comes back exactly as it was, to a clean apply. The
        # build would fail on it with an error that says nothing about this, so stop before it.
        if (Test-CsprojHasMarkers) {
            Write-Host ''
            Write-Host ('      the csproj came back holding CONFLICT MARKERS (' + $still + ' ' + $script:CsprojRel + ').') -ForegroundColor Red
            Show-ConflictRemedy
            Die 'the csproj holds conflict markers, not a working file.' ('Edit them out as printed above, then run this script again. The patch is kept at ' + $script:PatchFile + '.')
        }
        $script:Parked = $false
        Remove-Item $script:PatchFile -Force -ErrorAction SilentlyContinue
        Ok 'signing override is back, and the patch file is cleared'
    }

    Step 'Prove the tree is what you meant to build'
    if ($Merge) {
        $anc = Invoke-Git $R @('merge-base','--is-ancestor',$Merge,'HEAD')
        if ($anc.Code -ne 0) { Die ('HEAD does not contain ' + $Merge + '.') ('Either that is not a commit on origin/main, or the fast-forward did not land. git said: ' + (Get-GitSaid $anc)) }
        Ok ($Merge.Substring(0, [Math]::Min(7, $Merge.Length)) + ' is an ancestor of HEAD')
    }
    else { Note 'no -Merge given, so this run can only prove "level with origin/main"' }
    $lr = (Get-GitValue $R @('rev-list','--left-right','--count','HEAD...@{u}'))
    if ($lr -notmatch '^0\s+0$') { Die ('HEAD and the upstream differ: ' + $lr + '  (ahead / behind)') 'main should carry no local commits and be level with origin/main.' }
    Ok 'HEAD is level with the upstream (0 0)'
    # The web window's page ships as built files, and those are built in batches (#1969). An add-in that carries the window
    # must not carry a page older than its sources, so the test that compares them is asked to fail here.
    if (Select-String -LiteralPath $Csproj -Pattern 'mbi\.window\.web' -Quiet) {
        $env:MBI_PAGE_MUST_MATCH = '1'
        try { $said = @(& dotnet test (Join-Path $R 'tests\Web.Tests') --filter 'FullyQualifiedName~The_committed_page_is_what_its_sources_build_where_it_ships' --nologo -v q) }
        finally { Remove-Item Env:\MBI_PAGE_MUST_MATCH -ErrorAction SilentlyContinue }
        $code = $LASTEXITCODE
        $said | ForEach-Object { Info $_ }
        # A filter that finds no test ends with 0 too, so the one pass is read and not only the code.
        if ($code -ne 0 -or -not ($said -match 'Passed:\s+1,')) { Die 'the web window''s built page is older than its sources, or could not be compared.' 'The test above says which. Merge the pull request that builds the page (npm run build in platform\mbi.window.web\app), then run this again.' }
        Ok 'the web window''s page is what its sources build'
    }

    Step 'Fingerprint the tree, so a writer during the build cannot hide'
    $fpBefore = (@((Get-GitValue $R @('rev-parse','HEAD')), (Invoke-Git $R @('status','--porcelain')).Out, (Invoke-Git $R @('diff')).Out) -join "`n")
    Ok 'fingerprint taken'

    Step 'Excel still closed - re-asserted, because the build rewrites the registration'
    $procs2 = @(Get-Process EXCEL -ErrorAction SilentlyContinue)
    if ($procs2.Count -gt 0) { Die ([string]$procs2.Count + ' EXCEL process(es) started since step 1.') 'Close them and re-run. A full build rewrites the HKCU registration under a live Excel.' }
    Ok 'still no EXCEL process'

    if ($SkipBuild) {
        Step 'Build SKIPPED (-SkipBuild)'
        # True on a first run and on a resumed one alike. The first version said here that nothing had
        # been built since the pull because the pull happened inside this run; a run resumed after a
        # stop pulls nothing, and Visual Studio may well have built in between.
        Note 'No build runs here. Step 14 holds the DLL against the baseline, taken before the pull:'
        Note 'compiled files came in and the bytes did not move, and it stops and says to build.'
    }
    else {
        Step ('Build ' + $Config + ', full Build target, this csproj only')
        Restore-MissingPackages $R
        $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
        if (-not (Test-Path $vswhere)) { Die 'vswhere.exe not found, so MSBuild cannot be located.' 'Build in Visual Studio instead, then re-run with -SkipBuild.' }
        $msbuild = (& $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1)
        if (-not $msbuild) { Die 'MSBuild not found by vswhere.' 'Install the Office/SharePoint development workload (docs\SETUP-NEW-MACHINE.md).' }
        Info ('msbuild ' + $msbuild)
        $buildLog = Join-Path $env:TEMP ('mbix-build-' + $tag + '.log')
        & $msbuild $Csproj /t:Build "/p:Configuration=$Config" /p:Platform=AnyCPU /nologo /v:m "/flp:Verbosity=normal;LogFile=$buildLog"
        if ($LASTEXITCODE -ne 0) { Die 'the build FAILED.' ('Read ' + $buildLog + '. A signing failure here means the csproj override was lost - see issue #32.') }
        Ok ('build succeeded; log at ' + $buildLog)
    }

    # Both checks the header of this file promises, and until now promised without doing. Neither
    # depends on who built, so both run under -SkipBuild too.
    #  - A full build rewrites the HKCU registration. The DLL proof below hashes the path the
    #    registration named at the START of the run. If another checkout's build has moved the key
    #    since, that proof is about a DLL Excel will not load.
    #  - An Excel that came up in the middle of this run may hold a half-written DLL, or the old one.
    $procs3 = @(Get-Process EXCEL -ErrorAction SilentlyContinue)
    if ($procs3.Count -gt 0) {
        $procs3 | ForEach-Object { Info ('pid ' + $_.Id + '  started ' + $_.StartTime) }
        Die ([string]$procs3.Count + ' EXCEL process(es) started after the check before the build.') 'Close them and re-run. An Excel that came up in the middle of this run may hold a DLL this run cannot vouch for.'
    }
    Ok 'still no EXCEL process'

    $reg2 = Get-MbixRegistration
    if (-not $reg2 -or -not $reg2.IsDevBuild -or $reg2.Checkout -ne $R) {
        $now = 'the registration no longer points at this checkout: Excel now loads ' + [string]$reg2.BinDir + '.'
        if (-not $reg2) { $now = 'the registration is gone: Excel has no ' + $script:MbixStorageKeyLiteral + ' registration any more.' }
        Die $now ('Something rewrote the HKCU key while this ran - Visual Studio, or another checkout''s build. The DLL proof below reads ' + $Dll + ', which Excel no longer loads. If Excel is meant to load THIS checkout, point the key back with tools\use-addin.ps1 -Dev, then re-run from the top.')
    }
    Ok 'the registration still names this checkout'

    Step 'Re-assert the fingerprint - did anything write to the tree while the build ran'
    $fpAfter = (@((Get-GitValue $R @('rev-parse','HEAD')), (Invoke-Git $R @('status','--porcelain')).Out, (Invoke-Git $R @('diff')).Out) -join "`n")
    if ($fpBefore -ne $fpAfter) { Die 'the working tree CHANGED around the build.' 'Something else is writing to this checkout - close Visual Studio and any other session, then re-run. This build is void.' }
    Ok 'the tree is unchanged - the build compiled what was proven'

    Step 'Prove the DLL moved - where it should have'
    if (-not (Test-Path $Dll)) {
        $why = 'The build reported success but produced nothing at the registered path.'
        if ($SkipBuild) { $why = 'Nothing is built there. Build now in Visual Studio, then run this script again with -SkipBuild.' }
        Die ('no DLL at ' + $Dll) $why
    }
    $newHash = (Get-FileHash $Dll -Algorithm SHA256).Hash
    Info ('dll   ' + (Get-Item $Dll).LastWriteTime + '  ' + $newHash.Substring(0, 16) + '...')
    # Only a range that touched COMPILED SOURCE must change the bytes. PR #59 itself changed only
    # tools/ and docs/, and the first version of this step called that the 23:20 failure.
    $compiled = @((Invoke-Git $R @('diff','--name-only',($baseHead + '..HEAD'),'--',$script:ProjectDir)).Lines | Where-Object { $_ })
    if ($newHash -eq $baseDllHash) {
        if ($compiled.Count -eq 0) {
            Ok ('byte-identical, and the range touched nothing under ' + $script:ProjectDir + ' - expected')
            Info ('(the range changed ' + ((Invoke-Git $R @('diff','--name-only',($baseHead + '..HEAD'))).Lines.Count) + ' file(s), none of them compiled)')
        }
        elseif ($SkipBuild) {
            # A DLL that still has the baseline's bytes was not built from the pulled tree: the
            # baseline is taken before the pull (step 3), by this run or by the one it resumes. There
            # is no build log to read for a skipped CoreCompile, and calling it "the 23:20 failure"
            # would be a diagnosis of a build that never ran.
            # The remedy is THIS SCRIPT again, with -SkipBuild. The first version ended it with
            # -Verify. After this stop step 16 had not run, -Verify clears nothing, and a re-run on a
            # baseline taken after the pull found no icon change to clear it for. Measured: an
            # incoming mbiXaddin/UI/*.cs and an existing Cache\Renders\a.png; after the stop, -Verify
            # and a re-run, a.png was still there. The re-run this names proves the DLL moved against
            # the KEPT baseline, and so reaches step 16 with the range that pulled those files.
            Die 'The pull brought compiled changes and -SkipBuild skipped the build: build now in Visual Studio, then run this script again with -SkipBuild.' ($compiled.Count.ToString() + ' compiled file(s) came in and the DLL still has the bytes it had before the pull, so it does not contain them. The tree is proven and the pull is done; only the build is missing. This run stops short of clearing the render cache (step 16), and -Verify does not clear it either: the re-run does both.')
        }
        else {
            Die 'the DLL is BYTE-IDENTICAL to the one from before the pull.' ($compiled.Count.ToString() + ' compiled file(s) changed and the compiler produced the same bytes: it did not compile them. This is the 23:20 failure. Check the build log for a skipped CoreCompile.')
        }
    }
    else { Ok 'the DLL changed' }

    # The page of the web window is in a DLL of its own, and the proofs beside this one say nothing about it: a merge
    # that brings only a new page moves no byte of the add-in's DLL. So the page is read out of it and held against the
    # files of this tree, whoever built it.
    if (Select-String -LiteralPath $Csproj -Pattern 'mbi\.window\.web' -Quiet) {
        $webDll = Join-Path (Split-Path -Parent $Dll) 'mbi.window.web.dll'
        if (-not (Test-Path $webDll)) { Die ('no DLL at ' + $webDll) 'The add-in carries the web window and its DLL is not beside it. Build again.' }
        $web = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($webDll))
        foreach ($file in @(Get-ChildItem (Join-Path $R 'platform\mbi.window.web\page') -File)) {
            $stream = $web.GetManifestResourceStream('page/' + $file.Name)
            $same = $false
            if ($stream) {
                $held = New-Object IO.MemoryStream
                $stream.CopyTo($held)
                $same = [Convert]::ToBase64String($held.ToArray()) -ceq [Convert]::ToBase64String([IO.File]::ReadAllBytes($file.FullName))
            }
            if (-not $same) { Die ('the built web window holds another ' + $file.Name + ' than this tree.') 'Its DLL was not built from the pulled tree. Build now, in Visual Studio if you use -SkipBuild, then run this script again.' }
        }
        Ok 'the built web window holds the page of this tree'
    }

    # The second proof: against THIS run's own start (#483). The one above holds the DLL against
    # the kept baseline, from before the run that stopped. It cannot tell a DLL rebuilt after
    # that run from one built for what THIS run pulled. Measured before this proof existed: X.cs
    # pulled, then a stop here under -SkipBuild; the DLL rebuilt; Y.cs pushed; -SkipBuild again:
    # "OK the DLL changed", exit 0, the baseline file deleted, and "The build is in place" over a
    # DLL built before Y.cs arrived. So compiled source that came in since this run began must
    # have moved the bytes since then too. Where this run began at the baseline's HEAD - a first
    # run, or a resume from a stop before any pull - the range below is the one above, so this
    # proof is skipped.
    if ($runHead -ne $baseHead) {
        $compiledNow = @((Invoke-Git $R @('diff','--name-only',($runHead + '..HEAD'),'--',$script:ProjectDir)).Lines | Where-Object { $_ })
        if ($compiledNow.Count -gt 0 -and $newHash -eq $runDllHash) {
            if ($SkipBuild) {
                # The same remedy as above, and it holds here too: this stop leaves the baseline
                # file in place, so the re-run proves the DLL against the KEPT baseline, and the
                # proof above is what reaches step 16.
                Die 'The pull brought compiled changes and -SkipBuild skipped the build: build now in Visual Studio, then run this script again with -SkipBuild.' ($compiledNow.Count.ToString() + ' compiled file(s) came in during THIS run''s pull, and the DLL still has the bytes it had when this run began, so it does not contain them. The tree is proven and the pull is done; only the build is missing. This run stops short of clearing the render cache (step 16), and -Verify does not clear it either: the re-run does both.')
            }
            else {
                Die 'the DLL is BYTE-IDENTICAL to the one from before the pull.' ($compiledNow.Count.ToString() + ' compiled file(s) came in during THIS run''s pull and the compiler produced the same bytes it had when this run began: it did not compile them. This is the 23:20 failure. Check the build log for a skipped CoreCompile.')
            }
        }
        elseif ($compiledNow.Count -gt 0) { Ok ('and against where THIS run began: ' + $compiledNow.Count.ToString() + ' compiled file(s) came in since, and the DLL is not the one it began with') }
        else { Ok 'nothing compiled came in since this run began, so its own start has nothing more to prove' }
    }

    Step 'Re-fetch and re-assert - close the interval'
    $f2 = Invoke-Git $R @('fetch','origin','--quiet')
    # A failed fetch leaves @{u} where it was, so the count below would print 0 0 and prove nothing.
    if ($f2.Code -ne 0) { Die 'the re-fetch failed, so the run cannot prove no merge landed meanwhile' (Get-GitSaid $f2) }
    $lr2 = (Get-GitValue $R @('rev-list','--left-right','--count','HEAD...@{u}'))
    if ($lr2 -notmatch '^0\s+0$') {
        Die ('the upstream moved during the run: ' + $lr2) 'Re-run from the top. Nothing is broken - the build is simply one merge behind again.'
    }
    Ok 'still level with the upstream - no merge landed during the run'

    Step 'Caches that could mask a merged fix'
    $surface = @((Invoke-Git $R @('diff','--name-only',($baseHead + '..HEAD'),'--',($script:ProjectDir + '/Infrastructure/Icon'),($script:ProjectDir + '/UI'))).Lines | Where-Object { $_ })
    $renders = Get-MbixLocalPath $script:MbixRenderCacheLeaf
    if ($surface.Count -eq 0) { Ok 'nothing in the icon/ribbon surface changed - no cache to clear' }
    elseif (-not (Test-Path $renders)) { Ok ('the icon/ribbon surface changed but there is no render cache at ' + $renders) }
    else {
        Info ([string]$surface.Count + ' file(s) in the icon/ribbon surface changed')
        Note 'The render cache is keyed on the icon manifest version, NOT the build (#63), so a merged'
        Note 'icon fix can be masked by bitmaps rendered from the old code.'
        Remove-Item $renders -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path $renders) {
            Note ('could not clear ' + $renders + ' - clear it by hand before trusting an icon change')
        }
        else { Ok 'render cache cleared (it regenerates on the next start)' }
    }

    # baselineRun names the run whose baseline file is on disk. Written only here, where the run
    # finishes: the next run reads it to tell a stopped run's file from one this run failed to delete.
    @{
        startedAt    = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
        checkout     = $R
        baselineRun  = $baseRun
        baselineHead = $baseHead
        head         = (Get-GitValue $R @('rev-parse','HEAD'))
        merge        = $Merge
        dllTime      = (Get-Item $Dll).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')
        dllSha256    = $newHash
    } | ConvertTo-Json | Out-File -FilePath $StateFile -Encoding ascii

    Write-Host ''
    # The baseline file's job ends here and only here. A run that got this far leaves nothing for the
    # next one to resume from; one that stopped anywhere above leaves the file, and its values.
    # Should this deletion fail, the state file just written names the run, and the next run records
    # a new baseline rather than resume one whose pull is already built.
    Remove-Item $BaselineFile -Force -ErrorAction SilentlyContinue
    if (Test-Path $BaselineFile) {
        Note ('could not delete ' + $BaselineFile + ' - the next run will not resume it, but delete it by hand.')
    }
    # Without -Merge nothing above looked for any particular commit (step 9 said so), so the last
    # line may claim only what step 15 proved: level with origin/main.
    if ($Merge) { Write-Host '  The build is in place and proven to contain the merge.' -ForegroundColor Green }
    else { Write-Host '  The build is in place and level with origin/main.' -ForegroundColor Green }
    Write-Host '  Two things left, and neither can be done for you:' -ForegroundColor Cyan
    Write-Host ''
    Write-Host '    1.  Open Excel ONCE and let the add-in finish loading.'
    Write-Host '    2.  Then run:'
    Write-Host ''
    Write-Host ('        powershell.exe -ExecutionPolicy Bypass -File ' + (Join-Path $Tools 'after-merge.ps1') + ' -Verify') -ForegroundColor White
    Write-Host ''
    Write-Host '  That reads what Excel actually loaded and dates the session against this build.' -ForegroundColor DarkGray
    Write-Host ''
}
catch {
    $msg = [string]$_.Exception.Message
    if ($msg.StartsWith('MBIXSTOP')) {
        $parts = $msg.Split("`n")
        Write-Host ''
        Write-Host ('      STOP  ' + $parts[1]) -ForegroundColor Red
        # The fix is everything after the first line, newlines included. git's failures run to
        # several lines, and the first is often the least specific: a refused fast-forward opens with
        # "hint: Diverging branches can't be fast-forwarded" and says what to do only further down.
        # The first version printed that one line and dropped the rest.
        if ($parts.Count -gt 2 -and $parts[2]) {
            Write-Host ('      fix   ' + ($parts[2..($parts.Count - 1)] -join ("`n            "))) -ForegroundColor Yellow
        }
    }
    else {
        Write-Host ''
        Write-Host ('      UNEXPECTED FAILURE: ' + $msg) -ForegroundColor Red
        Write-Host ('      at ' + $_.InvocationInfo.ScriptLineNumber) -ForegroundColor DarkGray
    }
    Write-Host ''
    Write-Host '      Nothing further ran. The chain is ordered, so continuing past this would' -ForegroundColor Yellow
    Write-Host '      produce a build you cannot trust rather than no build at all.' -ForegroundColor Yellow
    $exitCode = 1
}
finally {
    # The signing override is restored on EVERY exit path, including the unexpected ones.
    Restore-Park
}

Write-Host ''
exit $exitCode
