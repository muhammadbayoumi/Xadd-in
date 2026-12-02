# _mbix.ps1 -- what which-build.ps1 and after-merge.ps1 both need to know. Dot-source it:
#
#   . (Join-Path $PSScriptRoot '_mbix.ps1')
#
# WHY THIS FILE EXISTS
# The merge gate on PR #59 found the add-in's HKCU key, the Manifest-to-path decode, the session-start
# marker and the %LOCALAPPDATA% layout each decided in two or three places - and the marker decided
# twice inside ONE file, with two different strings. By this project's own definition of DRY
# (mbiXaddin/GUIDE/DRY.md) that is a finding on sight: one piece of knowledge, one source of truth.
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

# ---------------------------------------------------------------- the one place each of these lives

# The bootstrap literal. It cannot be derived, because finding the checkout that holds Identity.cs
# requires reading this key first. Assert-StorageKey below closes the loop: once the checkout IS
# known, it checks this against Identity.StorageKey, so drift is a loud failure instead of silence.
$script:MbixStorageKeyLiteral = 'mbiXaddin'
$script:MbixAddinKey = 'HKCU:\Software\Microsoft\Office\Excel\Addins\' + $script:MbixStorageKeyLiteral

# Produced at mbiXaddin/Bootstrap/AddinServices.cs:141 and already held as a named const at
# mbiXaddin/UI/TaskPane/Views/LogViewerPanel.cs:352. This is the third reader, not a fourth decider:
# Assert-SessionMarker checks it against the C# const.
$script:MbixSessionMarker = '>>> Core Orchestration: Starting <<<'

# ---------------------------------------------------------------- git, without the terminating trap

<#
.SYNOPSIS
Run git and return its exit code and output together, without the NativeCommandError trap.
.DESCRIPTION
Sets $ErrorActionPreference to Continue for the duration, so a git that writes to stderr cannot
terminate the caller. stderr is kept SEPARATE from stdout: with 2>&1 into the pipeline, PowerShell
delivers stderr lines as ErrorRecord objects and stdout lines as strings, so they can be told apart.
That separation matters - folding them together put `warning: in the working copy of '...', LF will
be replaced by CRLF` into a list of changed file names, where it read as a phantom dirty file.
Returns a hashtable:
  Code  - git's exit code
  Out   - stdout as a single trimmed string
  Lines - stdout as an array, suitable for parsing
  Err   - stderr as a single trimmed string, for messages only
Callers check Code and parse Lines. Never use `2>$null` on git anywhere in these tools.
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
    $saved = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $all = @('-C', $Repo) + $GitArgs
        $raw = & git @all 2>&1
        $code = $LASTEXITCODE
        $stdout = @()
        $stderr = @()
        foreach ($item in $raw) {
            if ($item -is [System.Management.Automation.ErrorRecord]) { $stderr += [string]$item }
            else { $stdout += [string]$item }
        }
        return @{
            Code  = $code
            Out   = (($stdout -join "`n")).Trim()
            Lines = @($stdout)
            Err   = (($stderr -join "`n")).Trim()
        }
    }
    finally { $ErrorActionPreference = $saved }
}

<# Convenience: the trimmed first line of a git command that is expected to succeed, or $null.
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

# ---------------------------------------------------------------- the registration, read once

<#
.SYNOPSIS
Read Excel's add-in registration and resolve it to a checkout.
.DESCRIPTION
Returns a hashtable, or $null when there is no registration at all:
  Manifest     - the raw registry value
  LoadBehavior - the raw registry value
  VstoPath     - the .vsto file on disk
  BinDir       - the folder holding it
  DllPath      - mbiXaddin.dll beside it
  Checkout     - the repository root, or $null when BinDir is not a checkout build folder
  Config       - Debug or Release, or $null
  IsDevBuild   - $true only when Checkout is set AND it holds a .git
