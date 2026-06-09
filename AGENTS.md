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
- For Rhino 8 C# Script components, write the full `Script_Instance : GH_ScriptInstance` source through the `RhinoCodePlatform.GH.IScriptComponent.Text` property, then call `SetParametersFromScript()` to rebuild inputs/outputs from the `RunScript(...)` signature.
- Do not use the `SetSource(string)` body-only path for full GH scripts; it is useful for tiny probes but not for production `Script_Instance` scripts.
- GH preview geometry is not baked Rhino document geometry. Rhino viewport/document-object tools may report an empty document even when the GH C# component has valid `preview_geometry` output.
