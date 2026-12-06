using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SimioAPI;

namespace SimioMcp
{
    public sealed class PropertyChange
    {
        public string ObjectName { get; set; }
        public string PropertyName { get; set; }
        public string Value { get; set; }
    }

    public static class SimioEngine
    {
        static readonly string[] LinkTypes = { "Path", "Connector", "TimePath", "Conveyor" };
        static readonly string[] PropKeys =
        {
            "EntityType", "ArrivalMode", "InterarrivalTime", "ArrivalTimeProperty",
            "EntitiesPerArrival", "ProcessingTime", "InitialCapacity", "CapacityType",
            "WorkSchedule", "SelectionWeight", "SelectionGoal", "OutboundLinkRule",
            "EntityDestinationType", "Sequence", "TableName", "DrawnToScale", "LogicalLength"
        };

        public static string ListModels(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("directory es obligatorio.");
            if (!Directory.Exists(directory))
                throw new DirectoryNotFoundException("No existe la carpeta: " + directory);

            var files = Directory.GetFiles(directory, "*.spfx", SearchOption.AllDirectories)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var sb = new StringBuilder();
            sb.AppendLine($"Carpeta: {directory}");
            sb.AppendLine($"Modelos encontrados: {files.Count}");
            foreach (var f in files)
            {
                var fi = new FileInfo(f);
                sb.AppendLine($"- {fi.Name} | {fi.Length} bytes | {f}");
            }
            return sb.ToString().TrimEnd();
        }

        public static string Validate(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("path es obligatorio.");

            List<string> files;
            if (Directory.Exists(path))
                files = Directory.GetFiles(path, "*.spfx", SearchOption.AllDirectories)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            else if (File.Exists(path))
                files = new List<string> { path };
            else
                throw new FileNotFoundException("No existe el archivo o carpeta: " + path);

            var sb = new StringBuilder();
            int bad = 0;
            foreach (var f in files)
            {
                try
                {
                    string[] warnings = null;
                    var project = SimioProjectFactory.LoadProject(f, out warnings);
                    var model = project.Models["Model"];
                    if (model == null)
                    {
                        var names = string.Join(", ", project.Models.Cast<IModel>().Select(m => m.Name));
                        sb.AppendLine($"FAIL {Path.GetFileName(f)} -> sin modelo 'Model' (disponibles: {names})");
                        bad++;
                        continue;
                    }

                    var io = model.Facility.IntelligentObjects.Cast<IIntelligentObject>().ToList();
                    var objs = io
                        .Where(o => ((IElementObject)o).TypeName != "Path" && ((IElementObject)o).TypeName != "Connector")
                        .GroupBy(o => ((IElementObject)o).TypeName)
                        .Select(g => g.Key + "=" + g.Count());

                    sb.AppendLine($"OK   {Path.GetFileName(f)} | errores={model.Errors.Count} | warnings={(warnings?.Length ?? 0)} | [{string.Join(", ", objs)}]");
                    if (warnings != null)
                    {
                        foreach (var w in warnings) sb.AppendLine("     W: " + w);
                    }
                    if (model.Errors.Count > 0)
                    {
                        foreach (IError e in model.Errors) sb.AppendLine("     E: " + e);
                        bad++;
                    }
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"FAIL {Path.GetFileName(f)} -> {ex.GetType().Name}: {ex.Message}");
                    bad++;
                }
            }

            sb.AppendLine($"Resumen: {files.Count} modelos revisados, {bad} con problemas.");
            return sb.ToString().TrimEnd();
        }

