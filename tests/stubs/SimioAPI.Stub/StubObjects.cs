using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

// Implementaciones en memoria del stub. El estado vive en los DTO (StubModels.cs)
// para que SaveProject pueda serializarlo de vuelta a JSON.
namespace SimioAPI
{
    internal sealed class StubError : IError
    {
        private readonly string _message;

        public StubError(string message)
        {
            _message = message ?? "";
        }

        public string Message => _message;

        public override string ToString() => _message;
    }

    internal sealed class StubProperty : IProperty
    {
        private readonly Dictionary<string, string> _values;

        public StubProperty(Dictionary<string, string> values, string name)
        {
            _values = values;
            Name = name;
        }

        public string Name { get; }

        public string Value
        {
            get => _values.TryGetValue(Name, out var v) ? v : "";
            set => _values[Name] = value ?? "";
        }
    }

    internal sealed class StubPropertyCollection : IPropertyCollection
    {
        private readonly Dictionary<string, string> _values;

        public StubPropertyCollection(Dictionary<string, string> values)
        {
            _values = values ?? new Dictionary<string, string>();
        }

        public IProperty this[string name] =>
            name != null && _values.ContainsKey(name) ? new StubProperty(_values, name) : null;

        public int Count => _values.Count;

        public IEnumerable<IProperty> All =>
            _values.Keys.Select(k => (IProperty)new StubProperty(_values, k)).ToList();
    }

    internal sealed class StubNode : IElementObject
    {
        public StubNode(string name)
        {
            ObjectName = name;
        }

        public string ObjectName { get; set; }

        public string TypeName => "Node";
    }

    internal sealed class StubIntelligentObject : IIntelligentObject
    {
        private readonly ObjectDto _dto;

        public StubIntelligentObject(ObjectDto dto)
        {
            _dto = dto;
            _dto.Properties ??= new Dictionary<string, string>();
            Properties = new StubPropertyCollection(_dto.Properties);
        }

        public string ObjectName
        {
            get => _dto.Name;
            set => _dto.Name = value;
        }

        public string TypeName => _dto.Type;

        public IPropertyCollection Properties { get; }

        // ReadEndpoints() busca esta propiedad por reflexión en el tipo concreto.
        public List<StubNode> Nodes =>
            (_dto.Endpoints ?? new List<string>()).Select(n => new StubNode(n)).ToList();
    }

    internal sealed class StubIntelligentObjectCollection : IIntelligentObjectCollection
    {
        private readonly List<IIntelligentObject> _items;

        public StubIntelligentObjectCollection(List<IIntelligentObject> items)
        {
            _items = items;
        }

        public int Count => _items.Count;

        public IEnumerator<IIntelligentObject> GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal sealed class StubFacility : IFacility
    {
        public StubFacility(ModelDto dto)
        {
            var objects = (dto.Objects ?? new List<ObjectDto>())
                .Select(o => (IIntelligentObject)new StubIntelligentObject(o))
                .ToList();
            IntelligentObjects = new StubIntelligentObjectCollection(objects);
        }

        public IIntelligentObjectCollection IntelligentObjects { get; }
    }

    internal sealed class StubRunSetup : IRunSetup
    {
        private readonly RunSetupDto _dto;

        public StubRunSetup(RunSetupDto dto)
        {
            _dto = dto;
        }

        public DateTime StartingTime
        {
            get => _dto.StartingTime;
            set => _dto.StartingTime = value;
        }

        public DateTime EndingTime
        {
            get => _dto.EndingTime;
            set => _dto.EndingTime = value;
        }
    }

    internal sealed class StubErrorCollection : IErrorCollection
    {
        private readonly List<IError> _items;

        public StubErrorCollection(List<string> messages)
        {
            _items = (messages ?? new List<string>()).Select(m => (IError)new StubError(m)).ToList();
        }

        public int Count => _items.Count;

        public IEnumerator<IError> GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal sealed class StubExperimentResponse : IExperimentResponse
    {
        public StubExperimentResponse(ResponseDto dto)
        {
            Name = dto.Name ?? "";
            Expression = dto.Expression ?? "";
        }

        public string Name { get; }

        public string Expression { get; }
    }

