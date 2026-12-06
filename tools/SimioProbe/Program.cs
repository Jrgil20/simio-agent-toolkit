using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using SimioAPI;

class Program
{
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var simioDir = Environment.GetEnvironmentVariable("SIMIO_DIR");
        if (string.IsNullOrWhiteSpace(simioDir))
            simioDir = @"C:\Program Files\Simio LLC\Simio";

        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            var name = new AssemblyName(e.Name).Name + ".dll";
            var p = Path.Combine(simioDir, name);
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };

        bool detail = false;
        var targets = new List<string>();
        foreach (var a in args)
        {
            if (a == "--detail" || a == "-d") detail = true;
            else targets.Add(a);
        }

        if (targets.Count == 0)
        {
            Console.WriteLine("uso: SimioProbe [--detail] <archivo.spfx | carpeta> [...]");
            return 64;
        }

        return ProbeRunner.Run(targets, detail);
    }
}

static class ProbeRunner
{
    static readonly string[] LinkTypes = { "Path", "Connector", "TimePath", "Conveyor" };
    static readonly string[] PropKeys =
    {
        "EntityType", "ArrivalMode", "InterarrivalTime", "ArrivalTimeProperty",
        "EntitiesPerArrival", "ProcessingTime", "InitialCapacity", "CapacityType",
        "WorkSchedule", "SelectionWeight", "SelectionGoal", "OutboundLinkRule",
        "EntityDestinationType", "Sequence", "TableName", "DrawnToScale", "LogicalLength"
    };

    public static int Run(List<string> targets, bool detail)
    {
        int bad = 0, total = 0;
        foreach (var root in targets)
        {
            var files = Directory.Exists(root)
                ? Directory.GetFiles(root, "*.spfx", SearchOption.AllDirectories).OrderBy(x => x).ToList()
                : new List<string> { root };

            foreach (var path in files)
            {
                total++;
                try
                {
                    string[] warnings = null;
                    var project = SimioProjectFactory.LoadProject(path, out warnings);
                    var model = project.Models["Model"];
                    if (model == null)
                    {
                        var first = project.Models.Cast<IModel>().FirstOrDefault();
                        throw new Exception("sin modelo 'Model' (disponibles: " +
                            string.Join(", ", project.Models.Cast<IModel>().Select(m => m.Name)) + ")");
                    }

                    var io = model.Facility.IntelligentObjects.Cast<IIntelligentObject>().ToList();
                    var objs = io
                        .Where(o => ((IElementObject)o).TypeName != "Path" && ((IElementObject)o).TypeName != "Connector")
                        .GroupBy(o => ((IElementObject)o).TypeName)
                        .Select(g => g.Key + "=" + g.Count());
                    Console.WriteLine($"OK   {Path.GetFileName(path),-34} errores={model.Errors.Count}  [{string.Join(", ", objs)}]");

                    if (model.Errors.Count > 0)
                    {
                        foreach (IError e in model.Errors) Console.WriteLine("      E: " + e);
                        bad++;
                    }

                    if (detail)
                    {
                        PrintDetail(project, model, warnings, io);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"FAIL {Path.GetFileName(path)} -> {ex.GetType().Name}: {ex.Message}");
                    bad++;
                }
            }
        }
        Console.WriteLine();
        Console.WriteLine($"{total} modelos revisados; " + (bad == 0 ? "TODOS CARGAN SIN ERRORES" : bad + " CON PROBLEMAS"));
        return bad == 0 ? 0 : 1;
    }

