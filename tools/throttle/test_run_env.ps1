# Run in a fresh PowerShell process. All external effects are simulated.
$ErrorActionPreference = 'Stop'
$sut = Join-Path $PSScriptRoot 'run_env.ps1'
$save = Join-Path $PSScriptRoot 'restore-state.json'
$localRoot = Join-Path $PSScriptRoot 'FakeLocal'
$roamRoot = Join-Path $PSScriptRoot 'FakeRoaming'
$localDir = Join-Path $localRoot 'MBI\mbiXaddin'
$roamDir = Join-Path $roamRoot 'MBI\mbiXaddin'
$originalPac = 'https://example.org/CaseSensitive.pac'
$testPac = 'http://127.0.0.1:8899/proxy.pac'

$boundPattern = '^' + [regex]::Escape($testPac) + '\?state=[A-F0-9]{64}$'
$replacement = '{"HasAutoConfigURL":true,"AutoConfigURL":"new.pac","ProxyEnable":1,"ProxyServer":null}'

class Inet {
    static [int] $FailOn
    static [string] $Calls
    static [bool] InternetSetOption([IntPtr]$h, [int]$opt, [IntPtr]$buf, [int]$len) {
        [Inet]::Calls += "$opt,"
        if ($opt -ne [Inet]::FailOn) { return $true }
        [Inet]::FailOn = 0
        return $false
    }
}
function Add-Type {}
function Get-Process {}
function Join-Path($Path, $ChildPath) {
    if ($checkout -and $ChildPath -eq 'restore-state.json') { $Path = $checkout }
    Microsoft.PowerShell.Management\Join-Path $Path $ChildPath
}
function Test-Path([Alias('LiteralPath')]$Path) { $files.ContainsKey($Path) }
function Get-Item([Alias('LiteralPath')]$Path, [switch]$Force) {
    if (!$files.ContainsKey($Path)) { throw "Missing $Path" }
    if ($fault -eq 'busyFile') { throw 'Backup is busy' }
    $lease
}
function Get-Content([Alias('LiteralPath')]$Path, [switch]$Raw, $Encoding) {
    if ($Path -eq $stateFile -and $lease.Held) { $lease.Reads++ }
    $files[$Path]
}
function Set-Content {
    param([Alias('LiteralPath')]$Path, $Encoding, [Parameter(ValueFromPipeline)]$Value)
    process {
        $writes.Add('save')
        if ($fault -eq 'drop') { return }
        if ($fault -eq 'replace') { $Value = $savedJson }
        $files[$Path] = $Value
    }
}
function Remove-Item([Alias('LiteralPath')]$Path) {
    if ($Path -eq $stateFile -or $Path -like '*.claim.*.tmp') {
        if ($fault -eq 'lateReplacement') { $files[$stateFile] = $replacement }
        if ($fault -eq 'overlap') { Assert-Busy 'ProxyOn' }
        if ($fault -eq 'delete') { throw 'File in use' }
        $writes.Add('delete')
    }
    $files.Remove($Path)
}
function Get-ItemProperty { [pscustomobject]$registry }
function New-ItemProperty($Path, $Name, $Value, $PropertyType, [switch]$Force) {
    if ($fault -eq 'overlap') { Assert-Busy 'ProxyOff' }
    $writes.Add('install')
    if ($lease.Held -and $lease.Reads) { $lease.GuardedInstall = $true }
    # Force even a non-cooperating storage provider to exercise rollback.
    if ($fault -eq 'swapAtInstall') { $files[$stateFile] = $replacement }
    if ($fault -eq 'dropAtInstall') { $files.Remove($stateFile) }
    if ($fault -ne 'install') { $registry[$Name] = $Value }
}
function Set-ItemProperty($Path, $Name, $Value) {
    $writes.Add('set')
    if ($Name -ne $fault) { $registry[$Name] = $Value }
}
function Remove-ItemProperty {
    [CmdletBinding()]
    param($Path, $Name)
    $writes.Add('remove')
    if ($fault -eq 'denied') { Write-Error 'PAC removal denied'; return }
    if ($fault -eq 'ignored') { return }
    if (!$registry.ContainsKey($Name)) { Write-Error 'Value already absent'; return }
    $registry.Remove($Name)
}
function Rename-Item([Alias('LiteralPath')]$Path, $NewName) {
    if ($Path -eq $stateFile -and $lease.Held) { throw 'Backup still open' }
    $target = [IO.Path]::Combine((Split-Path $Path -Parent), $NewName)
    if ($Path -eq $stateFile -and $fault -eq 'beforeClaim') { $files[$Path] = $replacement }
    if ($target -eq $stateFile) {
        $writes.Add('publish')
        if ($fault -eq 'collision') {
            $files[$target] = 'concurrent save'
            throw 'Destination exists'
        }
    } elseif ($Path -ne $stateFile) {
        $moves.Add($Path)
    }
    if ($locked -and $Path -eq $roamDir) { throw 'Roaming folder locked' }
    if (!$files.ContainsKey($Path)) { throw "Missing $Path" }
    $files.Add($target, $files[$Path])
    $files.Remove($Path)
    if ($target -eq $stateFile -and $fault -eq 'afterRename') { $files[$target] = $savedJson }
}

