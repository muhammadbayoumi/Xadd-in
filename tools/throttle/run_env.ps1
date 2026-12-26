# Test environment for the #30 first-run runs and #195's throttled check. Test tooling only.
#   run_env.ps1 -Fresh <runName>   moves any test data aside as <runName> and leaves the add-in folders empty
#   run_env.ps1 -ProxyOn           points the user's proxy settings at the local PAC (add-in hosts only);
#                                  saves the current settings to restore-state.json before its first change
#   run_env.ps1 -ProxyOff          restores the settings -ProxyOn saved, then deletes restore-state.json
#   run_env.ps1 -Excel             starts Excel with a blank workbook
#   run_env.ps1 -CloseExcel        closes Excel gracefully (blank, unmodified workbook: no prompt)
#   run_env.ps1 -Log               prints the newest add-in log path
#
# #195's folder names: -Fresh bak once for the machine's own folders, then -Fresh s0, s1, ... after
# each scenario. README.md beside this file has the whole procedure.
#
# Run it in a real terminal. Where a Claude session's shell is sandboxed, its registry and
# %LOCALAPPDATA% writes never reach Windows, so -Fresh, -ProxyOn and -ProxyOff would do nothing there.
#
# ASCII-only: a .ps1 without a BOM is read as ANSI by Windows PowerShell, and non-ASCII inside a
# string literal turns into mojibake that breaks the parser with misleading errors.
param([string]$Fresh, [switch]$ProxyOn, [switch]$ProxyOff, [switch]$Excel, [switch]$CloseExcel, [switch]$Log,
      [switch]$RestoreLegacy)

$ErrorActionPreference = 'Stop'
if ($RestoreLegacy -and (!$ProxyOff -or $ProxyOn)) { throw 'Use -RestoreLegacy only with -ProxyOff.' }
$scr = Split-Path -Parent $MyInvocation.MyCommand.Path
$local = Join-Path $env:LOCALAPPDATA 'MBI\mbiXaddin'
$roam = Join-Path $env:APPDATA 'MBI\mbiXaddin'
$is = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings'
$stateFile = Join-Path $scr 'restore-state.json'
$retryFile = "$stateFile.retry.tmp"

Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Inet { [DllImport("wininet.dll", SetLastError=true)]
  public static extern bool InternetSetOption(IntPtr h, int opt, IntPtr buf, int len); }
"@
function Refresh-Inet {
    foreach ($option in 39, 37) {
        if (-not [Inet]::InternetSetOption([IntPtr]::Zero, $option, [IntPtr]::Zero, 0)) {
            $code = [Runtime.InteropServices.Marshal]::GetLastWin32Error()
            throw "InternetSetOption($option) failed (Win32 error $code)."
        }
    }
}

if ($Fresh) {
    if (Get-Process EXCEL -ErrorAction SilentlyContinue) { throw 'Close Excel first.' }
    $paths = @($local)
    if ($roam -ine $local) { $paths += $roam }
    $paths = $paths | Where-Object { Test-Path -LiteralPath $_ }
    foreach ($p in $paths) {
        $dest = "$p.$Fresh"
        if (Test-Path -LiteralPath $dest) { throw "$dest already exists." }
    }

    $moved = @()
    try {
        foreach ($p in $paths) {
            Rename-Item -LiteralPath $p -NewName ((Split-Path $p -Leaf) + ".$Fresh")
            $moved += $p
        }
    } catch {
        foreach ($p in $moved) {
            try {
                Rename-Item -LiteralPath "$p.$Fresh" -NewName (Split-Path $p -Leaf)
            } catch {
                Write-Warning "Could not restore $p from $p.$Fresh. $_"
            }
        }
        throw
    }
    foreach ($p in $moved) { "moved $p -> $p.$Fresh" }
}

$pac = 'http://127.0.0.1:8899/proxy.pac'

function Test-LocalPac([string]$url) {
    $url = $url.Trim()
    return $url.Equals($pac, [StringComparison]::OrdinalIgnoreCase) -or
        $url.StartsWith($pac + '?', [StringComparison]::OrdinalIgnoreCase) -or
        $url.StartsWith($pac + '#', [StringComparison]::OrdinalIgnoreCase)
}

