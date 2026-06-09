# GH Scene Sampler Cache And Materials Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the existing GH scene sampler faster by caching CSV/model reads, and expose original-model visual colors/material hints so the preview can be wired to Grasshopper `Custom Preview`.

**Architecture:** Keep the single-file GH C# script architecture in `room/scene_sampler.cs`. Add instance-level caches inside `Script_Instance`, controlled by a new `refresh_cache` input, then carry per-object display color metadata from `.3dm` objects through transformed preview geometry into a new output tree aligned with `preview_geometry`.

**Tech Stack:** Rhino 8, Grasshopper C# Script, RhinoCommon `File3dm`, `File3dmObject`, `ObjectAttributes`, `Layer`, `Material`, `DataTree<T>`, `System.Drawing.Color`, Rhino MCP for GH injection and visual/slider checks.

---

## File Structure

- Modify: `room/scene_sampler.cs`
  - Add cache fields and cache invalidation helpers.
  - Add `refresh_cache` input.
  - Add `preview_color` output aligned with `preview_geometry`.
  - Resolve `.3dm` object/layer/material color during `LoadModels`.
- Modify if MCP injection is needed: active GH C# Script component
  - Reinject the full source from `room/scene_sampler.cs`.
  - Add/connect GH Boolean Toggle for `refresh_cache`.
  - Add a panel or output receiver for `preview_color`.
- Optional after verification: `notes/variable-state-collision-layouttask-note.md`
  - Append short note documenting cache and material-preview wiring.

## Current Baseline

`room/scene_sampler.cs` currently does this on every solve:

```csharp
Dictionary<string, List<InternalState>> statesByFile = LoadPassedStatesByFile(resolvedStateCsvPath);
List<ModelSpec> specs = BuildModelSpecs(resolvedModelFolder, statesByFile, logs);
Dictionary<string, ModelGeometry> models = LoadModels(specs, logs);
```

This rereads the CSV and five `.3dm` files on every recompute. It also outputs only:

```csharp
preview_geometry
model_ids
passed
notes
scene_state_json
```

So GH preview uses default GH colors rather than original `.3dm` materials.

---

### Task 1: Add Cache Inputs And Fields

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add `refresh_cache` input before `run`**

Change the `RunScript` signature from:

```csharp
bool use_recorded_state,
string recorded_scene_state_json,
bool run,
ref object preview_geometry,
```

to:

```csharp
bool use_recorded_state,
string recorded_scene_state_json,
bool refresh_cache,
bool run,
ref object preview_geometry,
```

- [ ] **Step 2: Add instance cache fields near constants**

Add this inside `Script_Instance`, below constants:

```csharp
private string _cachedModelFolder = "";
private string _cachedStateCsvPath = "";
private Dictionary<string, List<InternalState>> _cachedStatesByFile = null;
private List<ModelSpec> _cachedSpecs = null;
private Dictionary<string, ModelGeometry> _cachedModels = null;
```

- [ ] **Step 3: Add cache validity helper**

Add:

```csharp
private bool CacheIsValid(string modelFolder, string stateCsvPath)
{
    return _cachedStatesByFile != null &&
           _cachedSpecs != null &&
           _cachedModels != null &&
           string.Equals(_cachedModelFolder, modelFolder, StringComparison.OrdinalIgnoreCase) &&
           string.Equals(_cachedStateCsvPath, stateCsvPath, StringComparison.OrdinalIgnoreCase);
}
```

- [ ] **Step 4: Add cached loader helper**

Add:

```csharp
private void GetSceneSourceData(
    string modelFolder,
    string stateCsvPath,
    bool refreshCache,
    List<string> logs,
    out Dictionary<string, List<InternalState>> statesByFile,
    out List<ModelSpec> specs,
    out Dictionary<string, ModelGeometry> models)
{
    if (!refreshCache && CacheIsValid(modelFolder, stateCsvPath))
    {
        statesByFile = _cachedStatesByFile;
        specs = _cachedSpecs;
        models = _cachedModels;
        logs.Add("cache=reused");
        return;
    }

    statesByFile = LoadPassedStatesByFile(stateCsvPath);
    specs = BuildModelSpecs(modelFolder, statesByFile, logs);
    models = LoadModels(specs, logs);

    _cachedModelFolder = modelFolder;
    _cachedStateCsvPath = stateCsvPath;
    _cachedStatesByFile = statesByFile;
    _cachedSpecs = specs;
    _cachedModels = models;
    logs.Add("cache=refreshed");
}
```

