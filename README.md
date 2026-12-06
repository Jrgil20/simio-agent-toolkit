# simio-agent-toolkit

Toolkit portátil para operar **Simio 20.290** desde agentes de IA (OpenCode, Antigravity, Claude Code, Claude Desktop): incluye un **mini-MCP** en C#/.NET 10 sobre `SimioAPI.dll`, un inspector CLI (`SimioProbe`), un **skill** (`SKILL.md`) y guías de UI y modelado.

> **Aviso:** Este repositorio **no** incluye instaladores, binarios propietarios (`SimioAPI.dll`, `SimioDLL.dll`) ni licencias (`.lic`) de Simio. Cada usuario necesita su propia instalación y licencia válida de Simio en Windows.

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
└── docs/                  # Guías UI-MAP.md y PLAYBOOK.md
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