# The proxy serves /proxy.pac with or without a query. Bind this activation
# to the Windows user, checkout and exact recovery data without exposing them.
function Get-ProxyStateId([string]$json) {
    $identity = $sid + "`n" + $stateFile.ToUpperInvariant() + "`n" + $json.Trim()
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $hash = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($identity))
        return [BitConverter]::ToString($hash).Replace('-', '')
    } finally { $sha.Dispose() }
}

function Get-BoundPac([string]$json) {
    return $pac + '?state=' + (Get-ProxyStateId $json)
}

# The backup must remain intact until refresh and cleanup succeed. Record only
# a fingerprint of the expected manual policy, scoped to this exact backup.
function Get-RetryId($snapshot, $live) {
    $manual = ConvertTo-Json -InputObject @($live.ProxyEnable, $live.ProxyServer) -Compress
    Get-ProxyStateId ("restored`n" + $snapshot.Json.Trim() + "`n" + $manual)
}

function Test-RetryId([string]$expected) {
    if (!(Test-Path -LiteralPath $retryFile)) { return $false }
    $raw = Get-Content -LiteralPath $retryFile -Raw -Encoding UTF8
    return [object]::Equals(([string]$raw).Trim(), $expected)
}

function Test-PendingRestore($live, $snapshot) {
    # A receipt is valid only after the original PAC is back. A later change
    # to either manual field must still trigger the stale-backup guard.
    return [object]::Equals($live.AutoConfigURL, $snapshot.Settings.AutoConfigURL) -and
        (Test-RetryId (Get-RetryId $snapshot $live))
}

function ConvertFrom-ProxyState([string]$json) {
    $invalid = "Invalid proxy recovery data in $stateFile"
    # The writer emits four literal field names and scalar values. Count each
    # name before ConvertFrom-Json can discard duplicates. Keep strings intact.
    $string = '"(?:[^"\\\x00-\x1f]|\\(?:["\\/bfnrt]|u[0-9a-fA-F]{4}))*"'
    $field = '"(?<key>[A-Za-z]+)"\s*:\s*(?:' + $string + '|true|false|null|0|1)'
    $shape = '\A\s*\{\s*' + $field + '(?:\s*,\s*' + $field + '){3}\s*\}\s*\z'
    $match = [regex]::Match($json, $shape)
    if (!$match.Success) { throw $invalid }
    $keys = $match.Groups['key'].Captures | ForEach-Object { $_.Value }
    foreach ($key in 'HasAutoConfigURL', 'AutoConfigURL', 'ProxyEnable', 'ProxyServer') {
        if ($keys -cnotcontains $key) { throw "$invalid (missing or repeated field)" }
    }
    try { $state = ConvertFrom-Json -InputObject $json -ErrorAction Stop }
    catch { throw $invalid }
    $url = $state.AutoConfigURL
    if ($state.HasAutoConfigURL -isnot [bool] -or
        ($state.HasAutoConfigURL -and ($url -isnot [string] -or ($url.Length -gt 0 -and !$url.Trim()))) -or
        (!$state.HasAutoConfigURL -and $null -ne $url)) { throw "$invalid (PAC)" }
    if (Test-LocalPac $url) { throw "$invalid (test PAC saved as original)" }
    $enabled = $state.ProxyEnable
    if ($null -ne $enabled -and
        (($enabled -isnot [int] -and $enabled -isnot [long]) -or $enabled -notin 0, 1)) {
        throw "$invalid (ProxyEnable)"
    }
    if ($null -ne $state.ProxyServer -and $state.ProxyServer -isnot [string]) {
        throw "$invalid (ProxyServer)"
    }
    return $state
}

function Read-ProxyState([string]$path, [string]$expectedJson) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing proxy recovery file $path" }
    $raw = Get-Content -LiteralPath $path -Raw -Encoding UTF8
    if ($expectedJson -and ![string]::Equals(([string]$raw).Trim(), $expectedJson.Trim(), [StringComparison]::Ordinal)) {
        throw "Proxy recovery file did not match the saved settings: $path"
    }
    $settings = ConvertFrom-ProxyState $raw
    [pscustomobject]@{ Settings = $settings; Json = $raw }
}

