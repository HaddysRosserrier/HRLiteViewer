# Publishes HR-Viewer and compiles the Inno Setup installer.
# Requires Inno Setup 6:  winget install JRSoftware.InnoSetup
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$publish = Join-Path $root 'publish'

if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

# Self-contained so users don't need the .NET 8 runtime installed.
dotnet publish (Join-Path $root 'WpfApp1\WpfApp1\Core.csproj') `
    -c Release -r win-x64 --self-contained true -o $publish
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found. Install it with: winget install JRSoftware.InnoSetup' }

& $iscc (Join-Path $PSScriptRoot 'HRViewer.iss')
if ($LASTEXITCODE -ne 0) { throw 'ISCC failed' }

Write-Host "Installer written to $(Join-Path $PSScriptRoot 'output')"
