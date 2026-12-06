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
param([string]$Fresh, [switch]$ProxyOn, [switch]$ProxyOff, [switch]$Excel, [switch]$CloseExcel, [switch]$Log)

$ErrorActionPreference = 'Stop'
$scr = Split-Path -Parent $MyInvocation.MyCommand.Path
$local = Join-Path $env:LOCALAPPDATA 'MBI\mbiXaddin'
$roam = Join-Path $env:APPDATA 'MBI\mbiXaddin'
$is = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings'
$stateFile = Join-Path $scr 'restore-state.json'

Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Inet { [DllImport("wininet.dll", SetLastError=true)]
  public static extern bool InternetSetOption(IntPtr h, int opt, IntPtr buf, int len); }
"@
function Refresh-Inet { [Inet]::InternetSetOption([IntPtr]::Zero, 39, [IntPtr]::Zero, 0) | Out-Null; [Inet]::InternetSetOption([IntPtr]::Zero, 37, [IntPtr]::Zero, 0) | Out-Null }

if ($Fresh) {
    if (Get-Process EXCEL -ErrorAction SilentlyContinue) { throw 'Close Excel first.' }
    foreach ($p in @($local, $roam)) {
        if (Test-Path $p) {
            $dest = "$p.$Fresh"
            if (Test-Path $dest) { throw "$dest already exists." }
            Rename-Item -Path $p -NewName (Split-Path $dest -Leaf)
            "moved $p -> $dest"
        }
    }
}

if ($ProxyOn) {
    # Save the machine's own settings once, before the first change, so -ProxyOff can put them back.
    # A second -ProxyOn keeps the first save: saving again would record the PAC as the original.
    if (-not (Test-Path $stateFile)) {
        $cur = Get-ItemProperty -Path $is
        $saved = [ordered]@{
            ProxyEnable      = $cur.ProxyEnable
            ProxyServer      = $cur.ProxyServer
            HasAutoConfigURL = ($null -ne $cur.AutoConfigURL)
            AutoConfigURL    = $cur.AutoConfigURL
        }
        $saved | ConvertTo-Json | Set-Content -Path $stateFile -Encoding UTF8
        "saved the current proxy settings to $stateFile"
    }
    New-ItemProperty -Path $is -Name AutoConfigURL -Value 'http://127.0.0.1:8899/proxy.pac' -PropertyType String -Force | Out-Null
    Refresh-Inet
    "PAC on"
}

if ($ProxyOff) {
    if (-not (Test-Path $stateFile)) { throw "Nothing to restore: $stateFile does not exist. -ProxyOn saves it before its first change." }
    $state = Get-Content $stateFile -Raw | ConvertFrom-Json
    if ($state.HasAutoConfigURL) { Set-ItemProperty -Path $is -Name AutoConfigURL -Value $state.AutoConfigURL }
    else { Remove-ItemProperty -Path $is -Name AutoConfigURL -ErrorAction SilentlyContinue }
    if ($null -ne $state.ProxyEnable) { Set-ItemProperty -Path $is -Name ProxyEnable -Value $state.ProxyEnable }
    Refresh-Inet
    # Deleted only after a full restore, so a failed restore can be retried, and the next -ProxyOn
    # saves the settings as they are then.
    Remove-Item -Path $stateFile
    "proxy settings restored"
}

if ($Excel) { Start-Process excel.exe -ArgumentList ('"' + (Join-Path $scr 'blank.xlsx') + '"'); "excel started $(Get-Date -Format HH:mm:ss.fff)" }

if ($CloseExcel) {
    $p = Get-Process EXCEL -ErrorAction SilentlyContinue
    foreach ($x in $p) { $x.CloseMainWindow() | Out-Null }
    Start-Sleep -Seconds 4
    if (Get-Process EXCEL -ErrorAction SilentlyContinue) { "excel still running" } else { "excel closed" }
}

if ($Log) { Get-ChildItem (Join-Path $local 'Logs') -Filter *.log -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName }
