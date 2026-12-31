# The updater accepts exactly <version>/mbiXaddin.vsto. The second copy in
# Application Files is not a deployment source.
[CmdletBinding()]
param(
    [Parameter(Mandatory, ParameterSetName='Folder')][string]$Directory,
    [Parameter(Mandatory, ParameterSetName='Zip')][string]$Package,
    [Parameter(Mandatory, ParameterSetName='Zip')][string]$Version
)
$ErrorActionPreference = 'Stop'
$manifest = 'mbiXaddin.vsto'
if ($PSCmdlet.ParameterSetName -eq 'Folder') {
    $files = @(Get-ChildItem -LiteralPath $Directory -File -Force -Filter '*.vsto')
    if ($files.Count -ne 1 -or $files[0].Name -cne $manifest -or
        $files[0].Length -eq 0 -or ($files[0].Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Expected one non-empty $manifest at the root of $Directory."
    }
    return
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Package).Path)
try {
    $expected = "$Version/$manifest"
    $nested = "$Version/Application Files/mbiXaddin_$($Version.Replace('.', '_'))/$manifest"
    $roots = 0
    foreach ($entry in $zip.Entries) {
        $path = $entry.FullName.Replace('\','/')
        if ($path -ceq $nested) { continue }
        if ($path -like '*.vsto') {
            if ($path -cne $expected -or $entry.Length -eq 0) {
                throw "Unexpected deployment manifest in the package at $path."
            }
            $roots++
        }
    }
    if ($roots -ne 1) { throw "Expected one $expected in the package, found $roots." }
}
finally { $zip.Dispose() }
