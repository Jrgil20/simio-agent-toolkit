using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SimioMcp.Tests
{
    public static class McpProtocolTests
    {
        private static string Request(int id, string method, object parameters = null)
        {
            if (parameters == null)
                return JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method });
            return JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = parameters });
        }

        private static string ToolCall(int id, string tool, object arguments)
        {
            if (arguments == null)
                return Request(id, "tools/call", new { name = tool });
            return Request(id, "tools/call", new { name = tool, arguments });
        }

        public static void Register(TestRunner t)
        {
            t.Add("mcp: initialize responde protocolo, capabilities y serverInfo", () =>
            {
                var msgs = TestEnv.RunMcp(new[]
                {
                    """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"tests","version":"1.0"}}}""",
                    """{"jsonrpc":"2.0","id":2,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}""",
                    """{"jsonrpc":"2.0","id":3,"method":"initialize"}"""
                }, out _);

                Check.Equal(3, msgs.Length, "respuestas");
                var first = TestEnv.ById(msgs, 1);
                Check.Equal("2.0", first.GetProperty("jsonrpc").GetString(), "jsonrpc");
                var result = first.GetProperty("result");
                Check.Equal("2024-11-05", result.GetProperty("protocolVersion").GetString(), "protocolVersion negociado");
                Check.True(result.GetProperty("capabilities").TryGetProperty("tools", out _), "capabilities.tools");
                Check.Equal("simio-mcp", result.GetProperty("serverInfo").GetProperty("name").GetString(), "serverInfo.name");
                Check.Equal("1.0.0", result.GetProperty("serverInfo").GetProperty("version").GetString(), "serverInfo.version");

                Check.Equal("2025-06-18", TestEnv.ById(msgs, 2).GetProperty("result").GetProperty("protocolVersion").GetString(), "eco de versión solicitada");
                Check.Equal("2024-11-05", TestEnv.ById(msgs, 3).GetProperty("result").GetProperty("protocolVersion").GetString(), "versión por defecto sin params");
            });

            t.Add("mcp: ping responde {} y las notificaciones/lineas vacias no generan salida", () =>
            {
                var msgs = TestEnv.RunMcp(new[]
                {
                    """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
                    "",
                    "   ",
                    """{"jsonrpc":"2.0","id":10,"method":"ping"}""",
                    """{"jsonrpc":"2.0","id":11,"method":"ping"}"""
                }, out var run);

                Check.Equal(2, msgs.Length, "solo las peticiones con id responden");
                Check.Equal(JsonValueKind.Object, TestEnv.ById(msgs, 10).GetProperty("result").ValueKind, "result objeto");
                Check.Equal(0, TestEnv.ById(msgs, 10).GetProperty("result").EnumerateObject().Count(), "result vacío");
                Check.Equal(0, run.StdErr.Trim().Length, "stderr limpio");
            });

            t.Add("mcp: tools/list expone las 5 herramientas con esquemas y required correctos", () =>
            {
                var msgs = TestEnv.RunMcp(new[] { Request(1, "tools/list") }, out _);
                Check.Equal(1, msgs.Length, "una respuesta");
                var tools = TestEnv.ById(msgs, 1).GetProperty("result").GetProperty("tools").EnumerateArray().ToList();
                var names = tools.Select(x => x.GetProperty("name").GetString()).ToArray();
                Check.Equal("simio_list_models,simio_validate,simio_inspect,simio_set_properties,simio_run_experiment", string.Join(",", names), "nombres y orden");

                var requiredByTool = new Dictionary<string, string>
                {
                    ["simio_list_models"] = "directory",
                    ["simio_validate"] = "path",
                    ["simio_inspect"] = "path",
                    ["simio_set_properties"] = "modelPath,outputPath",
                    ["simio_run_experiment"] = "modelPath"
                };
                foreach (var tool in tools)
                {
                    var name = tool.GetProperty("name").GetString();
                    Check.True(tool.GetProperty("description").GetString().Length > 20, name + ": descripción");
                    var schema = tool.GetProperty("inputSchema");
                    Check.Equal("object", schema.GetProperty("type").GetString(), name + ": inputSchema.type");
                    var required = string.Join(",", schema.GetProperty("required").EnumerateArray().Select(x => x.GetString()));
                    Check.Equal(requiredByTool[name], required, name + ": required");

                    if (name == "simio_set_properties")
                    {
                        var props = schema.GetProperty("properties");
                        Check.Equal("number", props.GetProperty("runHours").GetProperty("type").GetString(), "runHours.type");
                        var change = props.GetProperty("changes");
                        Check.Equal("array", change.GetProperty("type").GetString(), "changes.type");
                        Check.Equal("objectName,propertyName,value",
                            string.Join(",", change.GetProperty("items").GetProperty("required").EnumerateArray().Select(x => x.GetString())),
                            "changes.items.required");
                    }
                    if (name == "simio_run_experiment")
                    {
                        var props = schema.GetProperty("properties");
                        Check.Equal("integer", props.GetProperty("replications").GetProperty("type").GetString(), "replications.type");
                        Check.Equal("number", props.GetProperty("runHours").GetProperty("type").GetString(), "runHours.type");
                    }
                }
            });

            t.Add("mcp: tools/call simio_list_models y simio_validate", () =>
            {
                var dir = TestEnv.NewTempDir("mcp-list");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var msgs = TestEnv.RunMcp(new[]
                {
                    ToolCall(1, "simio_list_models", new { directory = dir }),
                    ToolCall(2, "simio_validate", new { path = model })
                }, out _);

                var list = TestEnv.SuccessText(TestEnv.ById(msgs, 1));
                Check.Contains(list, "Modelos encontrados: 1", "list_models conteo");
                Check.Contains(list, "- linea.spfx | ", "list_models archivo");

                var validate = TestEnv.SuccessText(TestEnv.ById(msgs, 2));
                Check.Contains(validate, "OK   linea.spfx", "validate OK");
                Check.Contains(validate, "Resumen: 1 modelos revisados, 0 con problemas.", "validate resumen");
            });

            t.Add("mcp: tools/call simio_inspect devuelve el detalle del modelo", () =>
            {
                var dir = TestEnv.NewTempDir("mcp-inspect");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var msgs = TestEnv.RunMcp(new[] { ToolCall(1, "simio_inspect", new { path = model }) }, out _);
                var text = TestEnv.SuccessText(TestEnv.ById(msgs, 1));
                Check.Contains(text, "RunSetup: StartingTime=2026-01-01 08:00:00, EndingTime=2026-01-01 16:00:00", "RunSetup");
                Check.Contains(text, "[Tabla: TABLA1] Filas=2", "tabla");
                Check.Contains(text, "Experimentos (1):", "experimentos");
                Check.Contains(text, "Response 'Throughput': Source1.Output.NumberCreated", "response");
            });

            t.Add("mcp: tools/call simio_set_properties guarda cambios, valida y preserva UTF-8", () =>
            {
                var dir = TestEnv.NewTempDir("mcp-set");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var output = Path.Combine(dir, "salida", "ajustado.spfx");
                var args = new
                {
                    modelPath = model,
                    outputPath = output,
                    runHours = 6,
                    changes = new object[]
                    {
                        new { objectName = "Server1", propertyName = "ProcessingTime", value = "2.25" },
                        new { objectName = "Source1", propertyName = "InterarrivalTime", value = "5" },
                        new { objectName = "Server1", propertyName = "CapacityType", value = "Fijo ñandú" }
                    }
                };
                var msgs = TestEnv.RunMcp(new[]
                {
                    ToolCall(1, "simio_set_properties", args),
                    ToolCall(2, "simio_inspect", new { path = output }),
                    ToolCall(3, "simio_validate", new { path = output })
                }, out _);

                var set = TestEnv.SuccessText(TestEnv.ById(msgs, 1));
                Check.Contains(set, "Guardado: " + output, "guardado");
                Check.Contains(set, "Cambios aplicados (4):", "3 cambios + runHours");
                Check.Contains(set, "  - Server1.ProcessingTime = 2.25", "cambio ProcessingTime");
                Check.Contains(set, "  - Server1.CapacityType = Fijo ñandú", "UTF-8 en argumentos");
                Check.Contains(set, "  - RunSetup.EndingTime = 2026-01-01 14:00:00 (6 h)", "runHours");

                var inspect = TestEnv.SuccessText(TestEnv.ById(msgs, 2));
                Check.Contains(inspect, "ProcessingTime=2.25", "cambio persistido");
                Check.Contains(inspect, "CapacityType=Fijo ñandú", "UTF-8 persistido y devuelto");
                Check.Contains(inspect, "EndingTime=2026-01-01 14:00:00", "EndingTime persistido");

                var validate = TestEnv.SuccessText(TestEnv.ById(msgs, 3));
                Check.Contains(validate, "errores=0", "modelo guardado válido");
            });

            t.Add("mcp: tools/call simio_run_experiment filtra, exporta CSV y aplica runHours", () =>
            {
                var dir = TestEnv.NewTempDir("mcp-run");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var csv = Path.Combine(dir, "out", "resultados.csv");
                var args = new
                {
                    modelPath = model,
                    experimentName = "Baseline",
                    replications = 5,
                    runHours = 6,
                    csvOutputPath = csv,
                    filterObject = "Server1"
                };
                var msgs = TestEnv.RunMcp(new[] { ToolCall(1, "simio_run_experiment", args) }, out _);
                var text = TestEnv.SuccessText(TestEnv.ById(msgs, 1));
                Check.Contains(text, "Experimento: Baseline | Réplicas: 10/10 | Tiempo: ", "experimento/réplicas");
                Check.Contains(text, "Ventana: 2026-01-01 08:00:00 -> 2026-01-01 14:00:00", "runHours");
                Check.Contains(text, "Estadísticas totales: 12 | Mostradas (filtradas): 6 de 6", "filtro por objeto");
                Check.Contains(text, "CSV exportado: " + csv, "CSV");
                Check.Contains(text, "[Scenario1] Server1.ScheduledUtilization (Output / Percent): avg=", "fila Server1");
                Check.NotContains(text, "Server2.", "filtro excluye Server2");

                Check.True(File.Exists(csv), "CSV debe existir");
                var rows = File.ReadAllLines(csv, Encoding.UTF8);
                Check.Equal(13, rows.Length, "CSV incluye todas las filas (sin filtro): cabecera + 12");
                Check.True(rows.Any(r => r.Contains(";Server2;")), "CSV contiene Server2");
            });

            t.Add("mcp: tools/call con parámetros faltantes o errores de dominio devuelve isError=true", () =>
            {
                var dir = TestEnv.NewTempDir("mcp-domain");
                var model = TestEnv.CopyFixtureAsSpfx(dir);
                var missing = Path.Combine(dir, "no-existe.spfx");
                var msgs = TestEnv.RunMcp(new[]
                {
                    ToolCall(1, "simio_validate", new { }),
                    ToolCall(2, "simio_list_models", null),
                    ToolCall(3, "simio_run_experiment", new { modelPath = model, replications = 0 }),
                    ToolCall(4, "simio_inspect", new { path = missing }),
                    ToolCall(5, "simio_validate", new { path = missing })
                }, out _);

                Check.Equal(5, msgs.Length, "5 respuestas de herramienta");
                Check.Equal("Falta el parámetro obligatorio 'path'.", TestEnv.DomainErrorText(TestEnv.ById(msgs, 1)), "validate sin path");
                Check.Equal("Falta el parámetro obligatorio 'directory'.", TestEnv.DomainErrorText(TestEnv.ById(msgs, 2)), "list_models sin arguments");
                Check.Contains(TestEnv.DomainErrorText(TestEnv.ById(msgs, 3)), "replications debe ser >= 1.", "replications inválido");
                Check.Equal("No existe el archivo .spfx: " + missing, TestEnv.DomainErrorText(TestEnv.ById(msgs, 4)), "inspect inexistente");
                Check.Contains(TestEnv.DomainErrorText(TestEnv.ById(msgs, 5)), "No existe el archivo o carpeta: " + missing, "validate inexistente");
            });

            t.Add("mcp: errores JSON-RPC (-32700, -32600, -32601, -32602) y recuperación", () =>
            {
                var msgs = TestEnv.RunMcp(new[]
                {
                    "{esto no es json",
                    """{"jsonrpc":"2.0","id":1,"method":"ping"}""",
                    """{"jsonrpc":"2.0","id":2}""",
                    """{"jsonrpc":"2.0","id":3,"method":42}""",
                    "\"solo texto\"",
                    """{"jsonrpc":"2.0","id":4,"method":"resources/list"}""",
                    """{"jsonrpc":"2.0","id":5,"method":"tools/call","params":{}}""",
                    """{"jsonrpc":"2.0","id":6,"method":"tools/call","params":{"name":"simio_nope"}}""",
                    """{"jsonrpc":"2.0","id":7,"method":"initialize"}"""
                }, out _);

                Check.Equal(9, msgs.Length, "una respuesta por linea");

                var parseError = msgs[0];
                Check.Equal(JsonValueKind.Null, parseError.GetProperty("id").ValueKind, "parse error id null");
                Check.Equal(-32700, TestEnv.ErrorCode(parseError), "parse error code");
                Check.StartsWith(TestEnv.ErrorMessage(parseError), "Parse error:", "parse error message");

                Check.Equal(JsonValueKind.Object, TestEnv.ById(msgs, 1).GetProperty("result").ValueKind, "ping tras parse error");

                Check.Equal(-32600, TestEnv.ErrorCode(TestEnv.ById(msgs, 2)), "request sin method");
                Check.Equal("Invalid Request: missing method", TestEnv.ErrorMessage(TestEnv.ById(msgs, 2)), "mensaje sin method");
                Check.Equal(-32600, TestEnv.ErrorCode(TestEnv.ById(msgs, 3)), "method no string");
                Check.Equal("Invalid Request: method debe ser string", TestEnv.ErrorMessage(TestEnv.ById(msgs, 3)), "mensaje method no string");

                var nonObject = msgs[4];
                Check.Equal(JsonValueKind.Null, nonObject.GetProperty("id").ValueKind, "non-object id null");
                Check.Equal(-32600, TestEnv.ErrorCode(nonObject), "non-object code");
                Check.Equal("Invalid Request: se esperaba un objeto JSON", TestEnv.ErrorMessage(nonObject), "mensaje non-object");

                var unknownMethod = TestEnv.ById(msgs, 4);
                Check.Equal(-32601, TestEnv.ErrorCode(unknownMethod), "method not found");
                Check.Equal("Method not found: resources/list", TestEnv.ErrorMessage(unknownMethod), "mensaje method not found");

                var missingName = TestEnv.ById(msgs, 5);
                Check.Equal(-32602, TestEnv.ErrorCode(missingName), "tools/call sin name");
                Check.Equal("Invalid params: missing tool name", TestEnv.ErrorMessage(missingName), "mensaje sin name");

                var unknownTool = TestEnv.ById(msgs, 6);
                Check.Equal(-32602, TestEnv.ErrorCode(unknownTool), "tools/call desconocida");
                Check.Equal("Unknown tool: simio_nope", TestEnv.ErrorMessage(unknownTool), "mensaje unknown tool");

                Check.Equal("2024-11-05", TestEnv.ById(msgs, 7).GetProperty("result").GetProperty("protocolVersion").GetString(), "initialize tras errores");
            });
        }
    }
}
