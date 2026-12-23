[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$Gif
)

# Genera la demo sin Simio instalado: compila stub + herramientas, ejecuta los .exe reales
# contra el stub y escribe demo/transcript.txt. Con -Gif tambien renderiza docs/demo.gif.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

& (Join-Path $PSScriptRoot 'build-stub.ps1') -Configuration $Configuration

& python (Join-Path $root 'demo\run_demo.py') --configuration $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "run_demo.py fallo con codigo $LASTEXITCODE"
}

if ($Gif) {
    & python (Join-Path $root 'demo\render_gif.py')
    if ($LASTEXITCODE -ne 0) {
        throw "render_gif.py fallo con codigo $LASTEXITCODE"
    }
    Write-Host 'Demo lista: demo/transcript.txt, docs/demo.gif, docs/demo-poster.png'
} else {
    Write-Host 'Demo lista: demo/transcript.txt (usa -Gif para renderizar docs/demo.gif)'
}