        public static string Inspect(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                throw new FileNotFoundException("No existe el archivo .spfx: " + path);

            string[] warnings = null;
            var project = SimioProjectFactory.LoadProject(path, out warnings);
            var model = project.Models["Model"] ?? throw new Exception("El proyecto no contiene un modelo llamado 'Model'.");
            var io = model.Facility.IntelligentObjects.Cast<IIntelligentObject>().ToList();

            var sb = new StringBuilder();
            sb.AppendLine($"Archivo: {path}");
            sb.AppendLine($"Errores: {model.Errors.Count} | Warnings: {(warnings?.Length ?? 0)}");
            if (warnings != null)
            {
                foreach (var w in warnings) sb.AppendLine("  W: " + w);
            }
            if (model.Errors.Count > 0)
            {
                foreach (IError e in model.Errors) sb.AppendLine("  E: " + e);
            }

            sb.AppendLine("Modelos: " + string.Join(", ", project.Models.Cast<IModel>().Select(m => m.Name)));
            sb.AppendLine($"RunSetup: StartingTime={model.RunSetup.StartingTime:yyyy-MM-dd HH:mm:ss}, EndingTime={model.RunSetup.EndingTime:yyyy-MM-dd HH:mm:ss}");

            var fixedObjs = new List<IIntelligentObject>();
            var linkObjs = new List<IIntelligentObject>();
            foreach (var o in io)
            {
                var t = ((IElementObject)o).TypeName;
                if (Array.IndexOf(LinkTypes, t) >= 0) linkObjs.Add(o);
                else fixedObjs.Add(o);
            }

            sb.AppendLine($"Objetos fijos ({fixedObjs.Count}):");
            foreach (var o in fixedObjs)
            {
                var eo = (IElementObject)o;
                var props = ReadProps(o as IPropertyObject);
                sb.AppendLine($"  * {eo.ObjectName} [{eo.TypeName}]" + (props.Count > 0 ? " -> " + string.Join("; ", props) : ""));
            }

            sb.AppendLine($"Links ({linkObjs.Count}):");
            foreach (var o in linkObjs)
            {
                var eo = (IElementObject)o;
                var props = ReadProps(o as IPropertyObject);
                var endpoints = ReadEndpoints(o);
                var extra = new List<string>();
                if (!string.IsNullOrEmpty(endpoints)) extra.Add(endpoints);
                extra.AddRange(props);
                sb.AppendLine($"  ~ {eo.ObjectName} [{eo.TypeName}]" + (extra.Count > 0 ? " -> " + string.Join("; ", extra) : ""));
            }

            AppendTables(sb, model);
            AppendExperiments(sb, model);
            return sb.ToString().TrimEnd();
        }

