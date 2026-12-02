# which-build.ps1 -- answer "which build is Excel actually running?" from evidence, not from memory.
#
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1 -Baseline 34f5972
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1 "a literal my change added"
#
# WHY THIS EXISTS
# The add-in does not record which build it is (issue #57), and AssemblyFileVersion is hand-edited per
# release (Directory.Build.props:31 says so), so it reads the SAME on both sides of every fix. A log
# line naming that version proves nothing. On 2026-12-01 four Excel sessions started after three fixes
# had merged and all four loaded a DLL built 1h40m earlier; every one logged "Up to date (v1.0.1.78)".
#
# Five checks, strongest LAST:
#   1. the registration  - WHERE Excel loads from, and whether Office has demoted or disabled it
#   2. the binary        - WHEN it was produced, against the UPSTREAM's commits (it fetches first)
#   3. the markers       - WHETHER a literal the change introduced is in the built binary
#   4. the shadow copy   - WHETHER the bytes Excel actually loaded are byte-identical to that binary
#   5. the log           - WHETHER the session that logged was started after the build
#
# -Baseline <sha> harvests the markers from <sha>..HEAD itself. Prefer it: markers typed into a command
# get re-used on the next run, by which time they are in the baseline too, and the one unfoolable check
# becomes unfailable.
#
# ASCII-only: a .ps1 without a BOM is read as ANSI by Windows PowerShell, and non-ASCII inside a
# string literal turns into mojibake that breaks the parser with misleading errors.

[CmdletBinding()]
param(
    # String literals your change introduces. Positional and ValueFromRemainingArguments, so they are
    # bare quoted arguments separated by SPACES with no -Marker name: powershell.exe -File passes every
    # argument as a plain string, so `-Marker "a","b"` arrives as ONE marker and reports ABSENT, and
    # `-Marker "a" "b"` fails to bind at all.
    [Parameter(Position = 0, ValueFromRemainingArguments = $true)]
    [string[]]$Marker,

    # A commit (usually the HEAD you had before the pull). Markers are harvested from <Baseline>..HEAD.
    [string]$Baseline,

    # Skip the fetch. Only for an offline machine - without a fetch, check 2 compares against a local
    # ref that may be days old and will call a stale checkout up to date.
    [switch]$NoFetch
)

$ErrorActionPreference = 'Stop'

$AddinKey = 'HKCU:\Software\Microsoft\Office\Excel\Addins\mbiXaddin'
# The control marker: a long-lived literal that must be in EVERY build. If a marker from the change is
# ABSENT and this is ABSENT too, the search is broken, not the build.
$ControlMarker = '>>> Core Orchestration: Starting <<<'
$thisRepo = Split-Path -Parent $PSScriptRoot
$script:Verdict = @()

function Write-Head([string]$t) { Write-Host ''; Write-Host ('  ' + $t) -ForegroundColor Cyan }
function Write-Row([string]$k, $v) { Write-Host ('    {0,-15} {1}' -f $k, $v) }
function Write-Bad([string]$t) { Write-Host ('    ' + $t) -ForegroundColor Red }
function Write-Warn([string]$t) { Write-Host ('    ' + $t) -ForegroundColor Yellow }
function Write-Good([string]$t) { Write-Host ('    ' + $t) -ForegroundColor Green }
function Add-Verdict([string]$state, [string]$t) { $script:Verdict += , @($state, $t) }

# A .NET assembly keeps its string literals as UTF-16 in the metadata user-string heap. That heap is
# NOT guaranteed to start at an even byte offset, and Encoding.Unicode.GetString decodes only one
# parity - so decoding from offset 0 alone misses every literal that happens to sit at an odd offset
# and reports a PRESENT marker as ABSENT. Try both.
function Test-Literal([byte[]]$bytes, [string]$needle) {
    if ([System.Text.Encoding]::Unicode.GetString($bytes).Contains($needle)) { return $true }
    if ($bytes.Length -lt 2) { return $false }
    return [System.Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1).Contains($needle)
}

# ---------------------------------------------------------------- 1. the registration

Write-Head '1. What Excel is told to load'

if (-not (Test-Path $AddinKey)) {
    Write-Bad 'Excel has NO mbiXaddin registration. Run tools\use-addin.ps1 -Dev.'
    Write-Host ''
    exit 1
}

