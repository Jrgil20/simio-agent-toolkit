[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

# Compila el stub de SimioAPI y las herramientas reales contra el (sin necesitar Simio instalado).
# La salida de los ejecutables queda en mcp/SimioMcp/bin y tools/SimioProbe/bin; el stub en tests/stubs/bin.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Invoke-Dotnet {
    param([string[]]$Arguments)
    Write-Host "> dotnet $($Arguments -join ' ')"
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet fallo con codigo $LASTEXITCODE : dotnet $($Arguments -join ' ')"
    }
}

$stubDir = Join-Path $root "tests\stubs\bin\$Configuration"

Invoke-Dotnet @('build', (Join-Path $root 'tests\stubs\SimioAPI.Stub\SimioAPI.Stub.csproj'), '-c', $Configuration, '--nologo')
Invoke-Dotnet @('build', (Join-Path $root 'tests\stubs\SimioDLL.Stub\SimioDLL.Stub.csproj'), '-c', $Configuration, '--nologo')
Invoke-Dotnet @('build', (Join-Path $root 'mcp\SimioMcp\SimioMcp.csproj'), '-c', $Configuration, '--nologo', "-p:SimioDir=$stubDir")
Invoke-Dotnet @('build', (Join-Path $root 'tools\SimioProbe\SimioProbe.csproj'), '-c', $Configuration, '--nologo', "-p:SimioDir=$stubDir")

$api = Join-Path $stubDir 'SimioAPI.dll'
if (-not (Test-Path $api)) {
    throw "No se genero el stub: $api"
}

Write-Host ''
Write-Host "Stub SimioAPI: $stubDir"
Write-Host "SimioMcp.exe:  $(Join-Path $root "mcp\SimioMcp\bin\$Configuration\net10.0-windows\SimioMcp.exe")"
Write-Host "SimioProbe.exe: $(Join-Path $root "tools\SimioProbe\bin\$Configuration\net10.0-windows\SimioProbe.exe")"