function Assert-ProxyCompatible($live, $snapshot) {
    if ([object]::Equals($live.AutoConfigURL, (Get-BoundPac $snapshot.Json))) { return }
    if ([object]::Equals($live.AutoConfigURL, $pac)) {
        if ($RestoreLegacy) { return }
        throw "Unbound legacy PAC. Verify $stateFile before using -ProxyOff -RestoreLegacy."
    }
    $state = $snapshot.Settings
    if (![object]::Equals($live.AutoConfigURL, $state.AutoConfigURL) -or
        $live.ProxyEnable -ne $state.ProxyEnable -or
        ![object]::Equals($live.ProxyServer, $state.ProxyServer)) {
        if (Test-PendingRestore $live $snapshot) { return }
        throw "Recovery data conflicts with current proxy settings. Check $stateFile before retrying."
    }
}

function Remove-ProxyState([string]$expectedJson) {
    # Claim by same-directory rename before checking. Never unlink the public
    # name: another writer might already have published a different snapshot.
    $claim = "$stateFile.claim.$([guid]::NewGuid().ToString('N')).tmp"
    Rename-Item -LiteralPath $stateFile -NewName (Split-Path $claim -Leaf)
    try {
        $null = Read-ProxyState $claim $expectedJson
        Remove-Item -LiteralPath $claim
    } catch {
        $failure = $_
        try { Rename-Item -LiteralPath $claim -NewName (Split-Path $stateFile -Leaf) }
        catch { throw "$failure Could not return $claim to $stateFile. $_" }
        throw $failure
    }
    # The backup is gone. A leftover fingerprint can be cleared on the next
    # activation and cannot restore any settings on its own.
    if (Test-Path -LiteralPath $retryFile) {
        try { Remove-Item -LiteralPath $retryFile }
        catch { Write-Warning "Could not clear $retryFile. $_" }
    }
}

function Restore-ProxySettings($snapshot) {
    $state = $snapshot.Settings
    $live = Get-ItemProperty -Path $is
    Assert-ProxyCompatible $live $snapshot
    # If policy changed the manual server, keep its current enable flag too.
    $enable = $state.ProxyEnable
    if ($null -eq $enable -or ![object]::Equals($live.ProxyServer, $state.ProxyServer)) {
        $enable = $live.ProxyEnable
    }
    if (Test-LocalPac $live.AutoConfigURL) {
        if ($enable -ne $state.ProxyEnable -or ![object]::Equals($live.ProxyServer, $state.ProxyServer)) {
            # Verify the receipt before switching away from the bound PAC.
            $id = Get-RetryId $snapshot $live
            $id | Set-Content -LiteralPath $retryFile -Encoding UTF8
            if (!(Test-RetryId $id)) { throw "Could not verify $retryFile. Retry -ProxyOff." }
        }
        # Leave the test PAC in place until the other write has succeeded.
        if ($live.ProxyEnable -ne $enable) {
            Set-ItemProperty -Path $is -Name ProxyEnable -Value $enable
            if ((Get-ItemProperty -Path $is).ProxyEnable -ne $enable) {
                throw "Proxy settings do not match $stateFile. Retry -ProxyOff."
            }
        }
        if ($state.HasAutoConfigURL) {
            Set-ItemProperty -Path $is -Name AutoConfigURL -Value $state.AutoConfigURL
        } else {
            Remove-ItemProperty -Path $is -Name AutoConfigURL
        }
    }
    $actual = Get-ItemProperty -Path $is
    if (![object]::Equals($actual.AutoConfigURL, $state.AutoConfigURL) -or
        ![object]::Equals($actual.ProxyServer, $live.ProxyServer) -or $actual.ProxyEnable -ne $enable) {
        throw "Proxy settings do not match $stateFile. Retry -ProxyOff."
    }
    Refresh-Inet
}

