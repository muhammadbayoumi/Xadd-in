# SP-E1 (#128): finds every registry key or value under the current user that names the spike add-in:
# its own registration and whatever Office writes about an add-in it has loaded.
function Find-SpikeTraces([switch]$Objects) {
    $needles = @('mbiSpikeE1', 'SpE1Addin', '5E1C7A20-8B4D-4E3B-9C61-2D7F0A6B9E14')
    $roots = @('HKCU:\Software\Microsoft\Office', 'HKCU:\Software\Classes\mbiSpikeE1.Connect', 'HKCU:\Software\Classes\CLSID\{5E1C7A20-8B4D-4E3B-9C61-2D7F0A6B9E14}')
    $hits = New-Object System.Collections.Generic.List[object]
    function Test-Text([string]$s) { if (-not $s) { return $false }; foreach ($n in $needles) { if ($s.IndexOf($n, [StringComparison]::OrdinalIgnoreCase) -ge 0) { return $true } }; return $false }
    foreach ($root in $roots) {
        if (-not (Test-Path $root)) { continue }
        $keys = @(Get-Item $root) + @(Get-ChildItem $root -Recurse -ErrorAction SilentlyContinue)
        foreach ($k in $keys) {
            $path = 'HKCU:\' + $k.Name.Substring($k.Name.IndexOf('\') + 1)
            if (Test-Text $k.PSChildName) { $hits.Add([pscustomobject]@{ Kind = 'key'; Path = $path; Name = '' }); continue }
            foreach ($v in $k.GetValueNames()) {
                $data = $k.GetValue($v, $null, 'DoNotExpandEnvironmentNames')
                $text = if ($data -is [byte[]]) { [Text.Encoding]::Unicode.GetString($data) + ' ' + [Text.Encoding]::ASCII.GetString($data) } elseif ($data -is [array]) { $data -join ' ' } else { [string]$data }
                if ((Test-Text $v) -or (Test-Text $text)) { $hits.Add([pscustomobject]@{ Kind = 'value'; Path = $path; Name = $v }) }
            }
        }
    }
    # A key inside a matched key is removed with it: report only the outermost.
    $keysHit = @($hits | Where-Object Kind -eq 'key' | ForEach-Object Path)
    $result = $hits | Where-Object { $p = $_.Path; -not ($keysHit | Where-Object { $p -ne $_ -and $p.StartsWith($_ + '\') }) -and -not ($_.Kind -eq 'value' -and ($keysHit -contains $p)) }
    if ($Objects) { return $result }
    return $result | ForEach-Object { if ($_.Kind -eq 'key') { "key   $($_.Path)" } else { "value $($_.Path) :: $($_.Name)" } }
}
