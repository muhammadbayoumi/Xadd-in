# Lists (or removes with -Remove) every HKCU value or key under Office that names this spike: its own
# registration and whatever Office wrote about it (Resiliency after a crash). Run outside the app's shell.
param([string]$Log, [switch]$Remove)
$needles = @('SpSWindowSpike', '6B1C2D33-7A51-4C7E-9E0B-5F1A2B3C4D51')
function L($m) { Add-Content $Log ("{0:HH:mm:ss.fff} [traces] {1}" -f (Get-Date), $m) }
function T([string]$s) { if (-not $s) { return $false }; foreach ($n in $needles) { if ($s.IndexOf($n, [StringComparison]::OrdinalIgnoreCase) -ge 0) { return $true } }; $false }
foreach ($k in @(Get-ChildItem 'HKCU:\Software\Microsoft\Office' -Recurse -ErrorAction SilentlyContinue)) {
  $path = 'HKCU:\' + $k.Name.Substring($k.Name.IndexOf('\') + 1)
  if (T $k.PSChildName) { L "key $path"; if ($Remove) { Remove-Item $path -Recurse -Force -ErrorAction SilentlyContinue; L "  removed" }; continue }
  foreach ($v in $k.GetValueNames()) {
    $d = $k.GetValue($v, $null, 'DoNotExpandEnvironmentNames')
    $t = if ($d -is [byte[]]) { [Text.Encoding]::Unicode.GetString($d) + ' ' + [Text.Encoding]::ASCII.GetString($d) } elseif ($d -is [array]) { $d -join ' ' } else { [string]$d }
    if ((T $v) -or (T $t)) { L "value $path :: $v"; if ($Remove) { Remove-ItemProperty -Path $path -Name $v -Force -ErrorAction SilentlyContinue; L "  removed" } }
  }
}
L "scan done"