        public static string SetProperties(string modelPath, string outputPath, List<PropertyChange> changes, double? runHours)
        {
            if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
                throw new FileNotFoundException("No existe modelPath: " + modelPath);
            if (string.IsNullOrWhiteSpace(outputPath))
                throw new ArgumentException("outputPath es obligatorio para evitar sobrescribir el modelo original por accidente.");

            string[] warnings = null;
            var project = SimioProjectFactory.LoadProject(modelPath, out warnings);
            var model = project.Models["Model"] ?? throw new Exception("El proyecto no contiene un modelo llamado 'Model'.");

            var applied = new List<string>();
            if (changes != null)
            {
                var allObjs = model.Facility.IntelligentObjects.Cast<IIntelligentObject>().ToList();
                foreach (var c in changes)
                {
                    if (string.IsNullOrWhiteSpace(c.ObjectName) || string.IsNullOrWhiteSpace(c.PropertyName))
                        throw new ArgumentException("Cada cambio requiere objectName y propertyName.");

                    var target = allObjs.FirstOrDefault(o =>
                        string.Equals(((IElementObject)o).ObjectName, c.ObjectName, StringComparison.OrdinalIgnoreCase));
                    if (target == null)
                        throw new Exception($"Objeto no encontrado en el modelo: '{c.ObjectName}'.");

                    var po = target as IPropertyObject ?? throw new Exception($"'{c.ObjectName}' no soporta propiedades.");
                    var prop = po.Properties[c.PropertyName] ?? throw new Exception($"Propiedad '{c.PropertyName}' no existe en '{c.ObjectName}'.");
                    prop.Value = c.Value ?? "";
                    applied.Add($"{((IElementObject)target).ObjectName}.{c.PropertyName} = {prop.Value}");
                }
            }

            if (runHours.HasValue)
            {
                if (runHours.Value <= 0) throw new ArgumentException("runHours debe ser mayor que 0.");
                model.RunSetup.EndingTime = model.RunSetup.StartingTime.AddHours(runHours.Value);
                applied.Add($"RunSetup.EndingTime = {model.RunSetup.EndingTime:yyyy-MM-dd HH:mm:ss} ({runHours.Value.ToString(CultureInfo.InvariantCulture)} h)");
            }

            var outDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

            string[] saveWarnings = null;
            SimioProjectFactory.SaveProject(project, outputPath, out saveWarnings);

            var sb = new StringBuilder();
            sb.AppendLine($"Guardado: {outputPath}");
            sb.AppendLine($"Cambios aplicados ({applied.Count}):");
            foreach (var a in applied) sb.AppendLine("  - " + a);
            sb.AppendLine($"Errores actuales del modelo: {model.Errors.Count}");
            foreach (IError e in model.Errors) sb.AppendLine("  E: " + e);
            if (saveWarnings != null && saveWarnings.Length > 0)
            {
                sb.AppendLine($"Warnings al guardar ({saveWarnings.Length}):");
                foreach (var w in saveWarnings) sb.AppendLine("  W: " + w);
            }
            return sb.ToString().TrimEnd();
        }

