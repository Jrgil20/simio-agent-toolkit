using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace SimioAPI
{
    internal static class StubProjectStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public static ISimioProject Load(string path, out string[] warnings)
        {
            ProjectDto dto;
            try
            {
                var json = File.ReadAllText(path, Encoding.UTF8);
                dto = JsonSerializer.Deserialize<ProjectDto>(json, JsonOptions);
                if (dto == null)
                    throw new InvalidDataException("descriptor JSON vacío");
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException(
                    "SimioAPI stub: se esperaba un descriptor JSON de prueba (esto no es un .spfx real de Simio). " +
                    ex.Message, ex);
            }

            dto.Warnings ??= new System.Collections.Generic.List<string>();
            dto.Models ??= new System.Collections.Generic.List<ModelDto>();
            foreach (var model in dto.Models)
            {
                model.LoadWarnings ??= new System.Collections.Generic.List<string>();
                model.RunSetup ??= new RunSetupDto();
            }

            warnings = dto.Warnings
                .Concat(dto.Models.SelectMany(m => m.LoadWarnings))
                .ToArray();

            return new StubSimioProject(dto);
        }

        public static void Save(ISimioProject project, string outputPath, out string[] warnings)
        {
            if (!(project is StubSimioProject stub))
                throw new ArgumentException("SimioAPI stub: el proyecto no fue creado por este stub.");

            if (string.IsNullOrWhiteSpace(outputPath))
                throw new ArgumentException("outputPath es obligatorio.");

            var directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllText(outputPath, JsonSerializer.Serialize(stub.Dto, JsonOptions), new UTF8Encoding(false));
            warnings = Array.Empty<string>();
        }
    }
}
