using System;
using System.Collections;
using System.Collections.Generic;

// Superficie mínima de SimioAPI usada por mcp/SimioMcp/SimioEngine.cs y
// tools/SimioProbe/Program.cs. Los nombres y firmas imitan el ensamblado real
// para poder compilar el mismo código fuente contra este stub.
namespace SimioAPI
{
    public interface IError
    {
        string Message { get; }
    }

    public interface IProperty
    {
        string Name { get; }
        string Value { get; set; }
    }

    public interface IPropertyCollection
    {
        IProperty this[string name] { get; }
        int Count { get; }
        IEnumerable<IProperty> All { get; }
    }

    public interface IElementObject
    {
        string ObjectName { get; set; }
        string TypeName { get; }
    }

    public interface IPropertyObject
    {
        IPropertyCollection Properties { get; }
    }

    public interface IIntelligentObject : IElementObject, IPropertyObject
    {
    }

    public interface IIntelligentObjectCollection : IEnumerable<IIntelligentObject>
    {
        int Count { get; }
    }

    public interface IRunSetup
    {
        DateTime StartingTime { get; set; }
        DateTime EndingTime { get; set; }
    }

    public interface IFacility
    {
        IIntelligentObjectCollection IntelligentObjects { get; }
    }

    public interface IErrorCollection : IEnumerable<IError>
    {
        int Count { get; }
    }

    public interface IModel
    {
        string Name { get; }
        IErrorCollection Errors { get; }
        IFacility Facility { get; }
        IRunSetup RunSetup { get; }
        IExperimentCollection Experiments { get; }
        ITableCollection Tables { get; }
    }

    public interface IModelCollection : IEnumerable<IModel>
    {
        IModel this[string name] { get; }
        int Count { get; }
    }

    public interface ISimioProject
    {
        IModelCollection Models { get; }
    }

    public interface IExperimentResponse
    {
        string Name { get; }
        string Expression { get; }
    }

    public interface IScenario
    {
        string Name { get; }
        int ReplicationsRequired { get; set; }
        int ReplicationsCompleted { get; }
        IEnumerable ResponseValues { get; }
    }

    public interface IScenarioCollection : IEnumerable<IScenario>
    {
        int Count { get; }
    }

    public interface IExperimentResponseCollection : IEnumerable<IExperimentResponse>
    {
        int Count { get; }
    }

    public interface IExperiment
    {
        string Name { get; }
        int DefaultReplicationsRequired { get; set; }
        IScenarioCollection Scenarios { get; }
        IExperimentResponseCollection Responses { get; }
        void Run();
    }

    public interface IExperimentCollection : IEnumerable<IExperiment>
    {
        IExperiment this[string name] { get; }
        int Count { get; }
        IExperiment Create(string name);
    }

    public interface ITableColumn
    {
        string Name { get; }
    }

    public interface ITableColumnCollection : IEnumerable<ITableColumn>
    {
        int Count { get; }
    }

    public interface IRow
    {
        IPropertyCollection Properties { get; }
    }

    public interface IRowCollection : IEnumerable<IRow>
    {
        int Count { get; }
    }

    public interface ITable
    {
        string Name { get; }
        ITableColumnCollection Columns { get; }
        IRowCollection Rows { get; }
    }

    public interface ITableCollection : IEnumerable<ITable>
    {
        int Count { get; }
    }

    /// <summary>Fachada de carga/guardado. En el stub lee y escribe descriptores JSON de prueba.</summary>
    public static class SimioProjectFactory
    {
        public static ISimioProject LoadProject(string path, out string[] warnings)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("path es obligatorio.");

            if (!System.IO.File.Exists(path))
                throw new System.IO.FileNotFoundException("SimioAPI stub: no existe el archivo: " + path);

            return StubProjectStore.Load(path, out warnings);
        }

        public static void SaveProject(ISimioProject project, string outputPath, out string[] warnings)
        {
            StubProjectStore.Save(project, outputPath, out warnings);
        }

        public static void Shutdown()
        {
        }
    }
}
