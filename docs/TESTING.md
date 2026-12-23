# Pruebas, CI y demo sin Simio instalado

Este repo incluye una suite que compila y ejercita el **código real** del toolkit (`SimioEngine.cs`, `SimioMcp.exe`, `SimioProbe.exe`) **sin requerir Simio 20.290 instalado**, usando un stub de `SimioAPI.dll` solo para pruebas y demo. La verificación contra `SimioAPI.dll` real sigue siendo una pasada manual en una máquina con Simio licenciado.

## Resumen de capas

| Capa | Qué ejercita | Archivo | Pruebas |
|---|---|---|---|
| Unitarias de motor | `SimioEngine.ListModels / Validate / Inspect / SetProperties / RunExperiment` (CSV, filtros, límite de 80 filas, sanitización de `;`, UTF-8, `runHours`) | `tests/SimioMcp.Tests/EngineTests.cs` | 18 |
| E2E protocolo MCP | `SimioMcp.exe` real por stdio: `initialize`, `ping`, `tools/list`, las 5 tools, notificaciones, UTF-8 y errores JSON-RPC (`-32700`, `-32600`, `-32601`, `-32602`) | `tests/SimioMcp.Tests/McpProtocolTests.cs` | 9 |
| E2E CLI | `SimioProbe.exe` real: uso/exit 64, `--detail`/`-d`, errores, carpetas recursivas, exit 0/1 | `tests/SimioMcp.Tests/ProbeCliTests.cs` | 6 |
| Demo / GIF (smoke en CI) | `demo/run_demo.py` + `demo/render_gif.py` ejecutan los binarios reales contra el stub y generan transcripción, GIF y poster | `.github/workflows/ci.yml` | 1 flujo |

Total: **33 pruebas** en un runner de consola propio, **sin dependencias NuGet**.

## Requisitos

- **.NET 10 SDK** (para compilar el stub y las herramientas `net10.0-windows`).
- **Windows** (las herramientas apuntan a `net10.0-windows`).
- **Python 3.12 + Pillow** solo para regenerar el GIF/poster (`python -m pip install pillow`).

## Ejecutar en local

```powershell
# Compila stub + SimioMcp/SimioProbe contra el stub y corre las 33 pruebas
pwsh ./scripts/test.ps1

# Equivalente desde Windows PowerShell 5.1
powershell -ExecutionPolicy Bypass -File .\scripts\test.ps1

# Solo compilar el stub y las herramientas (lo usan test.ps1, demo.ps1 y CI)
pwsh ./scripts/build-stub.ps1 -Configuration Release

# Regenerar demo/transcript.txt (y con -Gif: docs/demo.gif + docs/demo-poster.png)
pwsh ./scripts/demo.ps1 -Gif
```

`scripts/build-stub.ps1` deja:

- `tests/stubs/bin/<Configuration>/SimioAPI.dll` y `SimioDLL.dll` (falsos).
- `mcp/SimioMcp/bin/<Configuration>/net10.0-windows/SimioMcp.exe` y `tools/SimioProbe/bin/<Configuration>/net10.0-windows/SimioProbe.exe` compilados contra el stub.

Al ejecutar `SimioMcp.exe` / `SimioProbe.exe` con `SIMIO_DIR` apuntando a `tests/stubs/bin/<Configuration>` (lo hacen los tests y la demo), `AssemblyResolve` carga el stub. Las salidas de build (`bin/`, `obj/`, `tests/stubs/bin/`) están ignoradas por git.

## Cómo funciona el stub

- `tests/stubs/SimioAPI.Stub/` define la superficie mínima de `SimioAPI` que usan `SimioEngine.cs` y `SimioProbe/Program.cs`, con el nombre de ensamblado `SimioAPI` para satisfacer las referencias de los `.csproj`.
- `SimioProjectFactory.LoadProject/SaveProject` leen y escriben un **descriptor JSON** (fixture: `demo/fixtures/linea.spfx.json`; formato: `tests/stubs/README.md`). El archivo de prueba debe llamarse `*.spfx` para que `simio_list_models` y `SimioProbe` lo descubran.
- `IExperiment.Run()` no simula: genera filas deterministas (`ScheduledUtilization`, `NumberInStation`, `TimeInSystem`) a partir de `ProcessingTime`, `InitialCapacity` e `InterarrivalTime`/`EntitiesPerArrival`. **Son cifras ilustrativas**, no resultados de Simio.
- `tests/SimioMcp.Tests` enlaza el mismo `mcp/SimioMcp/SimioEngine.cs` de producción y referencia el stub; las pruebas de protocolo y CLI lanzan los `.exe` reales como subproceso.
- El stub **no** se distribuye ni debe copiarse a una instalación de Simio.