function Assert-Throws($action, $pattern) {
    try { & $action | Out-Null } catch {
        if ($_.Exception.Message -notlike $pattern) { throw }
        return
    }
    throw "Expected failure matching $pattern"
}

function Assert-Busy($operation) {
    $fault = $null
    $switches = @{ $operation = $true }
    Assert-Throws { & $sut @switches } '*Another proxy operation*'
    $blocked.Add($operation)
}

$failures = [Collections.Generic.List[string]]::new()
function Test-Case($name, $body) {
    $files = @{ $localDir = 'local'; $roamDir = 'roaming'; $save = $savedJson }
    $registry = @{ AutoConfigURL = $testPac; ProxyEnable = 1 }
    $writes = [Collections.Generic.List[string]]::new()
    $blocked = [Collections.Generic.List[string]]::new()
    $moves = [Collections.Generic.List[string]]::new()
    $lease = [pscustomobject]@{ Held = $false; Reads = 0; GuardedInstall = $false }
    $lease | Add-Member ScriptMethod OpenRead { $this.Held = $true; $this.Reads = 0; $this }
    $lease | Add-Member ScriptMethod Dispose { $this.Held = $false }
    $checkout = $null
    $locked = $false
    [Inet]::FailOn = 0
    [Inet]::Calls = ''
    $fault = $null
    $oldLocal, $oldRoam = $env:LOCALAPPDATA, $env:APPDATA
    try {
        $env:LOCALAPPDATA = $localRoot
        $env:APPDATA = $roamRoot
        & $body | Out-Null
        if ($lease.Held) { throw 'Leaked the recovery file handle' }
        "PASS $name"
    } catch {
        $failures.Add("$name - $_")
    } finally {
        $env:LOCALAPPDATA = $oldLocal
        $env:APPDATA = $oldRoam
    }
}

