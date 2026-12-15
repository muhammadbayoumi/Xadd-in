# Registers, removes or lists the spike's per-user COM add-in keys. run-spike.ps1 starts this script through
# WMI (Win32_Process.Create) because the Claude app's own shells see a virtualised HKCU: their writes never
# reach the Excel that COM starts (measured 2026-12-16, RECORD.md "Plumbing"). Never touches other add-ins' keys.
param([ValidateSet('register','unregister','query')][string]$Mode, [string]$Dll, [string]$Log)
$progId = 'SpSWindowSpike.Connect'
$clsid = '{6B1C2D33-7A51-4C7E-9E0B-5F1A2B3C4D51}'
$keys = @("HKCU:\Software\Classes\$progId", "HKCU:\Software\Classes\CLSID\$clsid", "HKCU:\Software\Microsoft\Office\Excel\Addins\$progId",
          'HKCU:\Software\SpSWindowSpikeProbe')
function L($m) { Add-Content $Log ("{0:HH:mm:ss.fff} [{1}] {2}" -f (Get-Date), $Mode, $m) }
function Set-Default([string]$path, [string]$value) {
    if (-not (Test-Path $path)) { New-Item -Path $path -Force | Out-Null }
    Set-ItemProperty -Path $path -Name '(default)' -Value $value
}
try {
    if ($Mode -eq 'register') {
        $codeBase = ([Uri]$Dll).AbsoluteUri
        Set-Default "HKCU:\Software\Classes\$progId" $progId
        Set-Default "HKCU:\Software\Classes\$progId\CLSID" $clsid
        $cls = "HKCU:\Software\Classes\CLSID\$clsid"
        Set-Default $cls $progId
        Set-Default "$cls\ProgId" $progId
        New-Item -Path "$cls\Implemented Categories\{62C8FE65-4EBB-45e7-B440-6E39B2CDBF29}" -Force | Out-Null
        $ip = "$cls\InprocServer32"
        Set-Default $ip 'mscoree.dll'
        Set-ItemProperty $ip -Name 'ThreadingModel' -Value 'Both'
        Set-ItemProperty $ip -Name 'Class' -Value $progId
        Set-ItemProperty $ip -Name 'Assembly' -Value 'SpSWindowSpike, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null'
        Set-ItemProperty $ip -Name 'RuntimeVersion' -Value 'v4.0.30319'
        Set-ItemProperty $ip -Name 'CodeBase' -Value $codeBase
        $ai = "HKCU:\Software\Microsoft\Office\Excel\Addins\$progId"
        New-Item -Path $ai -Force | Out-Null
        Set-ItemProperty $ai -Name 'FriendlyName' -Value 'SP-S window spike (temporary)'
        Set-ItemProperty $ai -Name 'Description' -Value 'Temporary; never loaded by default; removed by the spike driver'
        New-ItemProperty $ai -Name 'LoadBehavior' -Value 0 -PropertyType DWord -Force | Out-Null
        L "registered $codeBase"
    }
    elseif ($Mode -eq 'unregister') {
        foreach ($k in $keys) { if (Test-Path $k) { Remove-Item $k -Recurse -Force; L "removed $k" } }
    }
    $left = @($keys | Where-Object { Test-Path $_ })
    L ("keys present: {0} {1}" -f $left.Count, ($left -join ', '))
    $lb = (Get-ItemProperty "HKCU:\Software\Microsoft\Office\Excel\Addins\$progId" -ErrorAction SilentlyContinue).LoadBehavior
    if ($Mode -eq 'query' -and $lb -ne $null -and $lb -ne 0) {
        Set-ItemProperty "HKCU:\Software\Microsoft\Office\Excel\Addins\$progId" -Name LoadBehavior -Value 0
        L "LoadBehavior was $lb after Connect; reset to 0"
    }
    L "LoadBehavior=$lb; Addins: $((Get-ChildItem 'HKCU:\Software\Microsoft\Office\Excel\Addins' | ForEach-Object PSChildName) -join ', ')"
    L "mbiXaddin LoadBehavior=$((Get-ItemProperty 'HKCU:\Software\Microsoft\Office\Excel\Addins\mbiXaddin').LoadBehavior) (read only)"
}
catch { L "ERROR $_" }