        public static string RunExperiment(
            string modelPath,
            string experimentName,
            int replications,
            double? runHours,
            string csvOutputPath,
            string filterObject,
            string filterDataItem)
        {
            if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
                throw new FileNotFoundException("No existe modelPath: " + modelPath);
            if (replications <= 0)
                throw new ArgumentException("replications debe ser >= 1.");

            string[] warnings = null;
            var project = SimioProjectFactory.LoadProject(modelPath, out warnings);
            var model = project.Models["Model"] ?? throw new Exception("El proyecto no contiene un modelo llamado 'Model'.");

            if (model.Errors.Count > 0)
            {
                var errSb = new StringBuilder("El modelo tiene errores y no se puede correr:");
                foreach (IError e in model.Errors) errSb.AppendLine().Append("  E: ").Append(e);
                throw new Exception(errSb.ToString());
            }

            if (runHours.HasValue)
            {
                if (runHours.Value <= 0) throw new ArgumentException("runHours debe ser mayor que 0.");
                model.RunSetup.EndingTime = model.RunSetup.StartingTime.AddHours(runHours.Value);
            }

            var expName = string.IsNullOrWhiteSpace(experimentName) ? "McpRun" : experimentName;
            IExperiment exp = null;
            try { exp = model.Experiments[expName]; } catch { }
            if (exp == null) exp = model.Experiments.Create(expName);

            exp.DefaultReplicationsRequired = replications;
            foreach (IScenario sc in exp.Scenarios)
            {
                sc.ReplicationsRequired = replications;
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            exp.Run();
            sw.Stop();

            int completed = 0, required = 0;
            var rows = new List<(string Scenario, object Row)>();
            foreach (IScenario sc in exp.Scenarios)
            {
                completed += sc.ReplicationsCompleted;
                required += sc.ReplicationsRequired;
                foreach (var r in (IEnumerable)sc.ResponseValues)
                {
                    rows.Add((sc.Name, r));
                }
            }

            if (!string.IsNullOrWhiteSpace(csvOutputPath))
            {
                var csvDir = Path.GetDirectoryName(csvOutputPath);
                if (!string.IsNullOrEmpty(csvDir)) Directory.CreateDirectory(csvDir);
                var csv = new StringBuilder();
                csv.AppendLine("Scenario;ObjectType;ObjectName;DataItem;DataSource;StatisticCategory;StatisticType;Average;Minimum;Maximum;StandardDeviation;HalfWidth");
                foreach (var item in rows
                    .OrderBy(x => x.Scenario)
                    .ThenBy(x => Str(x.Row, "ObjectName"))
                    .ThenBy(x => Str(x.Row, "DataItem"))
                    .ThenBy(x => Str(x.Row, "DataSource"))
                    .ThenBy(x => Str(x.Row, "StatisticType")))
                {
                    var r = item.Row;
                    csv.AppendLine(string.Join(";", new[]
                    {
                        Csv(item.Scenario), Csv(Str(r, "ObjectType")), Csv(Str(r, "ObjectName")),
                        Csv(Str(r, "DataItem")), Csv(Str(r, "DataSource")), Csv(Str(r, "StatisticCategory")),
                        Csv(Str(r, "StatisticType")),
                        Fmt(Num(r, "Average")), Fmt(Num(r, "Minimum")), Fmt(Num(r, "Maximum")),
                        Fmt(Num(r, "StandardDeviation")), Fmt(Num(r, "HalfWidth"))
                    }));
                }
                File.WriteAllText(csvOutputPath, csv.ToString(), new UTF8Encoding(true));
            }

            var filtered = rows.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(filterObject))
                filtered = filtered.Where(x => Str(x.Row, "ObjectName").IndexOf(filterObject, StringComparison.OrdinalIgnoreCase) >= 0);
            if (!string.IsNullOrWhiteSpace(filterDataItem))
                filtered = filtered.Where(x => Str(x.Row, "DataItem").IndexOf(filterDataItem, StringComparison.OrdinalIgnoreCase) >= 0);

            var list = filtered
                .OrderBy(x => x.Scenario)
                .ThenBy(x => Str(x.Row, "ObjectName"))
                .ThenBy(x => Str(x.Row, "DataItem"))
                .ToList();

            var sb = new StringBuilder();
            sb.AppendLine($"Modelo: {modelPath}");
            sb.AppendLine($"Experimento: {exp.Name} | Réplicas: {completed}/{required} | Tiempo: {sw.Elapsed.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture)} s");
            sb.AppendLine($"Ventana: {model.RunSetup.StartingTime:yyyy-MM-dd HH:mm:ss} -> {model.RunSetup.EndingTime:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Estadísticas totales: {rows.Count} | Mostradas (filtradas): {Math.Min(list.Count, 80)} de {list.Count}");
            if (!string.IsNullOrWhiteSpace(csvOutputPath)) sb.AppendLine($"CSV exportado: {csvOutputPath}");
            sb.AppendLine();

            int shown = 0;
            foreach (var item in list)
            {
                if (shown >= 80)
                {
                    sb.AppendLine($"... ({list.Count - 80} filas omitidas; usa filterObject/filterDataItem o csvOutputPath)");
                    break;
                }
                var r = item.Row;
                sb.AppendLine($"[{item.Scenario}] {Str(r, "ObjectName")}.{Str(r, "DataItem")} ({Str(r, "DataSource")} / {Str(r, "StatisticType")}): avg={Fmt(Num(r, "Average"))}, min={Fmt(Num(r, "Minimum"))}, max={Fmt(Num(r, "Maximum"))}, hw={Fmt(Num(r, "HalfWidth"))}");
                shown++;
            }

            return sb.ToString().TrimEnd();
        }

        static List<string> ReadProps(IPropertyObject po)
        {
            var list = new List<string>();
            if (po == null) return list;
            foreach (var key in PropKeys)
            {
                try
                {
                    var p = po.Properties[key];
                    if (p != null && !string.IsNullOrWhiteSpace(p.Value))
                        list.Add($"{key}={p.Value}");
                }
                catch { }
            }
            return list;
        }

