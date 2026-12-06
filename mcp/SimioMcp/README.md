# SimioMcp — Mini-MCP local para Simio 20.290

Servidor MCP (Model Context Protocol, JSON-RPC 2.0 sobre `stdio`) en C# / .NET 10 sin dependencias externas, conectado directamente a `SimioAPI.dll`.

## Herramientas expuestas

1. `simio_list_models` — Lista archivos `.spfx` recursivamente en una carpeta.
2. `simio_validate` — Carga uno o varios `.spfx` y reporta `model.Errors`, warnings y conteo de objetos.
3. `simio_inspect` — Inspecciona `RunSetup`, objetos fijos, propiedades clave, links, tablas relacionales y experimentos.
4. `simio_set_properties` — Modifica propiedades de objetos y/o `runHours`, validando y guardando en `outputPath`.
5. `simio_run_experiment` — Ejecuta un experimento con `N` réplicas, devuelve estadísticas y opcionalmente exporta CSV (`;`).

## Compilar

```powershell
dotnet build -c Release <ruta-del-repo>\mcp\SimioMcp\SimioMcp.csproj
```

Genera `<ruta-del-repo>\mcp\SimioMcp\bin\Release\net10.0-windows\SimioMcp.exe`.

## Configuración en clientes MCP

### OpenCode (`~/.config/opencode/opencode.json`)
```json
"simio": {
  "command": [
    "<ruta-del-repo>\\mcp\\SimioMcp\\bin\\Release\\net10.0-windows\\SimioMcp.exe"
  ],
  "enabled": true,
  "type": "local"
}
```

### Antigravity / Claude Desktop (`mcp_config.json` / `claude_desktop_config.json`)
```json
"simio": {
  "command": "<ruta-del-repo>\\mcp\\SimioMcp\\bin\\Release\\net10.0-windows\\SimioMcp.exe",
  "args": []
}
```

## Cómo compartirlo con un amigo

1. Copia únicamente los archivos fuente (`SimioMcp.csproj`, `Program.cs`, `SimioEngine.cs`, `README.md`) — **sin** `bin/`, `obj/`, ni archivos `.lic` ni DLLs de Simio.
2. En la PC de tu amigo se necesita:
   - Windows con **Simio 20.290** instalado y licenciado (por defecto en `C:\Program Files\Simio LLC\Simio`; si está en otra ruta, definir `SIMIO_DIR`).
   - **.NET 10 SDK** (incluye el Windows Desktop Runtime 10).
3. En su PC, compila con `dotnet build -c Release` y agrega el `.exe` resultante a su cliente MCP (`opencode.json`, `mcp_config.json` o `claude_desktop_config.json`).