function Enable-TestProxy {
    # Complete an interrupted restore first so a new activation captures
    # the current manual policy.
    if (Test-Path -LiteralPath $retryFile) {
        if (Test-Path -LiteralPath $stateFile) {
            $pending = Read-ProxyState $stateFile
            if (Test-PendingRestore (Get-ItemProperty -Path $is) $pending) {
                Refresh-Inet
                Remove-ProxyState $pending.Json
            }
        } else {
            Remove-Item -LiteralPath $retryFile
        }
    }
    # Save the machine's own settings once, before the first change, so -ProxyOff can put them back.
    # A second -ProxyOn keeps the first save: saving again would record the PAC as the original.
    $newJson = $null
    if (-not (Test-Path -LiteralPath $stateFile)) {
        $cur = Get-ItemProperty -Path $is
        if (Test-LocalPac $cur.AutoConfigURL) {
            throw "Test PAC active without $stateFile. Recover the original settings before retrying."
        }
        $saved = [ordered]@{
            ProxyEnable      = $cur.ProxyEnable
            ProxyServer      = $cur.ProxyServer
            HasAutoConfigURL = ($null -ne $cur.AutoConfigURL)
            AutoConfigURL    = $cur.AutoConfigURL
        }
        $newJson = $saved | ConvertTo-Json
        $null = ConvertFrom-ProxyState $newJson
        # Verify a sibling file, then rename without replacing a concurrent save.
        $stage = "$stateFile.$([guid]::NewGuid().ToString('N')).tmp"
        try {
            $newJson | Set-Content -LiteralPath $stage -Encoding UTF8
            $null = Read-ProxyState $stage $newJson
            Rename-Item -LiteralPath $stage -NewName (Split-Path $stateFile -Leaf)
        } finally {
            if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage }
        }
    }
    # OpenRead shares only read access on Windows. Hold it from verification
    # through installation and refresh so a writer cannot remove the backup.
    $activationError = $null
    $guard = (Get-Item -LiteralPath $stateFile -Force).OpenRead()
    try {
        $snapshot = Read-ProxyState $stateFile $newJson
        $live = Get-ItemProperty -Path $is
        Assert-ProxyCompatible $live $snapshot
        $boundPac = Get-BoundPac $snapshot.Json
        if ([object]::Equals($live.AutoConfigURL, $boundPac)) {
            # A refresh failure must not roll back a previous activation.
            Refresh-Inet
            "PAC on"
            return
        }
        if ($newJson) { "saved the current proxy settings to $stateFile" }
        try {
            New-ItemProperty -Path $is -Name AutoConfigURL -Value $boundPac -PropertyType String -Force | Out-Null
            if (![object]::Equals((Get-ItemProperty -Path $is).AutoConfigURL, $boundPac)) { throw 'PAC write failed.' }
            Refresh-Inet
            $null = Read-ProxyState $stateFile $snapshot.Json
        } catch {
            $activationError = $_.Exception.Message
            # Use the verified snapshot even if the path is no longer readable.
            try { Restore-ProxySettings $snapshot }
            catch {
                throw "Proxy activation failed ($activationError). Rollback failed ($($_.Exception.Message)). Keep $stateFile and retry -ProxyOff."
            }
        }
    } finally { $guard.Dispose() }

    if ($null -ne $activationError) {
        $message = "Proxy activation failed ($activationError). Original settings restored."
        try {
            $null = Read-ProxyState $stateFile $snapshot.Json
            Remove-ProxyState $snapshot.Json
        } catch { throw "$message Recovery file cleanup failed. $_" }
        throw $message
    }
    "PAC on"
}

if ($ProxyOn -or $ProxyOff) {
    # Only the creator owns this per-user mutex. Reject overlapping commands.
    $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $owner = $false
    $mutex = [Threading.Mutex]::new($true, "Global\XaddIn.Throttle.Proxy.$sid", [ref]$owner)
    try {
        if (!$owner) { throw 'Another proxy operation is in progress. Retry later.' }
        if ($ProxyOn) { Enable-TestProxy }
        if ($ProxyOff) {
            $snapshot = Read-ProxyState $stateFile
            Restore-ProxySettings $snapshot
            Remove-ProxyState $snapshot.Json
            "proxy settings restored"
        }
    } finally {
        if ($owner) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}

if ($Excel) { Start-Process excel.exe -ArgumentList ('"' + (Join-Path $scr 'blank.xlsx') + '"'); "excel started $(Get-Date -Format HH:mm:ss.fff)" }

if ($CloseExcel) {
    $p = Get-Process EXCEL -ErrorAction SilentlyContinue
    foreach ($x in $p) { $x.CloseMainWindow() | Out-Null }
    Start-Sleep -Seconds 4
    if (Get-Process EXCEL -ErrorAction SilentlyContinue) { "excel still running" } else { "excel closed" }
}

if ($Log) { Get-ChildItem (Join-Path $local 'Logs') -Filter *.log -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName }
