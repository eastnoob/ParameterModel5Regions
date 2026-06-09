# Project Notes

## Rhino

- Default Rhino version: Rhino 8.
- Default Rhino executable path: `D:\PROSW\Rhino 8\System\Rhino.exe`.
- Registry source: `HKLM\SOFTWARE\McNeel\Rhinoceros\8.0\Install`.
- If Rhino MCP automatic discovery fails for version `8`, use the executable path above.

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
- For larger Rhino preprocessing scripts, `#load` in `mcp__rhino.run_csharp` may compile without actually executing the target file. Prefer `mcp__rhino.run_python` with `exec(open(path, encoding='utf-8').read())` for checked-in RhinoCommon preprocessing scripts when practical.
- Current material-preserving scene preview is two-stage: run `scripts/prepare_model_blocks.py` in Rhino first to create `SceneSampler::Mxx::<model>::GROUP/VARIABLE` block definitions, then let `room/scene_sampler.cs` insert/update block instances on `__SCENE_SAMPLER_BLOCK_PREVIEW__`.
