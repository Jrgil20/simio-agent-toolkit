# Simio 20.290 — Mapa de interfaz (ribbons, vistas y paneles)

Capturas en `screenshots/`. Referencia oficial completa en `reference/text/`
(633 páginas del CHM; `reference/Documentation/TOC.tsv` mapea título → archivo).

## 1. Anatomía de la ventana

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ File  Project Home  Run  Drawing  Animation  View  Visibility  Support  Help │  ← cinta (ribbon)
│ [ grupos de iconos de la pestaña activa ]                                   │
├──────────────────────────────────────────────────────────────────────────────┤
│ Facility │ Processes │ Definitions │ Data │ Results │ Planning               │  ← pestañas de vista
├───────────────┬──────────────────────────────────────────────┬───────────────┤
│ Libraries     │  Área de modelo / proceso / tabla / gráficos  │ Browse        │
│ (Standard,    │  (grilla 2D/3D en Facility)                   │ Navigation    │
│  Flow, Extras,│                                               │ Properties    │
│  Project)     │                                               │               │
├───────────────┴──────────────────────────────────────────────┴───────────────┤
│ ● Stopped · reloj/estado de corrida                         (barra de estado) │
└──────────────────────────────────────────────────────────────────────────────┘
```

- **Cinta superior**: pestañas globales. `Project Home` está siempre disponible; el resto
  cambia según la vista activa (p. ej. en Processes aparece `Process Tools`).
- **Pestañas de vista** (abajo de la cinta): cambian el área central y los paneles laterales.
- **Libraries** (izquierda): objetos de la Standard Library y de proyecto; se arrastran al modelo.
- **Browse/Navigation** (arriba derecha): modelos, experimentos, símbolos, texturas.
- **Properties** (abajo derecha): propiedades del objeto seleccionado.
- **Barra de estado** (abajo): estado de la corrida, hora simulada, licencia/avisos.

## 2. File (backstage) — `screenshots/08-file-backstage.png`

- **Save / Save As / Open / Close**
- **Export Portal Modeling Errors**
- **Recent Projects** (lista) y **Recent Places**
- **New**, **New From Template**
- **Licensing** (cargar/quitar/cambiar licencia)
- **Settings**
- **Exit**
- Casilla *"Load most recent project at startup"*.

## 3. Cinta superior

### Project Home — `screenshots/02-ribbon-project-home.png`

| Grupo | Botones |
|---|---|
| Clipboard | Paste, Cut, Copy |
| Create | **New Model**, New Experiment, New Symbol, New Texture, Import SkyBox |
| Library | Load Library, Check For Updates |
| Add-Ins | Add-Ins ▾, Modeling Helpers ▾, Edit User Script, Open Scripts in Explorer |
| Documentation | Documentation Report |
| Windows | Trace, Errors, Breakpoints, Watch, Search, Profile, Output, Properties, Entities, Reset, Render to Oculus |
| Theme | Office 2016 Colorful ▾ |

### Run — `screenshots/03-facility-run-ribbon.png`

| Grupo | Botones / campos |
|---|---|
| Run | **Run**, Stop, Reset, **Step**, **Fast-Forward**, Breakpoint |
| Run Setup | Starting Type (fecha/hora), Ending Type, Model Trace, Advanced Options ▾, Real Time Clock |
| Run Speed | Speed Factor (1.000), Adjust Speed (slider) |
| Display | Units Settings |

`Advanced Options` incluye Warning Level, Randomness, Financials, Interactive Logging
(solo Professional/RPS), Run-time Profiling, External Breakpoints.

### Drawing — `screenshots/04-ribbon-drawing.png`

| Grupo | Botones |
|---|---|
| Drawing | Polyline, Curve, Rectangle, Ellipse, Closed Curve |
| Decoration | Floating Label, Floor Label, Place Symbol |
| Object | Texture, Color, Erase Decoration, Line Style, Line Width, Object Height |
| Object | Tile Texture, Stretch Texture |

### Animation — `screenshots/05-ribbon-animation.png`

| Grupo | Botones |
|---|---|
| Charts | Time Plot, Pie Chart, Bar Chart |
| Charts | Circular Gauge, Linear Gauge |
| Dynamic Text | Status Label, Status Table, Floor Label |
| Contents | Queue, Stack |
| UI Controls | Button |

Se pueden colocar sueltos o **anclados a objetos** (siguen a entidades/transporters).

### View — `screenshots/06-ribbon-view.png`

| Grupo | Botones |
|---|---|
| View | 2D, 3D, Walk, View All, Auto Rotate |
| View | Background Color, SkyBox, Day/Night Cycle, Snap To Grid |
| Named Views | Change View, Add View, Manage Views |
| Map | Set Map Location, Map View |
| Camera Tracking | Change Item, Placement |
| Camera Sequence | Edit, Play |

### Visibility — `screenshots/07-ribbon-visibility.png`

| Grupo | Botones |
|---|---|
| Visibility | Grid, Labels, Node Labels, Breakpoints, Axes, Arrows, Links, Nodes, Queues, Status, Buttons |
| Runtime | Direct Shadows, Diffuse Shadows, Dynamic Labels |
| Networks | Entity Instances, View Networks, Union, Intersection |
| Layers | Add, Rename, Remove, Visible, Locked, Set Layer For Selection |

### Support

Ayuda y soporte (documentación/foro/sitio de Simio, licencias, acerca de). No capturado;
el contenido está en `reference/Documentation` y en `Support > Licensing` (vía alternativa
para activar licencia).

## 4. Pestañas de vista

### Facility — `screenshots/01-facility-project-home.png`
Modelo animado: se arrastran objetos (Source, Server, Sink, Vehicle, Worker…) desde
**Standard Library**. Nodos = diamantes; enlaces = Path/Conveyor/TimePath.
Aquí se edita apariencia, layout y animación.

### Processes — `screenshots/09-processes.png`
Lógica por pasos con tokens.
- Cinta **Process Tools**: Select Process, Create Process, Remove; Use Custom Ordering,
  Move Up/Down; Override/Restore; Breakpoint, Background Color; Step.
- Panel izquierdo: **Common Steps** (Assign, Create, Decide, Delay, Destroy, EndTransfer,
  Execute, Find, Fire, Move, Release, Scan, Search, Seize, SetNode, Tally, Transfer, Wait),
  **All Steps (A-Z)**, **User Defined**.

### Definitions — `screenshots/10-definitions.png`
- Cinta **Element Tools**: General (Station, Timer, Monitor), Workflow (Failure, Storage Queue,
  Routing Group, Task Sequence, Changeover Logic, Batch Logic), Materials (Inventory, Material,
  Bill Of Materials, BOM Group, Storage Bin, Storage Area), Path Networks (Network, Path Planner),
  Financial (Cost Center, Regulator), Flow (Container), Data Science (Neural Network),
  Statistics (Output/State/Tally/Periodic Statistic), User Defined, Remove.
- Panel izquierdo: Elements, Properties, States, Events, Functions, Lists, Tokens,
  Scripted Steps, External, Console.

### Data — `screenshots/11-data.png`
- Cinta **Table Tools** con subpestañas **Schema / Content / Run**:
  Add Table, Convert to Repeat Group, Remove Table; columnas (Element/Object/Foreign Key
  Property y State); Move Left/Right, Change Type, Remove; Show Table Schema Viewer.
- Panel izquierdo: Tables, Data Connectors, Lookup Tables, Rate Tables, Work Schedules,
  Changeover Matrices, Input Parameters, Neural Network Models.

### Results — `screenshots/12-results.png`
- Cinta **Pivot Grid Tools**: Run/Stop/Reset/Step/Fast-Forward/Breakpoint; Export Results,
  Change View; Add View, Manage Views; Units Settings.
- Panel izquierdo: Pivot Grid, Reports, Dashboard Reports, Table Reports, Resource Gantt,
  Entity Gantt, Logs.

### Planning — `screenshots/13-planning.png`
- Cinta **Planning Tools** + **Gantt Tools**: Create Plan, Analyze Risk, Stop, Reset;
  Planning Horizon (Starting/Ending Type, Confidence Level, Replications Required);
  Save for Comparing, Show Differences, Compare To; Actions; Errors, Search, Reset.
  Al activarla, la fila superior pasa a `Operational Planning | Gantt`.
- Panel izquierdo: Resource Plan, Entity Workflow, Logs, Tables, Work Schedules,
  Changeover Matrices, Facility Model, Results.

## 5. Atajos y ratón (verificados en la app)

| Acción | Atajo |
|---|---|
| Correr / pausar | `F5` |
| Detener corrida | `Shift+F5` |
| Paso simple | `F6` |
| Pantalla completa / volver | `F11` |
| Cancelar modo actual (link, repeat) | `Esc` o clic derecho |
| Ocultar ayuda de teclas en Facility | `H` |
| Vista 2D / 3D / Walk | `2` / `3` / `W` |
| Zoom | rueda; `Alt`+rueda = más fino |
| Pan | clic izquierdo en vacío o clic medio + arrastrar |
| Rotar en 3D | clic derecho + arrastrar |
| Subir/bajar objeto | `Shift` + arrastrar |
| Apilar objetos | `Ctrl` + arrastrar |
| Crear enlace | `Ctrl+Shift` + clic en nodo origen → nodo destino |
| Agregar repetido desde librería | doble clic en el objeto de la librería |
| Cortar/Copiar/Pegar | `Ctrl+X` / `Ctrl+C` / `Ctrl+V` |
| Borrar en Facility | `Ctrl+D` |
| Key tips de la cinta | `Alt` → letras (F, P, RU, DR, A, VI, VS, SU; FA, PR, DE, DA, RE, PL) |

## 6. Notas para automatizar la UI

- Simio es **WinForms dibujado a mano**: UIA solo expone paneles de vista; los botones del
  ribbon no son accesibles por nombre.
- Los clics del ribbon dependen del foco real de la ventana: si otra ventana (terminal)
  está al frente, el clic y las teclas van a ella. Antes de interactuar:
  `ShowWindow(SW_MAXIMIZE)` + `AttachThreadInput` + `SetForegroundWindow`.
- El repintado del ribbon puede ir **uno o dos clics por detrás** en automatización;
  no tomar captura inmediatamente después del clic sin verificar.
- Para automatización de verdad (correr modelos, experimentos, leer resultados) usar la
  **API de Simio** (`SimioAPI.dll`, `SimioReplicationRunner.exe`) o `SimioScriptHost`
  (Python embebido), no la UI.
