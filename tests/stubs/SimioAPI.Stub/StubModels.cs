using System;
using System.Collections.Generic;

// DTO serializables que describen un proyecto falso de Simio (.spfx de prueba).
// Formato: JSON con raíz { "warnings": [], "models": [ ... ] }.
namespace SimioAPI
{
    internal sealed class ProjectDto
    {
        public List<string> Warnings { get; set; } = new List<string>();
        public List<ModelDto> Models { get; set; } = new List<ModelDto>();
    }

    internal sealed class ModelDto
    {
        public string Name { get; set; } = "Model";
        public List<string> LoadWarnings { get; set; } = new List<string>();
        public RunSetupDto RunSetup { get; set; } = new RunSetupDto();
        public List<string> Errors { get; set; } = new List<string>();
        public List<ObjectDto> Objects { get; set; } = new List<ObjectDto>();
        public List<TableDto> Tables { get; set; } = new List<TableDto>();
        public List<ExperimentDto> Experiments { get; set; } = new List<ExperimentDto>();
    }

    internal sealed class RunSetupDto
    {
        public DateTime StartingTime { get; set; } = new DateTime(2026, 1, 1, 8, 0, 0);
        public DateTime EndingTime { get; set; } = new DateTime(2026, 1, 1, 16, 0, 0);
    }

    internal sealed class ObjectDto
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = "";
        public Dictionary<string, string> Properties { get; set; } = new Dictionary<string, string>();
        public List<string> Endpoints { get; set; } = new List<string>();
    }

    internal sealed class TableDto
    {
        public string Name { get; set; } = "";
        public List<ColumnDto> Columns { get; set; } = new List<ColumnDto>();
        public List<Dictionary<string, string>> Rows { get; set; } = new List<Dictionary<string, string>>();
    }

    internal sealed class ColumnDto
    {
        public string Name { get; set; } = "";
    }

    internal sealed class ExperimentDto
    {
        public string Name { get; set; } = "";
        public int DefaultReplicationsRequired { get; set; } = 1;
        public List<ScenarioDto> Scenarios { get; set; } = new List<ScenarioDto>();
        public List<ResponseDto> Responses { get; set; } = new List<ResponseDto>();
        public List<ControlDto> Controls { get; set; } = new List<ControlDto>();
    }

    internal sealed class ScenarioDto
    {
        public string Name { get; set; } = "Scenario1";
        public int ReplicationsRequired { get; set; } = 1;
    }

    internal sealed class ResponseDto
    {
        public string Name { get; set; } = "";
        public string Expression { get; set; } = "";
    }

    public sealed class ControlDto
    {
        public string Name { get; set; } = "";
        public string Value { get; set; } = "";
    }
}
