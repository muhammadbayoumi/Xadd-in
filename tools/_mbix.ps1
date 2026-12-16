# _mbix.ps1 -- what which-build.ps1 and after-merge.ps1 both need to know. Dot-source it:
#
#   . (Join-Path $PSScriptRoot '_mbix.ps1')
#
# WHY THIS FILE EXISTS
# The merge gate on PR #59 found the add-in's HKCU key, the Manifest-to-path decode, the session-start
# marker and the %LOCALAPPDATA% layout each decided in two or three places - and the marker decided
# twice inside ONE file, with two different strings. By this project's own definition of DRY
# (mbiXaddin/GUIDE/DRY.md) that is a finding on sight: one piece of knowledge, one source of truth.
# The two new scripts read all four from here. Since #453 the render cache leaf is here as well, for
# the same reason: after-merge.ps1 had decided it for itself, a second copy of what Paths.cs owns.
# tools/use-addin.ps1 still holds its own copies of the key and the decode, and migrating it is
# issue #65: this file is not yet the only place, only the place the new tools use.
#
# It also holds Invoke-Git, which exists because of a defect the gate demonstrated: in Windows
# PowerShell 5.1, redirecting a native command's stderr wraps every stderr line in a
# NativeCommandError ErrorRecord, and under $ErrorActionPreference = 'Stop' that is TERMINATING. So
# `git ... 2>$null` followed by `if ($LASTEXITCODE -ne 0) { ... }` does not take the branch written
# for it - it kills the script, before the checks that matter. Measured: `which-build.ps1 -Baseline
# deadbeef` died at the git line and never printed checks 3, 4 or 5.
#
# ASCII-only: a .ps1 without a BOM is read as ANSI by Windows PowerShell, and non-ASCII inside a
# string literal turns into mojibake that breaks the parser with misleading errors.

# ---------------------------------------------------------------- the place each of these lives

# The bootstrap literal. It cannot be derived, because finding the checkout that holds Identity.cs
# requires reading this key first. Test-MbixLiterals below closes the loop: once the checkout IS known,
# it checks this against Identity.StorageKey, so drift is a loud failure instead of silence.
$script:MbixStorageKeyLiteral = 'mbiXaddin'
$script:MbixAddinKey = 'HKCU:\Software\Microsoft\Office\Excel\Addins\' + $script:MbixStorageKeyLiteral

# Produced at mbiXaddin/Bootstrap/AddinServices.cs:141, and held as a named const at
# mbiXaddin/UI/TaskPane/Views/LogViewerPanel.cs:352. Test-MbixLiterals checks that AddinServices.cs
# still produces it, so a renamed marker fails loudly rather than making check 5 match nothing.
$script:MbixSessionMarker = '>>> Core Orchestration: Starting <<<'

# The render cache, as a leaf under the root Get-MbixLocalPath builds: Cache, then Renders. Both are
# mbiXaddin/Core/Paths.cs's to decide (CacheDir = Path.Combine(LocalRoot, "Cache"); RenderCacheDir =
# Path.Combine(CacheDir, "Renders")), and Test-MbixLiterals reads both back out of Paths.cs to check
# this copy. after-merge.ps1 clears the folder when a merge moves an icon - its key is the icon
# manifest version, not the build (#63) - so a stale copy here would clear a folder that is not there.
$script:MbixRenderCacheLeaf = 'Cache\Renders'

# ---------------------------------------------------------------- git, without the terminating trap

<#
.SYNOPSIS
Run git and return its exit code and output, without the NativeCommandError trap.
.DESCRIPTION
Sets $ErrorActionPreference to Continue for the duration, so a git that writes to stderr cannot
terminate the caller. stderr is kept SEPARATE from stdout: with 2>&1 into the pipeline, PowerShell
delivers stderr lines as ErrorRecord objects and stdout lines as strings, so they can be told apart.
Folding them together put `warning: in the working copy of '...', LF will be replaced by CRLF` into a
list of changed file names, where it read as a phantom dirty file.