### Cambios de contrato con Simio real

El stub replica solo lo que el toolkit usa hoy. Si el código de producción empieza a usar otros miembros de `SimioAPI`, el build contra el stub fallará hasta actualizar `tests/stubs/SimioAPI.Stub/`. Eso es intencional. Los cambios de firma/comportamiento del `SimioAPI.dll` real que no afecten al código fuente solo se detectan compilando/ejecutando contra Simio real.

## Integración continua

### `.github/workflows/ci.yml`

- Se dispara en `push` a `main`, `pull_request` y `workflow_dispatch`.
- Runner `windows-latest`, `actions/setup-dotnet` con `10.0.x`.
- Ejecuta `./scripts/test.ps1 -Configuration Release` (compila stub + herramientas + 33 pruebas).
- Smoke de demo: `python demo/run_demo.py` y `python demo/render_gif.py` con salida en `artifacts/demo/` y sube transcripción, GIF y poster como artefacto `demo-stub`.

### `.github/workflows/demo-gif.yml`

- Se dispara en `push` a `main` que toque `demo/**`, `tests/stubs/**`, `mcp/**`, `tools/**`, `scripts/build-stub.ps1` o el propio workflow; también `workflow_dispatch`.
- Compila el stub + herramientas, ejecuta `python demo/run_demo.py` y `python demo/render_gif.py`.
- Si cambia algo, commitea `demo/transcript.txt`, `docs/demo.gif` y `docs/demo-poster.png` con `github-actions[bot]` y `[skip ci]` (token del workflow con `contents: write`).

## Demo y GIF

- `demo/run_demo.py`: ejecuta `SimioProbe.exe --detail linea.spfx` y `SimioMcp.exe` (5 peticiones JSON-RPC) contra el stub en `demo/.work/`, guarda las respuestas crudas (`probe-output.txt`, `rpc-transcript.jsonl`) y escribe `demo/transcript.txt` (páginas separadas por `::page`; los `...` indican extractos).
- `demo/render_gif.py`: renderiza la transcripción como terminal animada con Pillow (`docs/demo.gif`, ~136 frames, ~16.5 s, ~171 KB) y `docs/demo-poster.png`.
- El GIF y el poster se etiquetan como **SimioAPI stub · sin Simio** y no deben presentarse como una corrida real de Simio.
- Guía corta: `demo/README.md`; fixture y formato: `demo/fixtures/linea.spfx.json`.

## Verificación con Simio real (manual, cuando esté instalado)

En una máquina Windows con Simio 20.290 licenciado y .NET 10 Desktop Runtime:

```powershell
# Compila contra la instalación real (ruta por defecto o -p:SimioDir="RUTA")
dotnet build -c Release .\mcp\SimioMcp\SimioMcp.csproj
dotnet build -c Release .\tools\SimioProbe\SimioProbe.csproj

# Inspector CLI sobre un modelo real
.\tools\SimioProbe\bin\Release\net10.0-windows\SimioProbe.exe --detail <carpeta>\modelo.spfx

# MCP por stdio (initialize, tools/list y las 5 tools con un modelo real)
.\mcp\SimioMcp\bin\Release\net10.0-windows\SimioMcp.exe
```

Checklist mínimo:

- [ ] `SimioProbe.exe` reporta `OK` y `errores=0` en un `.spfx` real.
- [ ] `simio_inspect` lista objetos, links, tablas y experimentos reales.
- [ ] `simio_set_properties` guarda en una ruta nueva sin sobrescribir el original.
- [ ] `simio_run_experiment` devuelve réplicas completas, estadísticas y CSV no vacío.
- [ ] No se commitean `.spfx` reales, `.lic`, DLLs de Simio ni CSV con datos sensibles (ya cubierto por `.gitignore` para `*.spfx`, `*.lic`, `*.dll`).
