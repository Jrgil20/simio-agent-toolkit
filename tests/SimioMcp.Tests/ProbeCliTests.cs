using System;
using System.IO;

namespace SimioMcp.Tests
{
    public static class ProbeCliTests
    {
        private const string WithErrorsJson = """
        {
          "models": [
            {
              "name": "Model",
              "errors": ["Error de prueba"],
              "objects": [ { "name": "Source1", "type": "Source", "properties": {} } ]
            }
          ]
        }
        """;

        private static RunResult Probe(params string[] args) => TestEnv.Run(TestEnv.SimioProbeExe, args);

        public static void Register(TestRunner t)
        {
            t.Add("probe: sin argumentos (o solo --detail) muestra uso y sale con 64", () =>
            {
                var noArgs = Probe();
                Check.Equal(64, noArgs.ExitCode, "exit sin argumentos");
                Check.Contains(noArgs.StdOut, "uso: SimioProbe [--detail] <archivo.spfx | carpeta> [...]", "ayuda");

                var onlyFlag = Probe("--detail");
                Check.Equal(64, onlyFlag.ExitCode, "exit solo --detail");
                Check.Contains(onlyFlag.StdOut, "uso: SimioProbe", "ayuda solo flag");
            });

            t.Add("probe: modelo válido sale con 0 y resume objetos por tipo", () =>
            {
                var dir = TestEnv.NewTempDir("probe-ok");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var run = Probe(model);
                Check.Equal(0, run.ExitCode, "exit código");
                Check.Contains(run.StdOut, "OK   linea.spfx", "estado OK");
                Check.Contains(run.StdOut, "errores=0", "errores");
                Check.Contains(run.StdOut, "[Source=1, Server=2, Conveyor=1, Sink=1]", "conteo por tipo");
                Check.Contains(run.StdOut, "1 modelos revisados; TODOS CARGAN SIN ERRORES", "resumen");
            });

            t.Add("probe: --detail y -d muestran RunSetup, objetos, links, tablas, experimentos y controles", () =>
            {
                var dir = TestEnv.NewTempDir("probe-detail");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                foreach (var flag in new[] { "--detail", "-d" })
                {
                    var run = Probe(flag, model);
                    Check.Equal(0, run.ExitCode, flag + ": exit código");
                    var output = run.StdOut;
                    Check.Contains(output, "  Modelos: Model", flag + ": modelos");
                    Check.Contains(output, "  RunSetup: StartingTime=2026-01-01 08:00:00, EndingTime=2026-01-01 16:00:00", flag + ": RunSetup");
                    Check.Contains(output, "  Objetos fijos (4):", flag + ": fijos");
                    Check.Contains(output, "    * Source1 [Source] -> EntityType=DefaultEntity; ArrivalMode=InterarrivalTime; InterarrivalTime=6; EntitiesPerArrival=1", flag + ": Source1");
                    Check.Contains(output, "    * Server2 [Server] -> ProcessingTime=3.2; InitialCapacity=1; CapacityType=Fixed", flag + ": Server2");
                    Check.Contains(output, "  Links (5):", flag + ": links");
                    Check.Contains(output, "    ~ Path1 [Path] -> Output@Source1 -> Input@Server1; DrawnToScale=True; LogicalLength=12", flag + ": Path1");
                    Check.Contains(output, "    ~ Conveyor1 [Conveyor] -> DrawnToScale=True; LogicalLength=18", flag + ": Conveyor1");
                    Check.Contains(output, "  Tablas (2):", flag + ": tablas");
                    Check.Contains(output, "    [Tabla: TABLA1] Filas=2 Columnas: PRENDA(TableColumn), PROPORCION(TableColumn)", flag + ": TABLA1");
                    Check.Contains(output, "      [0] PRENDA=Camisa | PROPORCION=0.6", flag + ": fila TABLA1");
                    Check.Contains(output, "  Experimentos (1):", flag + ": experimentos");
                    Check.Contains(output, "    [Experimento: Baseline] Escenarios=2, Responses=2", flag + ": Baseline");
                    Check.Contains(output, "      Escenario 'Scenario1' (reps=10): TiempoServicio=4.5", flag + ": control de escenario");
                    Check.Contains(output, "      Response 'Throughput': Source1.Output.NumberCreated", flag + ": response");
                }
            });

            t.Add("probe: modelo con errores sale con 1 y lista los errores", () =>
            {
                var dir = TestEnv.NewTempDir("probe-errors");
                var path = TestEnv.WriteFile(dir, "conerrores.spfx", WithErrorsJson);
                var run = Probe(path);
                Check.Equal(1, run.ExitCode, "exit código");
                Check.Contains(run.StdOut, "OK   conerrores.spfx", "cabecera del archivo");
                Check.Contains(run.StdOut, "errores=1", "conteo de errores");
                Check.Contains(run.StdOut, "      E: Error de prueba", "detalle del error");
                Check.Contains(run.StdOut, "1 modelos revisados; 1 CON PROBLEMAS", "resumen con problemas");
                Check.NotContains(run.StdOut, "TODOS CARGAN SIN ERRORES", "no debe declarar éxito");
            });

            t.Add("probe: archivo inválido o inexistente se reporta FAIL y sale con 1", () =>
            {
                var dir = TestEnv.NewTempDir("probe-invalid");
                var roto = TestEnv.WriteFile(dir, "roto.spfx", "no es json");
                var run = Probe(roto);
                Check.Equal(1, run.ExitCode, "exit roto");
                Check.Contains(run.StdOut, "FAIL roto.spfx -> InvalidDataException: SimioAPI stub:", "tipo de error");
                Check.Contains(run.StdOut, "1 modelos revisados; 1 CON PROBLEMAS", "resumen roto");

                var missing = Path.Combine(dir, "no-existe.spfx");
                var runMissing = Probe(missing);
                Check.Equal(1, runMissing.ExitCode, "exit inexistente");
                Check.Contains(runMissing.StdOut, "FAIL no-existe.spfx -> FileNotFoundException: SimioAPI stub: no existe el archivo:", "error archivo inexistente");
            });

            t.Add("probe: carpeta recursiva revisa todos los .spfx y agrega el resultado", () =>
            {
                var dir = TestEnv.NewTempDir("probe-dir-mixed");
                TestEnv.CopyFixtureAsSpfx(dir, "valid1.spfx");
                TestEnv.CopyFixtureAsSpfx(Path.Combine(dir, "sub"), "valid2.spfx");
                TestEnv.WriteFile(Path.Combine(dir, "sub"), "roto.spfx", "no es json");
                TestEnv.WriteFile(dir, "ignorado.txt", "texto");

                var mixed = Probe(dir);
                Check.Equal(1, mixed.ExitCode, "exit con un roto");
                Check.Contains(mixed.StdOut, "OK   valid1.spfx", "valid1");
                Check.Contains(mixed.StdOut, "OK   valid2.spfx", "valid2");
                Check.Contains(mixed.StdOut, "FAIL roto.spfx", "roto");
                Check.Contains(mixed.StdOut, "3 modelos revisados; 1 CON PROBLEMAS", "resumen 3/1");
                Check.NotContains(mixed.StdOut, "ignorado.txt", "ignora archivos que no son .spfx");

                var okDir = TestEnv.NewTempDir("probe-dir-ok");
                TestEnv.CopyFixtureAsSpfx(okDir, "a.spfx");
                TestEnv.CopyFixtureAsSpfx(Path.Combine(okDir, "nested"), "b.spfx");
                var ok = Probe(okDir);
                Check.Equal(0, ok.ExitCode, "exit todos válidos");
                Check.Contains(ok.StdOut, "2 modelos revisados; TODOS CARGAN SIN ERRORES", "resumen 2/0");
            });
        }
    }
}