    static void PrintDetail(ISimioProject project, IModel model, string[] warnings, List<IIntelligentObject> io)
    {
        if (warnings != null && warnings.Length > 0)
        {
            Console.WriteLine("  Warnings (" + warnings.Length + "):");
            foreach (var w in warnings) Console.WriteLine("    - " + w);
        }

        var modelNames = project.Models.Cast<IModel>().Select(m => m.Name).ToList();
        Console.WriteLine("  Modelos: " + string.Join(", ", modelNames));

        try
        {
            Console.WriteLine($"  RunSetup: StartingTime={model.RunSetup.StartingTime:yyyy-MM-dd HH:mm:ss}, EndingTime={model.RunSetup.EndingTime:yyyy-MM-dd HH:mm:ss}");
        }
        catch (Exception ex)
        {
            Console.WriteLine("  RunSetup: <error: " + ex.Message + ">");
        }

        var fixedObjs = new List<IIntelligentObject>();
        var linkObjs = new List<IIntelligentObject>();
        foreach (var o in io)
        {
            var t = ((IElementObject)o).TypeName;
            if (Array.IndexOf(LinkTypes, t) >= 0) linkObjs.Add(o);
            else fixedObjs.Add(o);
        }

        Console.WriteLine($"  Objetos fijos ({fixedObjs.Count}):");
        foreach (var o in fixedObjs)
        {
            var eo = (IElementObject)o;
            var po = o as IPropertyObject;
            var props = ReadProps(po);
            Console.WriteLine($"    * {eo.ObjectName} [{eo.TypeName}]" + (props.Count > 0 ? " -> " + string.Join("; ", props) : ""));
        }

        Console.WriteLine($"  Links ({linkObjs.Count}):");
        foreach (var o in linkObjs)
        {
            var eo = (IElementObject)o;
            var po = o as IPropertyObject;
            var props = ReadProps(po);
            string endpoints = ReadEndpoints(o);
            var extra = new List<string>();
            if (!string.IsNullOrEmpty(endpoints)) extra.Add(endpoints);
            extra.AddRange(props);
            Console.WriteLine($"    ~ {eo.ObjectName} [{eo.TypeName}]" + (extra.Count > 0 ? " -> " + string.Join("; ", extra) : ""));
        }

        PrintTables(model);
        PrintExperiments(model);
        Console.WriteLine();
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
                {
                    list.Add($"{key}={p.Value}");
                }
            }
            catch { }
        }
        return list;
    }

    static string ReadEndpoints(IIntelligentObject o)
    {
        try
        {
            var t = o.GetType();
            var nodesProp = t.GetProperty("Nodes");
            if (nodesProp != null)
            {
                var nodes = nodesProp.GetValue(o) as System.Collections.IEnumerable;
                if (nodes != null)
                {
                    var names = new List<string>();
                    foreach (var n in nodes)
                    {
                        var eo = n as IElementObject;
                        if (eo != null) names.Add(eo.ObjectName);
                    }
                    if (names.Count > 0) return string.Join(" -> ", names);
                }
            }
        }
        catch { }
        return "";
    }

    static void PrintTables(IModel model)
    {
        try
        {
            var tables = model.Tables;
            if (tables == null || tables.Count == 0)
            {
                Console.WriteLine("  Tablas: (ninguna)");
                return;
            }
            Console.WriteLine($"  Tablas ({tables.Count}):");
            foreach (ITable tbl in tables)
            {
                var cols = new List<string>();
                foreach (ITableColumn c in tbl.Columns)
                {
                    cols.Add($"{c.Name}({c.GetType().Name})");
                }
                Console.WriteLine($"    [Tabla: {tbl.Name}] Filas={tbl.Rows.Count} Columnas: {string.Join(", ", cols)}");
                int rowIdx = 0;
                foreach (IRow r in tbl.Rows)
                {
                    if (rowIdx >= 20)
                    {
                        Console.WriteLine($"      ... ({tbl.Rows.Count - 20} filas más)");
                        break;
                    }
                    var vals = new List<string>();
                    foreach (ITableColumn c in tbl.Columns)
                    {
                        try
                        {
                            var val = r.Properties[c.Name]?.Value ?? "";
                            vals.Add($"{c.Name}={val}");
                        }
                        catch
                        {
                            vals.Add($"{c.Name}=?");
                        }
                    }
                    Console.WriteLine($"      [{rowIdx}] {string.Join(" | ", vals)}");
                    rowIdx++;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("  Tablas: <error: " + ex.Message + ">");
        }
    }

    static void PrintExperiments(IModel model)
    {
        try
        {
            var exps = model.Experiments;
            if (exps == null || exps.Count == 0)
            {
                Console.WriteLine("  Experimentos: (ninguno)");
                return;
            }
            Console.WriteLine($"  Experimentos ({exps.Count}):");
            foreach (IExperiment exp in exps)
            {
                Console.WriteLine($"    [Experimento: {exp.Name}] Escenarios={exp.Scenarios.Count}, Responses={exp.Responses.Count}");
                foreach (IScenario sc in exp.Scenarios)
                {
                    var ctrls = new List<string>();
                    try
                    {
                        var controlsProp = exp.GetType().GetProperty("Controls");
                        var controls = controlsProp?.GetValue(exp) as System.Collections.IEnumerable;
                        var getVal = sc.GetType().GetMethod("GetControlValue", new[] { typeof(string) });
                        if (controls != null && getVal != null)
                        {
                            foreach (var ctrl in controls)
                            {
                                var cname = ctrl.GetType().GetProperty("Name")?.GetValue(ctrl)?.ToString();
                                if (!string.IsNullOrEmpty(cname))
                                {
                                    var cval = getVal.Invoke(sc, new object[] { cname })?.ToString();
                                    ctrls.Add($"{cname}={cval}");
                                }
                            }
                        }
                    }
                    catch { }
                    Console.WriteLine($"      Escenario '{sc.Name}' (reps={sc.ReplicationsRequired})" + (ctrls.Count > 0 ? ": " + string.Join(", ", ctrls) : ""));
                }
                foreach (IExperimentResponse resp in exp.Responses)
                {
                    try
                    {
                        Console.WriteLine($"      Response '{resp.Name}': {resp.Expression}");
                    }
                    catch
                    {
                        Console.WriteLine($"      Response '{resp.Name}'");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("  Experimentos: <error: " + ex.Message + ">");
        }
    }
}
