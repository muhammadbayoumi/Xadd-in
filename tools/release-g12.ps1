# release-g12.ps1 - guard G12 (design 2.3.2 and 2.9), the release's check of the module system's DLLs.
#
# release.yml runs it once the package is built, in a dry run and in a release alike. It fails when an
# assembly of a catalogue module, or the platform, is missing from the application manifest, has no digest
# there, or is over its budget, and it warns at 80 % of a budget. The budgets are D-M9's. A size is the
# uncompressed bytes the manifest records (MS 2.5); the package's is the zip's. Each row covers one module,
# keyed by its id, or the platform.
#
# No release runs on a pull request, so Core.Tests (G12Tests) runs this file with Windows PowerShell on
# manifests it builds: every failure and warning, and the rows it reports, against ModuleCatalog (each
# module's Assemblies and SizeBudgetBytes). The release runner runs it with PowerShell 7.
#
# Prints each assembly, each row and the package, then "G12 passed."; or each problem as ::error:: and throws.

param(
    # The publish output's "Application Files" folder, which holds one mbiXaddin.dll.manifest.
    [Parameter(Mandatory = $true)] [string] $ApplicationFiles,
    # The release zip.
    [Parameter(Mandatory = $true)] [string] $Package
)

# A read that fails stops G12, rather than reading as an empty manifest or a package of 0 bytes.
$ErrorActionPreference = 'Stop'
# Numbers print the same on every machine, so the log reads alike everywhere and the tests can compare it.
$invariant = [System.Globalization.CultureInfo]::InvariantCulture

$budgets = @(
    @{ Row = 'stationx'; Assemblies = @('mbi.stationx.ui', 'mbi.stationx.core'); Bytes = 1500000 }
    @{ Row = 'rebarx'; Assemblies = @('mbi.rebarx.ui', 'mbi.rebarx.core'); Bytes = 1500000 }
    # The platform's row holds the window core too: mbi.platform references it, so it ships with the platform (H2, #588).
    @{ Row = 'mbi.platform'; Assemblies = @('mbi.platform', 'mbi.window.core'); Bytes = 750000 }
)
# D-M9: the package grows at most 15 % over the 1.0.1.78 release zip, which MS 2.5 records as 6,006,604
# bytes. M1 part (b2) reads that growth as the package's budget, so the warning comes at 12 %: 80 % of the
# whole limit is 5,526,075 bytes, below 1.0.1.78's own package. The owner is asked to confirm it (#179).
$packageBaseline = 6006604
$packageGrowth = 0.15

$found = @(Get-ChildItem -LiteralPath $ApplicationFiles -Recurse -File -Filter 'mbiXaddin.dll.manifest')
if ($found.Count -ne 1) { throw "G12: expected one mbiXaddin.dll.manifest in the publish output, found $($found.Count)." }
[xml]$manifest = Get-Content -LiteralPath $found[0].FullName -Raw
$ns = New-Object System.Xml.XmlNamespaceManager($manifest.NameTable)
$ns.AddNamespace('asm', 'urn:schemas-microsoft-com:asm.v2')
$ns.AddNamespace('dsig', 'http://www.w3.org/2000/09/xmldsig#')

# Every assembly the installer copies, with its size and the digest the installer checks it against.
$installed = @{}
foreach ($node in $manifest.SelectNodes("//asm:dependentAssembly[@dependencyType='install']", $ns)) {
    $identity = $node.SelectSingleNode('asm:assemblyIdentity', $ns)
    $digest = $node.SelectSingleNode('asm:hash/dsig:DigestValue', $ns)
    if ($identity) {
        $installed[$identity.GetAttribute('name')] = @{
            Size   = [long]$node.GetAttribute('size')
            Digest = $(if ($digest) { $digest.InnerText.Trim() } else { '' })
        }
    }
}
Write-Host ([string]::Format($invariant, '{0} lists {1} installed assemblies.', $found[0].FullName, $installed.Count))

$problems = New-Object System.Collections.Generic.List[string]
function Test-Share([string]$line, [double]$share) {
    if ($share -gt 1) { $problems.Add("$line, over its budget.") }
    elseif ($share -ge 0.8) { Write-Host "::warning::G12 $line, at 80 % of its budget or more." }
    else { Write-Host $line }
}

foreach ($row in $budgets) {
    $total = [long]0
    foreach ($name in $row.Assemblies) {
        $entry = $installed[$name]
        if (-not $entry) { $problems.Add("$name is not installed by the application manifest."); continue }
        if (-not $entry.Digest) { $problems.Add("$name has no digest in the application manifest.") }
        Write-Host ([string]::Format($invariant, '{0}: {1:N0} bytes, digest {2}', $name, $entry.Size, $entry.Digest))
        $total += $entry.Size
    }
    Test-Share ([string]::Format($invariant, '{0}: {1:N0} of {2:N0} bytes', $row.Row, $total, $row.Bytes)) ($total / $row.Bytes)
}
$size = (Get-Item -LiteralPath $Package).Length
$growth = ($size - $packageBaseline) / $packageBaseline
Test-Share ([string]::Format($invariant, "the package: {0:N0} bytes, {1:P1} over 1.0.1.78's {2:N0}, of at most {3:P0}",
        $size, $growth, $packageBaseline, $packageGrowth)) ($growth / $packageGrowth)

if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host "::error::G12 $_" }
    throw "G12 failed with $($problems.Count) problem(s), listed above."
}
Write-Host 'G12 passed.'