        static string ReadEndpoints(IIntelligentObject o)
        {
            try
            {
                var nodesProp = o.GetType().GetProperty("Nodes");
                if (nodesProp != null)
                {
                    var nodes = nodesProp.GetValue(o) as IEnumerable;
                    if (nodes != null)
                    {
                        var names = new List<string>();
                        foreach (var n in nodes)
                        {
                            if (n is IElementObject eo) names.Add(eo.ObjectName);
                        }
                        if (names.Count > 0) return string.Join(" -> ", names);
                    }
                }
            }
            catch { }
            return "";
        }

        static void AppendTables(StringBuilder sb, IModel model)
        {
            try
            {
                var tables = model.Tables;
                if (tables == null || tables.Count == 0)
                {
                    sb.AppendLine("Tablas: (ninguna)");
                    return;
                }
                sb.AppendLine($"Tablas ({tables.Count}):");
                foreach (ITable tbl in tables)
                {
                    var cols = new List<string>();
                    foreach (ITableColumn c in tbl.Columns) cols.Add($"{c.Name}({c.GetType().Name})");
                    sb.AppendLine($"  [Tabla: {tbl.Name}] Filas={tbl.Rows.Count} Columnas: {string.Join(", ", cols)}");
                    int idx = 0;
                    foreach (IRow r in tbl.Rows)
                    {
                        if (idx >= 25)
                        {
                            sb.AppendLine($"    ... ({tbl.Rows.Count - 25} filas más)");
                            break;
                        }
                        var vals = new List<string>();
                        foreach (ITableColumn c in tbl.Columns)
                        {
                            try { vals.Add($"{c.Name}={r.Properties[c.Name]?.Value ?? ""}"); }
                            catch { vals.Add($"{c.Name}=?"); }
                        }
                        sb.AppendLine($"    [{idx}] {string.Join(" | ", vals)}");
                        idx++;
                    }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("Tablas: <error: " + ex.Message + ">");
            }
        }

        static void AppendExperiments(StringBuilder sb, IModel model)
        {
            try
            {
                var exps = model.Experiments;
                if (exps == null || exps.Count == 0)
                {
                    sb.AppendLine("Experimentos: (ninguno)");
                    return;
                }
                sb.AppendLine($"Experimentos ({exps.Count}):");
                foreach (IExperiment exp in exps)
                {
                    sb.AppendLine($"  [Experimento: {exp.Name}] Escenarios={exp.Scenarios.Count}, Responses={exp.Responses.Count}");
                    int scCount = 0;
                    foreach (IScenario sc in exp.Scenarios)
                    {
                        if (scCount >= 20)
                        {
                            sb.AppendLine($"    ... ({exp.Scenarios.Count - 20} escenarios más)");
                            break;
                        }
                        sb.AppendLine($"    Escenario '{sc.Name}' (reps={sc.ReplicationsRequired})");
                        scCount++;
                    }
                    foreach (IExperimentResponse resp in exp.Responses)
                    {
                        try { sb.AppendLine($"    Response '{resp.Name}': {resp.Expression}"); }
                        catch { sb.AppendLine($"    Response '{resp.Name}'"); }
                    }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("Experimentos: <error: " + ex.Message + ">");
            }
        }

        static string Str(object o, string prop)
        {
            var p = o.GetType().GetProperty(prop);
            if (p == null) return "";
            var v = p.GetValue(o);
            return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        static double Num(object o, string prop)
        {
            var p = o.GetType().GetProperty(prop);
            if (p == null) return double.NaN;
            var v = p.GetValue(o);
            if (v == null) return double.NaN;
            return Convert.ToDouble(v, CultureInfo.InvariantCulture);
        }

        static string Fmt(double v) => double.IsNaN(v) ? "n/d" : v.ToString("0.######", CultureInfo.InvariantCulture);
        static string Csv(string v) => v == null ? "" : v.Replace(';', ',').Replace('\r', ' ').Replace('\n', ' ');
    }
}
