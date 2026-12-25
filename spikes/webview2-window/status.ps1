# What Excel and Windows hold for this user: add-ins, trust entries, Excel's disabled list, certificates. Reads only.
param([string]$Name = 'status')
$out = Join-Path $PSScriptRoot 'out'; New-Item -ItemType Directory -Force $out | Out-Null
$lines = & {
    '== add-ins'
    Get-ChildItem 'HKCU:\Software\Microsoft\Office\Excel\Addins' | ForEach-Object { $_.PSChildName + ' | LoadBehavior ' + $_.GetValue('LoadBehavior') + ' | ' + $_.GetValue('Manifest') }
    '== trust entries'
    Get-ChildItem 'HKCU:\Software\Microsoft\VSTO\Security\Inclusion' -ErrorAction SilentlyContinue | ForEach-Object { $_.PSChildName + ' | ' + $_.GetValue('Url') }
    '== add-in data'
    Get-ChildItem 'HKCU:\Software\Microsoft\Office\Excel\AddInsData','HKCU:\Software\Microsoft\Office\16.0\Excel\AddInLoadTimes' -ErrorAction SilentlyContinue | ForEach-Object { $_.PSChildName }
    '== disabled by Excel'
    Get-ChildItem 'HKCU:\Software\Microsoft\Office\16.0\Excel\Resiliency' -Recurse -ErrorAction SilentlyContinue | ForEach-Object { $_.Name + ' : ' + ($_.GetValueNames() -join ',') }
    '== certificates'
    Get-ChildItem Cert:\CurrentUser\My | ForEach-Object { $_.Thumbprint + ' | test certificate: ' + ($_.Subject -like '*MbiWebWindowTest*') }
    '== anything named MbiWebWindowTest'
    Get-ChildItem 'HKCU:\Software\Microsoft\Office','HKCU:\Software\Microsoft\VSTO','HKCU:\Software\Microsoft\VSTA' -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.Name -like '*MbiWebWindowTest*' -or ($_.GetValueNames() -join '|') -like '*MbiWebWindowTest*' } | ForEach-Object { $_.Name }
    '== data folder: ' + (Test-Path (Join-Path $env:LOCALAPPDATA 'MbiWebWindowTest'))
    'end'
}
$lines | Out-File (Join-Path $out ($Name + '.txt')) -Encoding utf8
$lines