$savedJson = '{"HasAutoConfigURL":false,"AutoConfigURL":null,"ProxyEnable":0,"ProxyServer":null}'
$invalidCases = [ordered]@{
    empty = ''
    spaces = '   '
    nullValue = 'null'
    emptyObject = '{}'
    truncated = '{"HasAutoConfigURL":'
    array = "[$savedJson]"
    noFlag = $savedJson.Replace('"HasAutoConfigURL":false,', '')
    noUrl = $savedJson.Replace('"AutoConfigURL":null,', '')
    noEnable = $savedJson.Replace('"ProxyEnable":0,', '')
    noServer = $savedJson.Replace(',"ProxyServer":null', '')
    stringFlag = $savedJson.Replace('false', '"false"')
    unexpectedUrl = $savedJson.Replace('"AutoConfigURL":null', '"AutoConfigURL":"old.pac"')
    nullUrl = $savedJson.Replace('false', 'true')
    blankUrl = $savedJson.Replace('false', 'true').Replace('"AutoConfigURL":null', '"AutoConfigURL":" "')
    numericUrl = $savedJson.Replace('false', 'true').Replace('"AutoConfigURL":null', '"AutoConfigURL":1')
    badEnable = $savedJson.Replace(':0,', ':2,')
    stringEnable = $savedJson.Replace(':0,', ':"0",')
    badServer = $savedJson.Replace('"ProxyServer":null', '"ProxyServer":1')
    duplicateFlag = $savedJson.Replace('{', '{"HasAutoConfigURL":true,')
    duplicateValue = $savedJson.Replace('{', '{"ProxyEnable":0,')
    caseAlias = $savedJson.Replace('{', '{"proxyenable":1,')
    escapedKey = $savedJson.Replace('{', '{"\u0048asAutoConfigURL":true,')
    fourKeys = $savedJson.Replace('"ProxyServer":null', '"ProxyEnable":1')
    savedTestPac = $savedJson.Replace('false', 'true').Replace('"AutoConfigURL":null', ('"AutoConfigURL":"' + $testPac + '"'))
}
foreach ($sample in $invalidCases.GetEnumerator()) {
    foreach ($action in 'ProxyOn', 'ProxyOff') {
        Test-Case "$action rejects $($sample.Key) without writing" {
            $files[$save] = $sample.Value
            $registry.AutoConfigURL = $originalPac
            $fault = 'install'
            $switches = @{ $action = $true }
            Assert-Throws { & $sut @switches } '*Invalid proxy recovery data*'
            if ($writes.Count -or !$files.ContainsKey($save) -or $files[$save] -cne $sample.Value -or
                $registry.AutoConfigURL -cne $originalPac -or $registry.ProxyEnable -ne 1) {
                throw 'Changed settings or damaged the recovery file'
            }
        }
    }
}
foreach ($mode in 'drop', 'replace') {
    Test-Case "Failed save cannot poison a retry ($mode)" {
        $files.Remove($save)
        $registry.AutoConfigURL = $originalPac
        $fault = $mode
        $pattern = if ($mode -eq 'drop') { '*Missing proxy recovery file*' } else { '*did not match*' }
        Assert-Throws { & $sut -ProxyOn } $pattern
        if (($writes -join ',') -ne 'save' -or $files.ContainsKey($save) -or $files.Count -ne 2 -or
            $registry.AutoConfigURL -cne $originalPac -or $registry.ProxyEnable -ne 1) {
            throw 'Failed save left state behind'
        }
        $fault = $null
        $writes.Clear()
        & $sut -ProxyOn
        if (($writes -join ',') -ne 'save,publish,install' -or $registry.AutoConfigURL -cnotmatch $boundPattern) {
            throw 'Backup must be published before installation'
        }
        & $sut -ProxyOff
        if ($registry.AutoConfigURL -cne $originalPac -or $registry.ProxyEnable -ne 1 -or
            $files.Count -ne 2) { throw 'Retry lost the original settings' }
    }
}
Test-Case 'A concurrent save survives publication failure' {
    $files.Remove($save)
    $registry.AutoConfigURL = $originalPac
    $fault = 'collision'
    Assert-Throws { & $sut -ProxyOn } '*Destination exists*'
    if ($files[$save] -cne 'concurrent save' -or $files.Count -ne 3 -or
        ($writes -join ',') -ne 'save,publish') { throw 'Unsafe publication' }
}
Test-Case 'Missing backup while the test PAC is active' {
    $files.Remove($save)
    $registry.AutoConfigURL = $testPac
    Assert-Throws { & $sut -ProxyOn } '*Test PAC active without*'
    Assert-Throws { & $sut -ProxyOff } '*Missing proxy recovery file*'
    if ($writes.Count -or $files.ContainsKey($save) -or $registry.AutoConfigURL -cne $testPac) {
        throw 'Reconstructed a missing backup from the test PAC'
    }
}
Test-Case 'Quoted field names inside values are data' {
    $files.Remove($save)
    $registry.AutoConfigURL = $originalPac
    $value = 'proxy "HasAutoConfigURL":true, C:\example'
    $registry.ProxyServer = $value
    & $sut -ProxyOn
    if (($files[$save] | ConvertFrom-Json).ProxyServer -cne $value) { throw 'Changed value' }
    & $sut -ProxyOff
}
Test-Case 'A missing ProxyEnable value survives a round trip' {
    $files.Remove($save)
    $registry.AutoConfigURL = 'test.pac'
    $registry.Remove('ProxyEnable')
    $registry.ProxyServer = 'proxy.example.org:8080'
    & $sut -ProxyOn
    & $sut -ProxyOff
    if ($registry.ContainsKey('ProxyEnable') -or $registry.AutoConfigURL -cne 'test.pac' -or
        $files.ContainsKey($save)) { throw 'Failed to restore nullable proxy settings' }
}