$reg = Get-ItemProperty $AddinKey
Write-Row 'Manifest' $reg.Manifest

$behaviour = switch ([int]$reg.LoadBehavior) {
    3 { '  (loads at startup)' }
    2 { '  (DEMOTED - the last load FAILED)' }
    0 { '  (disabled)' }
    default { '' }
}
Write-Row 'LoadBehavior' ([string]$reg.LoadBehavior + $behaviour)

if ([int]$reg.LoadBehavior -eq 2) {
    Write-Bad 'A 2 means Office tried to load the add-in and the load FAILED. That is a STOP.'
    Write-Warn 'use-addin.ps1 -Repair only lets Excel try again; it fixes nothing. To see WHY it failed,'
    Write-Warn 'set $env:VSTO_SUPPRESSDISPLAYALERTS=0 and $env:VSTO_LOGALERTS=1 in a PowerShell window,'
    Write-Warn 'launch Excel FROM that window so it inherits them, and read the .log beside the .vsto.'
    Add-Verdict 'BAD' 'LoadBehavior is 2 - the last load failed'
}

# Excel's own refusal path, separate from LoadBehavior and invisible in it.
$resiliency = 'HKCU:\Software\Microsoft\Office\16.0\Excel\Resiliency\DisabledItems'
if (Test-Path $resiliency) {
    Write-Bad 'Excel has a Disabled Items list. The add-in may be on it, which looks identical to an'
    Write-Bad 'old build still running. Check File > Options > Add-ins > Manage: Disabled Items.'
    Add-Verdict 'BAD' 'Excel has a Disabled Items list'
}

$vsto = $reg.Manifest -replace '^file:///', '' -replace '\|vstolocal$', '' -replace '/', '\'
if (-not (Test-Path $vsto)) {
    Write-Bad ('TARGET MISSING: ' + $vsto)
    Write-Warn 'The registration points at a file that is not there. Build, or run use-addin.ps1 -Dev.'
    Write-Host ''
    exit 1
}

$binDir = Split-Path -Parent $vsto
$dllPath = Join-Path $binDir 'mbiXaddin.dll'
$loadedRepo = $null
if ($binDir -match '^(.*)\\mbiXaddin\\bin\\(Debug|Release)$') { $loadedRepo = $Matches[1] }

Write-Row 'loads from' $binDir

