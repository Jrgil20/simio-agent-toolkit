using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace SimioMcp
{
    static class Program
    {
        static TextWriter _rpcOut;

        static int Main(string[] args)
        {
            // Proteger stdout exclusivamente para JSON-RPC 2.0
            _rpcOut = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false))
            {
                AutoFlush = true
            };
            Console.SetOut(Console.Error);
            // UTF-8 explícito aunque stdin venga redirigido (MCP stdio no depende de la code page de Windows).
            var rpcIn = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));

            var simioDir = Environment.GetEnvironmentVariable("SIMIO_DIR");
            if (string.IsNullOrWhiteSpace(simioDir))
                simioDir = @"C:\Program Files\Simio LLC\Simio";

            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                var name = new AssemblyName(e.Name).Name + ".dll";
                var p = Path.Combine(simioDir, name);
                return File.Exists(p) ? Assembly.LoadFrom(p) : null;
            };

            string line;
            while ((line = rpcIn.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                HandleLine(line);
            }

            return 0;
        }

        static void HandleLine(string line)
        {
            JsonDocument doc = null;
            JsonElement? idEl = null;
            try
            {
                doc = JsonDocument.Parse(line);
                var root = doc.RootElement;

                if (root.ValueKind != JsonValueKind.Object)
                {
                    WriteErrorRaw(null, -32600, "Invalid Request: se esperaba un objeto JSON");
                    return;
                }

                if (root.TryGetProperty("id", out var idProp))
                    idEl = idProp.Clone();

                if (!root.TryGetProperty("method", out var methodProp))
                {
                    if (idEl.HasValue)
                        WriteError(idEl.Value, -32600, "Invalid Request: missing method");
                    return;
                }

                if (methodProp.ValueKind != JsonValueKind.String)
                {
                    if (idEl.HasValue)
                        WriteError(idEl.Value, -32600, "Invalid Request: method debe ser string");
                    return;
                }

                var method = methodProp.GetString();
                var hasParams = root.TryGetProperty("params", out var paramsEl);

                // Notificaciones (sin id) no llevan respuesta
                if (!idEl.HasValue) return;

                switch (method)
                {
                    case "initialize":
                        var proto = "2024-11-05";
                        if (hasParams && paramsEl.ValueKind == JsonValueKind.Object &&
                            paramsEl.TryGetProperty("protocolVersion", out var pv) &&
                            pv.ValueKind == JsonValueKind.String)
                        {
                            proto = pv.GetString() ?? proto;
                        }
                        WriteResult(idEl.Value, new
                        {
                            protocolVersion = proto,
                            capabilities = new { tools = new { } },
                            serverInfo = new { name = "simio-mcp", version = "1.0.0" }
                        });
                        break;

                    case "ping":
                        WriteResult(idEl.Value, new { });
                        break;

                    case "tools/list":
                        WriteResult(idEl.Value, new { tools = BuildToolList() });
                        break;

                    case "tools/call":
                        if (!hasParams || paramsEl.ValueKind != JsonValueKind.Object ||
                            !paramsEl.TryGetProperty("name", out var nameProp))
                        {
                            WriteError(idEl.Value, -32602, "Invalid params: missing tool name");
                            break;
                        }
                        var toolName = nameProp.GetString();
                        JsonElement argsEl = default;
                        if (paramsEl.TryGetProperty("arguments", out var a)) argsEl = a;
                        HandleToolCall(idEl.Value, toolName, argsEl);
                        break;

                    default:
                        WriteError(idEl.Value, -32601, "Method not found: " + method);
                        break;
                }
            }
            catch (JsonException jex)
            {
                // JSON-RPC 2.0: error de parseo responde con id null.
                WriteErrorRaw(null, -32700, "Parse error: " + jex.Message);
            }
            catch (Exception ex)
            {
                if (idEl.HasValue) WriteError(idEl.Value, -32603, "Internal error: " + ex.Message);
            }
            finally
            {
                doc?.Dispose();
            }
        }

        static void HandleToolCall(JsonElement idEl, string toolName, JsonElement args)
        {
            try
            {
                string output;
                switch (toolName)
                {
                    case "simio_list_models":
                        output = SimioEngine.ListModels(ReqStr(args, "directory"));
                        break;

                    case "simio_validate":
                        output = SimioEngine.Validate(ReqStr(args, "path"));
                        break;

                    case "simio_inspect":
                        output = SimioEngine.Inspect(ReqStr(args, "path"));
                        break;

                    case "simio_set_properties":
                        var changes = new List<PropertyChange>();
                        if (args.ValueKind == JsonValueKind.Object &&
                            args.TryGetProperty("changes", out var chArr) &&
                            chArr.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in chArr.EnumerateArray())
                            {
                                changes.Add(new PropertyChange
                                {
                                    ObjectName = OptStr(item, "objectName"),
                                    PropertyName = OptStr(item, "propertyName"),
                                    Value = OptStr(item, "value")
                                });
                            }
                        }
                        output = SimioEngine.SetProperties(
                            ReqStr(args, "modelPath"),
                            ReqStr(args, "outputPath"),
                            changes,
                            OptDouble(args, "runHours"));
                        break;

                    case "simio_run_experiment":
                        output = SimioEngine.RunExperiment(
                            ReqStr(args, "modelPath"),
                            OptStr(args, "experimentName"),
                            OptInt(args, "replications") ?? 10,
                            OptDouble(args, "runHours"),
                            OptStr(args, "csvOutputPath"),
                            OptStr(args, "filterObject"),
                            OptStr(args, "filterDataItem"));
                        break;

                    default:
                        WriteError(idEl, -32602, "Unknown tool: " + toolName);
                        return;
                }

                WriteResult(idEl, new
                {
                    content = new[] { new { type = "text", text = output } },
                    isError = false
                });
            }
            catch (Exception ex)
            {
                WriteResult(idEl, new
                {
                    content = new[] { new { type = "text", text = ex.Message } },
                    isError = true
                });
            }
        }

        static object[] BuildToolList()
        {
            return new object[]
            {
                new
                {
                    name = "simio_list_models",
                    description = "Lista archivos .spfx recursivamente dentro de una carpeta.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            directory = new { type = "string", description = "Ruta de la carpeta a explorar." }
                        },
                        required = new[] { "directory" }
                    }
                },
                new
                {
                    name = "simio_validate",
                    description = "Carga uno o varios archivos .spfx con SimioAPI.dll y reporta errores, warnings y conteo de objetos.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            path = new { type = "string", description = "Ruta a un archivo .spfx o carpeta con modelos." }
                        },
                        required = new[] { "path" }
                    }
                },
                new
                {
                    name = "simio_inspect",
                    description = "Inspecciona en detalle un .spfx: RunSetup, objetos fijos, propiedades clave, links, tablas relacionales y experimentos.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            path = new { type = "string", description = "Ruta al archivo .spfx." }
                        },
                        required = new[] { "path" }
                    }
                },
                new
                {
                    name = "simio_set_properties",
                    description = "Modifica propiedades de objetos de Simio y/o la duración de corrida (runHours), validando errores y guardando en outputPath.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            modelPath = new { type = "string", description = "Ruta al .spfx de entrada." },
                            outputPath = new { type = "string", description = "Ruta al .spfx de salida (obligatoria para no sobrescribir el original)." },
                            runHours = new { type = "number", description = "Opcional. Nueva duración de corrida en horas desde StartingTime." },
                            changes = new
                            {
                                type = "array",
                                description = "Lista de cambios de propiedades.",
                                items = new
                                {
                                    type = "object",
                                    properties = new
                                    {
                                        objectName = new { type = "string", description = "Nombre del objeto en Simio (ej. Server1, ENTRADA)." },
                                        propertyName = new { type = "string", description = "Nombre de la propiedad (ej. InitialCapacity, ProcessingTime)." },
                                        value = new { type = "string", description = "Nuevo valor como texto." }
                                    },
                                    required = new[] { "objectName", "propertyName", "value" }
                                }
                            }
                        },
                        required = new[] { "modelPath", "outputPath" }
                    }
                },
                new
                {
                    name = "simio_run_experiment",
                    description = "Ejecuta un experimento de Simio (creándolo si no existe), devuelve estadísticas y opcionalmente exporta CSV.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            modelPath = new { type = "string", description = "Ruta al archivo .spfx." },
                            experimentName = new { type = "string", description = "Nombre del experimento (default: McpRun)." },
                            replications = new { type = "integer", description = "Número de réplicas (default: 10)." },
                            runHours = new { type = "number", description = "Opcional. Duración en horas desde StartingTime." },
                            csvOutputPath = new { type = "string", description = "Opcional. Ruta donde guardar el CSV completo." },
                            filterObject = new { type = "string", description = "Opcional. Filtrar estadísticas por ObjectName (contiene)." },
                            filterDataItem = new { type = "string", description = "Opcional. Filtrar estadísticas por DataItem (contiene)." }
                        },
                        required = new[] { "modelPath" }
                    }
                }
            };
        }

        static string ReqStr(JsonElement obj, string key)
        {
            var v = OptStr(obj, key);
            if (string.IsNullOrWhiteSpace(v))
                throw new ArgumentException($"Falta el parámetro obligatorio '{key}'.");
            return v;
        }

        static string OptStr(JsonElement obj, string key)
        {
            if (obj.ValueKind == JsonValueKind.Object &&
                obj.TryGetProperty(key, out var prop) &&
                prop.ValueKind == JsonValueKind.String)
                return prop.GetString();
            return null;
        }

        static int? OptInt(JsonElement obj, string key)
        {
            if (obj.ValueKind == JsonValueKind.Object &&
                obj.TryGetProperty(key, out var prop) &&
                prop.ValueKind == JsonValueKind.Number &&
                prop.TryGetInt32(out var val))
                return val;
            return null;
        }

        static double? OptDouble(JsonElement obj, string key)
        {
            if (obj.ValueKind == JsonValueKind.Object &&
                obj.TryGetProperty(key, out var prop) &&
                prop.ValueKind == JsonValueKind.Number &&
                prop.TryGetDouble(out var val))
                return val;
            return null;
        }

        static void WriteResult(JsonElement id, object result)
        {
            var payload = JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result });
            _rpcOut.WriteLine(payload);
        }

        static void WriteError(JsonElement id, int code, string message) => WriteErrorRaw(id, code, message);

        static void WriteErrorRaw(JsonElement? id, int code, string message)
        {
            var payload = id.HasValue
                ? JsonSerializer.Serialize(new { jsonrpc = "2.0", id = id.Value, error = new { code, message } })
                : JsonSerializer.Serialize(new { jsonrpc = "2.0", id = (object)null, error = new { code, message } });
            _rpcOut.WriteLine(payload);
        }
    }
}
