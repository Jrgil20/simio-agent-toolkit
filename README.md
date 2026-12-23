# simio-agent-toolkit

[![CI](https://github.com/Jrgil20/simio-agent-toolkit/actions/workflows/ci.yml/badge.svg)](https://github.com/Jrgil20/simio-agent-toolkit/actions/workflows/ci.yml)
[![Demo GIF](https://github.com/Jrgil20/simio-agent-toolkit/actions/workflows/demo-gif.yml/badge.svg)](https://github.com/Jrgil20/simio-agent-toolkit/actions/workflows/demo-gif.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](#versiones-probadas)
[![Simio 20.290](https://img.shields.io/badge/Simio-20.290-0b7285)](#versiones-probadas)
[![License: MIT](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)

Toolkit portátil para operar **Simio 20.290** desde agentes de IA (OpenCode, Antigravity, Claude Code, Claude Desktop): incluye un **mini-MCP** en C#/.NET 10 sobre `SimioAPI.dll`, un inspector CLI (`SimioProbe`), un **skill** (`SKILL.md`) y guías de UI y modelado.

> **Aviso:** Este repositorio **no** incluye instaladores, binarios propietarios (`SimioAPI.dll`, `SimioDLL.dll`) ni licencias (`.lic`) de Simio. Cada usuario necesita su propia instalación y licencia válida de Simio en Windows.

---

## Demo de uso

![Demo: SimioProbe.exe y SimioMcp.exe operando contra el stub de SimioAPI](docs/demo.gif)

GIF generado por `.github/workflows/demo-gif.yml` ejecutando los binarios reales `SimioProbe.exe` y `SimioMcp.exe` contra el **stub de `SimioAPI`** (`tests/stubs/`), ya que Simio no está instalado en CI. El protocolo JSON-RPC, los argumentos, los filtros y el CSV son los reales; las cifras del experimento son sintéticas y así se indica en pantalla. Transcripción: [`demo/transcript.txt`](demo/transcript.txt) · poster: [`docs/demo-poster.png`](docs/demo-poster.png).

Regenerar en local (requiere .NET 10 SDK y Python 3.12 + Pillow):

```powershell
pwsh ./scripts/demo.ps1 -Gif
```

Detalle de qué es real y qué es sintético: [`demo/README.md`](demo/README.md).

---

## Versiones probadas

| Componente | Versión verificada | Notas |
|---|---|---|
| **Simio** | `20.290.53766` (Student Edition, x64) | Ruta por defecto: `C:\Program Files\Simio LLC\Simio` |
| **.NET** | `.NET 10 SDK` / `Microsoft.WindowsDesktop.App 10.0.15` | **Obligatorio** tanto para que Simio 20.290 abra como para compilar `SimioMcp` y `SimioProbe` |
| **Sistema Operativo** | Windows 10 / 11 (x64) | Simio y `SimioAPI.dll` son Windows-only |
| **Protocolo MCP** | `2024-11-05` (JSON-RPC 2.0 sobre `stdio`) | Sin dependencias NuGet externas |

---

## Contenido del repositorio

```text
simio-agent-toolkit/
├── mcp/SimioMcp/          # Servidor MCP stdio (5 tools sobre SimioAPI.dll)
├── tools/SimioProbe/      # Inspector CLI de archivos .spfx (--detail)
├── skills/simio/          # Skill portátil (SKILL.md + script de captura simio-shot.ps1)
├── docs/                  # UI-MAP.md, PLAYBOOK.md, TESTING.md, demo.gif y demo-poster.png
├── demo/                  # Fixture, transcripción, driver y renderizador del GIF (stub, sin Simio)
├── tests/                 # Suite sin NuGet + stub de SimioAPI (solo pruebas; no se distribuye)
│   ├── SimioMcp.Tests/    # 33 pruebas: motor + MCP stdio E2E + SimioProbe CLI E2E
│   └── stubs/             # SimioAPI.Stub (SimioAPI.dll falso) y SimioDLL.Stub
├── scripts/               # build-stub.ps1, test.ps1, demo.ps1
└── .github/workflows/     # ci.yml (pruebas) y demo-gif.yml (regenera docs/demo.gif)
```

### Herramientas del mini-MCP (`SimioMcp`)
1. `simio_list_models` — Lista archivos `.spfx` recursivamente en una carpeta.
2. `simio_validate` — Carga uno o varios `.spfx` y reporta `model.Errors`, warnings y conteo de objetos.
3. `simio_inspect` — Inspecciona `RunSetup`, objetos fijos, propiedades clave, links, tablas relacionales y experimentos.
4. `simio_set_properties` — Modifica propiedades de objetos y/o `runHours`, validando y guardando en `outputPath`.
5. `simio_run_experiment` — Ejecuta un experimento con `N` réplicas, devuelve estadísticas y opcionalmente exporta CSV (`;`).

---

## Instalación rápida

### 1. Clonar y compilar

```powershell
git clone https://github.com/Jrgil20/simio-agent-toolkit.git
cd simio-agent-toolkit

dotnet build -c Release .\mcp\SimioMcp\SimioMcp.csproj
dotnet build -c Release .\tools\SimioProbe\SimioProbe.csproj
```

*(Si Simio está instalado en una ruta distinta a `C:\Program Files\Simio LLC\Simio`, define `-p:SimioDir="RUTA"` al compilar y la variable de entorno `SIMIO_DIR` al ejecutar.)*

### 2. Instalar el skill en tu agente

Copia la carpeta `skills\simio` según el cliente que uses:
- **OpenCode:** `C:\Users\<usuario>\.config\opencode\skills\simio`
- **Claude Code:** `C:\Users\<usuario>\.claude\skills\simio`
- **Antigravity:** `C:\Users\<usuario>\.gemini\antigravity\skills\simio`

### 3. Registrar el MCP

- **OpenCode** (`~/.config/opencode/opencode.json`):
  ```json
  "simio": {
    "command": [
      "C:\\ruta\\a\\simio-agent-toolkit\\mcp\\SimioMcp\\bin\\Release\\net10.0-windows\\SimioMcp.exe"
    ],
    "enabled": true,
    "type": "local"
  }
  ```

- **Antigravity / Claude Desktop** (`mcp_config.json` / `claude_desktop_config.json`):
  ```json
  "simio": {
    "command": "C:\\ruta\\a\\simio-agent-toolkit\\mcp\\SimioMcp\\bin\\Release\\net10.0-windows\\SimioMcp.exe",
    "args": []
  }
  ```

---

## Pruebas y CI

La suite compila y ejercita el **código real** sin necesitar Simio instalado, gracias a un stub de `SimioAPI.dll` que solo se usa para pruebas y demo:

- **33 pruebas sin dependencias NuGet**: 18 unitarias de `SimioEngine` (contra el stub), 9 E2E del protocolo MCP por stdio (`SimioMcp.exe` real) y 6 E2E de `SimioProbe.exe`.
- **CI** (`.github/workflows/ci.yml`): en `windows-latest` con .NET 10 compila el stub, compila `SimioMcp`/`SimioProbe` contra él, corre las 33 pruebas y hace un smoke test de la demo (artefacto `demo-stub`).
- **Demo GIF** (`.github/workflows/demo-gif.yml`): regenera y commitea `demo/transcript.txt`, `docs/demo.gif` y `docs/demo-poster.png` cuando cambian el toolkit o la demo.

```powershell
pwsh ./scripts/test.ps1          # compila contra el stub y ejecuta las 33 pruebas
pwsh ./scripts/demo.ps1 -Gif     # regenera transcripción, GIF y poster
```

**Límite honesto:** CI no valida contra `SimioAPI.dll` real ni contra el motor de Simio; el stub replica solo la superficie que el toolkit usa hoy y genera estadísticas sintéticas. La pasada de verificación en una máquina con Simio 20.290 licenciado es manual (comandos y checklist en [`docs/TESTING.md`](docs/TESTING.md); formato del stub en [`tests/stubs/README.md`](tests/stubs/README.md)).
