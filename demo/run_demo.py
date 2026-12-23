#!/usr/bin/env python3
"""Genera demo/transcript.txt ejecutando los binarios REALES del toolkit contra el stub SimioAPI.

No necesita Simio instalado: usa tests/stubs (motor sintetico) y los mismos SimioProbe.exe /
SimioMcp.exe que se compilan para produccion. Requiere haber ejecutado antes:

    pwsh ./scripts/build-stub.ps1

Uso:
    python demo/run_demo.py [--configuration Release] [--output demo/transcript.txt]
"""
from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import subprocess
import sys

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PAGE_MARKER = "::page"


def compact(obj) -> str:
    return json.dumps(obj, ensure_ascii=False, separators=(",", ":"))


def run_command(cmd, cwd, env):
    proc = subprocess.run(
        cmd,
        cwd=cwd,
        env=env,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        timeout=60,
    )
    if proc.returncode != 0:
        raise SystemExit(
            "Fallo (codigo {0}): {1}\n--- stdout ---\n{2}\n--- stderr ---\n{3}".format(
                proc.returncode, " ".join(cmd), proc.stdout, proc.stderr
            )
        )
    return proc.stdout


def clean_lines(text: str):
    return [line.rstrip() for line in text.replace("\r\n", "\n").replace("\r", "\n").split("\n")]


def find_line(lines, prefix: str) -> str:
    for line in lines:
        if line.startswith(prefix):
            return line
    raise SystemExit("No se encontro una linea que empiece con {0!r}".format(prefix))