# The trap this script exists for: a build in the wrong checkout never reaches Excel.
if ($loadedRepo -and ($loadedRepo.TrimEnd('\') -ne $thisRepo.TrimEnd('\'))) {
    Write-Warn 'Excel loads from a DIFFERENT checkout than the one holding this script:'
    Write-Warn ('  Excel : ' + $loadedRepo)
    Write-Warn ('  here  : ' + $thisRepo)
    Write-Warn 'Building here will NOT change what Excel runs. Build in the checkout above.'
}
if ($binDir -match '\\\.claude\\worktrees\\') {
    Write-Warn 'That path is a git worktree. Building a worktree is fine - just know which one it is.'
}

# ---------------------------------------------------------------- 2. the binary, against the upstream

Write-Head '2. The binary that is built'

if (-not (Test-Path $dllPath)) {
    Write-Bad ('mbiXaddin.dll is not beside the manifest: ' + $dllPath)
    Write-Host ''
    exit 1
}

$dll = Get-Item $dllPath
$dllHash = (Get-FileHash $dllPath -Algorithm SHA256).Hash
Write-Row 'dll' $dll.FullName
Write-Row 'built' $dll.LastWriteTime
Write-Row 'FileVersion' ($dll.VersionInfo.FileVersion + '   (hand-edited per release - it does NOT identify a build)')
Write-Row 'SHA256' $dllHash

$vstoItem = Get-Item $vsto
if ($vstoItem.LastWriteTime -gt $dll.LastWriteTime) {
    Write-Warn ('The .vsto manifest is NEWER than the DLL (' + $vstoItem.LastWriteTime + ').')
    Write-Warn 'Manifest generation runs independently of the compile, so a build that found nothing to'
    Write-Warn 'recompile still restamps the manifest. A fresh manifest is NOT a fresh build.'
}

# Compare against the checkout Excel actually loads from, not necessarily this one.
$gitRepo = $thisRepo
if ($loadedRepo -and (Test-Path (Join-Path $loadedRepo '.git'))) { $gitRepo = $loadedRepo }

Push-Location $gitRepo
try {
    # Fetch FIRST. Every comparison below reads refs/remotes/origin/*, which only a fetch moves. Run
    # without it and a 19-commit-stale checkout reports "up to date" - the exact lie this script is
    # for. A fetch writes only remote-tracking refs: it cannot touch HEAD or the working tree.
    if ($NoFetch) {
        Write-Warn 'Fetch SKIPPED (-NoFetch). Everything below compares against a local ref that may be'
        Write-Warn 'stale, so "up to date" below means nothing. Re-run without -NoFetch to trust it.'
    }
    else {
        git fetch origin --quiet 2>$null
        if ($LASTEXITCODE -ne 0) {
            Write-Warn 'git fetch failed (offline?). The comparison below is against a possibly stale ref.'
        }
    }

    $head = (git rev-parse --short HEAD 2>$null)
    $headDate = (git log -1 --date=iso --format=%ad 2>$null)
    $branch = (git rev-parse --abbrev-ref HEAD 2>$null)
    Write-Row 'checkout HEAD' ($branch + '  ' + $head + '  ' + $headDate)

    if ($branch -eq 'HEAD') {
        Write-Bad 'DETACHED HEAD. This build may be right while the branch is not, so the next'
        Write-Bad 'checkout silently reverts the whole tree. Get back on a branch before trusting this.'
        Add-Verdict 'BAD' 'the checkout is on a detached HEAD'
    }

    $upstream = (git rev-parse --abbrev-ref '@{u}' 2>$null)
    $compare = 'HEAD'
    if ($upstream) {
        $behind = (git rev-list --count 'HEAD..@{u}' 2>$null)
        if ([int]$behind -gt 0) {
            $compare = '@{u}'
            Write-Bad ('This checkout is ' + $behind + ' commit(s) BEHIND ' + $upstream + '.')
            Write-Warn 'Nothing merged in those commits can be in any build made here.'
            Add-Verdict 'BAD' ('the checkout is ' + $behind + ' commits behind ' + $upstream)
        }
        else {
            $ahead = (git rev-list --count '@{u}..HEAD' 2>$null)
            if ([int]$ahead -gt 0) {
                Write-Warn ('This checkout is ' + $ahead + ' commit(s) AHEAD of ' + $upstream + ' -')
                Write-Warn 'main should carry no local commits. Check what they are before trusting a build.'
            }
            Write-Row 'upstream' ($upstream + '  up to date')
        }
    }
    else {
        Write-Warn 'This branch has no upstream, so "up to date" cannot be checked here.'
    }

    # Anything committed after the DLL was written is, by definition, not in it.
    $stamp = $dll.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')
    $newer = @(git log --format='%h %ad %s' --date=short --since=$stamp $compare 2>$null)
    if ($newer.Count -gt 0) {
        Write-Bad ([string]$newer.Count + ' commit(s) in ' + $compare + ' are NEWER than the built DLL - not in it:')
        $newer | Select-Object -First 8 | ForEach-Object { Write-Host ('      ' + $_) -ForegroundColor DarkGray }
        if ($newer.Count -gt 8) { Write-Host ('      ... and ' + ($newer.Count - 8) + ' more') -ForegroundColor DarkGray }
        Add-Verdict 'BAD' ([string]$newer.Count + ' commits are newer than the built DLL')
    }
    else {
        Write-Good ('No commit in ' + $compare + ' is newer than the built DLL.')
    }

    # Harvest the markers from the range, so they are never frozen into a command.
    if ($Baseline) {
        # Only mbiXaddin/**/*.cs. A literal added under tests/ is compiled into a TEST assembly and is
        # not in mbiXaddin.dll, so harvesting it produces a guaranteed ABSENT that means nothing.
        $addedFiles = @(git diff --name-status "$Baseline..HEAD" -- 'mbiXaddin/*.cs' 2>$null |
            Where-Object { $_ -match '^A' } | ForEach-Object { ($_ -split "`t")[-1] })
        $raw = @(git diff "$Baseline..HEAD" -- 'mbiXaddin/*.cs' 2>$null |
            Where-Object { $_.StartsWith('+') -and -not $_.StartsWith('+++') })
        $harvested = @()
        foreach ($line in $raw) {
            # Drop comment lines. A quoted PHRASE inside a doc comment looks exactly like a string
            # literal to a regex and is not in the binary at all - measured: the phrase
            # "works only after a restart" appears only in /// comments in NetworkMonitor.cs and
            # HttpClientService.cs, and harvesting it produced a false ABSENT on a correct build.
            $body = $line.Substring(1).TrimStart()
            if ($body.StartsWith('//') -or $body.StartsWith('*') -or $body.StartsWith('/*')) { continue }
            foreach ($m in [regex]::Matches($line, '"([A-Za-z][^"{}\\]{19,69})"')) {
                $harvested += $m.Groups[1].Value
            }
        }
        $harvested = @($harvested | Select-Object -Unique)
        if ($harvested.Count -eq 0) {
            Write-Warn ('-Baseline ' + $Baseline + ' added no usable string literal, so there is no marker')
            Write-Warn 'to search for. Check 4 is then the only proof of what Excel loaded.'
        }
        else {
            $Marker = @($harvested | Select-Object -First 3)
            Write-Row 'markers' ([string]$harvested.Count + ' harvested from ' + $Baseline + '..HEAD; using ' + $Marker.Count)
            if ($addedFiles.Count -gt 0) {
                Write-Warn ('That range ADDS ' + $addedFiles.Count + ' .cs file(s). A legacy csproj lists every')
                Write-Warn '<Compile Include> explicitly, so an added file is only compiled if the csproj change'
                Write-Warn 'came with it. Prefer a marker from an added file:'
                $addedFiles | Select-Object -First 4 | ForEach-Object { Write-Host ('      ' + $_) -ForegroundColor DarkGray }
            }
        }
    }
}
finally { Pop-Location }

# ---------------------------------------------------------------- 3. the markers

Write-Head '3. Is the change in the built binary'

$bytes = [System.IO.File]::ReadAllBytes($dllPath)
$controlOk = Test-Literal $bytes $ControlMarker
if ($controlOk) { Write-Good ('control  PRESENT  "' + $ControlMarker + '"') }
else {
    Write-Bad ('control  ABSENT   "' + $ControlMarker + '"')
    Write-Bad 'The control marker must be in EVERY build. Its absence means the SEARCH is broken, so'
    Write-Bad 'every ABSENT below is worthless. Do not read them.'
    Add-Verdict 'BAD' 'the control marker is absent - the search itself is broken'
}

if (-not $Marker -or $Marker.Count -eq 0) {
    Write-Warn 'No marker given. Pass -Baseline <the HEAD you had before the pull> and this check'
    Write-Warn 'harvests its own, or pass literals your change added as bare quoted arguments.'
}
else {
    $present = 0
    $absent = @()
    foreach ($m in $Marker) {
        if (Test-Literal $bytes $m) { Write-Good ('PRESENT  ' + $m); $present++ }
        else { Write-Bad ('ABSENT   ' + $m); $absent += $m }
    }
    # One absent marker beside a present one indicts the MARKER, not the build: a quoted phrase from a
    # comment, a fragment of an interpolated string, or a literal from a file this assembly does not
    # compile. Only a clean sweep of absences - with the control present - indicts the build.
    if ($absent.Count -gt 0 -and $present -gt 0) {
        Write-Warn ([string]$absent.Count + ' marker(s) are absent while ' + $present + ' are present, so those')
        Write-Warn 'literals are not in the binary AS WRITTEN - comment text, an interpolated fragment, or'
        Write-Warn 'a file this assembly does not compile. Not a finding about the build.'
    }
    elseif ($absent.Count -gt 0 -and $controlOk) {
        Add-Verdict 'BAD' 'every marker from the change is absent while the control is present'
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
    Write-Warn 'No Fusion download cache yet - the add-in has not been loaded on this machine.'
}
else {
    $copies = @(Get-ChildItem $dl3 -Recurse -Filter 'mbiXaddin.dll' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending)
    if ($copies.Count -eq 0) {
        Write-Warn 'The cache holds no mbiXaddin copy - Excel has not loaded this add-in yet.'
    }
    else {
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
        if ($newestMatches) {
            Write-Good 'The newest loaded copy is byte-identical to the built DLL.'
        }
        else {
            Write-Bad 'The newest copy Excel loaded is NOT the DLL that is built now.'
            Write-Warn 'Close EVERY Excel window and reopen - a process loads the assembly once, so a'
            Write-Warn 'reopened workbook in a live Excel keeps the old code.'
            Add-Verdict 'BAD' 'the newest loaded copy is not the current build'
        }
        Write-Warn 'Note: a copy timestamp follows its SOURCE file, and Fusion recycles directory slots,'
        Write-Warn 'so neither it nor CreationTime says WHEN the load happened. Check 5 dates the session.'
    }
}

# ---------------------------------------------------------------- 5. the log, dated against the build

Write-Head '5. Was the session that logged started after the build'

$logsDir = Join-Path $env:LOCALAPPDATA 'MBI\mbiXaddin\Logs'
Write-Row 'folder' $logsDir
if (-not (Test-Path $logsDir)) {
    Write-Warn 'No Logs folder yet - the add-in has not started on this machine.'
}
else {
    $log = Get-ChildItem $logsDir -Filter 'mbiXaddin_*.log' -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $log) { Write-Warn 'No log file yet.' }
    else {
        Write-Row 'newest log' ($log.Name + '   ' + [math]::Round($log.Length / 1MB, 2) + ' MB')
        $starts = @(Select-String -Path $log.FullName -Pattern 'Core Orchestration: Starting' -ErrorAction SilentlyContinue)
        if ($starts.Count -eq 0) { Write-Warn 'That log holds no session-start line.' }
        else {
            $last = $starts[-1].Line
            Write-Row 'sessions' ([string]$starts.Count + ' in that file, last started ' + $last.Substring(0, [Math]::Min(14, $last.Length)))
            # The log file name carries the date; the line carries the time.
            $day = $null
            if ($log.Name -match '_(\d{8})\.log$') {
                $day = [datetime]::ParseExact($Matches[1], 'yyyyMMdd', $null)
            }
            if ($day -and $last -match '^\[(\d{2}):(\d{2}):(\d{2})') {
                $started = $day.AddHours([int]$Matches[1]).AddMinutes([int]$Matches[2]).AddSeconds([int]$Matches[3])
                if ($started -gt $dll.LastWriteTime) {
                    Write-Good ('That session started AFTER the build (' + $started.ToString('HH:mm:ss') + ' > ' + $dll.LastWriteTime.ToString('HH:mm:ss') + ').')
                }
                else {
                    Write-Bad ('That session started BEFORE the build (' + $started.ToString('yyyy-MM-dd HH:mm:ss') + ' < ' + $dll.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss') + ').')
                    Write-Warn 'Nothing in it says anything about the current build. Reopen Excel first.'
                    Add-Verdict 'BAD' 'the last logged session predates the build'
                }
            }
        }
        Write-Warn 'That start time is the ONLY build-relevant fact in the log. The version it prints is'
        Write-Warn 'hand-edited per release and reads the same on both sides of every fix.'
    }
}

# ---------------------------------------------------------------- the verdict

Write-Head 'Verdict'
if ($script:Verdict.Count -eq 0) {
    Write-Good 'Nothing above contradicts "Excel is running the current build".'
    Write-Warn 'This is a reading of one moment. bin\Debug and the registration are shared mutable'
    Write-Warn 'state that Excel re-reads at every start, so it is not a standing guarantee. Issue #57'
    Write-Warn 'is what turns it into one: the add-in logging its own identity at every startup.'
}
else {
    foreach ($v in $script:Verdict) { Write-Bad ($v[0] + ': ' + $v[1]) }
    Write-Host ''
    Write-Warn 'Excel is NOT confirmed to be running the current build. Fix the lines above in order -'
    Write-Warn 'they are listed in the order the chain runs, so the first one is the real cause.'
}
Write-Host ''
exit $(if ($script:Verdict.Count -eq 0) { 0 } else { 1 })
