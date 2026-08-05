# use-addin.ps1 -- switch Excel between the Visual Studio build and the installed release, and repair
# the registration when Office demotes it.
#
#   powershell.exe -ExecutionPolicy Bypass -File tools\use-addin.ps1            # what is active now
#   powershell.exe -ExecutionPolicy Bypass -File tools\use-addin.ps1 -Dev       # use the VS build
#   powershell.exe -ExecutionPolicy Bypass -File tools\use-addin.ps1 -Restore   # put back what -Dev replaced
#   powershell.exe -ExecutionPolicy Bypass -File tools\use-addin.ps1 -Repair    # LoadBehavior 2 -> 3
#
# WHY THIS EXISTS
# The VS build and the ClickOnce release are the same add-in as far as Office is concerned: both own
#   HKCU\Software\Microsoft\Office\Excel\Addins\mbiXaddin
# so installing a release silently overwrites the dev registration and vice versa. The symptom is not
# an error message - the add-in just stops appearing in Excel, and LoadBehavior quietly becomes 2.
# Uninstalling one of them to get the other back is a heavy fix for a one-value problem.
#
# LoadBehavior: 3 = load at startup, 2 = Office tried, the load FAILED, and Office demoted it,
# 0 = off. A 2 is a symptom, never a cause - repairing it lets Excel try again, it does not fix
# whatever made the load fail.
#
# ASCII-only: a .ps1 without a BOM is read as ANSI by Windows PowerShell, and non-ASCII inside a
# string literal turns into mojibake that breaks the parser with misleading errors.

[CmdletBinding(DefaultParameterSetName = 'Status')]
param(
    [Parameter(ParameterSetName = 'Dev')][switch]$Dev,
    [Parameter(ParameterSetName = 'Restore')][switch]$Restore,
    [Parameter(ParameterSetName = 'Repair')][switch]$Repair
)

$ErrorActionPreference = 'Stop'

$AddinKey = 'HKCU:\Software\Microsoft\Office\Excel\Addins\mbiXaddin'
$SaveKey  = 'HKCU:\Software\mbiXaddin\AddinSwitch'   # ours, not Office's - safe to keep state in
$root     = Split-Path -Parent $PSScriptRoot

function Get-DevManifest {
    foreach ($cfg in 'Debug', 'Release') {
        $p = Join-Path $root ('mbiXaddin\bin\' + $cfg + '\mbiXaddin.vsto')
        if (Test-Path $p) { return $p }
    }
    return $null
}

function Format-Kind([string]$manifest) {
    if (-not $manifest) { return 'none' }
    if ($manifest -match 'bin[\\/](Debug|Release)') { return 'VS build (' + $Matches[1] + ')' }
    if ($manifest -match 'Apps.2\.0|ClickOnce') { return 'installed release' }
    return 'other'
}

function Show-Status {
    Write-Host ''
    if (-not (Test-Path $AddinKey)) {
        Write-Host '  Excel has NO mbiXaddin registration at all.' -ForegroundColor Yellow
        Write-Host '  Run with -Dev to point it at the Visual Studio build.'
        Write-Host ''
        return
    }
    $p = Get-ItemProperty $AddinKey
    $kind = Format-Kind $p.Manifest

    Write-Host ('  active       : ' + $kind)
    Write-Host ('  manifest     : ' + $p.Manifest)
    Write-Host ('  LoadBehavior : ' + $p.LoadBehavior + '  ' + $(
        switch ([int]$p.LoadBehavior) {
            3 { '(loads at startup)' }
            2 { '(DEMOTED - the last load failed; -Repair lets Excel try again)' }
            0 { '(disabled)' }
            default { '' }
        }))

    # A registration pointing at a file that is not there is the other silent failure.
    $file = $p.Manifest -replace '^file:///', '' -replace '\|vstolocal$', '' -replace '/', '\'
    if ($file -and -not (Test-Path $file)) {
        Write-Host ('  TARGET MISSING: ' + $file) -ForegroundColor Red
        Write-Host '                  build the project, or run with -Dev' -ForegroundColor Yellow
    }

    if (Test-Path $SaveKey) {
        $s = Get-ItemProperty $SaveKey
        Write-Host ('  saved        : ' + (Format-Kind $s.Manifest) + '  (-Restore brings it back)')
    }
    Write-Host ''
}

switch ($PSCmdlet.ParameterSetName) {

    'Dev' {
        $vsto = Get-DevManifest
        if (-not $vsto) {
            Write-Host ''
            Write-Host '  No built manifest found. Build the project in Visual Studio first.' -ForegroundColor Yellow
            Write-Host ('  Looked for mbiXaddin.vsto under ' + (Join-Path $root 'mbiXaddin\bin\{Debug,Release}')) -ForegroundColor DarkGray
            Write-Host ''
            exit 1
        }

        # Save whatever is there now, but never overwrite a saved release registration with a dev one -
        # that would lose the only record of how to get back.
        if (Test-Path $AddinKey) {
            $cur = (Get-ItemProperty $AddinKey).Manifest
            if ($cur -and (Format-Kind $cur) -ne (Format-Kind $vsto)) {
                if (-not (Test-Path $SaveKey)) { New-Item $SaveKey -Force | Out-Null }
                Set-ItemProperty $SaveKey -Name Manifest -Value $cur
                Set-ItemProperty $SaveKey -Name LoadBehavior -Value (Get-ItemProperty $AddinKey).LoadBehavior -Type DWord
                Write-Host ('  saved the current registration (' + (Format-Kind $cur) + ') for -Restore')
            }
        } else {
            New-Item $AddinKey -Force | Out-Null
            Set-ItemProperty $AddinKey -Name FriendlyName -Value 'mbiXaddin'
            Set-ItemProperty $AddinKey -Name Description  -Value 'mbiXaddin'
        }

        $uri = 'file:///' + ($vsto -replace '\\', '/') + '|vstolocal'
        Set-ItemProperty $AddinKey -Name Manifest -Value $uri
        Set-ItemProperty $AddinKey -Name LoadBehavior -Value 3 -Type DWord
        Show-Status
    }

    'Restore' {
        if (-not (Test-Path $SaveKey)) {
            Write-Host ''
            Write-Host '  Nothing saved. -Restore only undoes a previous -Dev.' -ForegroundColor Yellow
            Write-Host '  To go back to the released add-in, install it normally - ClickOnce writes its own registration.'
            Write-Host ''
            exit 1
        }
        $s = Get-ItemProperty $SaveKey
        if (-not (Test-Path $AddinKey)) { New-Item $AddinKey -Force | Out-Null }
        Set-ItemProperty $AddinKey -Name Manifest -Value $s.Manifest
        Set-ItemProperty $AddinKey -Name LoadBehavior -Value 3 -Type DWord
        Remove-Item $SaveKey -Force
        Show-Status
    }

    'Repair' {
        if (-not (Test-Path $AddinKey)) {
            Write-Host ''
            Write-Host '  No registration to repair. Run with -Dev.' -ForegroundColor Yellow
            Write-Host ''
            exit 1
        }
        $before = (Get-ItemProperty $AddinKey).LoadBehavior
        Set-ItemProperty $AddinKey -Name LoadBehavior -Value 3 -Type DWord
        Write-Host ''
        Write-Host ('  LoadBehavior ' + $before + ' -> 3')
        if ([int]$before -eq 2) {
            Write-Host '  Note: 2 meant the last load FAILED. This only lets Excel try again -' -ForegroundColor Yellow
            Write-Host '  if it fails once more it will go back to 2, and the real cause is elsewhere.' -ForegroundColor Yellow
        }
        Show-Status
    }

    default { Show-Status }
}
