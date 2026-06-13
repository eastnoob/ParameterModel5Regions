# Project Notes

## Rhino

- Default Rhino version: Rhino 8.
- Default Rhino executable path: `D:\PROSW\Rhino 8\System\Rhino.exe`.
- Default Rhino 8 install directory: `D:\PROSW\Rhino 8\System`.
- Registry source: `HKLM\SOFTWARE\McNeel\Rhinoceros\8.0\Install`.
- If Rhino MCP automatic discovery fails for version `8`, use the executable path above.

## RhinoMCP

- RhinoMCP is part of Phase 0 setup for integration verification; do not rely on manual-only Rhino/GH checks when MCP can be restored.
- Configuration reference: `https://mcneel.github.io/RhinoMCP/docs/getting-started/codex/`.
- After editing Codex MCP configuration, restart Codex before expecting the Rhino MCP server to appear.
- Current detected RhinoMCP router package is `C:\Users\tianf\AppData\Roaming\McNeel\Rhinoceros\packages\8.0\Rhino-MCP-Platform\0.1.5\router\win-x64\rhino-mcp-router.exe`; historical reference used `0.1.4`.
- Start a dedicated test Rhino with `D:\PROSW\Rhino 8\System\Rhino.exe /nosplash /runscript="_McpStart _Enter"` when no usable MCP slot exists.
- Codex may manage a dedicated Rhino 8 test instance for this project: launch Rhino, start RhinoMCP, open Grasshopper, run GH smoke checks, save test `.gh` files, close the test Rhino, and redeploy `.gha`.
- Rhino locks loaded `.gha` and dependency DLL files. If deployment is blocked by a Rhino process that Codex started as a test instance, Codex may close or kill that test process and retry deployment.
- Do not kill user-owned Rhino sessions, or sessions that may contain unsaved user work, unless the user explicitly allows it.

## Grasshopper MCP

- When placing a GH C# Script component through MCP, prefer the Rhino 8 script component GUID `b6ba1144-02d6-4a2d-b53c-ec62e290eeb7`.
- Confirm after placement that the component type is `RhinoCodePluginGH.Components.CSharpComponent`; avoid the old component type `ScriptComponents.Component_CSNET_Script` / components marked `OLD`.
- When component search returns multiple same-name candidates, prefer the later non-legacy Rhino 8 candidate, then verify by reading the placed component's actual type and parameters.
- The normal Transform > Euclidean > Move component can be placed with GUID `e9eb1dcf-92f6-4d4d-84ae-96222d60f56b`; verify it has inputs `Geometry (G)` and `Motion (T)`.
- For Rhino 8 C# Script components under MCP, use reflection and call the public `SetSource(string)` method with the full `Script_Instance : GH_ScriptInstance` source, then call `SetParametersFromScript()` and `VariableParameterMaintenance()`.
- `RhinoCodePlatform.GH.IScriptComponent.Text` is implemented explicitly in the current MCP C# context and does not appear as a public `Text` property; avoid compile-time references to `RhinoCodePlatform.GH` in temporary MCP scripts.
- If new GH8 C# script inputs/outputs do not appear after `SetParametersFromScript()`, create a `ScriptVariableParam` with `CreateParameter(...)` and register it with `comp.Params.RegisterInputParam(...)` or `RegisterOutputParam(...)`; merely calling `CreateParameter(...)` is not enough.
- For tree outputs such as `preview_geometry`, `preview_color`, and `model_ids`, ensure the `ScriptVariableParam.Access` property is set to `GH_ParamAccess.tree` after parameter rebuild.
- GH preview geometry is not baked Rhino document geometry. Rhino viewport/document-object tools may report an empty document even when the GH C# component has valid `preview_geometry` output.
- If `run_command` starts `_Grasshopper` or another interactive command and times out, Rhino may remain in an "already running a command" state. Later `run_command` calls can fail because Rhino is still waiting for input.
- `_Cancel` through `run_command` may not clear a stuck interactive command. `run_python` can still respond in some cases, but side effects may be unreliable while Rhino is stuck.
- `g1_start` can open Grasshopper, but `g1_get_canvas_graph` may return `Could not get GH document` until Grasshopper has an active document.
- `g1_search_components` can work even when no GH document is available, because it searches the component library rather than the active canvas.
- `g1_apply_graph` and `g1_connect_many` may return a generic `An error occurred` without enough detail. Use individual `g1_place_*` and `g1_connect` calls to isolate the failing component or wire.
- For pure params, sliders, and toggles in `g1_connect`, use `src: ""` for the output selector rather than `"0"`.
- Do not clear the GH canvas unless that is acceptable for the current test. The canvas may contain unrelated user/plugin components.
- For larger Rhino preprocessing scripts, `#load` in `mcp__rhino.run_csharp` may compile without actually executing the target file. Prefer `mcp__rhino.run_python` with `exec(open(path, encoding='utf-8').read())` for checked-in RhinoCommon preprocessing scripts when practical.
- Current material-preserving scene preview is two-stage: run `scripts/prepare_model_blocks.py` in Rhino first to create `SceneSampler::Mxx::<model>::GROUP/VARIABLE` block definitions, then let `room/scene_sampler.cs` insert/update block instances on `__SCENE_SAMPLER_BLOCK_PREVIEW__`.

## Code Style

- GH C# scripts should include necessary explanatory comments, with style and detail close to `room\divide.cs`: section comments for intent and short engineering notes for non-obvious decisions. Chinese/English mixed comments are acceptable.

## Python

- For this project, run Python scripts only through the current project Pixi environment from `D:\PROJECTS\RhinoGH\ParameterModel5Regions`.
- Use `pixi run python ...` for script execution and verification.
- Do not use `uv run python`, global `python`, or Windows Store Python aliases for this project.
