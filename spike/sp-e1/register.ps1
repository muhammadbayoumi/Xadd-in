# SP-E1 (#128): registers the spike's COM add-in for the current user only, so that an Excel instance the
# driver starts itself can connect it. LoadBehavior 0: Excel never loads it on its own; the driver connects
# it in its own instance and disconnects it before quitting. unregister.ps1 removes every key written here
# and any trace Excel leaves under the add-in's name.
# Run it in a real terminal: a sandboxed shell's registry writes do not reach Windows.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'traces.ps1')

$progId = 'mbiSpikeE1.Connect'
$clsid = '{5E1C7A20-8B4D-4E3B-9C61-2D7F0A6B9E14}'
$dll = Join-Path $PSScriptRoot 'src\SpE1Addin\bin\Release\SpE1Addin.dll'
if (-not (Test-Path $dll)) { throw "Build the add-in first: $dll" }
$codeBase = ([Uri](Resolve-Path $dll).Path).AbsoluteUri
$asm = 'SpE1Addin, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'

$before = @(Find-SpikeTraces)
"Traces of the spike before registering: $($before.Count)"
$before | ForEach-Object { "  $_" }

function Set-Default([string]$path, [string]$value) {
    if (-not (Test-Path $path)) { New-Item -Path $path -Force | Out-Null }
    Set-ItemProperty -Path $path -Name '(default)' -Value $value
}

Set-Default "HKCU:\Software\Classes\$progId" 'SpE1.Connect'
Set-Default "HKCU:\Software\Classes\$progId\CLSID" $clsid

$cls = "HKCU:\Software\Classes\CLSID\$clsid"
Set-Default $cls 'SpE1.Connect'
Set-Default "$cls\ProgId" $progId
New-Item -Path "$cls\Implemented Categories\{62C8FE65-4EBB-45e7-B440-6E39B2CDBF29}" -Force | Out-Null
foreach ($ip in @("$cls\InprocServer32", "$cls\InprocServer32\1.0.0.0")) {
    if ($ip.EndsWith('InprocServer32')) { Set-Default $ip 'mscoree.dll'; Set-ItemProperty $ip -Name 'ThreadingModel' -Value 'Both' }
    else { New-Item -Path $ip -Force | Out-Null }
    Set-ItemProperty $ip -Name 'Class' -Value 'SpE1.Connect'
    Set-ItemProperty $ip -Name 'Assembly' -Value $asm
    Set-ItemProperty $ip -Name 'RuntimeVersion' -Value 'v4.0.30319'
    Set-ItemProperty $ip -Name 'CodeBase' -Value $codeBase
}

$ai = "HKCU:\Software\Microsoft\Office\Excel\Addins\$progId"
New-Item -Path $ai -Force | Out-Null
Set-ItemProperty $ai -Name 'FriendlyName' -Value 'SP-E1 spike (temporary)'
Set-ItemProperty $ai -Name 'Description' -Value 'Temporary test add-in for issue 128; removed by unregister.ps1'
New-ItemProperty $ai -Name 'LoadBehavior' -Value 0 -PropertyType DWord -Force | Out-Null

"Registered $progId -> $codeBase (LoadBehavior 0, current user only)"
Get-ItemProperty $ai | Select-Object FriendlyName, LoadBehavior | Format-List
