# Demo de uso (sin Simio instalado)

Esta carpeta genera la demo que aparece en el README (`docs/demo.gif`) ejecutando los **binarios reales** del toolkit (`SimioProbe.exe` y `SimioMcp.exe`) contra el **stub de SimioAPI** de `tests/stubs/`. No se necesita Simio instalado; el motor de simulación es sintético y la demo lo indica en pantalla.

## Archivos

| Archivo | Rol |
|---|---|
| `fixtures/linea.spfx.json` | Modelo de prueba (JSON) que el stub presenta como `linea.spfx`: Source → Server1 → Conveyor1 → Server2 → Sink, 2 tablas y experimento `Baseline` con 2 escenarios. |
| `run_demo.py` | Ejecuta los `.exe` reales con `SIMIO_DIR=tests/stubs/bin/<cfg>`, guarda salidas crudas en `demo/.work/` y escribe `transcript.txt`. Solo usa la biblioteca estándar de Python. |
| `transcript.txt` | Transcripción curada (páginas separadas por `::page`) que consume el renderizador. Los `...` marcan extractos; el resto son líneas literales de las salidas reales. |
| `render_gif.py` | Renderiza `transcript.txt` como terminal animada con Pillow → `docs/demo.gif` y `docs/demo-poster.png`. |

## Regenerar

```powershell
# 1) Compilar stub + herramientas (o simplemente: pwsh ./scripts/build-stub.ps1)
pwsh ./scripts/test.ps1

# 2) Transcripción + GIF + poster
pwsh ./scripts/demo.ps1 -Gif

# Equivalente manual
python ./demo/run_demo.py
python ./demo/render_gif.py
```

Requisitos: .NET 10 SDK (para compilar) y Python 3.12 con Pillow (`python -m pip install pillow`).

## Salidas crudas vs. transcripción

- `demo/.work/` (ignorado por git) contiene la evidencia sin curar: `probe-output.txt`, `rpc-transcript.jsonl`, `linea.spfx`, `linea-ajustado.spfx` y `resultados.csv`.
- `transcript.txt` selecciona líneas de esas salidas y omite el tiempo medido (`Tiempo: … s`) para que el archivo sea determinista entre corridas.
- El GIF se regenera y commitea automáticamente en `main` mediante `.github/workflows/demo-gif.yml`.

## Qué es real y qué es sintético

- **Real:** los ejecutables, el protocolo JSON-RPC 2.0 sobre stdio, los esquemas de las tools, los argumentos, el manejo de errores, el guardado a otro `.spfx`, los filtros, el CSV con `;` y el código de `SimioEngine.cs`.
- **Sintético (stub):** la carga/guardado del modelo, las propiedades y las estadísticas del experimento (`ScheduledUtilization`, `NumberInStation`, `TimeInSystem`). Las cifras son ilustrativas.

Para la verificación con Simio real, ver `docs/TESTING.md`.
