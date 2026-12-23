[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

# Compila contra el stub SimioAPI y ejecuta la suite (motor + protocolo MCP + CLI SimioProbe).
# Uso: pwsh ./scripts/test.ps1   (o powershell -ExecutionPolicy Bypass -File .\scripts\test.ps1)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

& (Join-Path $PSScriptRoot 'build-stub.ps1') -Configuration $Configuration

$testProject = Join-Path $root 'tests\SimioMcp.Tests\SimioMcp.Tests.csproj'
$stubDir = Join-Path $root "tests\stubs\bin\$Configuration"

Write-Host ''
Write-Host '> dotnet run --project tests\SimioMcp.Tests (suite completa)'
& dotnet run --project $testProject -c $Configuration -- --repo-root $root --stub-dir $stubDir --configuration $Configuration
$code = $LASTEXITCODE
if ($code -ne 0) {
    Write-Host "Pruebas fallidas (codigo $code)."
    exit $code
}
Write-Host 'Pruebas OK.'
