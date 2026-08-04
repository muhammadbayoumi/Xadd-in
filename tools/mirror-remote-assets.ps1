<#
.SYNOPSIS
    Mirrors the published assets from the public delivery repo into this repository's working tree.

.DESCRIPTION
    mbiXaddin (this repo) is PRIVATE; mbi-addin is PUBLIC and is what raw.githubusercontent.com serves to
    installed clients. Verified: raw fetch of version.json returns HTTP 200 from mbi-addin and HTTP 404
    from mbiXaddin. So the delivery copy has to live in the public repo -- but the SOURCE OF TRUTH should
    live here, reviewed like code. This script establishes that common ancestor by pulling what clients
    actually receive today into the working tree.

    Drift this was written to end (measured 2026-08-04):
      repo   Icons/icons_map.json : Version "mbi 04JULY2026", 22 entries
      remote Icons/icons_map.json : Version "3Aug2026",       25 entries
      version.json / plans.json   : present remotely, ABSENT here and never committed
      icon images                 : 30+ remotely, ZERO tracked here

    ONE-TIME DIRECTION. After this lands, the release workflow publishes FROM here TO mbi-addin, and this
    script should be demoted to a read-only drift check (-CheckOnly). Leaving it writable in both
    directions lets the mirror and the publisher overwrite each other.

.PARAMETER CheckOnly
    Report differences and change nothing. Exit code 2 means drift was found.

.PARAMETER Force
    Overwrite locally modified files. Without it, the script refuses to clobber a file that differs from
    HEAD, so uncommitted local edits are never silently lost.

.NOTES
    Writes into the working tree and STOPS. It never runs `git add`, never commits, never pushes -- you
    review the diff. Binary files do not review themselves, so every file is listed in the report with
    its size and SHA-256 before and after.

    All-or-nothing: everything is staged to a temp directory and verified before anything is moved. A
    partial mirror is worse than none -- that half-state is what made the current drift invisible.
#>

