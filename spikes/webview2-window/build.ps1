# Builds the test add-in. A FULL BUILD REGISTERS IT with Excel for this user and adds its trust entry, so run it from
# the owner's own terminal. unregister.ps1 removes all of it. ASCII only.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$out = Join-Path $here 'out'; New-Item -ItemType Directory -Force $out | Out-Null
$log = Join-Path $out 'build.log'
if (Get-Process EXCEL -ErrorAction SilentlyContinue) { "STOP: an Excel is open" | Tee-Object $log; exit 1 }
$pfx = Join-Path $here 'addin\MbiWebWindowTest.pfx'
if (-not (Test-Path $pfx)) {
    # A certificate for this test only. It never leaves this folder and is not pushed.
    $rsa = [System.Security.Cryptography.RSA]::Create(2048)
    $req = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=MbiWebWindowTest (throwaway)', $rsa, 'SHA256', [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $usage = [System.Security.Cryptography.OidCollection]::new(); [void]$usage.Add([System.Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.3'))
    $req.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($usage, $false))
    $cert = $req.CreateSelfSigned([DateTimeOffset]::Now.AddDays(-1), [DateTimeOffset]::Now.AddDays(14))
    [IO.File]::WriteAllBytes($pfx, $cert.Export('Pfx'))
    $cert.Thumbprint | Set-Content (Join-Path $out 'thumbprint.txt')
}
$thumb = (Get-Content (Join-Path $out 'thumbprint.txt')).Trim()
# A compile-only build leaves a DLL without the ribbon file, and a full build would reuse it.
$obj = Join-Path $here 'addin\obj'; if (Test-Path $obj) { Remove-Item $obj -Recurse -Force -Confirm:$false }
$msbuild = 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe'
& $msbuild (Join-Path $here 'addin\MbiWebWindowTest.csproj') /t:Build /v:m /nologo "/p:ManifestCertificateThumbprint=$thumb" *>&1 | Out-File $log -Encoding utf8
"exit $LASTEXITCODE" | Out-File $log -Append -Encoding utf8
& (Join-Path $here 'status.ps1')
