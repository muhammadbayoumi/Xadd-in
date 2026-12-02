# which-build.ps1 -- answer "which build is Excel actually running?" from evidence, not from memory.
#
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1 -Baseline 34f5972
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1 "a literal my change added"
#
# Markers are bare quoted arguments, space-separated, with no -Marker name. A marker you TYPE is
# required: each one absent is a failure. Prefer -Baseline, which harvests its own - a literal typed
# into a command is in the baseline by the next run, which turns the check into one that cannot fail.
#
# WHY THIS EXISTS
# The add-in does not record which build it is (issue #57), and AssemblyFileVersion is hand-edited per
# release (Directory.Build.props:31 says so), so it reads the SAME on both sides of every fix. On
# 2026-12-01 four Excel sessions started after three fixes had merged and all four loaded a DLL built
# 1h40m earlier; every one logged "Up to date (v1.0.1.78)".
#
# Five checks, strongest LAST:
#   1. the registration  - WHERE Excel loads from, and whether Office has demoted or disabled it
#   2. the tree          - whether any compile input the csproj lists CHANGED ON DISK after the DLL
#                          was built, and whether the checkout is behind its upstream (it fetches first)
#   3. the markers       - WHETHER a literal the change introduced is in the built binary
#   4. the shadow copy   - WHETHER the bytes Excel loaded are byte-identical to that binary
#   5. the log           - WHETHER the session that logged was started after the build
#
# A CHECK THAT CANNOT RUN IS NOT A PASS. Every "could not check" records UNKNOWN, prints under its own
# heading, and the script exits non-zero unless checks 1, 2, 4 and 5 all actually ran - and check 3
# too, whenever there was a marker to test.
#
# ASCII-only: a .ps1 without a BOM is read as ANSI by Windows PowerShell, and non-ASCII inside a
# string literal turns into mojibake that breaks the parser with misleading errors.

