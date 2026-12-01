# which-build.ps1 -- answer "which build is Excel actually running?" from evidence, not from memory.
#
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1
#   powershell.exe -ExecutionPolicy Bypass -File tools\which-build.ps1 "a string my change added" "an older one"
#
# Markers are bare quoted arguments, space-separated, with no -Marker name. Pass at least two: one
# the change introduces and one that predates it, so an ABSENT answer can be told from a bad search.
#
# WHY THIS EXISTS
# The add-in does not record which build is running (issue #57), and AssemblyFileVersion is hand-edited
# per release (Directory.Build.props), so it is IDENTICAL on both sides of a fix. A log line reading
# "Up to date (v1.0.1.78)" therefore proves nothing about whether today's change is in the binary.
# On 2026-12-01 four Excel sessions started after three fixes had merged and all four loaded a DLL
# built 1h40m earlier; every one of them logged the same version string.
#
# Three checks, in increasing strength:
#   1. the registration   - WHERE Excel loads from, and whether that is the checkout you are editing
#   2. the DLL timestamp  - WHEN that binary was produced, against the commits that exist now
#   3. -Marker            - WHETHER a given string is in the loaded binary. This is the only one that
#                           cannot be fooled: pass a literal your change introduces.
#
# ASCII-only: a .ps1 without a BOM is read as ANSI by Windows PowerShell, and non-ASCII inside a
# string literal turns into mojibake that breaks the parser with misleading errors.

[CmdletBinding()]
param(
    # String literals your change introduces. PRESENT means the loaded DLL contains your change.
    # Positional and ValueFromRemainingArguments, so markers are passed as bare quoted arguments with
    # NO -Marker name: powershell.exe -File passes everything as plain strings, so `-Marker "a","b"`
    # arrives as ONE marker and silently reports ABSENT, and `-Marker "a" "b"` fails to bind at all.
    [Parameter(Position = 0, ValueFromRemainingArguments = $true)]
    [string[]]$Marker
)

$ErrorActionPreference = 'Stop'

$AddinKey = 'HKCU:\Software\Microsoft\Office\Excel\Addins\mbiXaddin'
$thisRepo = Split-Path -Parent $PSScriptRoot

function Write-Head([string]$t) { Write-Host ''; Write-Host ('  ' + $t) -ForegroundColor Cyan }
function Write-Row([string]$k, $v) { Write-Host ('    {0,-15} {1}' -f $k, $v) }
function Write-Bad([string]$t) { Write-Host ('    ' + $t) -ForegroundColor Red }
function Write-Warn([string]$t) { Write-Host ('    ' + $t) -ForegroundColor Yellow }
function Write-Good([string]$t) { Write-Host ('    ' + $t) -ForegroundColor Green }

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
    2 { '  (DEMOTED - the last load FAILED; use-addin.ps1 -Repair lets Excel try again)' }
    0 { '  (disabled)' }
    default { '' }
}
Write-Row 'LoadBehavior' ([string]$reg.LoadBehavior + $behaviour)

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
    Write-Warn 'Building here will NOT change what Excel runs. Build in the checkout above, or'
    Write-Warn 'repoint the registration with tools\use-addin.ps1 -Dev from here.'
}
if ($binDir -match '\\\.claude\\worktrees\\') {
    Write-Warn 'That path is a git worktree. Building a worktree is fine - just know which one it is.'
}

# ---------------------------------------------------------------- 2. the binary, against the commits

Write-Head '2. The binary that is loaded'

if (-not (Test-Path $dllPath)) {
    Write-Bad ('mbiXaddin.dll is not beside the manifest: ' + $dllPath)
    Write-Host ''
    exit 1
}

$dll = Get-Item $dllPath
Write-Row 'dll' $dll.FullName
Write-Row 'built' $dll.LastWriteTime
Write-Row 'FileVersion' $dll.VersionInfo.FileVersion
Write-Row 'bytes' $dll.Length

$vstoItem = Get-Item $vsto
if ($vstoItem.LastWriteTime -gt $dll.LastWriteTime) {
    Write-Warn ('The .vsto manifest is NEWER than the DLL (' + $vstoItem.LastWriteTime + ').')
    Write-Warn 'Manifests are regenerated without a recompile, so a fresh manifest is not a fresh build.'
}

# Compare against the checkout Excel actually loads from, not necessarily this one.
$gitRepo = $thisRepo
if ($loadedRepo -and (Test-Path (Join-Path $loadedRepo '.git'))) { $gitRepo = $loadedRepo }