def find_containing(lines, needle: str) -> str:
    for line in lines:
        if needle in line:
            return line
    raise SystemExit("No se encontro una linea que contenga {0!r}".format(needle))


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--configuration", default="Release")
    parser.add_argument("--output", default=os.path.join(REPO_ROOT, "demo", "transcript.txt"))
    args = parser.parse_args()

    cfg = args.configuration
    stub_dir = os.path.join(REPO_ROOT, "tests", "stubs", "bin", cfg)
    probe_exe = os.path.join(REPO_ROOT, "tools", "SimioProbe", "bin", cfg, "net10.0-windows", "SimioProbe.exe")
    mcp_exe = os.path.join(REPO_ROOT, "mcp", "SimioMcp", "bin", cfg, "net10.0-windows", "SimioMcp.exe")

    for required in (os.path.join(stub_dir, "SimioAPI.dll"), probe_exe, mcp_exe):
        if not os.path.exists(required):
            print("Falta: " + required, file=sys.stderr)
            print("Compila primero con: pwsh ./scripts/build-stub.ps1", file=sys.stderr)
            return 2

    work = os.path.join(REPO_ROOT, "demo", ".work")
    if os.path.isdir(work):
        shutil.rmtree(work)
    os.makedirs(work)
    fixture = os.path.join(REPO_ROOT, "demo", "fixtures", "linea.spfx.json")
    shutil.copyfile(fixture, os.path.join(work, "linea.spfx"))

    env = dict(os.environ)
    env["SIMIO_DIR"] = stub_dir

    # ------------------------------------------------------------------ Escena 1: SimioProbe
    probe_out = run_command([probe_exe, "--detail", "linea.spfx"], work, env)
    with open(os.path.join(work, "probe-output.txt"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write(probe_out.replace("\r\n", "\n"))
    probe_lines = clean_lines(probe_out)

    page1 = [
        "# SimioProbe.exe: inspeccion del modelo por CLI, sin abrir la GUI",
        "$ SimioProbe.exe --detail linea.spfx",
        find_line(probe_lines, "OK   linea.spfx"),
        find_line(probe_lines, "  Modelos:"),
        find_line(probe_lines, "  RunSetup:"),
        find_line(probe_lines, "  Objetos fijos"),
        find_line(probe_lines, "    * Source1"),
        find_line(probe_lines, "    * Server1"),
        find_line(probe_lines, "    * Server2"),
        find_line(probe_lines, "    * Sink1"),
        find_line(probe_lines, "  Links ("),
        find_line(probe_lines, "    ~ Path1"),
        "    ...",
        find_line(probe_lines, "  Tablas ("),
        find_line(probe_lines, "    [Tabla: TABLA1]"),
        "    ...",
        find_line(probe_lines, "  Experimentos ("),
        find_line(probe_lines, "    [Experimento: Baseline]"),
        find_line(probe_lines, "      Response 'Throughput'"),
        "    ...",
        find_line(probe_lines, "1 modelos revisados;"),
    ]

    # ------------------------------------------------------------------ Escenas 2-4: SimioMcp
    requests = [
        {
            "jsonrpc": "2.0",
            "id": 1,
            "method": "initialize",
            "params": {
                "protocolVersion": "2024-11-05",
                "capabilities": {},
                "clientInfo": {"name": "demo", "version": "1.0"},
            },
        },
        {"jsonrpc": "2.0", "id": 2, "method": "tools/list"},
        {
            "jsonrpc": "2.0",
            "id": 3,
            "method": "tools/call",
            "params": {"name": "simio_validate", "arguments": {"path": "linea.spfx"}},
        },
        {
            "jsonrpc": "2.0",
            "id": 4,
            "method": "tools/call",
            "params": {
                "name": "simio_set_properties",
                "arguments": {
                    "modelPath": "linea.spfx",
                    "outputPath": "linea-ajustado.spfx",
                    "runHours": 6,
                    "changes": [
                        {"objectName": "Server1", "propertyName": "ProcessingTime", "value": "3.5"},
                        {"objectName": "Server2", "propertyName": "InitialCapacity", "value": "2"},
                    ],
                },
            },
        },
        {
            "jsonrpc": "2.0",
            "id": 5,
            "method": "tools/call",
            "params": {
                "name": "simio_run_experiment",
                "arguments": {
                    "modelPath": "linea-ajustado.spfx",
                    "experimentName": "Baseline",
                    "replications": 10,
                    "csvOutputPath": "resultados.csv",
                    "filterObject": "Server1",
                    "filterDataItem": "Utilization",
                },
            },
        },
    ]

    stdin_text = "\n".join(compact(r) for r in requests) + "\n"
    proc = subprocess.run(
        [mcp_exe],
        cwd=work,
        env=env,
        input=stdin_text,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        timeout=60,
    )
    if proc.returncode != 0:
        raise SystemExit("SimioMcp.exe fallo ({0}):\n{1}".format(proc.returncode, proc.stderr))

    responses = {}
    raw_lines = [ln for ln in proc.stdout.replace("\r\n", "\n").split("\n") if ln.strip()]
    for raw in raw_lines:
        message = json.loads(raw)
        responses[message["id"]] = message

    with open(os.path.join(work, "rpc-transcript.jsonl"), "w", encoding="utf-8", newline="\n") as fh:
        for request in requests:
            fh.write(compact(request) + "\n")
            fh.write(compact(responses[request["id"]]) + "\n")

    def result_text(msg_id: int) -> str:
        message = responses[msg_id]
        if "error" in message:
            raise SystemExit("Error JSON-RPC inesperado para id {0}: {1}".format(msg_id, message["error"]))
        result = message["result"]
        text = result["content"][0]["text"]
        if result.get("isError"):
            raise SystemExit("La tool respondio isError=true (id {0}): {1}".format(msg_id, text))
        return text

    init_result = responses[1]["result"]
    server_info = init_result["serverInfo"]
    page2 = [
        "# SimioMcp.exe: servidor MCP por stdio (JSON-RPC 2.0)",
        "→ " + compact(requests[0]),
        "← protocolVersion={0} · serverInfo={1} {2} · capabilities.tools".format(
            init_result["protocolVersion"], server_info["name"], server_info["version"]
        ),
        "→ " + compact(requests[1]),
        "← {0} tools: {1}".format(
            len(responses[2]["result"]["tools"]),
            ", ".join(tool["name"] for tool in responses[2]["result"]["tools"]),
        ),
        "→ " + compact(requests[2]),
    ]
    validate_lines = [ln for ln in clean_lines(result_text(3)) if ln.strip()]
    page2.append("← " + validate_lines[0])
    page2.extend("  " + ln for ln in validate_lines[1:])

    set_lines = [ln for ln in clean_lines(result_text(4)) if ln.strip()]
    page3 = ["# Editar propiedades y guardar en otro .spfx sin tocar el original", "→ " + compact(requests[3])]
    page3.append("← " + set_lines[0])
    page3.extend("  " + ln for ln in set_lines[1:])

    run_lines = [ln for ln in clean_lines(result_text(5)) if ln.strip()]
    experiment_line = find_line(run_lines, "Experimento:")
    experiment_line = re.sub(r" \| Tiempo: [0-9.]+ s", "", experiment_line)

    csv_path = os.path.join(work, "resultados.csv")
    with open(csv_path, "r", encoding="utf-8-sig", newline="") as fh:
        csv_rows = [ln.rstrip("\r") for ln in fh.read().splitlines() if ln.strip()]
    csv_header = csv_rows[0]
    scheduled_rows = [ln for ln in csv_rows[1:] if ";ScheduledUtilization;" in ln]

    page4 = [
        "# Ejecutar experimento (N replicas), filtrar salida y exportar CSV",
        "→ " + compact(requests[4]),
        "← " + experiment_line,
        "  " + find_line(run_lines, "Ventana:"),
        "  " + find_line(run_lines, "Estadísticas totales:"),
        "  " + find_line(run_lines, "CSV exportado:"),
        "  " + find_containing(run_lines, "[Scenario1] Server1.ScheduledUtilization"),
        "  " + find_containing(run_lines, "[Scenario2] Server1.ScheduledUtilization"),
        "# resultados.csv (extracto real: ScheduledUtilization)",
        csv_header,
    ]
    page4.extend(scheduled_rows)
    page4.extend(
        [
            "# Demo con SimioAPI stub (sin Simio instalado): mismos binarios y protocolo,",
            "# con un motor sintetico. Pruebas/CI y limites reales: docs/TESTING.md",
        ]
    )

    pages = [page1, page2, page3, page4]
    content = ("\n" + PAGE_MARKER + "\n").join("\n".join(page) for page in pages) + "\n"

    output_path = os.path.abspath(args.output)
    os.makedirs(os.path.dirname(output_path), exist_ok=True)
    with open(output_path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(content)

    print("Transcript escrito: {0} ({1} lineas, {2} paginas)".format(
        os.path.relpath(output_path, REPO_ROOT), len(content.splitlines()), len(pages)))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