[CmdletBinding()]
param(
    [Parameter(Position = 0, ValueFromRemainingArguments = $true)]
    [string[]]$Marker,

    # A commit - usually the HEAD you had before the pull. Markers are harvested from <Baseline>..HEAD.
    [string]$Baseline,

    # Skip the fetch. Only for an offline machine; the upstream comparison then records UNKNOWN.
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

# The first string literal on a CODE line, or $null. Skips whole-line comments, lines that start with
# an attribute (an attribute argument is stored as UTF-8 in the blob heap, never in the UTF-16 heap
# Test-Literal searches - and [SuppressMessage] is not emitted at all), and anything after a trailing
# `//`. Each of those produced a marker that cannot be in the binary, which then read as a defect.
function Get-CodeLiteral([string]$line) {
    $b = $line.TrimStart()
    if ($b.StartsWith('//') -or $b.StartsWith('*') -or $b.StartsWith('/*') -or $b.StartsWith('[')) { return $null }
    $cut = $line.IndexOf('//')
    if ($cut -ge 0) { $line = $line.Substring(0, $cut) }
    $m = [regex]::Match($line, '"([A-Za-z][^"{}\\]{19,69})"')
    if ($m.Success) { return $m.Groups[1].Value }
    return $null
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

# Anything but 3 is a contradiction: Excel is not loading the add-in at startup.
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

# Excel's own refusal path. Only an entry that names THIS add-in is a verdict; other disabled items
# are reported and left alone.
$disabled = @(Get-MbixDisabledItems)
$mine = @($disabled | Where-Object { $_.Mine })
$others = @($disabled | Where-Object { -not $_.Mine })
if ($disabled.Count -eq 0) { Write-Row 'Disabled Items' 'none, for any Office version' }
if ($others.Count -gt 0) {
    Write-Row 'Disabled Items' ([string]$others.Count + ' entry(ies) for other items - not this add-in, left alone')
}
if ($mine.Count -gt 0) {
    Write-Bad ('Excel has DISABLED this add-in (' + (($mine | ForEach-Object { 'Office ' + $_.Version }) -join ', ') + ').')
    Write-Warn 'A disabled add-in looks exactly like an old build still running. Clear it in'
    Write-Warn 'File > Options > Add-ins > Manage: Disabled Items.'
    Add-Bad 'Excel has this add-in on its Disabled Items list'
}

if (-not $r.VstoPath -or -not (Test-Path $r.VstoPath)) {
    Write-Bad ('TARGET MISSING: ' + $r.VstoPath)
    Write-Warn 'The registration points at a file that is not there. Build, or run use-addin.ps1 -Dev.'
    Write-Host ''
    exit 1
}

Write-Row 'loads from' $r.BinDir

# REFUSE rather than guess. With no checkout behind the registration there is no history to compare
# against, and falling back to the checkout holding this script compares two unrelated things.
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

foreach ($d in (Test-MbixLiterals -Checkout $r.Checkout)) { Write-Bad $d; Add-Bad $d }

# ---------------------------------------------------------------- 2. the tree, against the build

Write-Head '2. The binary, against the tree it was built from'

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

$repo = $r.Checkout

# Did the tree change AFTER the build? This is the question, and it is answered by the files on disk,
# not by commit dates. A commit's date says when it was made UPSTREAM, not when it reached this
# checkout, so comparing the DLL with `git log --since` passed a DLL that was pulled over and never
# rebuilt whenever the merge was older than the build - the 2026-12-01 failure in a new shape. A pull or
# a checkout rewrites every changed file with the current time, and a commit touches no file, so a
# compile input newer than the DLL is the direct evidence of an unbuilt change.
#
# The csproj decides what reaches the DLL - its Compile, EmbeddedResource and Resource items - so it is
# the one source for what counts as a compile input. An extension list here re-decided that and got it
# wrong both ways: it counted <None> items like packages.config, whose change no incremental build
# picks up, and it read `git ls-files`, so it never saw a file the csproj lists that git does not track
# yet - Visual Studio's Add > Class puts a file in the csproj at once, and an edit to it after the
# build passed with exit 0. Both found by round 3.
$csprojFile = Join-Path $repo ($script:MbixStorageKeyLiteral + '\' + $script:MbixStorageKeyLiteral + '.csproj')
if (-not (Test-Path $csprojFile)) { Add-Unknown ('whether the tree changed after the build - there is no csproj at ' + $csprojFile) }
else {
    $projDir = Split-Path -Parent $csprojFile
    # -Encoding UTF8: the csproj carries no BOM, so Windows PowerShell would read it as ANSI and turn any
    # non-ASCII item name into mojibake that never matches a file on disk.
    $items = [regex]::Matches((Get-Content $csprojFile -Raw -Encoding UTF8), '<(?:Compile|EmbeddedResource|Resource)\s+Include\s*=\s*"([^"]+)"')
    $inputs = New-Object 'System.Collections.Generic.List[string]'
    $inputs.Add($csprojFile)
    foreach ($it in $items) {
        $rel = [System.Uri]::UnescapeDataString($it.Groups[1].Value.Replace('&amp;', '&'))
        $inputs.Add([System.IO.Path]::GetFullPath((Join-Path $projDir $rel)))
    }
    $newer = New-Object 'System.Collections.Generic.List[string]'
    $missing = 0
    foreach ($full in $inputs) {
        if (-not [System.IO.File]::Exists($full)) { $missing++; continue }
        if ([System.IO.File]::GetLastWriteTime($full) -gt $dll.LastWriteTime) {
            $shown = $full
            if ($full.StartsWith($repo, [System.StringComparison]::OrdinalIgnoreCase)) { $shown = $full.Substring($repo.Length).TrimStart('\') }
            $newer.Add($shown)
        }
    }
    Set-Ran 'tree'
    if ($missing -gt 0) {
        Write-Warn ([string]$missing + ' item(s) the csproj lists are not on disk, so the next build would fail on them.')
    }
    if ($newer.Count -gt 0) {
        Write-Bad ([string]$newer.Count + ' compile input(s) changed on disk AFTER the DLL was built - not in it:')
        $newer | Select-Object -First 8 | ForEach-Object { Write-Host ('      ' + $_) -ForegroundColor DarkGray }
        if ($newer.Count -gt 8) { Write-Host ('      ... and ' + ($newer.Count - 8) + ' more') -ForegroundColor DarkGray }
        Write-Warn 'A pull, a checkout or an edit happened after the build. Rebuild, then reopen Excel.'
        Add-Bad ([string]$newer.Count + ' compile inputs are newer than the built DLL')
    }
    else { Write-Good ('None of the ' + ($inputs.Count - $missing) + ' compile inputs the csproj lists changed after the build.') }
}

# And is the checkout itself current? Fetch first: every comparison below reads origin/main, which
# only a fetch moves. A fetch writes only remote-tracking refs and cannot touch the tree.
$canCompare = $true
if ($NoFetch) {
    Add-Unknown 'whether the checkout is behind its upstream - fetch skipped (-NoFetch)'
    $canCompare = $false
}
else {
    $f = Invoke-Git $repo @('fetch', 'origin', '--quiet')
    if ($f.Code -ne 0) {
        Add-Unknown ('whether the checkout is behind its upstream - git fetch failed: ' + (Get-GitSaid $f))
        $canCompare = $false
    }
}

$branch = Get-GitValue $repo @('rev-parse', '--abbrev-ref', 'HEAD')
$head = Get-GitValue $repo @('rev-parse', '--short', 'HEAD')
$headDate = Get-GitValue $repo @('log', '-1', '--date=iso', '--format=%ad')
Write-Row 'checkout HEAD' ($branch + '  ' + $head + '  ' + $headDate)

if ($branch -eq 'HEAD') {
    Write-Bad 'DETACHED HEAD. This build may be right while the branch is not, so the next checkout'
    Write-Bad 'silently reverts the whole tree. Get back on a branch before trusting this.'
    Add-Bad 'the checkout is on a detached HEAD'
}

$upstream = Get-GitValue $repo @('rev-parse', '--abbrev-ref', '@{u}')
if (-not $upstream) { Add-Unknown 'whether the checkout is current - this branch has no upstream' }
elseif ($canCompare) {
    $behind = Get-GitValue $repo @('rev-list', '--count', 'HEAD..@{u}')
    $ahead = Get-GitValue $repo @('rev-list', '--count', '@{u}..HEAD')
    if ([int]$behind -gt 0) {
        Write-Bad ('This checkout is ' + $behind + ' commit(s) BEHIND ' + $upstream + '.')
        Write-Warn 'Nothing merged in those commits can be in any build made here. Pull, then rebuild.'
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

# ---------------------------------------------------------------- the harvest

$userMarkers = @($Marker | Where-Object { $_ })
$freshMarkers = @()
$requiredMarkers = @()
$listedRequired = @()
$baselineOk = $false

if ($Baseline) {
    # An explicitly requested baseline that git cannot resolve is a FAILED check, not an empty range.
    # Before the fix that made git failures survivable this died with a non-zero exit; after it, the
    # same typo silently passed. Measured: `-Baseline deadbeef` printed "nothing contradicts", exit 0.
    $bc = Invoke-Git $repo @('rev-parse', '--verify', '--quiet', ($Baseline + '^{commit}'))
    if ($bc.Code -ne 0) {
        Write-Bad ('-Baseline ' + $Baseline + ' is not a commit in this checkout.')
        Add-Bad ('-Baseline ' + $Baseline + ' could not be resolved, so the check you asked for never ran')
    }
    else {
        $baselineOk = $true
        # mbiXaddin only. A literal added under tests/ is compiled into a TEST assembly.
        $ns = Invoke-Git $repo @('diff', '--name-status', ($Baseline + '..HEAD'), '--', 'mbiXaddin/*.cs')
        if ($ns.Code -ne 0) {
            Add-Bad ('could not read the range ' + $Baseline + '..HEAD: ' + (Get-GitSaid $ns))
            $baselineOk = $false
        }
        else {
            $addedFiles = @($ns.Lines | Where-Object { $_ -match '^A' } | ForEach-Object { ($_ -split "`t")[-1] })

            $dr = Invoke-Git $repo @('diff', ($Baseline + '..HEAD'), '--', 'mbiXaddin/*.cs')
            $harvested = New-Object 'System.Collections.Generic.List[string]'
            foreach ($line in $dr.Lines) {
                if (-not $line.StartsWith('+') -or $line.StartsWith('+++')) { continue }
                $lit = Get-CodeLiteral $line.Substring(1)
                if ($lit -and -not $harvested.Contains($lit)) { $harvested.Add($lit) }
            }

            # A harvested literal is evidence only if it is NEW at the baseline. Stop at three: only
            # three are used, and each git grep costs about a quarter of a second - a 159-commit range
            # measured 139 greps and 71.6 s when the loop ran to the end.
            foreach ($h in $harvested) {
                if ($freshMarkers.Count -ge 3) { break }
                $hit = Invoke-Git $repo @('grep', '-F', '-q', '-e', $h, $Baseline, '--', 'mbiXaddin/*.cs')
                if ($hit.Code -ne 0) { $freshMarkers += $h }
            }
            Write-Row 'markers' ([string]$harvested.Count + ' harvested from ' + $Baseline + '..HEAD; using ' +
                $freshMarkers.Count + ' that are new')

            # An added .cs file is compiled only if the csproj gained its <Compile Include>. The csproj
            # is the VERDICT for that: it needs no marker and settles it even for a file with no
            # string literal at all. A marker from an added file is supporting evidence only.
            if ($addedFiles.Count -gt 0) {
                Write-Warn ('That range ADDS ' + $addedFiles.Count + ' .cs file(s) under mbiXaddin:')
                $csprojPath = Join-Path $repo ($script:MbixStorageKeyLiteral + '\' + $script:MbixStorageKeyLiteral + '.csproj')
                $csproj = $null
                if (Test-Path $csprojPath) { $csproj = Get-Content $csprojPath -Raw -Encoding UTF8 }
                else { Add-Unknown ('whether the added files are compiled - could not read ' + $csprojPath) }

                foreach ($af in $addedFiles) {
                    $rel = ($af -replace '^mbiXaddin/', '') -replace '/', '\'
                    $listed = $false
                    if ($csproj) {
                        $listed = $csproj -match ('<Compile\s+Include\s*=\s*"' + [regex]::Escape($rel) + '"')
                        if ($listed) { Write-Good ('listed in the csproj  ' + $rel) }
                        else {
                            Write-Bad ('NOT listed in the csproj  ' + $rel)
                            Write-Warn 'A legacy csproj compiles only what it lists, so this file is in the repository'
                            Write-Warn 'and not in the assembly. It compiles cleanly and does nothing.'
                            Add-Bad ($rel + ' is not in mbiXaddin.csproj, so it was never compiled')
                        }
                    }
                    $blob = Invoke-Git $repo @('show', ('HEAD:' + $af))
                    if ($blob.Code -eq 0) {
                        foreach ($line in $blob.Lines) {
                            $lit = Get-CodeLiteral $line
                            if ($lit) {
                                $requiredMarkers += $lit
                                if ($listed) { $listedRequired += $lit }
                                break
                            }
                        }
                    }
                }
            }
        }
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

$tested = 0
if ($controlOk) {
    # A marker you typed is REQUIRED. You chose it, so "it might be comment text" does not apply, and
    # softening it let one present marker hide an absent one: a range of two merges with only one built
    # passed with exit 0.
    foreach ($m in $userMarkers) {
        $tested++
        if (Test-Literal $bytes $m) { Write-Good ('PRESENT  ' + $m) }
        else { Write-Bad ('ABSENT   ' + $m); Add-Bad ('a marker you gave is absent: ' + $m) }
    }

    # A marker from an added file: when the csproj lists that file, the csproj has already decided -
    # so an absent marker is recorded as unchecked rather than overruling it. When the csproj does not
    # list it, that is already a verdict above.
    foreach ($m in $requiredMarkers) {
        $tested++
        if (Test-Literal $bytes $m) { Write-Good ('PRESENT  ' + $m + '   (from an added file)') }
        elseif ($listedRequired -contains $m) {
            Write-Warn ('ABSENT   ' + $m + '   (from an added file the csproj DOES list)')
            $script:Unknown += ('whether "' + $m + '" should be in the binary - its file is listed, so the csproj check stands')
        }
        else { Write-Bad ('ABSENT   ' + $m + '   (from an added file)') }
    }

    # Harvested markers: a literal pulled out of a diff can still be text the compiler never emits, so
    # a single absence beside a presence is not conclusive. A clean sweep of absences is.
    $present = 0
    $absent = @()
    foreach ($m in $freshMarkers) {
        $tested++
        if (Test-Literal $bytes $m) { Write-Good ('PRESENT  ' + $m); $present++ }
        else { Write-Bad ('ABSENT   ' + $m); $absent += $m }
    }
    if ($absent.Count -gt 0 -and $present -gt 0) {
        Write-Warn ([string]$absent.Count + ' harvested marker(s) absent while ' + $present + ' present - not conclusive either way.')
        foreach ($a in $absent) { $script:Unknown += ('whether harvested "' + $a + '" should be in the binary') }
    }
    elseif ($absent.Count -gt 0) {
        Add-Bad 'every harvested marker from the range is absent while the control is present'
    }
}

# Check 3 is REQUIRED only when there was something to test: a marker you typed, or a literal the range
# actually added. Requiring it whenever -Baseline was given (round 2) made 10 of the last 13 real merges
# end NOT PROVEN with exit 1 on a current build - a logic-only fix, a docs-only merge, this PR's own
# merge - which teaches the owner to ignore the exit code. A range with no searchable literal is covered
# by check 2's tree test, which is what catches a pulled-but-not-rebuilt build. Found by round 3.
$markersRequired = ($userMarkers.Count -gt 0) -or (($freshMarkers.Count + $requiredMarkers.Count) -gt 0)
if ($markersRequired) {
    if ($tested -gt 0) { Set-Ran 'markers' }
    else { Add-Unknown 'whether the change is in the binary - there were markers to test and none could be tested' }
}
elseif ($baselineOk) {
    Write-Warn ('The range ' + $Baseline + '..HEAD added no literal that can be searched for in the binary - a')
    Write-Warn 'logic-only or docs-only change. Check 2, the tree against the build, is what covers it.'
}
elseif ($controlOk -and -not $Baseline) {
    Write-Warn 'No markers asked for. Pass -Baseline <the HEAD you had before the pull> to check the change itself.'
}

# ---------------------------------------------------------------- 4. what Excel actually loaded

Write-Head '4. The bytes Excel actually loaded'

# |vstolocal loads the solution in place rather than through the ClickOnce store, but the CLR still
# shadow-copies the assembly into the Fusion download cache - one entry per build Excel has loaded.
# A copy byte-identical to the built DLL can exist only if THOSE bytes were loaded, after they were
# written. Which copy was loaded LAST cannot be told from here - a copy's timestamp follows its SOURCE,
# so a worktree build loaded earlier can carry a newer stamp - and check 5 dates the session. So this
# passes when ANY copy matches; the previous version required the newest-stamped one to, and a
# worktree build then caused a false failure that reopening Excel could never clear.
$dl3 = Join-Path $env:LOCALAPPDATA 'assembly\dl3'
if (-not (Test-Path $dl3)) {
    Add-Unknown 'what Excel loaded - there is no Fusion download cache, so the add-in has never loaded here'
}
else {
    $copies = @(Get-ChildItem $dl3 -Recurse -Filter ($script:MbixStorageKeyLiteral + '.dll') -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending)
    if ($copies.Count -eq 0) { Add-Unknown 'what Excel loaded - the cache holds no copy of this add-in yet' }
    else {
        Write-Row 'copies' ([string]$copies.Count + ' build(s) of this add-in have been loaded here')
        $anyMatch = $false
        foreach ($c in $copies) {
            $h = (Get-FileHash $c.FullName -Algorithm SHA256).Hash
            $match = ($h -eq $dllHash)
            if ($match) { $anyMatch = $true }
            $tag = 'a different build'
            $colour = 'DarkGray'
            if ($match) { $tag = 'MATCHES the built DLL'; $colour = 'Green' }
            Write-Host ('      ' + $c.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss') + '   ' + $tag) -ForegroundColor $colour
        }
        Set-Ran 'loaded'
        if ($anyMatch) { Write-Good 'These exact bytes have been loaded by Excel.' }
        else {
            Write-Bad 'Excel has NEVER loaded the DLL that is built now.'
            Write-Warn 'Close EVERY Excel window and reopen - a process loads the assembly once, so a'
            Write-Warn 'reopened workbook in a live Excel keeps the old code.'
            Add-Bad 'Excel has never loaded the current build'
        }
    }
}

# ---------------------------------------------------------------- 5. the log, dated against the build

Write-Head '5. Was the session that logged started after the build'

$logsDir = Get-MbixLocalPath 'Logs'
Write-Row 'folder' $logsDir
if (-not (Test-Path $logsDir)) { Add-Unknown 'when the last session started - there is no Logs folder' }
else {
    $log = Get-ChildItem $logsDir -Filter ($script:MbixStorageKeyLiteral + '_*.log') -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $log) { Add-Unknown 'when the last session started - there is no log file' }
    else {
        Write-Row 'newest log' ($log.Name + '   ' + [math]::Round($log.Length / 1MB, 2) + ' MB')
        # The same marker the control check uses, from the one place it is decided.
        $starts = @(Select-String -Path $log.FullName -SimpleMatch -Pattern $script:MbixSessionMarker -ErrorAction SilentlyContinue)
        if ($starts.Count -eq 0) { Add-Unknown 'when the last session started - that log holds no session-start line' }
        else {
            $last = $starts[-1].Line
            Write-Row 'sessions' ([string]$starts.Count + ' in that file, last started ' + $last.Substring(0, [Math]::Min(14, $last.Length)))
            $day = $null
            if ($log.Name -match '_(\d{8})\.log$') { $day = [datetime]::ParseExact($Matches[1], 'yyyyMMdd', $null) }
            if (-not $day) { Add-Unknown ('when that session started - the log name ' + $log.Name + ' carries no yyyyMMdd date') }
            elseif ($last -notmatch '^\[(\d{2}):(\d{2}):(\d{2})') { Add-Unknown 'when that session started - the session-start line carries no [HH:mm:ss] stamp' }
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

$required = @('registration', 'tree', 'loaded', 'session')
if ($markersRequired) { $required += 'markers' }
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

Write-Good ('Checks ' + ($required -join ', ') + ' all ran, and nothing contradicts "Excel is running the current build".')
Write-Warn 'This is a reading of one moment. bin\Debug and the registration are shared mutable state'
Write-Warn 'that Excel re-reads at every start, so it is not a standing guarantee. Issue #57 is what'
Write-Warn 'turns it into one: the add-in logging its own identity at every startup.'
Write-Host ''
exit 0
