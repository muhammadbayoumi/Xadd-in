$d = Join-Path $PSScriptRoot 'rep'; New-Item -ItemType Directory -Force $d | Out-Null
$a = "$d\a.bin"; $t = "$d\a.tmp"
[IO.File]::WriteAllText($a, 'old'); [IO.File]::WriteAllText($t, 'new')
$h = [IO.File]::Open($a, 'Open', 'ReadWrite', 'Read')   # as Excel holds it: others may read, nobody may write or delete
try { [IO.File]::Replace($t, $a, [NullString]::Value); 'replaced' } catch { $_.Exception.InnerException.GetType().Name }
$h.Close(); "original: $([IO.File]::ReadAllText($a)); temp still there: $(Test-Path $t)"
[IO.File]::Replace($t, $a, [NullString]::Value); "after release: $([IO.File]::ReadAllText($a)); temp still there: $(Test-Path $t)"
# With a backup name, which Microsoft's page needs for a safe failure (error 1176 without one loses the original).
$b = "$d\a.bak"; [IO.File]::WriteAllText($t, 'newer')
$h = [IO.File]::Open($a, 'Open', 'ReadWrite', 'Read')
try { [IO.File]::Replace($t, $a, $b); 'replaced' } catch { $_.Exception.InnerException.GetType().Name }
$h.Close(); "original: $([IO.File]::ReadAllText($a)); temp still there: $(Test-Path $t); backup: $(Test-Path $b)"
[IO.File]::Replace($t, $a, $b); "after release: $([IO.File]::ReadAllText($a)); temp still there: $(Test-Path $t); backup holds: $([IO.File]::ReadAllText($b))"
