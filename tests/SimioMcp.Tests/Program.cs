using System;
using System.Text;

namespace SimioMcp.Tests
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
            }
            catch
            {
                // Consola sin handle (CI con salida redirigida): seguir con la codificación por defecto.
            }

            try
            {
                TestEnv.Configure(args);
                TestEnv.EnsureExecutables();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Error de configuración de las pruebas: " + ex.Message);
                return 2;
            }

            Console.WriteLine("Simio Agent Toolkit — pruebas (SimioAPI stub, sin Simio)");
            Console.WriteLine("Repo: " + TestEnv.RepoRoot);
            Console.WriteLine("Stub: " + TestEnv.StubDir);
            Console.WriteLine();

            int failed = 0, total = 0;
            failed += RunSection("SimioEngine (unitarias contra stub)", EngineTests.Register, ref total);
            failed += RunSection("SimioMcp (JSON-RPC sobre stdio, E2E)", McpProtocolTests.Register, ref total);
            failed += RunSection("SimioProbe (CLI, E2E)", ProbeCliTests.Register, ref total);

            Console.WriteLine();
            Console.WriteLine($"TOTAL: {total - failed}/{total} pruebas OK, {failed} fallidas.");
            return failed == 0 ? 0 : 1;
        }

        private static int RunSection(string title, Action<TestRunner> register, ref int total)
        {
            Console.WriteLine("== " + title + " ==");
            var runner = new TestRunner();
            register(runner);
            total += runner.Total;
            var failed = runner.RunAll();
            Console.WriteLine();
            return failed;
        }
    }
}