- [ ] **Step 5: Replace direct load calls**

Replace:

```csharp
Dictionary<string, List<InternalState>> statesByFile = LoadPassedStatesByFile(resolvedStateCsvPath);
List<ModelSpec> specs = BuildModelSpecs(resolvedModelFolder, statesByFile, logs);
Dictionary<string, ModelGeometry> models = LoadModels(specs, logs);
```

with:

```csharp
Dictionary<string, List<InternalState>> statesByFile;
List<ModelSpec> specs;
Dictionary<string, ModelGeometry> models;
GetSceneSourceData(
    resolvedModelFolder,
    resolvedStateCsvPath,
    refresh_cache,
    logs,
    out statesByFile,
    out specs,
    out models);
```

- [ ] **Step 6: Verify compile in GH**

Inject the script into the Rhino 8 C# component and solve.

Expected:

```text
notes contains cache=refreshed on first run
notes contains cache=reused after moving a placement/angle/random slider with refresh_cache=false
```

---

### Task 2: Preserve Per-Object Preview Color Metadata

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Extend `SourceGeometry`**

Change:

```csharp
private class SourceGeometry
{
    public GeometryBase Geometry;
    public string SourceLayer;
    public bool IsVariable;
}
```

to:

```csharp
private class SourceGeometry
{
    public GeometryBase Geometry;
    public string SourceLayer;
    public bool IsVariable;
    public Color PreviewColor;
    public string VisualSource;
}
```

- [ ] **Step 2: Extend `PlacementResult`**

Change:

```csharp
public List<GeometryBase> FinalGroup = new List<GeometryBase>();
public List<GeometryBase> FinalVariable = new List<GeometryBase>();
```

to:

```csharp
public List<GeometryBase> FinalGroup = new List<GeometryBase>();
public List<Color> FinalGroupColors = new List<Color>();
public List<GeometryBase> FinalVariable = new List<GeometryBase>();
public List<Color> FinalVariableColors = new List<Color>();
```

- [ ] **Step 3: Add color resolver**

Add:

```csharp
private Color ResolvePreviewColor(File3dm file, File3dmObject obj, Dictionary<int, Layer> layersByIndex, out string visualSource)
{
    visualSource = "default";
    Color fallback = Color.LightGray;

    if (obj == null || obj.Attributes == null)
        return fallback;

    if (obj.Attributes.ColorSource == ObjectColorSource.ColorFromObject)
    {
        visualSource = "object_color";
        return obj.Attributes.ObjectColor;
    }

    if (obj.Attributes.MaterialSource == ObjectMaterialSource.MaterialFromObject)
    {
        int materialIndex = obj.Attributes.MaterialIndex;
        if (materialIndex >= 0 && materialIndex < file.AllMaterials.Count)
        {
            Material material = file.AllMaterials[materialIndex];
            if (material != null)
            {
                visualSource = "object_material";
                return material.DiffuseColor;
            }
        }
    }

    Layer layer;
    if (layersByIndex.TryGetValue(obj.Attributes.LayerIndex, out layer) && layer != null)
    {
        visualSource = "layer_color";
        return layer.Color;
    }

    return fallback;
}
```

If GH compilation reports that `File3dmObject`, `ObjectColorSource`, or `ObjectMaterialSource` names differ in Rhino 8, inspect the compiler message and use the RhinoCommon enum names shown by the error. Do not remove the color output; keep at least layer color fallback.

- [ ] **Step 4: Build `layersByIndex` in `LoadModels`**

Inside `LoadModels`, change the layer loop from only collecting names:

```csharp
Dictionary<int, string> layerNames = new Dictionary<int, string>();
foreach (var layer in file.AllLayers)
{
    layerNames[layer.Index] = layer.FullPath;
    if (layer.Name.Equals(VariableLayerName, StringComparison.OrdinalIgnoreCase))
        variableLayerIndex = layer.Index;
}
```

to:

```csharp
Dictionary<int, string> layerNames = new Dictionary<int, string>();
Dictionary<int, Layer> layersByIndex = new Dictionary<int, Layer>();
foreach (var layer in file.AllLayers)
{
    layerNames[layer.Index] = layer.FullPath;
    layersByIndex[layer.Index] = layer;
    if (layer.Name.Equals(VariableLayerName, StringComparison.OrdinalIgnoreCase))
        variableLayerIndex = layer.Index;
}
```

- [ ] **Step 5: Store color while reading objects**

Before creating `SourceGeometry`, add:

```csharp
string visualSource;
Color previewColor = ResolvePreviewColor(file, obj, layersByIndex, out visualSource);
```

Then change the initializer to:

```csharp
SourceGeometry source = new SourceGeometry
{
    Geometry = duplicate,
    SourceLayer = sourceLayer,
    IsVariable = isVariable,
    PreviewColor = previewColor,
    VisualSource = visualSource
};
```

- [ ] **Step 6: Carry colors through transformed output**

In `BuildPlacementResult`, change the group loop to:

```csharp
foreach (SourceGeometry source in model.Group)
{
    GeometryBase final = DuplicateTransformed(source.Geometry, placementTransform);
    if (final != null)
    {
        result.FinalGroup.Add(final);
        result.FinalGroupColors.Add(source.PreviewColor);
    }
}
```

Change the variable loop to:

```csharp
foreach (SourceGeometry source in model.Variable)
{
    GeometryBase final = DuplicateTransformed(source.Geometry, variableTransform);
    if (final != null)
    {
        result.FinalVariable.Add(final);
        result.FinalVariableColors.Add(source.PreviewColor);
    }
}
```

- [ ] **Step 7: Verify compile in GH**

Expected:

```text
No C# compile errors.
Existing preview geometry still appears.
scene_state_json stays structurally unchanged except possible random/effective seed values.
```

---

### Task 3: Add `preview_color` Output Aligned With Geometry

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add output parameter**

Change the output section of `RunScript` from:

```csharp
ref object preview_geometry,
ref object model_ids,
ref object passed,
ref object notes,
ref object scene_state_json)
```

to:

```csharp
ref object preview_geometry,
ref object preview_color,
ref object model_ids,
ref object passed,
ref object notes,
ref object scene_state_json)
```

- [ ] **Step 2: Initialize color tree**

Change:

```csharp
DataTree<GeometryBase> geometryTree = new DataTree<GeometryBase>();
DataTree<string> idTree = new DataTree<string>();
```

to:

```csharp
DataTree<GeometryBase> geometryTree = new DataTree<GeometryBase>();
DataTree<Color> colorTree = new DataTree<Color>();
DataTree<string> idTree = new DataTree<string>();
```

Change:

```csharp
preview_geometry = geometryTree;
model_ids = idTree;
```

to:

```csharp
preview_geometry = geometryTree;
preview_color = colorTree;
model_ids = idTree;
```

- [ ] **Step 3: Update `FillPreviewTrees` signature**

Change:

```csharp
private void FillPreviewTrees(List<PlacementResult> results, DataTree<GeometryBase> geometryTree, DataTree<string> idTree)
```

to:

```csharp
private void FillPreviewTrees(List<PlacementResult> results, DataTree<GeometryBase> geometryTree, DataTree<Color> colorTree, DataTree<string> idTree)
```

- [ ] **Step 4: Add colors in matching order**

Replace the group branch loop:

```csharp
foreach (GeometryBase g in result.FinalGroup)
{
    geometryTree.Add(g, groupPath);
    idTree.Add(result.Placement.ModelId + ":GROUP", groupPath);
}
```

with:

```csharp
for (int i = 0; i < result.FinalGroup.Count; i++)
{
    geometryTree.Add(result.FinalGroup[i], groupPath);
    colorTree.Add(i < result.FinalGroupColors.Count ? result.FinalGroupColors[i] : Color.LightGray, groupPath);
    idTree.Add(result.Placement.ModelId + ":GROUP", groupPath);
}
```

Replace the variable branch loop:

```csharp
foreach (GeometryBase g in result.FinalVariable)
{
    geometryTree.Add(g, variablePath);
    idTree.Add(result.Placement.ModelId + ":VARIABLE", variablePath);
}
```

with:

```csharp
for (int i = 0; i < result.FinalVariable.Count; i++)
{
    geometryTree.Add(result.FinalVariable[i], variablePath);
    colorTree.Add(i < result.FinalVariableColors.Count ? result.FinalVariableColors[i] : Color.LightGray, variablePath);
    idTree.Add(result.Placement.ModelId + ":VARIABLE", variablePath);
}
```

- [ ] **Step 5: Update call site**

Change:

```csharp
FillPreviewTrees(results, geometryTree, idTree);
```

to:

```csharp
FillPreviewTrees(results, geometryTree, colorTree, idTree);
```

- [ ] **Step 6: Verify output tree alignment**

In GH, connect:

```text
preview_geometry -> Custom Preview G
preview_color    -> Custom Preview M
```