function Start-SavedProxy {
    $state = $files[$save] | ConvertFrom-Json
    $registry.Clear()
    if ($state.HasAutoConfigURL) { $registry.AutoConfigURL = $state.AutoConfigURL }
    $registry.ProxyEnable = $state.ProxyEnable
    & $sut -ProxyOn
    if ($registry.AutoConfigURL -cnotmatch $boundPattern) { throw 'Missing activation ID' }
    $registry.ProxyEnable = 1
    $writes.Clear()
}

foreach ($case in 'denied', 'ignored', 39, 37) {
    Test-Case "ProxyOff preserves recovery data on $case" {
        Start-SavedProxy
        $fault = $case
        $pattern = switch ($case) {
            'denied'  { '*PAC removal denied*' }
            'ignored' { '*do not match*' }
            default   { [Inet]::FailOn = $fault; "InternetSetOption($fault) failed*" }
        }
        Assert-Throws { & $sut -ProxyOff } $pattern
        if ($files[$save] -ne $savedJson) { throw 'Lost recovery data' }
    }
}
Test-Case 'ProxyOff removes the test PAC and clears recovery data on success' {
    Start-SavedProxy
    & $sut -ProxyOff
    if ($registry.ContainsKey('AutoConfigURL') -or $files.ContainsKey($save) -or
        $registry.ProxyEnable -ne 0) { throw 'Incomplete restore' }
}
Test-Case 'ProxyOff retry succeeds when the PAC is already absent' {
    $registry.Remove('AutoConfigURL')
    $registry.ProxyEnable = 0
    & $sut -ProxyOff
    if ($files.ContainsKey($save) -or $registry.ProxyEnable -ne 0) { throw 'Incomplete restore' }
}

Test-Case 'Repeated activation preserves the original PAC' {
    $files.Remove($save)
    $registry.AutoConfigURL = $originalPac
    & $sut -ProxyOn
    if ($registry.AutoConfigURL -cnotmatch $boundPattern) { throw 'PAC missing' }
    & $sut -ProxyOn
    $registry.ProxyEnable = 0
    & $sut -ProxyOff
    if ($registry.AutoConfigURL -cne $originalPac -or $registry.ProxyEnable -ne 1 -or
        $files.ContainsKey($save)) { throw 'Original settings lost' }
}
foreach ($property in 'AutoConfigURL', 'ProxyEnable') {
    Test-Case "ProxyOff detects an ignored $property write" {
        $before = '{"HasAutoConfigURL":true,"AutoConfigURL":"old.pac","ProxyEnable":0,"ProxyServer":null}'
        $files[$save] = $before
        Start-SavedProxy
        $fault = $property
        Assert-Throws { & $sut -ProxyOff } '*do not match*'
        if ($files[$save] -cne $before) { throw 'Lost recovery data' }
        $fault = $null
        & $sut -ProxyOff
        if ($registry.AutoConfigURL -cne 'old.pac' -or $registry.ProxyEnable -ne 0 -or
            $files.ContainsKey($save)) { throw 'Restore retry failed' }
    }
}
foreach ($option in 39, 37) {
    Test-Case "ProxyOn rolls back a failed WinINet call ($option)" {
        $files.Remove($save)
        $registry.AutoConfigURL = $originalPac
        [Inet]::FailOn = $option
        Assert-Throws { & $sut -ProxyOn } "*InternetSetOption($option)*settings restored*"
        if ($registry.AutoConfigURL -cne $originalPac -or $files.ContainsKey($save)) {
            throw 'Activation rollback failed'
        }
    }
}
Test-Case 'ProxyOn detects an ignored PAC installation' {
    $files.Remove($save)
    $registry.AutoConfigURL = 'test.pac'
    $fault = 'install'
    Assert-Throws { & $sut -ProxyOn } '*PAC write failed*settings restored*'
    if ($registry.AutoConfigURL -ne 'test.pac' -or $files.ContainsKey($save)) { throw 'Bad rollback' }
}
Test-Case 'Failed activation and rollback leave a usable recovery file' {
    $files.Remove($save)
    $registry.Remove('AutoConfigURL')
    $fault = 'denied'
    [Inet]::FailOn = 37
    Assert-Throws { & $sut -ProxyOn } '*Rollback failed*retry -ProxyOff*'
    $saved = $files[$save] | ConvertFrom-Json
    if ($saved.HasAutoConfigURL -ne $false -or $saved.ProxyEnable -ne 1) { throw 'Bad backup' }
    $fault = $null
    & $sut -ProxyOff
    if ($registry.ContainsKey('AutoConfigURL') -or $files.ContainsKey($save)) { throw 'Retry failed' }
}

function Invoke-BadPublication {
    $files.Remove($save)
    $registry.AutoConfigURL = $originalPac
    $fault = 'afterRename'
    Assert-Throws { & $sut -ProxyOn } '*did not match*'
}
function Assert-StaleBackupRejected {
    $before = $files[$save]
    $settings = $registry | ConvertTo-Json
    $writes.Clear()
    Assert-Throws { & $sut -ProxyOn } '*conflicts with current*'
    Assert-Throws { & $sut -ProxyOff } '*conflicts with current*'
    if ($writes.Count -or $files[$save] -cne $before -or
        ($registry | ConvertTo-Json) -cne $settings) { throw 'Stale backup changed live state' }
}
Test-Case 'Backup replaced after publication' {
    Invoke-BadPublication
    if (($writes -join ',') -ne 'save,publish' -or $files[$save] -cne $savedJson -or
        $registry.AutoConfigURL -cne $originalPac -or $registry.ProxyEnable -ne 1) {
        throw 'Overwrote competing save or changed the registry'
    }
}
Test-Case 'Retry after failed final verification' {
    Invoke-BadPublication
    Assert-StaleBackupRejected
}
Test-Case 'Settings changed after failed backup deletion' {
    Start-SavedProxy
    $fault = 'delete'
    Assert-Throws { & $sut -ProxyOff } '*File in use*'
    if ($registry.ContainsKey('AutoConfigURL') -or $registry.ProxyEnable -ne 0 -or
        $files[$save] -cne $savedJson) { throw 'Unexpected state before policy change' }
    $fault = $null
    $registry.AutoConfigURL = $originalPac
    $registry.ProxyEnable = 1
    Assert-StaleBackupRejected
}
Test-Case 'ProxyOn and ProxyOff cannot overlap during installation or deletion' {
    $registry.Remove('AutoConfigURL')
    $registry.ProxyEnable = 0
    $fault = 'overlap'
    & $sut -ProxyOn
    if (!$files.ContainsKey($save) -or $registry.AutoConfigURL -cnotmatch $boundPattern) { throw 'Lost backup' }
    & $sut -ProxyOff
    if (($blocked -join ',') -ne 'ProxyOff,ProxyOn' -or $files.ContainsKey($save) -or
        $registry.ContainsKey('AutoConfigURL')) { throw 'Competing operation was not blocked' }
}
Test-Case 'Restore an existing empty REG_SZ from an older backup' {
    $files[$save] = '{"HasAutoConfigURL":true,"AutoConfigURL":"","ProxyEnable":1,"ProxyServer":null}'
    Assert-Throws { & $sut -ProxyOn } '*Unbound legacy*'
    Assert-Throws { & $sut -ProxyOff } '*Unbound legacy*'
    if ($writes.Count) { throw 'Unverified legacy restore' }
    & $sut -ProxyOff -RestoreLegacy
    if (!$registry.ContainsKey('AutoConfigURL') -or $registry.AutoConfigURL -cne '' -or
        $files.ContainsKey($save)) { throw 'Empty PAC was lost' }
}
Test-Case 'Activate and restore with an empty REG_SZ' {
    $files.Remove($save)
    $registry.AutoConfigURL = ''
    & $sut -ProxyOn
    $state = $files[$save] | ConvertFrom-Json
    if (!$state.HasAutoConfigURL -or $state.AutoConfigURL -cne '' -or
        $registry.AutoConfigURL -cnotmatch $boundPattern) { throw 'Empty PAC was not backed up' }
    & $sut -ProxyOff
    if (!$registry.ContainsKey('AutoConfigURL') -or $registry.AutoConfigURL -cne '' -or
        $files.ContainsKey($save)) { throw 'Empty PAC did not survive activation' }
}