    internal sealed class StubScenario : IScenario
    {
        private readonly ScenarioDto _dto;
        private readonly ExperimentDto _experimentDto;

        public StubScenario(ScenarioDto dto, ExperimentDto experimentDto)
        {
            _dto = dto;
            _experimentDto = experimentDto;
        }

        public string Name => _dto.Name;

        public int ReplicationsRequired
        {
            get => _dto.ReplicationsRequired;
            set => _dto.ReplicationsRequired = value;
        }

        public int ReplicationsCompleted { get; internal set; }

        public List<StubStatRow> Rows { get; } = new List<StubStatRow>();

        public IEnumerable ResponseValues => Rows;

        // Usado por SimioProbe vía reflexión (GetControlValue(string)).
        public object GetControlValue(string controlName)
        {
            var control = (_experimentDto.Controls ?? new List<ControlDto>())
                .FirstOrDefault(c => string.Equals(c.Name, controlName, StringComparison.OrdinalIgnoreCase));
            return control?.Value;
        }
    }

    internal sealed class StubScenarioCollection : IScenarioCollection
    {
        private readonly List<IScenario> _items;

        public StubScenarioCollection(List<IScenario> items)
        {
            _items = items;
        }

        public int Count => _items.Count;

        public IEnumerator<IScenario> GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal sealed class StubResponseCollection : IExperimentResponseCollection
    {
        private readonly List<IExperimentResponse> _items;

        public StubResponseCollection(List<IExperimentResponse> items)
        {
            _items = items;
        }

        public int Count => _items.Count;

        public IEnumerator<IExperimentResponse> GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal sealed class StubExperiment : IExperiment
    {
        private readonly ExperimentDto _dto;
        private readonly StubModel _model;
        private readonly List<StubScenario> _scenarios;
        private readonly List<IExperimentResponse> _responses;

        public StubExperiment(ExperimentDto dto, StubModel model)
        {
            _dto = dto;
            _model = model;
            _dto.Scenarios ??= new List<ScenarioDto>();
            _dto.Responses ??= new List<ResponseDto>();
            _dto.Controls ??= new List<ControlDto>();
            _scenarios = _dto.Scenarios.Select(s => new StubScenario(s, _dto)).ToList();
            _responses = _dto.Responses.Select(r => (IExperimentResponse)new StubExperimentResponse(r)).ToList();
        }

        public string Name => _dto.Name;

        public int DefaultReplicationsRequired
        {
            get => _dto.DefaultReplicationsRequired;
            set => _dto.DefaultReplicationsRequired = value;
        }

        public IScenarioCollection Scenarios =>
            new StubScenarioCollection(_scenarios.Cast<IScenario>().ToList());

        public IExperimentResponseCollection Responses => new StubResponseCollection(_responses);

        // SimioProbe lee esta propiedad por reflexión para listar controles del experimento.
        public List<ControlDto> Controls => _dto.Controls;

        public void Run()
        {
            StubSimulation.Run(_model, _scenarios);
        }
    }

    internal sealed class StubExperimentCollection : IExperimentCollection
    {
        private readonly List<StubExperiment> _items;
        private readonly StubModel _model;

        public StubExperimentCollection(StubModel model)
        {
            _model = model;
            _model.Dto.Experiments ??= new List<ExperimentDto>();
            _items = _model.Dto.Experiments.Select(d => new StubExperiment(d, model)).ToList();
        }

        public IExperiment this[string name]
        {
            get
            {
                var found = _items.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
                if (found == null)
                    throw new KeyNotFoundException("SimioAPI stub: experimento no encontrado: " + name);
                return found;
            }
        }

        public int Count => _items.Count;

        public IExperiment Create(string name)
        {
            var dto = new ExperimentDto
            {
                Name = name,
                DefaultReplicationsRequired = 1,
                Scenarios = new List<ScenarioDto>
                {
                    new ScenarioDto { Name = "Scenario1", ReplicationsRequired = 1 }
                },
                Responses = new List<ResponseDto>(),
                Controls = new List<ControlDto>()
            };
            _model.Dto.Experiments.Add(dto);
            var experiment = new StubExperiment(dto, _model);
            _items.Add(experiment);
            return experiment;
        }

        public IEnumerator<IExperiment> GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    // Nombre "TableColumn" a secas para que la salida de --detail sea legible.
    internal sealed class TableColumn : ITableColumn
    {
        public TableColumn(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }

    internal sealed class StubColumnCollection : ITableColumnCollection
    {
        private readonly List<ITableColumn> _items;

        public StubColumnCollection(List<ITableColumn> items)
        {
            _items = items;
        }

        public int Count => _items.Count;

        public IEnumerator<ITableColumn> GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal sealed class StubRow : IRow
    {
        public StubRow(Dictionary<string, string> values)
        {
            Properties = new StubPropertyCollection(values);
        }

        public IPropertyCollection Properties { get; }
    }

    internal sealed class StubRowCollection : IRowCollection
    {
        private readonly List<IRow> _items;

        public StubRowCollection(List<IRow> items)
        {
            _items = items;
        }

        public int Count => _items.Count;

        public IEnumerator<IRow> GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal sealed class StubTable : ITable
    {
        private readonly TableDto _dto;

        public StubTable(TableDto dto)
        {
            _dto = dto;
            _dto.Columns ??= new List<ColumnDto>();
            _dto.Rows ??= new List<Dictionary<string, string>>();
        }

        public string Name => _dto.Name;

        public ITableColumnCollection Columns =>
            new StubColumnCollection(_dto.Columns.Select(c => (ITableColumn)new TableColumn(c.Name ?? "")).ToList());

        public IRowCollection Rows =>
            new StubRowCollection(_dto.Rows.Select(r => (IRow)new StubRow(r)).ToList());
    }

    internal sealed class StubTableCollection : ITableCollection
    {
        private readonly List<StubTable> _items;

        public StubTableCollection(ModelDto dto)
        {
            _items = (dto.Tables ?? new List<TableDto>()).Select(t => new StubTable(t)).ToList();
        }

        public int Count => _items.Count;

        public IEnumerator<ITable> GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal sealed class StubModel : IModel
    {
        internal StubModel(ModelDto dto)
        {
            Dto = dto;
            dto.Objects ??= new List<ObjectDto>();
            dto.Tables ??= new List<TableDto>();
            dto.Experiments ??= new List<ExperimentDto>();
            dto.Errors ??= new List<string>();
            dto.LoadWarnings ??= new List<string>();
            dto.RunSetup ??= new RunSetupDto();
            foreach (var o in dto.Objects)
            {
                o.Properties ??= new Dictionary<string, string>();
                o.Endpoints ??= new List<string>();
            }

            Errors = new StubErrorCollection(dto.Errors);
            Facility = new StubFacility(dto);
            RunSetup = new StubRunSetup(dto.RunSetup);
            Experiments = new StubExperimentCollection(this);
            Tables = new StubTableCollection(dto);
        }

        internal ModelDto Dto { get; }

        public string Name => Dto.Name;

        public IErrorCollection Errors { get; }

        public IFacility Facility { get; }

        public IRunSetup RunSetup { get; }

        public IExperimentCollection Experiments { get; }

        public ITableCollection Tables { get; }
    }

    internal sealed class StubModelCollection : IModelCollection
    {
        private readonly List<StubModel> _items;

        public StubModelCollection(ProjectDto dto)
        {
            dto.Models ??= new List<ModelDto>();
            _items = dto.Models.Select(m => new StubModel(m)).ToList();
        }

        public IModel this[string name] =>
            _items.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

        public int Count => _items.Count;

        public IEnumerator<IModel> GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal sealed class StubSimioProject : ISimioProject
    {
        internal StubSimioProject(ProjectDto dto)
        {
            Dto = dto;
            Models = new StubModelCollection(dto);
        }

        internal ProjectDto Dto { get; }

        public IModelCollection Models { get; }
    }
}
