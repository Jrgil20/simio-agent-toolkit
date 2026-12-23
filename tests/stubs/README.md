# SimioAPI stub (solo pruebas y demo)

> **No es Simio.** Este proyecto genera un `SimioAPI.dll` falso que implementa únicamente la superficie de la API usada por `mcp/SimioMcp/SimioEngine.cs` y `tools/SimioProbe/Program.cs`. Sirve para compilar, probar y demostrar el toolkit en máquinas o CI **sin Simio instalado**. Nunca debe copiarse a una instalación de Simio ni distribuirse como si fuera la DLL real.

- `SimioAPI.Stub/` → genera `SimioAPI.dll` (`OutDir = tests/stubs/bin/<Configuration>/`).
- `SimioDLL.Stub/` → genera un `SimioDLL.dll` vacío para satisfacer la referencia de los `.csproj`.

## Formato del `.spfx` falso

`SimioProjectFactory.LoadProject` lee un **descriptor JSON** (ver `demo/fixtures/linea.spfx.json`). Para que las herramientas lo acepten como modelo, el archivo debe terminar en `.spfx` (o pasarse por ruta explícita a `SimioProbe.exe`/`simio_validate`).

```json
{
  "warnings": ["opcional, warnings de carga del proyecto"],
  "models": [
    {
      "name": "Model",
      "loadWarnings": [],
      "runSetup": { "startingTime": "2026-01-01T08:00:00", "endingTime": "2026-01-01T16:00:00" },
      "errors": ["opcional; si hay errores el modelo se reporta con problemas"],
      "objects": [
        { "name": "Source1", "type": "Source", "properties": { "InterarrivalTime": "6", "EntitiesPerArrival": "1" } },
        { "name": "Server1", "type": "Server", "properties": { "ProcessingTime": "4.5", "InitialCapacity": "1" } },
        { "name": "Path1", "type": "Path", "properties": { "LogicalLength": "12" }, "endpoints": ["Output@Source1", "Input@Server1"] }
      ],
      "tables": [
        { "name": "TABLA1", "columns": [{ "name": "PRENDA" }], "rows": [{ "PRENDA": "Camisa" }] }
      ],
      "experiments": [
        {
          "name": "Baseline",
          "defaultReplicationsRequired": 10,
          "scenarios": [{ "name": "Scenario1", "replicationsRequired": 10 }],
          "responses": [{ "name": "Throughput", "expression": "Source1.Output.NumberCreated" }],
          "controls": [{ "name": "TiempoServicio", "value": "4.5" }]
        }
      ]
    }
  ]
}
```

`SimioProjectFactory.SaveProject` vuelve a serializar ese mismo JSON (conservando cambios de propiedades y `runHours`), por lo que `simio_set_properties` se puede probar de extremo a extremo.

## Estadísticas sintéticas

`IExperiment.Run()` no simula nada: genera filas deterministas por cada `Server` y escenario (`ScheduledUtilization`, `NumberInStation`, `TimeInSystem`) usando `ProcessingTime`, `InitialCapacity` e `InterarrivalTime`/`EntitiesPerArrival` como aproximación. Son cifras ilustrativas para demo y pruebas, **no** resultados de Simio.

## Limitaciones

- Solo cubre los miembros que el toolkit usa hoy; si el código de producción empieza a usar otra parte de SimioAPI, el stub dejará de compilar hasta actualizarlo.
- No reproduce validaciones, tolerancias ni comportamiento numérico real de Simio.
- La verificación contra `SimioAPI.dll` real requiere Simio 20.290 instalado y licenciado (ver `docs/TESTING.md`).