Test-Case 'A stale checkout cannot restore over another checkout' {
    Start-SavedProxy
    $fault = 'delete'
    Assert-Throws { & $sut -ProxyOff } '*File in use*'
    $fault = $null
    $registry.AutoConfigURL = $originalPac
    $registry.ProxyEnable = 1
    $other = Join-Path $PSScriptRoot 'OtherCheckout'
    $otherSave = Join-Path $other 'restore-state.json'
    $checkout = $other
    & $sut -ProxyOn
    $active = $files[$otherSave]
    $checkout = $null
    Assert-StaleBackupRejected
    Assert-Throws { & $sut -ProxyOff -RestoreLegacy } '*conflicts with current*'
    if (!$active -or $files[$otherSave] -cne $active -or $files[$save] -cne $savedJson) {
        throw 'Lost a recovery file'
    }
    $checkout = $other
    & $sut -ProxyOff
    if ($registry.AutoConfigURL -cne $originalPac -or $registry.ProxyEnable -ne 1 -or
        $files.ContainsKey($otherSave) -or $files[$save] -cne $savedJson) { throw 'Wrong restore' }
}
Test-Case 'A copied snapshot in a different checkout is rejected' {
    Start-SavedProxy
    $checkout = Join-Path $PSScriptRoot 'OtherCheckout'
    $otherSave = Join-Path $checkout 'restore-state.json'
    $files[$otherSave] = $files[$save]
    Assert-StaleBackupRejected
    if ($files[$otherSave] -cne $savedJson) { throw 'Changed the copy' }
}
Test-Case 'A different snapshot in the active checkout is rejected' {
    Start-SavedProxy
    $files[$save] = $replacement
    Assert-StaleBackupRejected
}
Test-Case 'A missing bound snapshot cannot be regenerated from the PAC' {
    Start-SavedProxy
    $files.Remove($save)
    Assert-Throws { & $sut -ProxyOn } '*Test PAC active without*'
    if ($writes.Count -or $files.ContainsKey($save)) { throw 'Saved the bound PAC' }
}
Test-Case 'A replacement just before deletion survives' {
    Start-SavedProxy
    $fault = 'lateReplacement'
    & $sut -ProxyOff
    if ($files[$save] -cne $replacement -or $files.Count -ne 3 -or
        $registry.ContainsKey('AutoConfigURL')) { throw 'Deleted a replacement or leaked a claim' }
}
Test-Case 'A replacement just before the rename is returned intact' {
    Start-SavedProxy
    $fault = 'beforeClaim'
    Assert-Throws { & $sut -ProxyOff } '*did not match*'
    if ($files[$save] -cne $replacement -or $files.Count -ne 3) { throw 'Lost the replacement' }
}
foreach ($field in 'ProxyEnable', 'ProxyServer', 'PAC path case') {
    Test-Case "Reject a conflict only in $field" {
        $files.Remove($save)
        $registry.AutoConfigURL = $originalPac
        $registry.ProxyServer = 'proxy.example.org:8080'
        & $sut -ProxyOn
        $fault = 'delete'
        Assert-Throws { & $sut -ProxyOff } '*File in use*'
        $fault = $null
        switch ($field) {
            'ProxyEnable' { $registry.ProxyEnable = 0 }
            'ProxyServer' { $registry.ProxyServer = 'proxy.example.org:8888' }
            'PAC path case' { $registry.AutoConfigURL = $originalPac.Replace('Case', 'case') }
        }
        Assert-StaleBackupRejected
    }
}

