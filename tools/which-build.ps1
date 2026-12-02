# which-build.ps1 -- answer "which build is Excel actually running?" from evidence, not from memory.
#
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1 -Baseline 34f5972
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1 "a literal my change added"
#
# Markers are bare quoted arguments, space-separated, with no -Marker name. Prefer -Baseline: it
# harvests its own, and a literal typed into a command is in the baseline by the next run, which turns
# the one unfoolable check into an unfailable one.
#
# WHY THIS EXISTS
# The add-in does not record which build it is (issue #57), and AssemblyFileVersion is hand-edited per
# release (Directory.Build.props:31 says so), so it reads the SAME on both sides of every fix. On
# 2026-12-01 four Excel sessions started after three fixes had merged and all four loaded a DLL built
# 1h40m earlier; every one logged "Up to date (v1.0.1.78)".
#
# Five checks, strongest LAST:
#   1. the registration  - WHERE Excel loads from, and whether Office has demoted or disabled it
#   2. the binary        - WHEN it was produced, against the UPSTREAM's commits (it fetches first)
#   3. the markers       - WHETHER a literal the change introduced is in the built binary
#   4. the shadow copy   - WHETHER the bytes Excel actually loaded are byte-identical to that binary
#   5. the log           - WHETHER the session that logged was started after the build
#
# A CHECK THAT CANNOT RUN IS NOT A PASS. The merge gate on this file found the opposite: with four of
# five checks silent and the add-in disabled, it still printed "Nothing above contradicts..." and
# exited 0. Every "could not check" now records UNKNOWN, prints under its own heading, and the script
# exits non-zero unless checks 1, 4 and 5 all actually ran.
#
# ASCII-only: a .ps1 without a BOM is read as ANSI by Windows PowerShell, and non-ASCII inside a
# string literal turns into mojibake that breaks the parser with misleading errors.

[CmdletBinding()]
param(
    [Parameter(Position = 0, ValueFromRemainingArguments = $true)]
    [string[]]$Marker,

    # A commit - usually the HEAD you had before the pull. Markers are harvested from <Baseline>..HEAD.
    [string]$Baseline,

    # Skip the fetch. Only for an offline machine, and it downgrades check 2 to UNKNOWN.
    [switch]$NoFetch
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '_mbix.ps1')

$script:Bad = @()
$script:Unknown = @()
$script:Ran = @{}

function Write-Head([string]$t) { Write-Host ''; Write-Host ('  ' + $t) -ForegroundColor Cyan }
function Write-Row([string]$k, $v) { Write-Host ('    {0,-15} {1}' -f $k, $v) }
function Write-Bad([string]$t) { Write-Host ('    ' + $t) -ForegroundColor Red }
function Write-Warn([string]$t) { Write-Host ('    ' + $t) -ForegroundColor Yellow }
function Write-Good([string]$t) { Write-Host ('    ' + $t) -ForegroundColor Green }
function Add-Bad([string]$t) { $script:Bad += $t }
function Add-Unknown([string]$t) { $script:Unknown += $t; Write-Warn ('CANNOT CHECK: ' + $t) }
function Set-Ran([string]$check) { $script:Ran[$check] = $true }

# A .NET assembly keeps its string literals as UTF-16 in the metadata user-string heap. That heap is
# NOT guaranteed to start at an even byte offset, and Encoding.Unicode.GetString decodes only one
# parity - so decoding from offset 0 alone reports a PRESENT literal as ABSENT. Try both.
function Test-Literal([byte[]]$bytes, [string]$needle) {
    if ([System.Text.Encoding]::Unicode.GetString($bytes).Contains($needle)) { return $true }
    if ($bytes.Length -lt 2) { return $false }
    return [System.Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1).Contains($needle)
}

# ---------------------------------------------------------------- 1. the registration

Write-Head '1. What Excel is told to load'

$r = Get-MbixRegistration
if (-not $r) {
    Write-Bad 'Excel has NO mbiXaddin registration. Run tools\use-addin.ps1 -Dev.'
    Write-Host ''
    exit 1
}

Write-Row 'Manifest' $r.Manifest

$behaviour = switch ([int]$r.LoadBehavior) {
    3 { '  (loads at startup)' }
    2 { '  (DEMOTED - the last load FAILED)' }
    0 { '  (disabled)' }
    1 { '  (not loaded at startup)' }
    default { '  (unexpected)' }
}
Write-Row 'LoadBehavior' ([string]$r.LoadBehavior + $behaviour)

# Anything but 3 is a contradiction, not a note: Excel is not loading the add-in at startup, so
# whatever is built is beside the point.
if ([int]$r.LoadBehavior -ne 3) {
    if ([int]$r.LoadBehavior -eq 2) {
        Write-Bad 'A 2 means Office tried to load the add-in and the load FAILED. That is a STOP.'
        Write-Warn 'use-addin.ps1 -Repair only lets Excel try again; it fixes nothing. To see WHY it failed,'
        Write-Warn 'set $env:VSTO_SUPPRESSDISPLAYALERTS=0 and $env:VSTO_LOGALERTS=1 in a PowerShell window,'
        Write-Warn 'launch Excel FROM that window so it inherits them, and read the .log beside the .vsto.'
        Add-Bad 'LoadBehavior is 2 - the last load failed'
    }
    else {
        Write-Bad 'Excel is not set to load this add-in at startup.'
        Add-Bad ('LoadBehavior is ' + $r.LoadBehavior + ', not 3')
    }
}

# Excel's own refusal path, separate from LoadBehavior. Office leaves the key behind EMPTY once an
# item is re-enabled, so the key's existence proves nothing - count the entries.
$disabled = Get-MbixDisabledItems
if ($disabled.Count -eq 0) { Write-Row 'Disabled Items' 'no such key for any Office version' }
else {
    foreach ($d in $disabled) {
        if ($d.Count -eq 0) { Write-Row 'Disabled Items' ('Office ' + $d.Version + ': key present but EMPTY - nothing disabled') }
        else {
            Write-Bad ('Office ' + $d.Version + ' has ' + $d.Count + ' disabled item(s): ' + ($d.Names -join ', '))
            Write-Warn 'A disabled add-in looks exactly like an old build still running. Clear it in'
            Write-Warn 'File > Options > Add-ins > Manage: Disabled Items.'
            Add-Bad ('Excel ' + $d.Version + ' has ' + $d.Count + ' disabled item(s)')
        }
    }
}

if (-not $r.VstoPath -or -not (Test-Path $r.VstoPath)) {
    Write-Bad ('TARGET MISSING: ' + $r.VstoPath)
    Write-Warn 'The registration points at a file that is not there. Build, or run use-addin.ps1 -Dev.'
    Write-Host ''
    exit 1
}

Write-Row 'loads from' $r.BinDir

# REFUSE rather than guess. With no checkout behind the registration there is no commit history to
# compare against, and falling back to the checkout holding this script compares two unrelated things
# while printing an authoritative-looking answer.
if (-not $r.IsDevBuild) {
    Write-Bad 'That is not a checkout build folder, so this is not a development build.'
    Write-Warn 'An installed release loads from the ClickOnce store and has no commit history here to'
    Write-Warn 'compare against. This script would otherwise fall back to the checkout holding itself'
    Write-Warn 'and compare an unrelated repository - the exact lie it exists to prevent.'
    Write-Warn 'For a released build, read the version the Update lane logs instead.'
    Write-Host ''
    exit 1
}
Set-Ran 'registration'

$thisRepo = Split-Path -Parent $PSScriptRoot
if ($r.Checkout.TrimEnd('\') -ne $thisRepo.TrimEnd('\')) {
    Write-Warn 'Excel loads from a DIFFERENT checkout than the one holding this script:'
    Write-Warn ('  Excel : ' + $r.Checkout)
    Write-Warn ('  here  : ' + $thisRepo)
    Write-Warn 'Building here will NOT change what Excel runs. Build in the checkout above.'
}
if ($r.BinDir -match '\\\.claude\\worktrees\\') {
    Write-Warn 'That path is a git worktree. Building a worktree is fine - just know which one it is.'
}

# The bootstrap literals, checked against the C# that owns them.
foreach ($d in (Test-MbixLiterals -Checkout $r.Checkout)) { Write-Bad $d; Add-Bad $d }

# ---------------------------------------------------------------- 2. the binary, against the upstream

Write-Head '2. The binary that is built'

if (-not (Test-Path $r.DllPath)) {
    Write-Bad ('mbiXaddin.dll is not beside the manifest: ' + $r.DllPath)
    Write-Host ''
    exit 1
}

$dll = Get-Item $r.DllPath
$dllHash = (Get-FileHash $r.DllPath -Algorithm SHA256).Hash
Write-Row 'dll' $dll.FullName
Write-Row 'built' $dll.LastWriteTime
Write-Row 'FileVersion' ($dll.VersionInfo.FileVersion + '   (hand-edited per release - it does NOT identify a build)')
Write-Row 'SHA256' $dllHash

# The .vsto is restamped by manifest generation whether or not anything compiled, so it is NEWER than
# the DLL after every build - which is why its being newer is not on its own a finding. It only
# matters when the gap is large enough to mean two different build runs.
$gap = ((Get-Item $r.VstoPath).LastWriteTime - $dll.LastWriteTime).TotalMinutes
if ($gap -gt 2) {
    Write-Warn ('The .vsto manifest is ' + [math]::Round($gap) + ' minutes newer than the DLL.')
    Write-Warn 'Manifest generation runs independently of the compile, so a build that found nothing to'
    Write-Warn 'recompile still restamps the manifest. That gap means two separate build runs, and the'
    Write-Warn 'later one did not recompile. On 2026-12-01 this gap was 123 minutes.'
}

$repo = $r.Checkout
if ($NoFetch) {
    Add-Unknown 'the upstream comparison - fetch skipped (-NoFetch), so origin/main may be days old'
}
else {
    $f = Invoke-Git $repo @('fetch','origin','--quiet')
    if ($f.Code -ne 0) {
        Add-Unknown ('git fetch failed, so the upstream comparison is against a possibly stale ref: ' + (Get-GitSaid $f))
    }
}

$branch = Get-GitValue $repo @('rev-parse','--abbrev-ref','HEAD')
$head = Get-GitValue $repo @('rev-parse','--short','HEAD')
$headDate = Get-GitValue $repo @('log','-1','--date=iso','--format=%ad')
Write-Row 'checkout HEAD' ($branch + '  ' + $head + '  ' + $headDate)

if ($branch -eq 'HEAD') {
    Write-Bad 'DETACHED HEAD. This build may be right while the branch is not, so the next checkout'
    Write-Bad 'silently reverts the whole tree. Get back on a branch before trusting this.'
    Add-Bad 'the checkout is on a detached HEAD'
}

$compare = 'HEAD'
$upstream = Get-GitValue $repo @('rev-parse','--abbrev-ref','@{u}')
if (-not $upstream) {
    Add-Unknown 'whether the checkout is current - this branch has no upstream'
}
else {
    $behind = Get-GitValue $repo @('rev-list','--count','HEAD..@{u}')
    $ahead = Get-GitValue $repo @('rev-list','--count','@{u}..HEAD')
    if ([int]$behind -gt 0) {
        $compare = '@{u}'
        Write-Bad ('This checkout is ' + $behind + ' commit(s) BEHIND ' + $upstream + '.')
        Write-Warn 'Nothing merged in those commits can be in any build made here.'
        Add-Bad ('the checkout is ' + $behind + ' commits behind ' + $upstream)
    }
    else {
        if ([int]$ahead -gt 0) {
            Write-Warn ('This checkout is ' + $ahead + ' commit(s) AHEAD of ' + $upstream + ' - main should')
            Write-Warn 'carry no local commits. Check what they are before trusting a build.'
        }
        Write-Row 'upstream' ($upstream + '  up to date')
    }
}

$stamp = $dll.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')
$nl = Invoke-Git $repo @('log','--format=%h %ad %s','--date=short',('--since=' + $stamp),$compare)
if ($nl.Code -ne 0) { Add-Unknown ('could not list commits newer than the build: ' + (Get-GitSaid $nl)) }
elseif ($nl.Lines.Count -gt 0 -and $nl.Out -ne '') {
    Write-Bad ([string]$nl.Lines.Count + ' commit(s) in ' + $compare + ' are NEWER than the built DLL - not in it:')
    $nl.Lines | Select-Object -First 8 | ForEach-Object { Write-Host ('      ' + $_) -ForegroundColor DarkGray }
    if ($nl.Lines.Count -gt 8) { Write-Host ('      ... and ' + ($nl.Lines.Count - 8) + ' more') -ForegroundColor DarkGray }
    Add-Bad ([string]$nl.Lines.Count + ' commits are newer than the built DLL')
}
else { Write-Good ('No commit in ' + $compare + ' is newer than the built DLL.') }

# ---------------------------------------------------------------- the harvest

$addedFiles = @()
$requiredMarkers = @()
if ($Baseline) {
    if ($Marker -and $Marker.Count -gt 0) {
        Write-Warn ('-Baseline given as well as ' + $Marker.Count + ' literal(s); both are used.')
    }

    # mbiXaddin only. A literal added under tests/ is compiled into a TEST assembly and is not in
    # mbiXaddin.dll, so harvesting it produces a guaranteed ABSENT that means nothing.
    $ns = Invoke-Git $repo @('diff','--name-status',($Baseline + '..HEAD'),'--','mbiXaddin/*.cs')
    if ($ns.Code -ne 0) { Add-Unknown ('could not read the range ' + $Baseline + '..HEAD: ' + (Get-GitSaid $ns)) }
    else {
        $addedFiles = @($ns.Lines | Where-Object { $_ -match '^A' } | ForEach-Object { ($_ -split "`t")[-1] })

        $dr = Invoke-Git $repo @('diff',($Baseline + '..HEAD'),'--','mbiXaddin/*.cs')
        $harvested = @()
        foreach ($line in $dr.Lines) {
            if (-not $line.StartsWith('+') -or $line.StartsWith('+++')) { continue }
            # Drop comment lines. A quoted PHRASE inside a doc comment looks exactly like a string
            # literal to a regex and is not in the binary at all - measured: "works only after a
            # restart" appears only in /// comments and produced a false ABSENT on a correct build.
            $body = $line.Substring(1).TrimStart()
            if ($body.StartsWith('//') -or $body.StartsWith('*') -or $body.StartsWith('/*')) { continue }
            foreach ($m in [regex]::Matches($line, '"([A-Za-z][^"{}\\]{19,69})"')) {
                $harvested += $m.Groups[1].Value
            }
        }
        $harvested = @($harvested | Select-Object -Unique)

        # A harvested literal is only evidence if it is NEW. The gate measured 12 of 16 harvested from
        # a real range as already present at the baseline, which makes them controls, not markers.
        $fresh = @()
        foreach ($h in $harvested) {
            $hit = Invoke-Git $repo @('grep','-F','-q','-e', $h, $Baseline,'--','mbiXaddin/*.cs')
            if ($hit.Code -ne 0) { $fresh += $h }
        }
        Write-Row 'markers' ([string]$harvested.Count + ' harvested from ' + $Baseline + '..HEAD, ' +
            $fresh.Count + ' of them new')

        # An added .cs file is only compiled if the csproj gained its <Compile Include> too. That is
        # the failure the previous version warned about and then excused, so a marker from an added
        # file is REQUIRED evidence and its absence is a verdict.
        if ($addedFiles.Count -gt 0) {
            Write-Warn ('That range ADDS ' + $addedFiles.Count + ' .cs file(s) under mbiXaddin. A legacy csproj')
            Write-Warn 'lists every <Compile Include> explicitly, so an added file is compiled only if the'
            Write-Warn 'csproj change came with it:'
            $addedFiles | ForEach-Object { Write-Host ('      ' + $_) -ForegroundColor DarkGray }
            # The decisive check for an added file needs no marker at all: does the csproj list it?
            # A file with no string literals - a pure policy class, say - can never be proven by a
            # marker search, and this settles it directly.
            $csprojPath = Join-Path $r.Checkout ($script:MbixStorageKeyLiteral + '\' + $script:MbixStorageKeyLiteral + '.csproj')
            if (Test-Path $csprojPath) {
                $csproj = Get-Content $csprojPath -Raw
                foreach ($af in $addedFiles) {
                    # The csproj spells paths relative to the project, with backslashes.
                    $rel = ($af -replace '^mbiXaddin/', '') -replace '/', '\'
                    if ($csproj -match ('<Compile\s+Include\s*=\s*"' + [regex]::Escape($rel) + '"')) {
                        Write-Good ('listed in the csproj  ' + $rel)
                    }
                    else {
                        Write-Bad ('NOT listed in the csproj  ' + $rel)
                        Write-Warn 'A legacy csproj compiles only what it lists, so this file is in the repository'
                        Write-Warn 'and not in the assembly. It compiles cleanly and does nothing.'
                        Add-Bad ($rel + ' is not in mbiXaddin.csproj, so it was never compiled')
                    }
                }
            }
            else { Add-Unknown ('whether the added files are compiled - could not read ' + $csprojPath) }

            foreach ($af in $addedFiles) {
                $blob = Invoke-Git $repo @('show',('HEAD:' + $af))
                $got = $null
                if ($blob.Code -eq 0) {
                    foreach ($line in $blob.Lines) {
                        $b = $line.TrimStart()
                        if ($b.StartsWith('//') -or $b.StartsWith('*') -or $b.StartsWith('/*')) { continue }
                        $mm = [regex]::Match($line, '"([A-Za-z][^"{}\\]{19,69})"')
                        if ($mm.Success) { $got = $mm.Groups[1].Value; break }
                    }
                }
                if ($got) { $requiredMarkers += $got }
                else { Add-Unknown ('whether ' + $af + ' was compiled - it holds no usable string literal') }
            }
        }

        if ($fresh.Count -eq 0 -and $requiredMarkers.Count -eq 0) {
            Add-Unknown ('whether the range ' + $Baseline + '..HEAD is in the binary - it added no usable new literal')
        }
        $Marker = @($Marker) + @($fresh | Select-Object -First 3) + @($requiredMarkers)
        $Marker = @($Marker | Where-Object { $_ } | Select-Object -Unique)
    }
}

# ---------------------------------------------------------------- 3. the markers

Write-Head '3. Is the change in the built binary'

$bytes = [System.IO.File]::ReadAllBytes($r.DllPath)
$controlOk = Test-Literal $bytes $script:MbixSessionMarker
if ($controlOk) { Write-Good ('control  PRESENT  "' + $script:MbixSessionMarker + '"') }
else {
    Write-Bad ('control  ABSENT   "' + $script:MbixSessionMarker + '"')
    Write-Bad 'The control marker must be in EVERY build. Its absence means the SEARCH is broken, so'
    Write-Bad 'every ABSENT below is worthless. Do not read them.'
    Add-Bad 'the control marker is absent - the search itself is broken'
}

if (-not $Marker -or $Marker.Count -eq 0) {
    Add-Unknown 'whether any change is in the binary - no marker was given or harvested'
}
else {
    $present = 0
    $absent = @()
    foreach ($m in $Marker) {
        if (Test-Literal $bytes $m) { Write-Good ('PRESENT  ' + $m); $present++ }
        else { Write-Bad ('ABSENT   ' + $m); $absent += $m }
    }

    # A marker taken from a file the range ADDED is required evidence: its absence means that file was
    # not compiled, which is exactly the defect the warning above describes.
    $absentRequired = @($absent | Where-Object { $requiredMarkers -contains $_ })
    if ($absentRequired.Count -gt 0) {
        Write-Bad 'A marker from a file this range ADDED is absent. That file was not compiled - check'
        Write-Bad 'that mbiXaddin.csproj gained its <Compile Include> entry.'
        Add-Bad ([string]$absentRequired.Count + ' added file(s) were not compiled into the binary')
    }

    $absentOther = @($absent | Where-Object { $requiredMarkers -notcontains $_ })
    if ($absentOther.Count -gt 0 -and $present -gt 0) {
        Write-Warn ([string]$absentOther.Count + ' other marker(s) are absent while ' + $present + ' are present, so')
        Write-Warn 'those literals are probably not in the binary AS WRITTEN - comment text or an'
        Write-Warn 'interpolated fragment. Not conclusive either way, so it is recorded as unchecked.'
        foreach ($a in $absentOther) { $script:Unknown += ('whether "' + $a + '" should be in the binary') }
    }
    elseif ($absentOther.Count -gt 0 -and $controlOk) {
        Add-Bad 'every marker from the change is absent while the control is present'
    }
}

# ---------------------------------------------------------------- 4. what Excel actually loaded

Write-Head '4. The bytes Excel actually loaded'

# |vstolocal loads the solution in place rather than through the ClickOnce store, but the CLR still
# shadow-copies the assembly into the Fusion download cache. One entry per build Excel has loaded, so
# this folder is a history of what ran - and a hash match against bin\Debug is the only check here
# that speaks about the running process rather than about files on disk.
$dl3 = Join-Path $env:LOCALAPPDATA 'assembly\dl3'
if (-not (Test-Path $dl3)) {
    Add-Unknown 'what Excel loaded - there is no Fusion download cache, so the add-in has never loaded here'
}
else {
    $copies = @(Get-ChildItem $dl3 -Recurse -Filter 'mbiXaddin.dll' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending)
    if ($copies.Count -eq 0) {
        Add-Unknown 'what Excel loaded - the cache holds no copy of this add-in yet'
    }
    else {
        Set-Ran 'loaded'
        Write-Row 'copies' ([string]$copies.Count + ' build(s) of this add-in have been loaded here')
        $i = 0
        $newestMatches = $false
        foreach ($c in $copies) {
            $h = (Get-FileHash $c.FullName -Algorithm SHA256).Hash
            $match = ($h -eq $dllHash)
            if ($i -eq 0) { $newestMatches = $match }
            $tag = if ($match) { 'MATCHES the built DLL' } else { 'a different build' }
            Write-Host ('      ' + $c.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss') + '   ' + $tag) -ForegroundColor $(if ($match) { 'Green' } else { 'DarkGray' })
            $i++
        }
        if ($newestMatches) { Write-Good 'The newest loaded copy is byte-identical to the built DLL.' }
        else {
            Write-Bad 'The newest copy Excel loaded is NOT the DLL that is built now.'
            Write-Warn 'Close EVERY Excel window and reopen - a process loads the assembly once, so a'
            Write-Warn 'reopened workbook in a live Excel keeps the old code.'
            Add-Bad 'the newest loaded copy is not the current build'
        }
        Write-Warn 'Note: a copy timestamp follows its SOURCE file, and Fusion recycles directory slots,'
        Write-Warn 'so neither it nor CreationTime says WHEN the load happened. Check 5 dates the session.'
    }
}

# ---------------------------------------------------------------- 5. the log, dated against the build

Write-Head '5. Was the session that logged started after the build'

$logsDir = Get-MbixLocalPath 'Logs'
Write-Row 'folder' $logsDir
if (-not (Test-Path $logsDir)) {
    Add-Unknown 'when the last session started - there is no Logs folder'
}
else {
    $log = Get-ChildItem $logsDir -Filter ($script:MbixStorageKeyLiteral + '_*.log') -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $log) { Add-Unknown 'when the last session started - there is no log file' }
    else {
        Write-Row 'newest log' ($log.Name + '   ' + [math]::Round($log.Length / 1MB, 2) + ' MB')
        $starts = @(Select-String -Path $log.FullName -SimpleMatch -Pattern 'Core Orchestration: Starting' -ErrorAction SilentlyContinue)
        if ($starts.Count -eq 0) { Add-Unknown 'when the last session started - that log holds no session-start line' }
        else {
            $last = $starts[-1].Line
            Write-Row 'sessions' ([string]$starts.Count + ' in that file, last started ' + $last.Substring(0, [Math]::Min(14, $last.Length)))
            $day = $null
            if ($log.Name -match '_(\d{8})\.log$') { $day = [datetime]::ParseExact($Matches[1], 'yyyyMMdd', $null) }
            if (-not $day) {
                Add-Unknown ('when that session started - the log name ' + $log.Name + ' carries no yyyyMMdd date')
            }
            elseif ($last -notmatch '^\[(\d{2}):(\d{2}):(\d{2})') {
                Add-Unknown 'when that session started - the session-start line carries no [HH:mm:ss] stamp'
            }
            else {
                $started = $day.AddHours([int]$Matches[1]).AddMinutes([int]$Matches[2]).AddSeconds([int]$Matches[3])
                Set-Ran 'session'
                if ($started -gt $dll.LastWriteTime) {
                    Write-Good ('That session started AFTER the build (' + $started.ToString('HH:mm:ss') + ' > ' + $dll.LastWriteTime.ToString('HH:mm:ss') + ').')
                }
                else {
                    Write-Bad ('That session started BEFORE the build (' + $started.ToString('yyyy-MM-dd HH:mm:ss') + ' < ' + $dll.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss') + ').')
                    Write-Warn 'Nothing in it says anything about the current build. Reopen Excel first.'
                    Add-Bad 'the last logged session predates the build'
                }
            }
        }
        Write-Warn 'That start time is the ONLY build-relevant fact in the log. The version it prints is'
        Write-Warn 'hand-edited per release and reads the same on both sides of every fix.'
    }
}

# ---------------------------------------------------------------- the verdict

Write-Head 'Verdict'

$required = @('registration', 'loaded', 'session')
$missing = @($required | Where-Object { -not $script:Ran[$_] })

if ($script:Unknown.Count -gt 0) {
    Write-Warn 'Could not check:'
    foreach ($u in $script:Unknown) { Write-Host ('      - ' + $u) -ForegroundColor Yellow }
}

if ($script:Bad.Count -gt 0) {
    foreach ($b in $script:Bad) { Write-Bad ('BAD: ' + $b) }
    Write-Host ''
    Write-Warn 'Excel is NOT confirmed to be running the current build. Fix the lines above in order -'
    Write-Warn 'they are listed in the order the chain runs, so the first one is the real cause.'
    Write-Host ''
    exit 1
}

if ($missing.Count -gt 0) {
    Write-Bad ('NOT PROVEN: ' + ($missing -join ', ') + ' could not be checked.')
    Write-Warn 'Nothing contradicts "Excel is running the current build", but the checks that would'
    Write-Warn 'have confirmed it did not run. An absence of evidence is not a pass.'
    Write-Host ''
    exit 1
}

Write-Good 'Checks 1, 4 and 5 all ran, and nothing contradicts "Excel is running the current build".'
Write-Warn 'This is a reading of one moment. bin\Debug and the registration are shared mutable state'
Write-Warn 'that Excel re-reads at every start, so it is not a standing guarantee. Issue #57 is what'
Write-Warn 'turns it into one: the add-in logging its own identity at every startup.'
Write-Host ''
exit 0
