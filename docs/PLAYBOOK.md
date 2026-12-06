# Simio — Playbook de trabajo

Rutas: proyectos en `<carpeta-proyectos>\`, salidas en `<carpeta-salidas>\`.
Capturas: `screenshots/`. Manual completo: `reference/text/`.

## 1. Crear proyecto y modelo

1. Abrir Simio (`C:\Program Files\Simio LLC\Simio\Simio.exe`).
2. `File > New` (o `Project Home > New Model` si ya hay proyecto).
3. `File > Save As` → guardar en `<carpeta-proyectos>\<practica>\`.
   Evitar `Documents\SimioModels` (carpeta por defecto).
4. Cada modelo vive dentro de un **proyecto** (`.spfx`); la ventana **Navigation**
   permite cambiar entre modelos, experimentos, símbolos y texturas.

## 2. Modelo básico Source → Server → Sink

1. En **Facility**, arrastrar desde **Standard Library**: `Source`, `Server`, `Sink`.
2. Conectar nodos: `Ctrl+Shift` + clic en el nodo de salida del Source y clic en el nodo
   de entrada del Server; elegir **Path**. Repetir Server → Sink.
   - Alternativa: elegir `Path` en la librería y hacer clic en los nodos.
   - `Esc` o clic derecho cancela el modo.
3. Seleccionar un objeto y editar en **Properties** (abajo derecha):
   - `Source`: `Interarrival Time`, `Entities Per Arrival`.
   - `Server`: `Processing Time`, `Capacity`.
   - `Sink`: sin cambios.
4. Doble clic en un objeto de la librería = modo de agregado repetido.

## 3. Correr interactivamente

1. Pestaña **Run**.
2. Ajustar `Starting Type` / `Ending Type` (fecha-hora o duración).
3. `F5` o **Run**; `F5` pausa, `F6` paso a paso, `Shift+F5` detiene.
4. `Speed Factor` / `Adjust Speed` controla la animación.
5. `Model Trace` abre la traza; `Breakpoints` y `Watch` para depurar.
6. La barra de estado muestra hora simulada y estado (`Stopped/Running`).

## 4. Experimentos (corridas por lotes)

1. `Project Home > New Experiment` (requiere un modelo fijo activo).
2. Definir **controles**: propiedades del modelo (crear propiedades en `Definitions > Properties`).
3. Definir **respuestas**: Output/State/Tally Statistics en el modelo o en el experimento.
4. En el experimento: escenarios, `Replications`, `Warmup Period`, nivel de confianza.
5. `Run` ejecuta en lote sin animación (más rápido). Resultados en **Results**.
6. La edición **Student corre localmente**; `Distribute Runs` (Replication Runner)
   requiere RPS/Professional.

## 5. Tablas de datos

1. Vista **Data** → subpestaña **Schema** → `Add Table`.
2. Definir columnas (`Add Column`), tipos y claves foráneas.
3. Subpestaña **Content** para editar filas; **Run** para ver la tabla en ejecución.
4. `Data Connectors` para importar/exportar CSV, Excel o base de datos.
5. Enlazar tablas a propiedades de objetos (repeating properties) o a lógica de procesos.

## 6. Resultados

1. Correr el modelo (interactivo o experimento).
2. Vista **Results** → **Pivot Grid** (arrastrar campos), **Reports**, **Dashboard Reports**,
   **Table Reports**, **Resource Gantt**, **Entity Gantt**, **Logs**.
3. `Export Results` / clic derecho → exportar a CSV en `<carpeta-salidas>\`.
4. Los reportes se generan también con `Documentation Report` (Project Home).

## 7. Procesos y lógica (cuando el modelo básico no alcanza)

1. Vista **Processes** → `Create Process`; definir `Triggering Event` o invocarlo como
   add-on process desde un objeto.
2. Arrastrar pasos desde **Common Steps** (Assign, Delay, Seize, Release, Decide, Execute…).
3. Para lógica de objeto: `Definitions` → States/Properties/Events/Functions/Lists.
4. `Scripted Steps` permite Python (SimioScriptHost incluye Python 3.12 embebido).

## 8. Planning / RPS

Vista **Planning**: `Create Plan` con horizonte, nivel de confianza y réplicas; genera
Resource Plan + Gantt. Requiere datos de capacidad/tiempos bien parametrizados.
Referencia: `PlanningAndSchedulingWithSimio.pdf` y `reference/.../RPS Planning Window`.

## 9. Automatización

| Vía | Qué permite | Notas |
|---|---|---|
| `Simio.exe <archivo.spfx>` | Abrir un modelo directo | Modo normal |
| `Simio (runtime mode)` / `SimioReplicationRunner.exe` | Ejecución distribuida de experimentos | Runner solo RPS/Professional |
| `SimioAPI.dll` (.NET) | Crear/correr modelos, leer resultados | `C:\Program Files\Simio LLC\Simio\SimioAPI.dll`; verificar disponibilidad por edición |
| `SimioScriptHost.exe` + Python 3.12 | Scripts dentro de Simio | `SimioScriptHost\` |
| `ImporterConsole` | Importar CAD/geometría | `SimioImporterConsole64.exe` |

La **UI no es automatizable de forma fiable** (WinForms dibujado a mano): para trabajos
repetitivos usar API/scripts, no clics.

## 10. Problemas conocidos y solución

| Síntoma | Causa | Solución |
|---|---|---|
| Simio no abre; proceso desaparece a los ~40 s | Falta .NET 10 Desktop Runtime | Instalar `windowsdesktop-runtime-10.0.x-win-x64.exe`; verificar `dotnet --list-runtimes` |
| "Activation failed ... -1005" | Clave sin plazas | Pedir al instructor más asientos |
| Título dice `Trial Edition` | Licencia no activada | `Enter your license key…` o `File > Licensing` |
| Modelo no abre en otra PC/edición | Restricción Student/Trial | Usar misma PC y edición Student; los modelos Student no abren en comercial |
| Proyecto guardado en Documents | Ruta por defecto | `Save As` a `<carpeta-proyectos>\` |
| Ventana detrás del terminal en automatización | Foco de Windows | `AttachThreadInput` + `SetForegroundWindow` antes de enviar teclas/clics |

## 11. Checklist de cierre de práctica

- [ ] Proyecto guardado en `<carpeta-proyectos>\`.
- [ ] Modelo corre sin errores (`Errors` vacío) y termina en el tiempo previsto.
- [ ] Resultados exportados a `<carpeta-salidas>\`.
- [ ] Supuestos y parámetros anotados (propiedades del modelo).
- [ ] Si se usó una clave/licencia, **no** dejarla en el proyecto ni en capturas.