A null Checkout means this is not a development build - an installed release loads from the ClickOnce
store - and the caller must REFUSE rather than fall back to its own checkout. The gate found that
falling back compares an installed release's DLL against an unrelated repository's commits and prints
an authoritative-looking answer, which is the exact lie these tools exist to prevent.
#>
function Get-MbixRegistration {
    if (-not (Test-Path $script:MbixAddinKey)) { return $null }
    $reg = Get-ItemProperty $script:MbixAddinKey

    # The decode: strip the file:/// scheme, the |vstolocal suffix, and swap separators. Production
    # does the same at mbiXaddin/Infrastructure/Update/UpdateService.cs:565 (it builds the key from
    # Identity.StorageKey, which is why Assert-StorageKey exists below).
    $vsto = $null
    if ($reg.Manifest) {
        $vsto = $reg.Manifest -replace '^file:///', '' -replace '\|vstolocal$', '' -replace '/', '\'
    }

    $binDir = $null
    $checkout = $null
    $config = $null
    if ($vsto) { $binDir = Split-Path -Parent $vsto }
    if ($binDir -and ($binDir -match '^(.*)\\' + [regex]::Escape($script:MbixStorageKeyLiteral) + '\\bin\\(Debug|Release)$')) {
        $checkout = $Matches[1]
        $config = $Matches[2]
    }

    return @{
        Manifest     = $reg.Manifest
        LoadBehavior = $reg.LoadBehavior
        VstoPath     = $vsto
        BinDir       = $binDir
        DllPath      = $(if ($binDir) { Join-Path $binDir ($script:MbixStorageKeyLiteral + '.dll') } else { $null })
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
Paths.cs owns the AppData layout; AddinServices.cs produces the session-start marker. These tools
cannot read a C# const at run time, so they hold copies - and this turns each copy into a CHECKED
copy. A mismatch is reported, not silently tolerated.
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
                '" is not in AddinServices.cs any more, so the control marker and the log scan are both stale.')
        }
    }
    else { $drift += ('Could not read ' + $svc + ' to check the session-start marker.') }

    return $drift
}

# ---------------------------------------------------------------- the add-in's own folders

if (-not $script:MbixVendorKey) { $script:MbixVendorKey = 'MBI' }

<#
.SYNOPSIS
A folder under the add-in's LocalApplicationData root, as Core/Paths.cs lays it out.
.DESCRIPTION
Paths.cs:30-46 builds LocalRoot as %LOCALAPPDATA%\<VendorKey>\<StorageKey>, with Logs, Cache and
Icons beneath it and the render cache at Cache\Renders. Call Test-MbixLiterals first so VendorKey is
read from Identity.cs rather than assumed.
#>
function Get-MbixLocalPath {
    param([string]$Leaf)
    $root = Join-Path (Join-Path $env:LOCALAPPDATA $script:MbixVendorKey) $script:MbixStorageKeyLiteral
    if ($Leaf) { return Join-Path $root $Leaf }
    return $root
}

<#
.SYNOPSIS
The Excel Resiliency DisabledItems keys that exist on this machine, for every installed Office
version, with how many entries each holds.
.DESCRIPTION
The gate found two defects in the previous check: it hard-coded Office 16.0, so any other version was
skipped in silence; and it raised a verdict from the key's EXISTENCE, while Office leaves the key
behind empty once an item is re-enabled. This enumerates the versions and counts the entries, so an
empty key is reported as empty.
#>
function Get-MbixDisabledItems {
    $found = @()
    $root = 'HKCU:\Software\Microsoft\Office'
    if (-not (Test-Path $root)) { return $found }
    foreach ($ver in (Get-ChildItem $root -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -match '^\d+\.\d+$' })) {
        $k = Join-Path $ver.PSPath 'Excel\Resiliency\DisabledItems'
        if (Test-Path $k) {
            $names = @((Get-Item $k).Property)
            $found += @{ Version = $ver.PSChildName; Key = $k; Count = $names.Count; Names = $names }
        }
    }
    return $found
}

<#
.SYNOPSIS
What git said when it failed: its stderr if there is any, else its stdout.
.DESCRIPTION
Used only to build a message. Invoke-Git keeps the two streams apart so that parsing reads stdout
alone, which means a failure message has to look in both places - git sends some diagnostics to
stdout and most to stderr.
#>
function Get-GitSaid {
    param($Result)
    if ($Result.Err) { return $Result.Err }
    return $Result.Out
}
