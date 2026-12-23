using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SimioAPI;

namespace SimioMcp.Tests
{
    public static class EngineTests
    {
        private const string MinimalModelJson = """
        {
          "models": [
            {
              "name": "Model",
              "runSetup": { "startingTime": "2026-01-01T08:00:00", "endingTime": "2026-01-01T10:00:00" },
              "objects": [
                { "name": "Source1", "type": "Source", "properties": { "InterarrivalTime": "6", "EntitiesPerArrival": "1" } },
                { "name": "Server1", "type": "Server", "properties": { "ProcessingTime": "4", "InitialCapacity": "1" } }
              ],
              "experiments": []
            }
          ]
        }
        """;

        private const string WithWarningsAndErrorsJson = """
        {
          "warnings": ["Aviso de proyecto"],
          "models": [
            {
              "name": "Model",
              "loadWarnings": ["Aviso de modelo"],
              "errors": ["Error uno", "Error dos"],
              "objects": [ { "name": "S1", "type": "Source", "properties": {} } ]
            }
          ]
        }
        """;

        public static void Register(TestRunner t)
        {
            // ---------- simio_list_models ----------
            t.Add("list_models: lista .spfx recursivo, ordenado y con tamaños", () =>
            {
                var dir = TestEnv.NewTempDir("list");
                TestEnv.WriteFile(dir, "b.spfx", "abc");
                TestEnv.WriteFile(dir, "sub\\a.spfx", "hola!");
                TestEnv.WriteFile(dir, "nota.txt", "no debe aparecer");
                TestEnv.WriteFile(dir, "sub\\otro.json", "{}");

                var text = SimioEngine.ListModels(dir);
                Check.Contains(text, "Carpeta: " + dir, "cabecera");
                Check.Contains(text, "Modelos encontrados: 2", "conteo");
                Check.Contains(text, "- b.spfx | 3 bytes | " + Path.Combine(dir, "b.spfx"), "archivo raíz");
                Check.Contains(text, "- a.spfx | 5 bytes | " + Path.Combine(dir, "sub", "a.spfx"), "archivo anidado");
                Check.NotContains(text, "nota.txt", "solo .spfx");
                Check.NotContains(text, "otro.json", "solo .spfx");
                Check.True(text.IndexOf("- b.spfx", StringComparison.Ordinal) < text.IndexOf("- a.spfx", StringComparison.Ordinal),
                    "el orden debe ser OrdinalIgnoreCase por ruta completa");
            });

            t.Add("list_models: carpeta vacía devuelve 0 modelos", () =>
            {
                var dir = TestEnv.NewTempDir("list-empty");
                var text = SimioEngine.ListModels(dir);
                Check.Contains(text, "Modelos encontrados: 0", "conteo vacío");
            });

            t.Add("list_models: carpeta inexistente lanza DirectoryNotFoundException", () =>
            {
                var missing = Path.Combine(Path.GetTempPath(), "no-existe-" + Guid.NewGuid().ToString("N"));
                Check.Throws<DirectoryNotFoundException>(() => SimioEngine.ListModels(missing), "carpeta inexistente");
                Check.Throws<ArgumentException>(() => SimioEngine.ListModels("  "), "directory vacío");
            });

            // ---------- simio_validate ----------
            t.Add("validate: fixture canónico carga sin errores y cuenta objetos", () =>
            {
                var dir = TestEnv.NewTempDir("validate-ok");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var text = SimioEngine.Validate(model);
                Check.Contains(text, "OK   linea.spfx", "estado OK");
                Check.Contains(text, "errores=0 | warnings=0", "conteo errores/warnings");
                Check.Contains(text, "Source=1, Server=2, Conveyor=1, Sink=1", "conteo por tipo");
                Check.Contains(text, "Resumen: 1 modelos revisados, 0 con problemas.", "resumen");
            });

            t.Add("validate: modelo con errores se reporta con problemas (FAIL lógico)", () =>
            {
                var dir = TestEnv.NewTempDir("validate-errors");
                var path = TestEnv.WriteFile(dir, "con-errores.spfx", WithWarningsAndErrorsJson);
                var text = SimioEngine.Validate(path);
                Check.Contains(text, "OK   con-errores.spfx | errores=2 | warnings=2", "cabecera con conteos");
                Check.Contains(text, "W: Aviso de proyecto", "warning de proyecto");
                Check.Contains(text, "W: Aviso de modelo", "warning de modelo");
                Check.Contains(text, "E: Error uno", "primer error");
                Check.Contains(text, "E: Error dos", "segundo error");
                Check.Contains(text, "Resumen: 1 modelos revisados, 1 con problemas.", "resumen con problemas");
            });

            t.Add("validate: archivo no JSON y sin modelo 'Model' se reportan FAIL", () =>
            {
                var dir = TestEnv.NewTempDir("validate-fail");
                var roto = TestEnv.WriteFile(dir, "roto.spfx", "esto no es JSON");
                var sinModelo = TestEnv.WriteFile(dir, "sinmodelo.spfx", """{ "models": [ { "name": "Otro" } ] }""");
                var text = SimioEngine.Validate(roto);
                Check.Contains(text, "FAIL roto.spfx -> InvalidDataException", "tipo de excepción");
                Check.Contains(text, "SimioAPI stub: se esperaba un descriptor JSON de prueba", "mensaje del stub");
                Check.Contains(text, "Resumen: 1 modelos revisados, 1 con problemas.", "resumen roto");

                var text2 = SimioEngine.Validate(sinModelo);
                Check.Contains(text2, "FAIL sinmodelo.spfx -> sin modelo 'Model' (disponibles: Otro)", "sin modelo Model");
                Check.Contains(text2, "Resumen: 1 modelos revisados, 1 con problemas.", "resumen sin modelo");
            });

            t.Add("validate: carpeta mezcla válidos y rotos", () =>
            {
                var dir = TestEnv.NewTempDir("validate-dir");
                TestEnv.CopyFixtureAsSpfx(dir, "ok1.spfx");
                TestEnv.CopyFixtureAsSpfx(Path.Combine(dir, "sub"), "ok2.spfx");
                TestEnv.WriteFile(dir, "sub\\roto.spfx", "no json");
                var text = SimioEngine.Validate(dir);
                Check.Contains(text, "Resumen: 3 modelos revisados, 1 con problemas.", "resumen de carpeta");
                Check.Equal(2, CountOccurrences(text, "OK   ok"), "modelos OK");
                Check.Equal(1, CountOccurrences(text, "FAIL roto.spfx"), "modelos FAIL");
            });

            t.Add("validate: ruta inexistente lanza FileNotFoundException", () =>
            {
                Check.Throws<FileNotFoundException>(() => SimioEngine.Validate(Path.Combine(Path.GetTempPath(), "nope.spfx")), "ruta inexistente");
            });

            // ---------- simio_inspect ----------
            t.Add("inspect: fixture canónico muestra RunSetup, objetos, links, tablas y experimentos", () =>
            {
                var dir = TestEnv.NewTempDir("inspect-ok");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var text = SimioEngine.Inspect(model);
                Check.Contains(text, "Archivo: " + model, "archivo");
                Check.Contains(text, "Errores: 0 | Warnings: 0", "errores/warnings");
                Check.Contains(text, "Modelos: Model", "modelos");
                Check.Contains(text, "RunSetup: StartingTime=2026-01-01 08:00:00, EndingTime=2026-01-01 16:00:00", "RunSetup");
                Check.Contains(text, "Objetos fijos (4):", "conteo fijos");
                Check.Contains(text, "* Source1 [Source] -> EntityType=DefaultEntity; ArrivalMode=InterarrivalTime; InterarrivalTime=6; EntitiesPerArrival=1", "Source1");
                Check.Contains(text, "* Server1 [Server] -> ProcessingTime=4.5; InitialCapacity=1; CapacityType=Fixed", "Server1");
                Check.Contains(text, "* Server2 [Server] -> ProcessingTime=3.2; InitialCapacity=1; CapacityType=Fixed", "Server2");
                Check.Contains(text, "* Sink1 [Sink]", "Sink1");
                Check.Contains(text, "Links (5):", "conteo links");
                Check.Contains(text, "~ Path1 [Path] -> Output@Source1 -> Input@Server1; DrawnToScale=True; LogicalLength=12", "Path1");
                Check.Contains(text, "~ Connector1 [Connector] -> Output@Server1 -> Input@Conveyor1", "Connector1");
                Check.Contains(text, "~ Connector2 [Connector] -> Output@Conveyor1 -> Input@Server2", "Connector2");
                Check.Contains(text, "~ Path2 [Path] -> Output@Server2 -> Input@Sink1; DrawnToScale=True; LogicalLength=9", "Path2");
                Check.Contains(text, "~ Conveyor1 [Conveyor] -> DrawnToScale=True; LogicalLength=18", "Conveyor1");
                Check.Contains(text, "Tablas (2):", "conteo tablas");
                Check.Contains(text, "[Tabla: TABLA1] Filas=2 Columnas: PRENDA(TableColumn), PROPORCION(TableColumn)", "tabla TABLA1");
                Check.Contains(text, "[0] PRENDA=Camisa | PROPORCION=0.6", "fila 0 TABLA1");
                Check.Contains(text, "[1] PRENDA=Pantalon | PROPORCION=0.4", "fila 1 TABLA1");
                Check.Contains(text, "[Tabla: SECUENCIAS] Filas=2", "tabla SECUENCIAS");
                Check.Contains(text, "[0] SECUENCIA_PRENDA=1 | PRENDA=Camisa | TIEMPOSERVICIO=4.5", "fila 0 SECUENCIAS");
                Check.Contains(text, "Experimentos (1):", "conteo experimentos");
                Check.Contains(text, "[Experimento: Baseline] Escenarios=2, Responses=2", "experimento Baseline");
                Check.Contains(text, "Escenario 'Scenario1' (reps=10)", "escenario 1");
                Check.Contains(text, "Escenario 'Scenario2' (reps=10)", "escenario 2");
                Check.Contains(text, "Response 'Throughput': Source1.Output.NumberCreated", "response Throughput");
                Check.Contains(text, "Response 'TiempoEnSistema': Server2.TimeInSystem.Average", "response TiempoEnSistema");
            });

            t.Add("inspect: muestra warnings y errores del modelo", () =>
            {
                var dir = TestEnv.NewTempDir("inspect-warn");
                var path = TestEnv.WriteFile(dir, "warn.spfx", WithWarningsAndErrorsJson);
                var text = SimioEngine.Inspect(path);
                Check.Contains(text, "Errores: 2 | Warnings: 2", "conteos");
                Check.Contains(text, "  W: Aviso de proyecto", "warning proyecto");
                Check.Contains(text, "  W: Aviso de modelo", "warning modelo");
                Check.Contains(text, "  E: Error uno", "error 1");
                Check.Contains(text, "  E: Error dos", "error 2");
                Check.Contains(text, "Tablas: (ninguna)", "tablas vacías");
                Check.Contains(text, "Experimentos: (ninguno)", "experimentos vacíos");
            });

            t.Add("inspect: archivo inexistente lanza FileNotFoundException", () =>
            {
                Check.Throws<FileNotFoundException>(() => SimioEngine.Inspect(Path.Combine(Path.GetTempPath(), "nope.spfx")), "inspect inexistente");
            });

            // ---------- simio_set_properties ----------
            t.Add("set_properties: aplica cambios y runHours, y persiste en outputPath", () =>
            {
                var dir = TestEnv.NewTempDir("setprops");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var output = Path.Combine(dir, "salida", "linea-ajustada.spfx");
                var changes = new List<PropertyChange>
                {
                    new PropertyChange { ObjectName = "Server1", PropertyName = "ProcessingTime", Value = "3.5" },
                    new PropertyChange { ObjectName = "Source1", PropertyName = "InterarrivalTime", Value = "8" }
                };

                var text = SimioEngine.SetProperties(model, output, changes, 4);
                Check.Contains(text, "Guardado: " + output, "ruta guardada");
                Check.Contains(text, "Cambios aplicados (3):", "conteo cambios");
                Check.Contains(text, "  - Server1.ProcessingTime = 3.5", "cambio Server1");
                Check.Contains(text, "  - Source1.InterarrivalTime = 8", "cambio Source1");
                Check.Contains(text, "  - RunSetup.EndingTime = 2026-01-01 12:00:00 (4 h)", "runHours");
                Check.Contains(text, "Errores actuales del modelo: 0", "errores tras guardar");
                Check.True(File.Exists(output), "outputPath debe existir");

                string[] warnings;
                var project = SimioProjectFactory.LoadProject(output, out warnings);
                var reloaded = project.Models["Model"];
                var server = reloaded.Facility.IntelligentObjects.First(o => o.ObjectName == "Server1");
                var source = reloaded.Facility.IntelligentObjects.First(o => o.ObjectName == "Source1");
                Check.Equal("3.5", server.Properties["ProcessingTime"].Value, "ProcessingTime persistido");
                Check.Equal("8", source.Properties["InterarrivalTime"].Value, "InterarrivalTime persistido");
                Check.Equal(new DateTime(2026, 1, 1, 12, 0, 0), reloaded.RunSetup.EndingTime, "EndingTime persistido");

                var inspected = SimioEngine.Inspect(output);
                Check.Contains(inspected, "ProcessingTime=3.5", "inspect refleja cambio");
                Check.Contains(inspected, "InterarrivalTime=8", "inspect refleja InterarrivalTime");
                Check.Contains(inspected, "EndingTime=2026-01-01 12:00:00", "inspect refleja EndingTime");
            });

            t.Add("set_properties: valida objeto/propiedad inexistentes y parámetros", () =>
            {
                var dir = TestEnv.NewTempDir("setprops-err");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var output = Path.Combine(dir, "out.spfx");

                var noObj = Check.Throws<Exception>(() => SimioEngine.SetProperties(model, output,
                    new List<PropertyChange> { new PropertyChange { ObjectName = "Fantasma", PropertyName = "ProcessingTime", Value = "1" } }, null),
                    "objeto inexistente");
                Check.Contains(noObj.Message, "Objeto no encontrado en el modelo: 'Fantasma'.", "mensaje objeto");

                var noProp = Check.Throws<Exception>(() => SimioEngine.SetProperties(model, output,
                    new List<PropertyChange> { new PropertyChange { ObjectName = "Server1", PropertyName = "NoExiste", Value = "1" } }, null),
                    "propiedad inexistente");
                Check.Contains(noProp.Message, "Propiedad 'NoExiste' no existe en 'Server1'.", "mensaje propiedad");

                Check.Throws<ArgumentException>(() => SimioEngine.SetProperties(model, output,
                    new List<PropertyChange> { new PropertyChange { ObjectName = "", PropertyName = "X", Value = "1" } }, null),
                    "cambio sin objectName");
                Check.Throws<ArgumentException>(() => SimioEngine.SetProperties(model, "", null, null), "outputPath vacío");
                Check.Throws<FileNotFoundException>(() => SimioEngine.SetProperties(Path.Combine(dir, "nope.spfx"), output, null, null), "modelPath inexistente");
                Check.Throws<ArgumentException>(() => SimioEngine.SetProperties(model, output, null, 0), "runHours 0");
                Check.Throws<ArgumentException>(() => SimioEngine.SetProperties(model, output, null, -2), "runHours negativo");
                Check.True(!File.Exists(output), "no debe guardarse nada si la validación falla");
            });

            // ---------- simio_run_experiment ----------
            t.Add("run_experiment: ejecuta réplicas, muestra estadísticas y exporta CSV", () =>
            {
                var dir = TestEnv.NewTempDir("run");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var csv = Path.Combine(dir, "resultados", "stats.csv");

                var text = SimioEngine.RunExperiment(model, "Baseline", 10, null, csv, null, null);
                Check.Contains(text, "Modelo: " + model, "modelo");
                Check.Contains(text, "Experimento: Baseline | Réplicas: 20/20 | Tiempo: ", "experimento y réplicas");
                Check.Contains(text, "Ventana: 2026-01-01 08:00:00 -> 2026-01-01 16:00:00", "ventana");
                Check.Contains(text, "Estadísticas totales: 12 | Mostradas (filtradas): 12 de 12", "conteo estadísticas");
                Check.Contains(text, "CSV exportado: " + csv, "ruta CSV");
                Check.Contains(text, "[Scenario1] Server1.ScheduledUtilization (Output / Percent): avg=", "fila Scenario1/Server1");
                Check.Contains(text, "[Scenario2] Server2.TimeInSystem (Output / Average (Hours)): avg=", "fila Scenario2/Server2");
                Check.Contains(text, "[Scenario1] Server1.NumberInStation (InputBuffer / Average): avg=", "fila NumberInStation");

                Check.True(File.Exists(csv), "CSV debe existir");
                var raw = File.ReadAllBytes(csv);
                Check.True(raw.Length > 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF, "CSV debe llevar BOM UTF-8");
                var lines = File.ReadAllLines(csv, Encoding.UTF8);
                Check.Equal(13, lines.Length, "líneas CSV (cabecera + 12 filas)");
                Check.Equal("Scenario;ObjectType;ObjectName;DataItem;DataSource;StatisticCategory;StatisticType;Average;Minimum;Maximum;StandardDeviation;HalfWidth", lines[0], "cabecera CSV");
                Check.StartsWith(lines[1], "Scenario1;Server;Server1;NumberInStation;InputBuffer;Resource;Average;", "primera fila CSV");
                Check.StartsWith(lines[4], "Scenario1;Server;Server2;NumberInStation;", "cuarta fila CSV");
                foreach (var row in lines.Skip(1))
                {
                    var cols = row.Split(';');
                    Check.Equal(12, cols.Length, "columnas CSV en fila: " + row);
                    Check.True(double.TryParse(cols[7], NumberStyles.Float, CultureInfo.InvariantCulture, out _), "Average numérico: " + cols[7]);
                }
                var firstAverage = double.Parse(lines[1].Split(';')[7], CultureInfo.InvariantCulture);
                Check.True(firstAverage > 0, "Average de NumberInStation debe ser positivo");
            });

            t.Add("run_experiment: filtra por objeto y por DataItem", () =>
            {
                var dir = TestEnv.NewTempDir("run-filter");
                var model = TestEnv.CopyFixtureAsSpfx(dir);

                var byObject = SimioEngine.RunExperiment(model, "Baseline", 5, null, null, "Server2", null);
                Check.Contains(byObject, "Réplicas: 10/10", "réplicas con 2 escenarios");
                Check.Contains(byObject, "Estadísticas totales: 12 | Mostradas (filtradas): 6 de 6", "filtro por objeto");
                Check.NotContains(byObject, "Server1.", "solo Server2");
                Check.Contains(byObject, "Server2.ScheduledUtilization", "incluye Server2");

                var byItem = SimioEngine.RunExperiment(model, "Baseline", 5, null, null, null, "Utilization");
                Check.Contains(byItem, "Estadísticas totales: 12 | Mostradas (filtradas): 4 de 4", "filtro por DataItem");
                Check.NotContains(byItem, "NumberInStation", "excluye NumberInStation");
                Check.Contains(byItem, "ScheduledUtilization", "incluye ScheduledUtilization");

                var both = SimioEngine.RunExperiment(model, "Baseline", 5, null, null, "Server1", "TimeInSystem");
                Check.Contains(both, "Mostradas (filtradas): 2 de 2", "filtro combinado");
                Check.Contains(both, "[Scenario1] Server1.TimeInSystem", "Scenario1");
                Check.Contains(both, "[Scenario2] Server1.TimeInSystem", "Scenario2");
                Check.NotContains(both, "ScheduledUtilization", "sin otras métricas");
            });

            t.Add("run_experiment: crea el experimento si no existe y aplica runHours", () =>
            {
                var dir = TestEnv.NewTempDir("run-new");
                var path = TestEnv.WriteFile(dir, "min.spfx", MinimalModelJson);
                var text = SimioEngine.RunExperiment(path, "Nuevo", 7, 2, null, null, null);
                Check.Contains(text, "Experimento: Nuevo | Réplicas: 7/7", "experimento creado");
                Check.Contains(text, "Ventana: 2026-01-01 08:00:00 -> 2026-01-01 10:00:00", "runHours aplicado");
                Check.Contains(text, "Estadísticas totales: 3 | Mostradas (filtradas): 3 de 3", "3 filas por Server");
                Check.Contains(text, "[Scenario1] Server1.ScheduledUtilization", "estadística del Server1");

                var defaultName = SimioEngine.RunExperiment(path, null, 3, null, null, null, null);
                Check.Contains(defaultName, "Experimento: McpRun | Réplicas: 3/3", "nombre por defecto McpRun");
            });

            t.Add("run_experiment: modelo con errores o argumentos inválidos lanzan excepción", () =>
            {
                var dir = TestEnv.NewTempDir("run-err");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var withErrors = TestEnv.WriteFile(dir, "errores.spfx", WithWarningsAndErrorsJson);

                var ex = Check.Throws<Exception>(() => SimioEngine.RunExperiment(withErrors, "Baseline", 1, null, null, null, null), "modelo con errores");
                Check.Contains(ex.Message, "El modelo tiene errores y no se puede correr:", "mensaje modelo con errores");
                Check.Contains(ex.Message, "  E: Error uno", "incluye error 1");

                Check.Throws<ArgumentException>(() => SimioEngine.RunExperiment(model, "Baseline", 0, null, null, null, null), "0 réplicas");
                Check.Throws<ArgumentException>(() => SimioEngine.RunExperiment(model, "Baseline", -3, null, null, null, null), "réplicas negativas");
                Check.Throws<ArgumentException>(() => SimioEngine.RunExperiment(model, "Baseline", 1, 0, null, null, null), "runHours 0");
                Check.Throws<FileNotFoundException>(() => SimioEngine.RunExperiment(Path.Combine(dir, "nope.spfx"), "Baseline", 1, null, null, null, null), "archivo inexistente");
            });

            t.Add("run_experiment: sanitiza ';' en CSV y omite filas tras 80", () =>
            {
                var dir = TestEnv.NewTempDir("run-csv");
                var semicolon = TestEnv.WriteFile(dir, "puntoycoma.spfx", """
                {
                  "models": [
                    {
                      "name": "Model",
                      "objects": [
                        { "name": "Source1", "type": "Source", "properties": { "InterarrivalTime": "5" } },
                        { "name": "Server;A", "type": "Server", "properties": { "ProcessingTime": "2" } }
                      ]
                    }
                  ]
                }
                """);
                var csv = Path.Combine(dir, "raro.csv");
                var text = SimioEngine.RunExperiment(semicolon, "Run", 3, null, csv, null, null);
                Check.Contains(text, "Server;A.ScheduledUtilization", "texto conserva el nombre original");
                var rows = File.ReadAllLines(csv, Encoding.UTF8);
                Check.Equal(4, rows.Length, "cabecera + 3 filas");
                Check.Equal(12, rows[1].Split(';').Length, "el ';' del nombre no agrega columnas");
                Check.Equal("Server,A", rows[1].Split(';')[2], "nombre saneado en CSV");

                var objects = new List<string>();
                for (int i = 1; i <= 14; i++)
                    objects.Add($$"""{ "name": "Server{{i:00}}", "type": "Server", "properties": { "ProcessingTime": "{{4 + (i % 3)}}" } }""");
                var big = TestEnv.WriteFile(dir, "grande.spfx", """
                {
                  "models": [
                    {
                      "name": "Model",
                      "objects": [
                        { "name": "Source1", "type": "Source", "properties": { "InterarrivalTime": "6" } },
                """ + string.Join(",\n", objects) + """
                      ],
                      "experiments": [
                        { "name": "Big", "scenarios": [ { "name": "S1", "replicationsRequired": 5 }, { "name": "S2", "replicationsRequired": 5 } ] }
                      ]
                    }
                  ]
                }
                """);
                var bigText = SimioEngine.RunExperiment(big, "Big", 5, null, null, null, null);
                Check.Contains(bigText, "Estadísticas totales: 84 | Mostradas (filtradas): 80 de 84", "límite de 80 filas");
                Check.Contains(bigText, "... (4 filas omitidas; usa filterObject/filterDataItem o csvOutputPath)", "aviso de omisión");
            });
        }

        private static int CountOccurrences(string text, string needle)
        {
            int count = 0, index = 0;
            while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += needle.Length;
            }
            return count;
        }
    }
}