Push-Location $gitRepo
try {
    $head = (git rev-parse --short HEAD 2>$null)
    $headDate = (git log -1 --date=iso --format=%ad 2>$null)
    $branch = (git rev-parse --abbrev-ref HEAD 2>$null)
    Write-Row 'checkout HEAD' ($branch + '  ' + $head + '  ' + $headDate)

    # The first way a fix fails to arrive, and the quietest: the checkout was never pulled. A build
    # of a stale checkout is a correct build of the wrong code, and every timestamp below agrees
    # with it. Compare against the upstream, not only against HEAD.
    $upstream = (git rev-parse --abbrev-ref '@{u}' 2>$null)
    $compare = 'HEAD'
    if ($upstream) {
        $behind = (git rev-list --count 'HEAD..@{u}' 2>$null)
        if ([int]$behind -gt 0) {
            $compare = '@{u}'
            Write-Bad ('This checkout is ' + $behind + ' commit(s) BEHIND ' + $upstream + '.')
            Write-Warn ('Nothing merged in those commits can be in any build made here. Run: git pull')
            Write-Warn ('(fetch first if ' + $upstream + ' is itself stale: git fetch origin)')
        }
        else {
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
        Write-Bad ([string]$newer.Count + ' commit(s) in ' + $compare + ' are NEWER than the loaded DLL - not in it:')
        $newer | Select-Object -First 8 | ForEach-Object { Write-Host ('      ' + $_) -ForegroundColor DarkGray }
        if ($newer.Count -gt 8) { Write-Host ('      ... and ' + ($newer.Count - 8) + ' more') -ForegroundColor DarkGray }
        Write-Warn 'Pull if needed, rebuild, then CLOSE EVERY Excel window and reopen - a process'
        Write-Warn 'loads the DLL once, so a reopened workbook in a live Excel keeps the old code.'
    }
    else {
        Write-Good ('No commit in ' + $compare + ' is newer than the loaded DLL.')
        Write-Warn 'Necessary, not sufficient: a timestamp does not prove the compile produced this file.'
        Write-Warn 'Pass -Marker with a string your change introduces to settle it.'
    }
}
finally { Pop-Location }

# ---------------------------------------------------------------- 3. the check that cannot be fooled

if ($Marker) {
    Write-Head '3. Is the change actually in the loaded binary'
    # .NET keeps string literals as UTF-16 in the metadata user-string heap.
    $text = [System.Text.Encoding]::Unicode.GetString([System.IO.File]::ReadAllBytes($dllPath))
    foreach ($m in $Marker) {
        if ($text.Contains($m)) { Write-Good ('PRESENT  ' + $m) }
        else { Write-Bad ('ABSENT   ' + $m) }
    }
    Write-Warn 'Pair a marker from your change with one that predates it. If the old one is ABSENT too,'
    Write-Warn 'the search is wrong, not the build.'
}

# ---------------------------------------------------------------- the log you are about to read

Write-Head 'The log on this machine'

$logsDir = Join-Path $env:LOCALAPPDATA 'MBI\mbiXaddin\Logs'
Write-Row 'folder' $logsDir
if (-not (Test-Path $logsDir)) {
    Write-Warn 'No Logs folder yet - the add-in has not started on this machine.'
    Write-Host ''
    exit 0
}

$log = Get-ChildItem $logsDir -Filter 'mbiXaddin_*.log' -File |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $log) {
    Write-Warn 'No log file yet.'
    Write-Host ''
    exit 0
}

Write-Row 'newest log' ($log.Name + '   ' + $log.LastWriteTime + '   ' + [math]::Round($log.Length / 1MB, 2) + ' MB')

$starts = @(Select-String -Path $log.FullName -Pattern 'Core Orchestration: Starting' |
    ForEach-Object { $_.Line.Substring(0, [Math]::Min(14, $_.Line.Length)) })
if ($starts.Count -gt 0) {
    Write-Row 'sessions' ([string]$starts.Count + ' in that file, last started ' + $starts[-1])
    Write-Warn 'Only a session that started AFTER the build time above is running that build.'
}

Write-Host ''
Write-Host '  Issue #57: once the add-in logs its own commit SHA at startup, steps 2 and 3 collapse into' -ForegroundColor DarkGray
Write-Host '  reading the first line of the log. Until then, this script is the check.' -ForegroundColor DarkGray
Write-Host ''
