using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SimioMcp.Tests
{
    public sealed class TestRunner
    {
        private readonly List<(string Name, Action Body)> _tests = new List<(string, Action)>();

        public void Add(string name, Action body) => _tests.Add((name, body));

        public int Total => _tests.Count;

        public int RunAll()
        {
            int passed = 0, failed = 0;
            foreach (var test in _tests)
            {
                try
                {
                    test.Body();
                    passed++;
                    Console.WriteLine("  PASS  " + test.Name);
                }
                catch (Exception ex)
                {
                    failed++;
                    Console.WriteLine("  FAIL  " + test.Name);
                    var detail = ex is TestFailure ? ex.Message : ex.GetType().Name + ": " + ex.Message;
                    foreach (var line in detail.Replace("\r\n", "\n").Split('\n'))
                        Console.WriteLine("        " + line);
                }
            }

            Console.WriteLine($"  -> {passed} OK, {failed} fallidas, {_tests.Count} totales.");
            return failed;
        }
    }

    public sealed class TestFailure : Exception
    {
        public TestFailure(string message) : base(message)
        {
        }
    }

    public static class Check
    {
        public static void True(bool condition, string message)
        {
            if (!condition) throw new TestFailure(message);
        }

        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new TestFailure($"{what}: esperado <{expected}>, obtenido <{actual}>.");
        }

        public static void Contains(string haystack, string needle, string what)
        {
            if (haystack == null || !haystack.Contains(needle, StringComparison.Ordinal))
                throw new TestFailure($"{what}: no se encontró <{needle}> en:\n{Truncate(haystack)}");
        }

        public static void NotContains(string haystack, string needle, string what)
        {
            if (haystack != null && haystack.Contains(needle, StringComparison.Ordinal))
                throw new TestFailure($"{what}: no se esperaba <{needle}> en:\n{Truncate(haystack)}");
        }

        public static void StartsWith(string haystack, string prefix, string what)
        {
            if (haystack == null || !haystack.StartsWith(prefix, StringComparison.Ordinal))
                throw new TestFailure($"{what}: se esperaba que empezara con <{prefix}>:\n{Truncate(haystack)}");
        }

        public static T Throws<T>(Action action, string what) where T : Exception
        {
            try
            {
                action();
            }
            catch (T ex)
            {
                return ex;
            }
            catch (Exception ex)
            {
                throw new TestFailure($"{what}: se esperaba {typeof(T).Name}, llegó {ex.GetType().Name}: {ex.Message}");
            }
            throw new TestFailure($"{what}: se esperaba {typeof(T).Name} y no se lanzó ninguna excepción.");
        }

        private static string Truncate(string value)
        {
            if (value == null) return "<null>";
            return value.Length <= 2000 ? value : value.Substring(0, 2000) + "\n... (truncado)";
        }
    }

    public sealed class RunResult
    {
        public int ExitCode { get; set; }
        public string StdOut { get; set; }
        public string StdErr { get; set; }
    }

    public static class TestEnv
    {
        public static string RepoRoot { get; private set; }
        public static string StubDir { get; private set; }
        public static string Configuration { get; private set; } = "Release";

        public static string FixturePath => Path.Combine(RepoRoot, "demo", "fixtures", "linea.spfx.json");

        public static string SimioMcpExe =>
            Path.Combine(RepoRoot, "mcp", "SimioMcp", "bin", Configuration, "net10.0-windows", "SimioMcp.exe");

        public static string SimioProbeExe =>
            Path.Combine(RepoRoot, "tools", "SimioProbe", "bin", Configuration, "net10.0-windows", "SimioProbe.exe");

        public static void Configure(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--repo-root":
                        RepoRoot = Path.GetFullPath(args[++i]);
                        break;
                    case "--stub-dir":
                        StubDir = Path.GetFullPath(args[++i]);
                        break;
                    case "--configuration":
                        Configuration = args[++i];
                        break;
                }
            }

            if (string.IsNullOrEmpty(RepoRoot))
                RepoRoot = FindRepoRoot();
            if (string.IsNullOrEmpty(StubDir))
                StubDir = Path.Combine(RepoRoot, "tests", "stubs", "bin", Configuration);

            if (!File.Exists(FixturePath))
                throw new TestFailure("No se encontró el fixture: " + FixturePath);
            if (!File.Exists(Path.Combine(StubDir, "SimioAPI.dll")))
                throw new TestFailure("No se encontró el stub compilado en: " + StubDir);
        }

        public static void EnsureExecutables()
        {
            if (!File.Exists(SimioMcpExe))
                throw new TestFailure("Falta SimioMcp.exe compilado contra el stub: " + SimioMcpExe);
            if (!File.Exists(SimioProbeExe))
                throw new TestFailure("Falta SimioProbe.exe compilado contra el stub: " + SimioProbeExe);
        }

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "demo", "fixtures", "linea.spfx.json")))
                    return dir.FullName;
                dir = dir.Parent;
            }
            throw new TestFailure("No se pudo ubicar la raíz del repo; pasa --repo-root <ruta>.");
        }

        public static string NewTempDir(string prefix)
        {
            var dir = Path.Combine(Path.GetTempPath(), "simio-agent-toolkit-tests", prefix + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string CopyFixtureAsSpfx(string directory, string fileName = "linea.spfx")
        {
            Directory.CreateDirectory(directory);
            var dest = Path.Combine(directory, fileName);
            File.Copy(FixturePath, dest, true);
            return dest;
        }

        public static string WriteFile(string directory, string relativeName, string content)
        {
            var path = Path.Combine(directory, relativeName);
            var parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return path;
        }

        public static RunResult Run(string exe, IEnumerable<string> arguments, string stdin = null, string workingDirectory = null)
        {
            if (!File.Exists(exe))
                throw new TestFailure("No existe el ejecutable: " + exe);

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = new UTF8Encoding(false),
                StandardErrorEncoding = new UTF8Encoding(false),
                StandardInputEncoding = new UTF8Encoding(false),
                WorkingDirectory = workingDirectory ?? RepoRoot
            };
            foreach (var arg in arguments) psi.ArgumentList.Add(arg);
            psi.Environment["SIMIO_DIR"] = StubDir;

            using (var process = new Process { StartInfo = psi })
            {
                process.Start();
                var outTask = process.StandardOutput.ReadToEndAsync();
                var errTask = process.StandardError.ReadToEndAsync();

                if (stdin != null) process.StandardInput.Write(stdin);
                process.StandardInput.Close();

                if (!process.WaitForExit(45000))
                {
                    try { process.Kill(true); } catch { }
                    throw new TestFailure("Tiempo de espera agotado ejecutando " + Path.GetFileName(exe));
                }

                return new RunResult
                {
                    ExitCode = process.ExitCode,
                    StdOut = outTask.GetAwaiter().GetResult(),
                    StdErr = errTask.GetAwaiter().GetResult()
                };
            }
        }

        public static JsonElement[] RunMcp(string[] requestLines, out RunResult run)
        {
            var stdin = string.Join("\n", requestLines) + "\n";
            run = Run(SimioMcpExe, Array.Empty<string>(), stdin);
            Check.Equal(0, run.ExitCode, "SimioMcp.exe debe terminar con código 0. stderr: " + run.StdErr);

            var lines = run.StdOut.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var messages = new List<JsonElement>();
            foreach (var line in lines)
            {
                try
                {
                    using (var doc = JsonDocument.Parse(line))
                        messages.Add(doc.RootElement.Clone());
                }
                catch (JsonException ex)
                {
                    throw new TestFailure("stdout contiene una línea que no es JSON-RPC: <" + line + "> (" + ex.Message + ")");
                }
            }
            return messages.ToArray();
        }

        public static JsonElement ById(JsonElement[] messages, int id)
        {
            foreach (var m in messages)
            {
                if (m.TryGetProperty("id", out var idProp) &&
                    idProp.ValueKind == JsonValueKind.Number &&
                    idProp.TryGetInt32(out var value) && value == id)
                    return m;
            }
            throw new TestFailure($"No hubo respuesta JSON-RPC con id={id}. Mensajes: {string.Join(" | ", messages.Select(m => m.GetRawText()))}");
        }

        public static string ContentText(JsonElement response)
        {
            var result = response.GetProperty("result");
            var content = result.GetProperty("content").EnumerateArray().First();
            return content.GetProperty("text").GetString();
        }

        public static string SuccessText(JsonElement response)
        {
            var result = response.GetProperty("result");
            var text = ContentText(response);
            Check.True(!result.GetProperty("isError").GetBoolean(), "isError=true inesperado: " + text);
            return text;
        }

        public static string DomainErrorText(JsonElement response)
        {
            var result = response.GetProperty("result");
            Check.True(result.GetProperty("isError").GetBoolean(), "se esperaba isError=true");
            return ContentText(response);
        }

        public static string ErrorMessage(JsonElement response)
        {
            return response.GetProperty("error").GetProperty("message").GetString();
        }

        public static int ErrorCode(JsonElement response)
        {
            return response.GetProperty("error").GetProperty("code").GetInt32();
        }
    }
}
