# Builds the release package: dist\DID3DISO-<version>-Revit2026.zip
# Usage:  .\setup\Build-Release.ps1 -Version 0.1.0
param([string]$Version = '0.1.0')
$ErrorActionPreference = 'Stop'
$root  = Split-Path $PSScriptRoot -Parent
$name  = "DID3DISO-$Version-Revit2026"
$stage = Join-Path $root "dist\$name"
$zip   = Join-Path $root "dist\$name.zip"

# Build into its own folder so it does not clash with DLLs Revit has loaded.
$out = Join-Path $root 'dist\build'
dotnet build (Join-Path $root 'src\DID3DISO.Revit') -c Release -o $out
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
if (Test-Path $zip)   { Remove-Item $zip -Force }
New-Item -ItemType Directory -Force (Join-Path $stage 'bin') | Out-Null

Copy-Item (Join-Path $out 'DID3DISO.*.dll'), (Join-Path $out 'DID3DISO.Revit.deps.json') (Join-Path $stage 'bin')
# Manifest template (Assembly = __ASSEMBLY__); the installer fills in the installed dll path.
Copy-Item (Join-Path $root 'src\DID3DISO.Revit\DID3DISO.addin') $stage
Copy-Item (Join-Path $PSScriptRoot 'Setup.bat'), (Join-Path $PSScriptRoot 'Install-DID3DISO.ps1') $stage
Copy-Item (Join-Path $root 'README.md') $stage
Copy-Item (Join-Path $PSScriptRoot 'README-FIRST.txt'), (Join-Path $root 'LICENSE') $stage

Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Write-Host "Package: $zip" -ForegroundColor Green
