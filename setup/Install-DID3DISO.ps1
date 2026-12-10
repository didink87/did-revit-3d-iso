# DID3DISO - simple installer for Revit 2026
# Usage:  .\Install-DID3DISO.ps1            (install / update)
#         .\Install-DID3DISO.ps1 -Uninstall (uninstall)
# Copies bin\* to %AppData%\Autodesk\Revit\Addins\2026\DID3DISO\ and writes
# %AppData%\Autodesk\Revit\Addins\2026\DID3DISO.addin from the DID3DISO.addin template next to this
# script (its __ASSEMBLY__ placeholder becomes the installed DID3DISO.Revit.dll path).
param(
    [switch]$Uninstall,
    [string]$Source = (Join-Path $PSScriptRoot 'bin'),
    [string]$RevitVersion = '2026'
)
$ErrorActionPreference = 'Stop'
$addinsDir = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$RevitVersion"
$targetDir = Join-Path $addinsDir 'DID3DISO'
$manifest  = Join-Path $addinsDir 'DID3DISO.addin'
$template  = Join-Path $PSScriptRoot 'DID3DISO.addin'

Write-Host ''
Write-Host '=== DID3DISO for Revit' $RevitVersion '===' -ForegroundColor Cyan

if (Get-Process -Name Revit -ErrorAction SilentlyContinue) {
    Write-Host 'Revit is running. Close all Revit windows first, then run this again.' -ForegroundColor Yellow
    exit 2
}

if ($Uninstall) {
    if (Test-Path $manifest)  { Remove-Item $manifest -Force }
    if (Test-Path $targetDir) { Remove-Item $targetDir -Recurse -Force }
    Write-Host 'DID3DISO has been uninstalled.' -ForegroundColor Green
    Write-Host "(Settings are kept in $env:APPDATA\DID3DISO)"
    exit 0
}

$dll = Join-Path $Source 'DID3DISO.Revit.dll'
if (-not (Test-Path $dll)) {
    Write-Host "Add-in file not found: $dll" -ForegroundColor Red
    Write-Host 'Make sure the "bin" folder sits next to this script (extract the whole ZIP).'
    exit 1
}
if (-not (Test-Path $template)) {
    Write-Host "Manifest template not found: $template" -ForegroundColor Red
    Write-Host 'Make sure DID3DISO.addin sits next to this script (extract the whole ZIP).'
    exit 1
}

New-Item -ItemType Directory -Force $targetDir | Out-Null
Copy-Item (Join-Path $Source '*') $targetDir -Recurse -Force
Get-ChildItem $targetDir -Recurse -File | Unblock-File

$assembly = Join-Path $targetDir 'DID3DISO.Revit.dll'
$xml = [System.IO.File]::ReadAllText($template).Replace('__ASSEMBLY__', $assembly)
[System.IO.File]::WriteAllText($manifest, $xml, (New-Object System.Text.UTF8Encoding($false)))

Write-Host 'Installed:' -ForegroundColor Green
Write-Host "  $manifest"
Write-Host "  $targetDir"
Write-Host ''
Write-Host 'Open Revit 2026 -> DID tab -> View panel -> 3D Iso Room / Refresh 3D Iso.'
Write-Host 'If an add-in security dialog appears, choose "Always Load".'