[CmdletBinding()]
param(
    [switch]$CheckOnly,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Windows PowerShell 5.1 decodes a native command's stdout using the console's ANSI codepage, not UTF-8.
# Several published icon filenames are Arabic (Icons/GARB/...png), so without this the paths handed back
# by `gh api` are mojibake, every URL built from them is wrong, and every fetch 404s.
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$SourceRepo  = 'muhammadbayoumi/mbi-addin'
$SourceBranch = 'main'
$RawBase     = "https://raw.githubusercontent.com/$SourceRepo/$SourceBranch"

# Paths mirrored verbatim. Icons/** is expanded from the remote tree, not from either manifest: the repo
# manifest is the stale one, and the code already expects unreferenced orphans to exist under Icons/.
$RootFiles = @('version.json', 'plans.json')
$TreeRoots = @('Icons')

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Report   = Join-Path $PSScriptRoot 'mirror-report.txt'

function Write-Step { param([string]$Text) Write-Host "`n=== $Text ===" -ForegroundColor Cyan }

function Get-Sha256 {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

# raw.githubusercontent.com needs each path SEGMENT escaped, not the whole path: several icon filenames
# contain spaces and parentheses, and the separators must survive.
function Get-RawUrl {
    param([string]$RelativePath)
    $segments = $RelativePath -split '/' | ForEach-Object { [uri]::EscapeDataString($_) }
    return "$RawBase/$($segments -join '/')"
}

function Get-RemoteTree {
    Write-Step "Enumerating $SourceRepo@$SourceBranch"
    $json = gh api "repos/$SourceRepo/git/trees/$SourceBranch`?recursive=1" 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Could not read the remote tree. Is gh authenticated? $json" }

    $tree = $json | ConvertFrom-Json
    if ($tree.truncated) { throw 'The remote tree came back truncated; this script would mirror an incomplete set.' }

    return @($tree.tree | Where-Object { $_.type -eq 'blob' } | ForEach-Object { $_.path })
}

function Select-MirroredPaths {
    param([string[]]$AllPaths)

    $wanted = [System.Collections.Generic.List[string]]::new()
    foreach ($p in $AllPaths) {
        if ($RootFiles -contains $p) { $wanted.Add($p); continue }
        foreach ($root in $TreeRoots) {
            if ($p.StartsWith("$root/", [StringComparison]::OrdinalIgnoreCase)) { $wanted.Add($p); break }
        }
    }
    return $wanted
}

# Computed ONCE, not per file. Two reasons: 288 git invocations is needlessly slow, and under
# $ErrorActionPreference='Stop' PowerShell 5.1 turns any native command's stderr output into a terminating
# NativeCommandError -- `git ls-files --error-unmatch` on an untracked path writes to stderr by design, so
# the per-file form aborted the whole run on the first new icon.
function Get-LocallyModifiedSet {
    Push-Location $RepoRoot
    try {
        $previous = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        $output = git diff --name-only 2>$null
        $ErrorActionPreference = $previous

        $set = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        foreach ($line in @($output)) {
            if (-not [string]::IsNullOrWhiteSpace($line)) { [void]$set.Add($line.Trim()) }
        }
        return $set     # git reports forward slashes, matching the remote paths we compare against
    }
    finally { Pop-Location }
}

# -- 1. Discover ----------------------------------------------------------------------------------------
$paths = Select-MirroredPaths (Get-RemoteTree)
if ($paths.Count -eq 0) { throw 'The remote tree contained none of the expected assets.' }
Write-Host "Remote publishes $($paths.Count) mirrored file(s)."

# -- 2. Stage everything before touching the working tree -----------------------------------------------
Write-Step 'Downloading to a staging directory'
$staging = Join-Path ([System.IO.Path]::GetTempPath()) ("mbix-mirror-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging -Force | Out-Null

$rows = [System.Collections.Generic.List[object]]::new()
try {
    foreach ($rel in $paths) {
        $dest = Join-Path $staging ($rel -replace '/', '\')
        New-Item -ItemType Directory -Path (Split-Path $dest -Parent) -Force | Out-Null

        # -UseBasicParsing keeps this working on hosts without IE engine registration.
        $url = Get-RawUrl $rel
        try {
            Invoke-WebRequest -Uri $url -OutFile $dest -UseBasicParsing | Out-Null
        }
        catch {
            # Name the file. A bare 404 over 288 downloads is undiagnosable, and the likely causes are
            # specific: a non-ASCII or space/parenthesis filename that escaped wrong.
            throw "Failed to fetch '$rel' from $url : $($_.Exception.Message)"
        }
        if (-not (Test-Path -LiteralPath $dest)) { throw "Download produced no file: $rel" }

        $localPath = Join-Path $RepoRoot ($rel -replace '/', '\')
        $before    = Get-Sha256 $localPath
        $after     = Get-Sha256 $dest

        $state = if ($null -eq $before) { 'ADDED' } elseif ($before -ne $after) { 'CHANGED' } else { 'unchanged' }

        $rows.Add([pscustomobject]@{
            Path     = $rel
            State    = $state
            Bytes    = (Get-Item -LiteralPath $dest).Length
            Before   = if ($before) { $before.Substring(0, 12) } else { '-' }
            After    = $after.Substring(0, 12)
            Staged   = $dest
            Local    = $localPath
        })
    }

    # -- 3. Report --------------------------------------------------------------------------------------
    $changed = @($rows | Where-Object { $_.State -ne 'unchanged' })

    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add("Mirror report -- source $SourceRepo@$SourceBranch")
    $lines.Add("Files: $($rows.Count) total, $($changed.Count) differing")
    $lines.Add('')
    $lines.Add(('{0,-10} {1,10}  {2,-14} {3,-14} {4}' -f 'STATE', 'BYTES', 'SHA BEFORE', 'SHA AFTER', 'PATH'))
    foreach ($r in ($rows | Sort-Object State, Path)) {
        $lines.Add(('{0,-10} {1,10}  {2,-14} {3,-14} {4}' -f $r.State, $r.Bytes, $r.Before, $r.After, $r.Path))
    }
    Set-Content -Path $Report -Value $lines -Encoding utf8
    Write-Step "Report written to $Report"
    $lines | Select-Object -First 40 | ForEach-Object { Write-Host $_ }

    if ($changed.Count -eq 0) {
        Write-Host "`nNo drift: the working tree already matches what clients receive." -ForegroundColor Green
        exit 0
    }

    if ($CheckOnly) {
        Write-Host "`n$($changed.Count) file(s) differ from the published copy. (-CheckOnly: nothing written.)" -ForegroundColor Yellow
        exit 2
    }

    # -- 4. Refuse to clobber uncommitted work ----------------------------------------------------------
    if (-not $Force) {
        $modified = Get-LocallyModifiedSet
        $dirty = @($changed | Where-Object { $modified.Contains($_.Path) })
        if ($dirty.Count -gt 0) {
            Write-Host "`nRefusing to overwrite locally modified file(s):" -ForegroundColor Red
            $dirty | ForEach-Object { Write-Host "  $($_.Path)" }
            Write-Host 'Commit or stash them, or re-run with -Force.'
            exit 1
        }
    }

    # -- 5. Move into place. Everything is already downloaded and verified. -----------------------------
    Write-Step 'Updating the working tree'
    foreach ($r in $changed) {
        New-Item -ItemType Directory -Path (Split-Path $r.Local -Parent) -Force | Out-Null
        Move-Item -LiteralPath $r.Staged -Destination $r.Local -Force
        Write-Host ("  {0,-9} {1}" -f $r.State, $r.Path)
    }

    Write-Host "`n$($changed.Count) file(s) updated. NOTHING has been staged or committed." -ForegroundColor Green
    Write-Host 'Review with:  git status  /  git diff -- version.json plans.json Icons/icons_map.json'
    Write-Host "Binary diffs will not render -- check $Report for their hashes and sizes."
}
finally {
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue }
}
