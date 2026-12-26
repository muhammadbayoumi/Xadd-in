# Removes everything build.ps1 added for this user, and nothing else: the registration, the trust entry, the VSTO
# metadata, the throwaway certificate and the data folder. Then writes out\after.txt and compares it with out\before.txt.
# ASCII only.
$here = $PSScriptRoot; $out = Join-Path $here 'out'
$manifest = 'spikes/webview2-window/addin/bin/Debug/MbiWebWindowTest.vsto'
$addin = 'HKCU:\Software\Microsoft\Office\Excel\Addins\MbiWebWindowTest'
if (Get-Process EXCEL -ErrorAction SilentlyContinue) { 'STOP: an Excel is open'; exit 1 }
if (Test-Path $addin) { Remove-Item $addin -Recurse -Confirm:$false }
# A recovery entry that an Excel of this test left: only one that names this test's own books folder.
$books = 'spikes\webview2-window\out\books\'
Get-ChildItem 'HKCU:\Software\Microsoft\Office\16.0\Excel\Resiliency\DocumentRecovery' -ErrorAction SilentlyContinue | ForEach-Object {
    $data = $_.GetValue($_.PSChildName)
    if ($data -is [byte[]] -and ([Text.Encoding]::Unicode.GetString($data) + [Text.Encoding]::Unicode.GetString($data, 1, $data.Length - 1 - (($data.Length - 1) % 2))).IndexOf($books, [StringComparison]::OrdinalIgnoreCase) -ge 0) { Remove-Item $_.PSPath -Confirm:$false }
}
# Excel's own notes about the add-in: keys and values with exactly its name.
Get-ChildItem 'HKCU:\Software\Microsoft\Office' -Recurse -ErrorAction SilentlyContinue | ForEach-Object {
    if ($_.PSChildName -eq 'MbiWebWindowTest') { Remove-Item $_.PSPath -Recurse -Confirm:$false }
    else { foreach ($v in $_.GetValueNames()) { if ($v -eq 'MbiWebWindowTest' -or $v -like 'MbiWebWindowTest.*') { Remove-ItemProperty $_.PSPath -Name $v } } }
}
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
for ($i = 0; $i -lt 20 -and (Test-Path $data); $i++) { Remove-Item $data -Recurse -Force -Confirm:$false -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 300 }
& (Join-Path $here 'status.ps1') -Name after | Out-Null
$diff = Compare-Object (Get-Content (Join-Path $out 'before.txt')) (Get-Content (Join-Path $out 'after.txt'))
$(if ($diff) { 'DIFFERENT FROM BEFORE:'; $diff | ForEach-Object { $_.SideIndicator + ' ' + $_.InputObject } } else { 'SAME AS BEFORE: nothing of the test add-in is left.' }) | Tee-Object (Join-Path $out 'removed.txt')