Test-Case 'Activation holds the verified backup open until the final read' {
    Start-SavedProxy
    if (!$lease.GuardedInstall -or $lease.Reads -lt 2 -or $lease.Held) { throw 'Unsafe backup lifetime' }
}
Test-Case 'A busy backup prevents installation' {
    $registry.Remove('AutoConfigURL')
    $registry.ProxyEnable = 0
    $fault = 'busyFile'
    Assert-Throws { & $sut -ProxyOn } '*Backup is busy*'
    if ($writes.Count -or $files[$save] -cne $savedJson) { throw 'Changed state while busy' }
}
foreach ($failure in 'swapAtInstall', 'dropAtInstall') {
    Test-Case "Rollback uses verified settings on $failure" {
        $files.Remove($save)
        $registry.AutoConfigURL = $originalPac
        $fault = $failure
        Assert-Throws { & $sut -ProxyOn } '*activation failed*Original settings restored*'
        if ($registry.AutoConfigURL -cne $originalPac -or $registry.ProxyEnable -ne 1) {
            throw 'Left the test PAC active'
        }
        if ($failure -eq 'swapAtInstall' -and $files[$save] -cne $replacement) { throw 'Lost replacement' }
        if ($failure -eq 'dropAtInstall' -and $files.ContainsKey($save)) { throw 'Unexpected backup' }
    }
}
foreach ($option in 39, 37) {
    Test-Case "A repeated activation failing option $option preserves the active session" {
        Start-SavedProxy
        $before = $registry.AutoConfigURL
        [Inet]::FailOn = $option
        Assert-Throws { & $sut -ProxyOn } "*InternetSetOption($option)*"
        if ($writes.Count -or $registry.AutoConfigURL -cne $before -or $files[$save] -cne $savedJson) {
            throw 'Rolled back an earlier activation'
        }
        & $sut -ProxyOff
        if ($registry.ContainsKey('AutoConfigURL') -or $files.ContainsKey($save)) { throw 'Restore failed' }
    }
}
function Start-ChangedPolicy {
    $files.Remove($save)
    $registry.AutoConfigURL = $originalPac
    $registry.ProxyServer = 'old.example.org:8080'
    $registry.ProxyEnable = 0
    & $sut -ProxyOn
    $registry.ProxyServer = 'new.example.org:8080'
    $registry.ProxyEnable = 1
}

foreach ($failure in 39, 37, 'delete') {
    Test-Case "ProxyOff retries after a manual policy change and $failure failure" {
        Start-ChangedPolicy
        if ($failure -eq 'delete') {
            $fault = 'delete'
            $pattern = '*File in use*'
        } else {
            [Inet]::FailOn = $failure
            $pattern = "InternetSetOption($failure) failed*"
        }
        Assert-Throws { & $sut -ProxyOff } $pattern
        if (!$files.ContainsKey($save) -or $registry.AutoConfigURL -cne $originalPac -or
            $registry.ProxyEnable -ne 1 -or $registry.ProxyServer -cne 'new.example.org:8080') {
            throw 'Lost recovery data or changed the policy'
        }

        $fault = $null
        $writes.Clear()
        [Inet]::Calls = ''
        & $sut -ProxyOff
        if ([Inet]::Calls -ne '39,37,' -or $files.ContainsKey($save) -or $files.Count -ne 2 -or
            $writes -contains 'set' -or $writes -contains 'remove' -or $writes -contains 'install' -or
            $registry.AutoConfigURL -cne $originalPac -or $registry.ProxyEnable -ne 1 -or
            $registry.ProxyServer -cne 'new.example.org:8080') { throw 'Incomplete or unsafe retry' }
    }
}
Test-Case 'A second policy change invalidates a pending restore retry' {
    Start-ChangedPolicy
    [Inet]::FailOn = 37
    Assert-Throws { & $sut -ProxyOff } '*InternetSetOption(37)*'
    $registry.ProxyServer = 'third.example.org:8080'
    Assert-StaleBackupRejected
}
Test-Case 'An unverified retry record leaves the test PAC and backup intact' {
    Start-ChangedPolicy
    $bound = $registry.AutoConfigURL
    $backup = $files[$save]
    $fault = 'drop'
    Assert-Throws { & $sut -ProxyOff } '*Could not verify*'
    if ($registry.AutoConfigURL -cne $bound -or $files[$save] -cne $backup) {
        throw 'Lost the active binding before the retry record was verified'
    }
    $fault = $null
    & $sut -ProxyOff
    if ($files.Count -ne 2 -or $registry.AutoConfigURL -cne $originalPac) { throw 'Retry failed' }
}
Test-Case 'A retry record cannot authorize a different backup with the same PAC' {
    Start-ChangedPolicy
    [Inet]::FailOn = 39
    Assert-Throws { & $sut -ProxyOff } '*InternetSetOption(39)*'
    $files[$save] = $files[$save].Replace('old.example.org', 'other.example.org')
    Assert-StaleBackupRejected
}
Test-Case 'Reactivation after failed cleanup uses the verified policy' {
    Start-ChangedPolicy
    $fault = 'delete'
    Assert-Throws { & $sut -ProxyOff } '*File in use*'
    $fault = $null
    & $sut -ProxyOn
    if ($registry.AutoConfigURL -cnotmatch $boundPattern) { throw 'Reactivation failed' }
    & $sut -ProxyOff
    if ($registry.AutoConfigURL -cne $originalPac -or $files.ContainsKey($save) -or
        $registry.ProxyServer -cne 'new.example.org:8080' -or $registry.ProxyEnable -ne 1) {
        throw 'Reactivation lost the updated policy'
    }
}
Test-Case 'Manual proxy policy changes survive restoration of the original PAC' {
    Start-ChangedPolicy
    & $sut -ProxyOff
    if ($registry.AutoConfigURL -cne $originalPac -or $registry.ProxyEnable -ne 1 -or
        $registry.ProxyServer -cne 'new.example.org:8080' -or $files.ContainsKey($save)) {
        throw 'Mixed the old enable flag with the new policy server'
    }
}

Test-Case 'Fresh moves a shared profile directory only once' {
    $env:APPDATA = $localRoot.ToUpperInvariant()
    $files.Remove($roamDir)
    & $sut -Fresh s1
    if ($moves.Count -ne 1 -or $files["$localDir.s1"] -ne 'local' -or
        $files.ContainsKey($localDir)) { throw 'Incorrect shared backup' }
}
Test-Case 'Fresh checks both destinations before the first rename' {
    $files["$roamDir.s1"] = 'existing'
    Assert-Throws { & $sut -Fresh s1 } '*already exists*'
    if ($moves.Count -or $files["$roamDir.s1"] -ne 'existing') { throw 'Moved data on conflict' }
}
Test-Case 'Fresh rolls back the first rename if the second fails' {
    $locked = $true
    Assert-Throws { & $sut -Fresh s1 } '*Roaming folder locked*'
    if ($files[$localDir] -ne 'local' -or $files[$roamDir] -ne 'roaming' -or
        $files.ContainsKey("$localDir.s1") -or $files.ContainsKey("$roamDir.s1")) {
        throw 'Incomplete rollback'
    }
}
Test-Case 'Fresh moves both folders on success' {
    & $sut -Fresh s1
    if ($files["$localDir.s1"] -ne 'local' -or $files["$roamDir.s1"] -ne 'roaming' -or
        $files.ContainsKey($localDir) -or $files.ContainsKey($roamDir)) { throw 'Incorrect backups' }
}
if ($failures.Count) { throw ($failures -join [Environment]::NewLine) }
