# SP-E2 (#130): reopening the spike's own test workbooks (out\work) makes Windows and Office add "recent"
# shortcuts to them. This removes only shortcuts whose target is inside this spike's out folder, and lists
# what it removed. Run it in a real terminal: a sandboxed shell's writes outside the repo do not reach Windows.
$ErrorActionPreference = 'Continue'
$spikeOut = (Join-Path $PSScriptRoot 'out')
$sh = New-Object -ComObject WScript.Shell
$folders = @("$env:APPDATA\Microsoft\Office\Recent", "$env:APPDATA\Microsoft\Windows\Recent")
$removed = 0
foreach ($dir in $folders) {
    foreach ($f in @(Get-ChildItem -LiteralPath $dir -Filter '*.lnk' -ErrorAction SilentlyContinue)) {
        $target = $sh.CreateShortcut($f.FullName).TargetPath
        if ($target -and $target.StartsWith($spikeOut, [StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item -LiteralPath $f.FullName -Force
            "removed $($f.FullName) -> $target"
            $removed++
        }
    }
}
"Shortcuts to the spike's files removed: $removed"
$left = 0
foreach ($dir in $folders) {
    foreach ($f in @(Get-ChildItem -LiteralPath $dir -Filter '*.lnk' -ErrorAction SilentlyContinue)) {
        $target = $sh.CreateShortcut($f.FullName).TargetPath
        if ($target -and $target.StartsWith($spikeOut, [StringComparison]::OrdinalIgnoreCase)) { $left++ }
    }
}
"Shortcuts to the spike's files left: $left"