Two more things it does, each for a measured defect:
  - it decodes git's output as UTF-8. Windows PowerShell 5.1 decodes a native command's stdout with
    [Console]::OutputEncoding, which on this machine is the OEM code page 437, so every non-ASCII
    literal - and this codebase puts em dashes in many log strings - came back as mojibake. A
    mojibake literal is never found by `git grep` at the baseline, so it was counted as NEW, and then
    never found in the DLL, so it was reported ABSENT: under chcp 437, 10 of 84 real markers read
    absent against 2 under UTF-8, and the extra 8 all contained an em dash.
  - it collects lines into a List[string]. `$a += $x` copies the whole array on every line, so it is
    quadratic: 7,574 lines took 5.7 s and 17,428 took 37.6 s, against under a second for a List.

Returns a hashtable:
  Code  - git's exit code
  Out   - stdout as a single trimmed string
  Lines - stdout as an array, suitable for parsing
  Err   - stderr as a single trimmed string, for messages only
Callers check Code and parse Lines. Never redirect git's stderr to $null anywhere in these tools.
#>
function Invoke-Git {
    # Deliberately NOT ValueFromRemainingArguments, and deliberately not [CmdletBinding()]: loose
    # arguments are bound against this function's own parameters first, so a git flag that looks like
    # one is swallowed or rejected. Measured: `Invoke-Git -Repo $r grep -F -q -e $pat ...` died with
    # "the parameter name 'e' is ambiguous. Possible matches include: -ErrorAction -ErrorVariable."
    # An explicit array at every call site makes that impossible.
    param(
        [Parameter(Mandatory = $true, Position = 0)][string]$Repo,
        [Parameter(Mandatory = $true, Position = 1)][string[]]$GitArgs
    )
    $savedPref = $ErrorActionPreference
    $savedEnc = [Console]::OutputEncoding
    $ErrorActionPreference = 'Continue'
    try {
        [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
        $all = @('-c', 'core.quotepath=off', '-C', $Repo) + $GitArgs
        $stdout = New-Object 'System.Collections.Generic.List[string]'
        $stderr = New-Object 'System.Collections.Generic.List[string]'
        # A foreach STATEMENT over the collected output, not a ForEach-Object pipeline: measured on a
        # 17,428-line diff, 0.71 s against 1.66 s.
        $raw = & git @all 2>&1
        $code = $LASTEXITCODE
        foreach ($item in $raw) {
            if ($item -is [System.Management.Automation.ErrorRecord]) { $stderr.Add([string]$item) }
            else { $stdout.Add([string]$item) }
        }
        return @{
            Code  = $code
            Out   = ($stdout -join "`n").Trim()
            Lines = $stdout.ToArray()
            Err   = ($stderr -join "`n").Trim()
        }
    }
    finally {
        [Console]::OutputEncoding = $savedEnc
        $ErrorActionPreference = $savedPref
    }
}

<# The trimmed first line of a git command that is expected to succeed, or $null.
   Same explicit-array rule as Invoke-Git, for the same reason. #>
function Get-GitValue {
    param(
        [Parameter(Mandatory = $true, Position = 0)][string]$Repo,
        [Parameter(Mandatory = $true, Position = 1)][string[]]$GitArgs
    )
    $r = Invoke-Git $Repo $GitArgs
    if ($r.Code -ne 0) { return $null }
    if ($r.Lines.Count -eq 0) { return $null }
    return ([string]$r.Lines[0]).Trim()
}

<#
.SYNOPSIS
What git said when it failed: its stderr if there is any, else its stdout.
.DESCRIPTION
Used only to build a message. Invoke-Git keeps the two streams apart so that parsing reads stdout
alone, which means a failure message has to look in both places.
#>
function Get-GitSaid {
    param($Result)
    if ($Result.Err) { return $Result.Err }
    return $Result.Out
}

# ---------------------------------------------------------------- the registration, read once

<#
.SYNOPSIS
Read Excel's add-in registration and resolve it to a checkout.
.DESCRIPTION
Returns a hashtable, or $null when there is no registration at all:
  Manifest, LoadBehavior - the raw registry values
  VstoPath, BinDir, DllPath - the deployment on disk
  Checkout - the repository root, or $null when BinDir is not a checkout build folder
  Config - Debug or Release, or $null
  IsDevBuild - $true only when Checkout is set AND it holds a .git
A null Checkout means this is not a development build - an installed release loads from the ClickOnce
store - and the caller must REFUSE rather than fall back to its own checkout. Falling back compares an
installed release's DLL against an unrelated repository's commits and prints an authoritative-looking
answer, which is the exact lie these tools exist to prevent.
#>
function Get-MbixRegistration {
    if (-not (Test-Path $script:MbixAddinKey)) { return $null }
    $reg = Get-ItemProperty $script:MbixAddinKey

    # Production does the same decode at mbiXaddin/Infrastructure/Update/UpdateService.cs:565,
    # building the key from Identity.StorageKey; that copy is correct by construction.
    $vsto = $null
    if ($reg.Manifest) {
        $vsto = $reg.Manifest -replace '^file:///', '' -replace '\|vstolocal$', '' -replace '/', '\'
    }

    $binDir = $null
    $checkout = $null
    $config = $null
    if ($vsto) { $binDir = Split-Path -Parent $vsto }
    if ($binDir -and ($binDir -match ('^(.*)\\' + [regex]::Escape($script:MbixStorageKeyLiteral) + '\\bin\\(Debug|Release)$'))) {
        $checkout = $Matches[1]
        $config = $Matches[2]
    }

    $dll = $null
    if ($binDir) { $dll = Join-Path $binDir ($script:MbixStorageKeyLiteral + '.dll') }

    return @{
        Manifest     = $reg.Manifest
        LoadBehavior = $reg.LoadBehavior
        VstoPath     = $vsto
        BinDir       = $binDir
        DllPath      = $dll
        Checkout     = $checkout
        Config       = $config
        IsDevBuild   = [bool]($checkout -and (Test-Path (Join-Path $checkout '.git')))
    }
}

# ---------------------------------------------------------------- close the loop on the literals

<#
.SYNOPSIS
Check the bootstrap literals against the C# that owns them. Returns an array of drift messages, empty
when everything agrees.
.DESCRIPTION
Identity.cs owns VendorKey and StorageKey and marks them "DO NOT change after the first release";
AddinServices.cs produces the session-start marker; Paths.cs builds the render cache. These tools
cannot read a C# const at run time, so they hold copies - and this turns each copy into a CHECKED
copy. A file that cannot be read is a drift message, not a pass.

It also reads VendorKey into $script:MbixVendorKey, which Get-MbixLocalPath needs. That is a side
effect, so the callers that use Get-MbixLocalPath call this first, and Get-MbixLocalPath falls back to
the documented default only when this has not run.
#>
function Test-MbixLiterals {
    param([Parameter(Mandatory = $true)][string]$Checkout)
    $drift = @()

    $identity = Join-Path $Checkout ($script:MbixStorageKeyLiteral + '\Core\Identity.cs')
    if (Test-Path $identity) {
        $t = Get-Content $identity -Raw
        $m = [regex]::Match($t, 'StorageKey\s*=\s*"([^"]+)"')
        if ($m.Success -and $m.Groups[1].Value -ne $script:MbixStorageKeyLiteral) {
            $drift += ('Identity.StorageKey is "' + $m.Groups[1].Value + '" but these tools assume "' +
                $script:MbixStorageKeyLiteral + '" - the registry key and every path below are wrong.')
        }
        $v = [regex]::Match($t, 'VendorKey\s*=\s*"([^"]+)"')
        if ($v.Success) { $script:MbixVendorKey = $v.Groups[1].Value }
    }
    else { $drift += ('Could not read ' + $identity + ' to check the storage keys.') }

    $svc = Join-Path $Checkout ($script:MbixStorageKeyLiteral + '\Bootstrap\AddinServices.cs')
    if (Test-Path $svc) {
        if (-not (Select-String -Path $svc -SimpleMatch -Pattern $script:MbixSessionMarker -Quiet)) {
            $drift += ('The session-start marker "' + $script:MbixSessionMarker +
                '" is not in AddinServices.cs any more, so the control marker and check 5 are both stale.')
        }
    }
    else { $drift += ('Could not read ' + $svc + ' to check the session-start marker.') }

    # Paths.cs builds the render cache in two steps - CacheDir under the local root, RenderCacheDir
    # under CacheDir - so it is read in two steps and put back together for the comparison.
    $paths = Join-Path $Checkout ($script:MbixStorageKeyLiteral + '\Core\Paths.cs')
    if (Test-Path $paths) {
        $t = Get-Content $paths -Raw
        $cache = [regex]::Match($t, 'CacheDir\s*=\s*Path\.Combine\(\s*LocalRoot\s*,\s*"([^"]+)"\s*\)')
        $render = [regex]::Match($t, 'RenderCacheDir\s*=\s*Path\.Combine\(\s*CacheDir\s*,\s*"([^"]+)"\s*\)')
        if ($cache.Success -and $render.Success) {
            $leaf = $cache.Groups[1].Value + '\' + $render.Groups[1].Value
            if ($leaf -ne $script:MbixRenderCacheLeaf) {
                $drift += ('Paths.cs puts the render cache at ' + $leaf + ' but these tools assume ' +
                    $script:MbixRenderCacheLeaf + ' - after-merge.ps1 would clear a folder that is not there.')
            }
        }
        else {
            $drift += ('Could not read how ' + $paths + ' builds CacheDir and RenderCacheDir, so the' +
                ' render cache leaf ' + $script:MbixRenderCacheLeaf + ' is unchecked.')
        }
    }
    else { $drift += ('Could not read ' + $paths + ' to check the render cache leaf.') }

    return $drift
}

# ---------------------------------------------------------------- the add-in's own folders

<#
.SYNOPSIS
A folder under the add-in's LocalApplicationData root, as Core/Paths.cs lays it out:
%LOCALAPPDATA%\<VendorKey>\<StorageKey>, with Logs, Cache and Icons beneath it and the render cache
at Cache\Renders (that leaf is $script:MbixRenderCacheLeaf, checked against Paths.cs). Call
Test-MbixLiterals first so VendorKey is read from Identity.cs.
#>
function Get-MbixLocalPath {
    param([string]$Leaf)
    $vendor = $script:MbixVendorKey
    if (-not $vendor) { $vendor = 'MBI' }
    $root = Join-Path (Join-Path $env:LOCALAPPDATA $vendor) $script:MbixStorageKeyLiteral
    if ($Leaf) { return Join-Path $root $Leaf }
    return $root
}

<#
.SYNOPSIS
Every Excel Resiliency DisabledItems entry on this machine, for every installed Office version, each
marked by whether it is THIS add-in.
.DESCRIPTION
Three defects closed here, each found by a gate pass on PR #59:
  - the first version hard-coded Office 16.0, so any other version was skipped in silence;
  - the second counted the key's value NAMES, so any disabled item - another add-in, an XLL - raised
    a verdict against mbiXaddin. The names are opaque; the value DATA is a binary blob that names the
    item, as UTF-16. This decodes it and asks whether it mentions this add-in;
  - an empty key (Office leaves one behind once an item is re-enabled) is not a verdict.
Returns an array of hashtables: Version, Name, Mine, Text.
#>
function Get-MbixDisabledItems {
    $entries = @()
    $root = 'HKCU:\Software\Microsoft\Office'
    if (-not (Test-Path $root)) { return $entries }
    $versions = @(Get-ChildItem $root -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -match '^\d+\.\d+$' })
    foreach ($ver in $versions) {
        $k = Join-Path $ver.PSPath 'Excel\Resiliency\DisabledItems'
        if (-not (Test-Path $k)) { continue }
        $key = Get-Item $k -ErrorAction SilentlyContinue
        if (-not $key) { continue }
        foreach ($name in @($key.Property)) {
            $data = $key.GetValue($name)
            $text = ''
            if ($data -is [byte[]]) { $text = [System.Text.Encoding]::Unicode.GetString($data) }
            elseif ($data) { $text = [string]$data }
            $mine = ($text -match [regex]::Escape($script:MbixStorageKeyLiteral))
            $entries += @{ Version = $ver.PSChildName; Name = $name; Mine = $mine; Text = $text }
        }
    }
    # Plain return, and the caller wraps it in @(). Returning ', $entries' AS WELL nested the list one
    # level deep: @() then held one element - the whole list - so $_.Mine member-enumerated and two
    # disabled entries for OTHER add-ins read as 'Excel has DISABLED this add-in'. Found by round 3.
    return $entries
}
