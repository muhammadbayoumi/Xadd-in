# Removes everything build.ps1 added for this user, and nothing else: the registration, the trust entry, the VSTO
# metadata, the throwaway certificate and the data folder. Then writes out\after.txt and compares it with out\before.txt.
# ASCII only.
$here = $PSScriptRoot; $out = Join-Path $here 'out'
$manifest = 'spikes/webview2-window/addin/bin/Debug/MbiWebWindowTest.vsto'
$addin = 'HKCU:\Software\Microsoft\Office\Excel\Addins\MbiWebWindowTest'
if (Test-Path $addin) { Remove-Item $addin -Recurse -Confirm:$false }
Get-ChildItem 'HKCU:\Software\Microsoft\VSTO\Security\Inclusion' -ErrorAction SilentlyContinue |
    Where-Object { [string]$_.GetValue('Url') -like "*$manifest" } | ForEach-Object { Remove-Item $_.PSPath -Recurse -Confirm:$false }
$meta = 'HKCU:\Software\Microsoft\VSTO\SolutionMetadata'
if (Test-Path $meta) {
    $key = Get-Item $meta
    foreach ($name in $key.GetValueNames() | Where-Object { $_ -like "*$manifest*" }) {
        $id = [string]$key.GetValue($name)
        if ($id -match '^\{?[0-9a-fA-F-]{36}\}?$' -and (Test-Path (Join-Path $meta $id))) { Remove-Item (Join-Path $meta $id) -Recurse -Confirm:$false }
        Remove-ItemProperty $meta -Name $name
    }
}
$thumb = Join-Path $out 'thumbprint.txt'
if (Test-Path $thumb) {
    $cert = 'Cert:\CurrentUser\My\' + (Get-Content $thumb).Trim()
    if ((Test-Path $cert) -and (Get-Item $cert).Subject -eq 'CN=MbiWebWindowTest (throwaway)') { Remove-Item $cert -DeleteKey -Confirm:$false }
}
$data = Join-Path $env:LOCALAPPDATA 'MbiWebWindowTest'
if (Test-Path $data) { Remove-Item $data -Recurse -Force -Confirm:$false }
& (Join-Path $here 'status.ps1') -Name after | Out-Null
$diff = Compare-Object (Get-Content (Join-Path $out 'before.txt')) (Get-Content (Join-Path $out 'after.txt'))
if ($diff) { 'DIFFERENT FROM BEFORE:'; $diff | Format-Table -AutoSize -Wrap } else { 'SAME AS BEFORE: nothing of the test add-in is left.' }