Expected:

```text
Custom Preview receives one color item per geometry item on the same tree paths.
GROUP and VARIABLE branches still use paths {slot;0} and {slot;1}.
```

---

### Task 4: Reinject And Wire GH Controls

**Files / Tools:**
- Modify active GH document through Rhino MCP.
- Source file: `room/scene_sampler.cs`.

- [ ] **Step 1: Reinject full C# source**

Use the Rhino 8 C# Script component, not the legacy C# component.

Known correct component:

```text
Rhino 8 C# Script GUID: b6ba1144-02d6-4a2d-b53c-ec62e290eeb7
Component type: RhinoCodePluginGH.Components.CSharpComponent
```

Set `RhinoCodePlatform.GH.IScriptComponent.Text` to the full contents of `room/scene_sampler.cs`, then call `SetParametersFromScript()` if available.

- [ ] **Step 2: Add/connect `refresh_cache` toggle**

Create a Boolean Toggle named:

```text
refresh_cache
```

Initial value:

```text
false
```

Wire it into the new `refresh_cache` input.

- [ ] **Step 3: Confirm output list**

The C# component should expose outputs in this order:

```text
preview_geometry
preview_color
model_ids
passed
notes
scene_state_json
```

- [ ] **Step 4: Optional visual wiring**

If the user wants immediate material preview, place or use an existing GH `Custom Preview` component:

```text
preview_geometry -> Custom Preview G
preview_color    -> Custom Preview M
```

---

### Task 5: Manual Verification In Rhino/GH

**Files / Tools:**
- Active Rhino MCP slot.
- Active GH canvas.

- [ ] **Step 1: First solve refreshes cache**

Set:

```text
run=true
refresh_cache=true
randomize_each_run=false
```

Expected:

```text
passed=true
notes includes cache=refreshed
scene_state_json is non-empty
preview_geometry is non-empty
preview_color is non-empty
```

- [ ] **Step 2: Reuse cache on slider edits**

Set:

```text
refresh_cache=false
```

Move one angle slider.

Expected:

```text
notes includes cache=reused
scene_state_json angle value changes
models are not reread from disk
solve feels faster than baseline
```

- [ ] **Step 3: Verify deterministic mode still works**

Set:

```text
randomize_each_run=false
random_seed_slider=123
```

Solve twice without changing sliders.

Expected:

```text
scene_state_json has the same effective_seed and the same per-model state labels both times
```

- [ ] **Step 4: Verify randomize mode still works**

Set:

```text
randomize_each_run=true
```

Solve twice.

Expected:

```text
scene_state_json effective_seed changes
at least one sampled internal state usually changes
```

- [ ] **Step 5: Verify replay ignores randomness**

Copy current `scene_state_json` into `recorded_scene_state_json`.

Set:

```text
use_recorded_state=true
randomize_each_run=true
```

Solve twice.

Expected:

```text
placements and internal state labels match the recorded JSON
```

- [ ] **Step 6: Verify visual colors**

Connect:

```text
preview_geometry -> Custom Preview G
preview_color    -> Custom Preview M
```

Expected:

```text
Objects no longer all use the default GH preview color.
Colors should roughly follow object/layer/material colors from the source .3dm files.
```

Limitation:

```text
This is color/material hint preview, not guaranteed full Rhino render-material fidelity. Texture maps, procedural materials, and advanced render materials may need a later bake-based or DisplayMaterial-based path.
```

---

## Commit / Checkpoint

After verification:

```powershell
jj status
jj describe -m "Add cache and preview colors to GH scene sampler"
jj new
jj status
```

Expected final status:

```text
The working copy has no changes.
Parent commit has description: Add cache and preview colors to GH scene sampler
```

---

## Self-Review

- Spec coverage:
  - Faster GH recompute: covered by cache fields, `refresh_cache`, and cache notes.
  - Original-model visual preservation: covered by per-object color resolution and `preview_color` output.
  - GH-controllable workflow: covered by real `refresh_cache` input and `Custom Preview` wiring.
  - No baking requirement: preserved; all output remains GH preview data.
- Placeholder scan:
  - No open implementation placeholders. RhinoCommon enum/property mismatches are handled by compile-check instruction with fallback to layer color.
- Type consistency:
  - `preview_color` uses `DataTree<Color>`.
  - `FillPreviewTrees` receives `DataTree<GeometryBase>`, `DataTree<Color>`, `DataTree<string>`.
  - `PlacementResult` color lists align with geometry lists by index.
