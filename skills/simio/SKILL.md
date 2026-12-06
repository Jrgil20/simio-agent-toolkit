---
name: simio
description: "Trigger: Simio, simulación de eventos discretos, Simio Student, archivo .spfx, crear/correr/animar un modelo de Simio, activar licencia Simio, ribbon y pestañas de Simio, prácticas de simulación. Opera la instalación local de Simio 20.290 en el nodo Windows y su documentación."
metadata:
  added: "2026-12-06"
  updated: "2026-12-06"
  review-by: "2027-06-06"
  volatility: "tooling"
  status: "active"
  lang: "es"
  origin: "own"
---

# Simio 20.290 en el nodo Windows

## Activation Contract

Usar cuando haya que abrir, modelar, correr, animar o diagnosticar Simio en este nodo,
o activar/verificar su licencia. No aplica a otros simuladores (Arena, AnyLogic, FlexSim)
ni a Simio en Linux (no existe).

## Hard Rules

- **Rutas de trabajo**: proyectos en `<carpeta-proyectos>\`, salidas en `<carpeta-salidas>\`.
  No usar `Documents\SimioModels` salvo que el usuario lo pida.
- **Nunca** guardar la clave de licencia en repos, scripts, capturas ni Engram. Vive solo en
  `C:\ProgramData\Simio\<clave>.lic`. No copiar ese archivo fuera del equipo.
- **No editar** nada bajo `C:\Program Files\Simio LLC\Simio` (se pierde al actualizar);
  copiar ejemplos/SimBits a `<carpeta-proyectos>\` antes de modificarlos.
- **.NET 10 Desktop Runtime es obligatorio**. Si Simio muere a los ~40 s sin ventana,
  revisar `Application` log, `.NET Runtime` **ID 1023**; instalar el runtime y reintentar.
- **Edición Student**: modela sin límites pero prohíbe uso comercial y sus modelos
  **no abren** en edición comercial. No prometer interoperabilidad con licencias comerciales.
- **UI no automatizable de forma fiable**: es WinForms dibujado a mano; UIA solo expone paneles.
  Para trabajos repetitivos usar la API (`SimioAPI.dll`) o `SimioScriptHost`, no clics.
- Si se automatiza la UI: traer la ventana al frente con `AttachThreadInput` +
  `SetForegroundWindow`; el ribbon puede repintar 1-2 clics por detrás. Verificar con captura
  antes de afirmar que una pestaña quedó activa.

## Decision Gates

| Necesito | Camino |
|---|---|
| Abrir/editar un modelo | `Simio.exe` → `File > Open`; modelos en `<carpeta-proyectos>` |
| Saber si está licenciado | Título de ventana: `Simio Student Edition (COMMERCIAL USE PROHIBITED)` vs `Trial Edition` |
| Activar/cambiar licencia | `Enter your license key…` (arriba derecha) o `File > Licensing` → *Node-Locked* → Activate |
| Correr interactivo | Pestaña **Run**: `F5` corre/pausa, `F6` paso, `Shift+F5` detiene |
| Corrida por lotes | `Project Home > New Experiment` (corre sin animación) |
| Ver resultados | Vista **Results** → Pivot Grid / Reports → exportar CSV |
| Lógica avanzada | Vista **Processes** (pasos/tokens) y **Definitions** (states, properties, lists) |
| Automatizar | `SimioAPI.dll`, `SimioScriptHost.exe`, `SimioReplicationRunner.exe` (solo RPS/Pro) |
| Aprender un ribbon | `docs/UI-MAP.md` en este repositorio |
| Buscar en el manual | `Documentation.chm` dentro de la instalación de Simio |

## Execution Steps

1. **Comprobar entorno** (si algo falla al abrir):
   ```powershell
   dotnet --list-runtimes | Select-String 'WindowsDesktop.App 10'
   Get-ItemProperty 'HKCU:\SOFTWARE\Simio\Simio'
   Get-ChildItem 'C:\ProgramData\Simio' -Filter '*.lic'
   ```
2. **Abrir Simio** y verificar el título de la ventana (edición correcta).
3. **Trabajar el modelo**: arrastrar objetos desde *Standard Library* (Source, Server, Sink,
   Vehicle, Worker…), conectar nodos con `Ctrl+Shift`+clic, editar en *Properties*.
4. **Correr** con `F5`/`F6`; revisar `Errors`, `Trace`, `Breakpoints`, `Watch`.
5. **Guardar** en `<carpeta-proyectos>\<practica>\` y exportar resultados a
   `<carpeta-salidas>\`.
6. Si se pide análisis: crear **Experiment** con controles, réplicas y warmup; documentar
   supuestos y parámetros.

## API (verificado 2026-12-06)

Herramientas incluidas en el repositorio (`simio-agent-toolkit`):
- `mcp/SimioMcp/` — mini-MCP local (`SimioMcp.exe`) con 5 tools (`simio_list_models`, `simio_validate`, `simio_inspect`, `simio_set_properties`, `simio_run_experiment`).
- `tools/SimioProbe/` — inspector CLI por API (`SimioProbe.exe [--detail] <ruta>`).

Receta mínima:

```csharp
var project = SimioProjectFactory.LoadProject(path, out warnings);
project.Libraries.LoadFromFile(@"...\Libraries\StandardLibrary.spfx", default(LoadLibraryOptions));
var model = project.Models["Model"];               // NO Models[0] (= ModelEntity)
var io = model.Facility.IntelligentObjects;
var src = io.CreateObject("Source", new FacilityLocation(0, 0, 0));
((IPropertyObject)src).Properties["EntityType"].Value = "DefaultEntity";
io.CreateLink("Path", nodoSalida, nodoEntrada, null);
model.RunSetup.StartingTime = ...;                 // ventana de corrida
model.RunSetup.EndingTime = ...;
SimioProjectFactory.SaveProject(project, outPath, out warnings);
```

Gotchas comprobados:

- Sin cargar `StandardLibrary.spfx`, `CreateObject` devuelve `null`.
- `EntityType` debe ser `DefaultEntity`; `ModelEntity` compila pero falla en runtime.
- Unidades de las expresiones de tiempo: **minutos**; el reloj de simulación usa fechas/horas
  y las estadísticas de tiempo se reportan en **horas**.
- Nodos por `((IPropertyObject)n).ObjectName` (`Output@Source1`, `Input@Server1`…).
- Borrar primero `Path`/`Connector`/`TimePath`, después los objetos fijos.
- Corrida headless: `Simio.exe <modelo> -run-and-exit` (exit 0 = OK).
- Experimentos: `model.Experiments.Create("Baseline")` → `DefaultReplicationsRequired` →
  `exp.Run()`. Las respuestas personalizadas **no** aparecen en `ResponseValues`; usar las
  estadísticas base: `ScheduledUtilization`/`Percent`, `NumberInStation`/`InputBuffer`/`Average`,
  `TimeInSystem`/`Average (Hours)`.
- `--nologo` **no** es opción de `dotnet run`: se reenvía como primer argumento y rompe el
  programa. Usar `dotnet run -- <args>` o `dotnet <dll>`.
- Patrones de referencia de clase (inspeccionados vía `SimioAPI.dll`):
  - Los modelos de clase usan `Path` (`LogicalLength=10.0`, `DrawnToScale=True`) en lugar de `Connector`.
  - Para llegadas mixtas + ruteo por secuencia (Práctica 4): tabla maestra `TABLA1` (`PRENDA`, `PROPORCION`) referenciada en `Source.EntityType = TABLA1.PRENDA` y `Source.ArrivalTimeProperty = TABLA1.PROPORCION`; tabla relacional `SECUENCIAS` (`SECUENCIA_PRENDA` tipo `Sequence`, `PRENDA` Foreign Key, `TIEMPOSERVICIO`) referenciada en cada `Server.ProcessingTime = SECUENCIAS.TIEMPOSERVICIO`.
  - Para inspección rápida sin abrir GUI: `SimioProbe.exe --detail <ruta>` (lista objetos, links, tablas y experimentos).

## Verification

- Apertura: proceso `Simio` vivo y título con `Student Edition` (o la edición esperada).
- Licencia: existe `C:\ProgramData\Simio\*.lic` y persiste tras cerrar/reabrir.
- Runtime: `Microsoft.WindowsDesktop.App 10.0.x` listado.
- Modelo: sin errores en la ventana `Errors`; la corrida llega a la hora final configurada.
- Resultados: archivo exportado existe y no está vacío en `<carpeta-salidas>\`.

## Output Contract

Reportar: versión y edición, estado de licencia, ruta del proyecto/resultados, qué se corrió
(tiempo simulado, réplicas), incidencias y qué quedó pendiente. Nunca incluir la clave.

## References

- `docs/UI-MAP.md` — anatomía, ribbons, vistas, atajos.
- `docs/PLAYBOOK.md` — flujos: modelo básico, experimentos, tablas, resultados.
- `scripts/simio-shot.ps1` — trae Simio al frente y captura pantalla (verificar estado/edición).
- `tools/SimioProbe/` — inspector CLI por API (`SimioProbe.exe [--detail] <ruta>`).
- `mcp/SimioMcp/README.md` — mini-MCP local (`SimioMcp.exe`) con 5 tools sobre `SimioAPI.dll`.
- Instalación: `C:\Program Files\Simio LLC\Simio\` (Documentation.chm, Examples, SimBits, PDFs).
