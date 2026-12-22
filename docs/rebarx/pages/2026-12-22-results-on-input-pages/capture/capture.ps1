param([string]$Source, [string]$Out, [string]$Runner)
# Builds the gallery from -Source and captures every scenario into -Out on a desktop of its own (hidden-run.ps1).
$ErrorActionPreference = 'Stop'
Push-Location $Source
try {
  dotnet build tools/gallery/mbi.gallery.csproj -c Release -v q -nologo 2>&1 | Select-String -Pattern "error|Warn.*0|Build succeeded" | Select-Object -First 15
  $exe = Get-ChildItem -Recurse -Filter mbi.gallery.exe tools/gallery/bin | Where-Object { $_.FullName -match 'Release' } | Select-Object -First 1
  if (-not $exe) { throw "no mbi.gallery.exe under tools/gallery/bin" }
  "exe: " + $exe.FullName
  if (Test-Path $Out) { Remove-Item -Recurse -Force $Out }
  New-Item -ItemType Directory -Force $Out | Out-Null
  & $Runner -Exe $exe.FullName -Arguments ('--capture "' + $Out + '"') -TimeoutSec 1500 -WorkingDirectory $Source
  "exit: $LASTEXITCODE"
  "pictures: " + (Get-ChildItem $Out -Filter *.png).Count
}
finally { Pop-Location }
