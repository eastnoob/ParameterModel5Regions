# GH Block Instance Preview Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace material-poor GH geometry preview with Rhino document block instances that preserve each source `.3dm` model's object materials, bitmap textures, UVs, and original GROUP/VARIABLE relative placement.

**Architecture:** Keep `room/scene_sampler.cs` as the runtime GH sampler and keep its existing state selection, replay, JSON, and collision logic. Add a Rhino-document visual layer: for each source `.3dm`, create two sibling block definitions (`<model>::GROUP` and `<model>::VARIABLE`) using the source file's original WorldXY coordinate system as the shared block base; on each solve, clear a dedicated preview layer and insert/update block instances for the four selected models. GROUP instances receive only the scene placement transform, while VARIABLE instances receive placement plus the sampled VARIABLE action transform.

**Tech Stack:** Rhino 8, Grasshopper C# Script, RhinoCommon `InstanceDefinitionTable`, `InstanceObject`, `File3dm`, `ObjectAttributes`, `Layer`, `Material`, `Transform`, existing CSV state whitelist, existing geometry collision code.

---

## File Structure

- Modify: `room/scene_sampler.cs`
  - Add block preview inputs.
  - Add cached block definition bookkeeping.
  - Create or reuse GROUP/VARIABLE block definitions for each matched `.3dm`.
  - Clear and recreate Rhino document block instances on a dedicated preview layer.
  - Keep current `preview_geometry`, `preview_color`, and `model_ids` outputs as debug/proxy outputs.
- Modify via Rhino MCP: `gha/5points.gh`
  - Add real GH inputs/toggles for block instance preview.
  - Save the GH document after injection.
- Modify if needed: `AGENTS.md`
  - Record any RhinoCommon block-definition API details discovered during implementation.

## Core Decision

Do **not** bake exploded Brep/Mesh geometry. The visual result should be real Rhino block instances in a temporary layer:

```text
__SCENE_SAMPLER_BLOCK_PREVIEW__
```

This layer may be cleared and rebuilt on every solve when block preview is enabled. It is a controlled side effect of the GH sampler, not permanent output.

## Coordinate Rule

Each source `.3dm` already contains the intended relationship between GROUP and VARIABLE. Preserve this by building both block definitions with the same base point:

```csharp
Point3d.Origin
```

Do not use each part's own bounding-box center as a block base. That would destroy the original relative offset between GROUP and VARIABLE.

Runtime transform:

```text
GROUP instance    = T_model
VARIABLE instance = T_model * T_action
```

Where:

```text
T_model  = placement point translation * whole-model Z rotation
T_action = VARIABLE local XY move + VARIABLE local Z rotation around the original VARIABLE group center
```

The existing `BuildPlacementTransform(...)` and `BuildInternalVariableTransform(...)` already express these concepts for geometry; reuse their result instead of inventing another transform convention.

---

### Task 1: Add Block Preview Inputs And Defaults

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add constants**

Add near the existing constants:

```csharp
private const string DefaultBlockPreviewLayerName = "__SCENE_SAMPLER_BLOCK_PREVIEW__";
private const string GroupBlockSuffix = "::GROUP";
private const string VariableBlockSuffix = "::VARIABLE";
```

- [ ] **Step 2: Add RunScript inputs**

Change the `RunScript(...)` signature by adding these inputs after `refresh_cache` and before `run`:

```csharp
object block_preview_enabled,
object clear_block_preview,
string block_preview_layer_name,
```

The relevant signature section becomes:

```csharp
object refresh_cache,
object block_preview_enabled,
object clear_block_preview,
string block_preview_layer_name,
bool run,
```

Use `object` instead of `bool` for new toggle inputs because the current GH8 C# component may initially infer manually inserted script params as `object`.

- [ ] **Step 3: Resolve toggle values inside `RunScript`**

After resolving `refreshCache`, add:

```csharp
bool blockPreviewEnabled = ToBool(block_preview_enabled);
bool clearBlockPreview = ToBool(clear_block_preview);
string resolvedBlockPreviewLayer = ResolvePathOrDefault(block_preview_layer_name, DefaultBlockPreviewLayerName);
```

Note: `ResolvePathOrDefault` trims strings and is fine for layer-name fallback even though the name says path.

- [ ] **Step 4: Add block preview note when idle**

When `run=false`, keep existing behavior:

```csharp
notes = "run=false; sampler idle.";
```

Do not clear block instances when `run=false`. Clearing should only happen when `clear_block_preview=true` or when a running solve with block preview enabled rebuilds the preview layer.

---

### Task 2: Track Source Attributes For Block Definitions

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Extend `SourceGeometry` with original attributes**

Change:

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

to:

```csharp
private class SourceGeometry
{
    public GeometryBase Geometry;
    public ObjectAttributes Attributes;
    public string SourceLayer;
    public bool IsVariable;
    public Color PreviewColor;
    public string VisualSource;
}
```

- [ ] **Step 2: Store duplicated attributes in `LoadModels`**

Inside the object loop in `LoadModels`, before `SourceGeometry source = ...`, add:

```csharp
ObjectAttributes attributes = obj.Attributes == null ? new ObjectAttributes() : obj.Attributes.Duplicate();
```

Then add it to the initializer:

```csharp
Attributes = attributes,
```

- [ ] **Step 3: Add block definition names to `ModelGeometry`**

Change:

```csharp
private class ModelGeometry
{
    public ModelSpec Spec;
    public List<SourceGeometry> Group = new List<SourceGeometry>();
    public List<SourceGeometry> Variable = new List<SourceGeometry>();
}
```

to:

```csharp
private class ModelGeometry
{
    public ModelSpec Spec;
    public List<SourceGeometry> Group = new List<SourceGeometry>();
    public List<SourceGeometry> Variable = new List<SourceGeometry>();
    public string GroupBlockName;
    public string VariableBlockName;
}
```

The names will be assigned during block definition creation.

---

### Task 3: Add Rhino Document Layer And Block Helpers

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add preview layer helper**

Add:

```csharp
private int EnsureLayer(RhinoDoc doc, string layerName)
{
    int index = doc.Layers.FindByFullPath(layerName, -1);
    if (index >= 0)
        return index;

    Layer layer = new Layer();
    layer.Name = layerName;
    index = doc.Layers.Add(layer);
    if (index < 0)
        throw new InvalidOperationException("Failed to create preview layer: " + layerName);
    return index;
}
```

- [ ] **Step 2: Add preview layer clearing helper**

Add:

```csharp
private int ClearObjectsOnLayer(RhinoDoc doc, string layerName)
{
    RhinoObject[] existing = doc.Objects.FindByLayer(layerName);
    if (existing == null || existing.Length == 0)
        return 0;

    int deleted = 0;
    foreach (RhinoObject obj in existing)
    {
        if (obj != null && doc.Objects.Delete(obj.Id, true))
            deleted++;
    }
    return deleted;
}
```

- [ ] **Step 3: Add safe block name helper**

Add:

```csharp
private string BlockBaseName(ModelSpec spec)
{
    string name = Path.GetFileNameWithoutExtension(spec.FileName);
    foreach (char c in Path.GetInvalidFileNameChars())
        name = name.Replace(c, '_');
    return "SceneSampler::" + spec.ModelId + "::" + name;
}
```

- [ ] **Step 4: Add block definition lookup helper**

Add:

```csharp
private int FindInstanceDefinition(RhinoDoc doc, string name)
{
    InstanceDefinition definition = doc.InstanceDefinitions.Find(name, true);
    return definition == null ? -1 : definition.Index;
}
```

If RhinoCommon reports that `Find(string, bool)` is unavailable, inspect `InstanceDefinitionTable` methods and use the available equivalent. Record the exact API in `AGENTS.md`.

---

### Task 4: Create GROUP And VARIABLE Block Definitions

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add object preparation helper**

Add:

```csharp
private void PrepareBlockDefinitionData(
    List<SourceGeometry> sources,
    out GeometryBase[] geometries,
    out ObjectAttributes[] attributes)
{
    List<GeometryBase> geometryList = new List<GeometryBase>();
    List<ObjectAttributes> attributeList = new List<ObjectAttributes>();

    foreach (SourceGeometry source in sources)
    {
        if (source == null || source.Geometry == null)
            continue;

        GeometryBase geometry = source.Geometry.Duplicate();
        if (geometry == null)
            continue;

        ObjectAttributes attr = source.Attributes == null ? new ObjectAttributes() : source.Attributes.Duplicate();
        geometryList.Add(geometry);
        attributeList.Add(attr);
    }

    geometries = geometryList.ToArray();
    attributes = attributeList.ToArray();
}
```

- [ ] **Step 2: Add block definition creation helper**

Add:

```csharp
private int EnsureBlockDefinition(
    RhinoDoc doc,
    string name,
    List<SourceGeometry> sources,
    List<string> logs)
{
    int existing = FindInstanceDefinition(doc, name);
    if (existing >= 0)
        return existing;

    GeometryBase[] geometries;
    ObjectAttributes[] attributes;
    PrepareBlockDefinitionData(sources, out geometries, out attributes);
    if (geometries.Length == 0)
        throw new InvalidOperationException("Cannot create empty block definition: " + name);

    int index = doc.InstanceDefinitions.Add(
        name,
        "Scene sampler block definition generated from source .3dm",
        Point3d.Origin,
        geometries,
        attributes);

    if (index < 0)
        throw new InvalidOperationException("Failed to add block definition: " + name);

    logs.Add("block definition created: " + name + " objects=" + geometries.Length.ToString(CultureInfo.InvariantCulture));
    return index;
}
```

If this overload is unavailable, use the closest RhinoCommon overload that accepts geometry and attributes. Do not fall back to exploded bake.

- [ ] **Step 3: Add per-model definition helper**

Add:

```csharp
private void EnsureModelBlockDefinitions(RhinoDoc doc, Dictionary<string, ModelGeometry> models, List<string> logs)
{
    foreach (ModelGeometry model in models.Values)
    {
        string baseName = BlockBaseName(model.Spec);
        model.GroupBlockName = baseName + GroupBlockSuffix;
        model.VariableBlockName = baseName + VariableBlockSuffix;

        EnsureBlockDefinition(doc, model.GroupBlockName, model.Group, logs);
        EnsureBlockDefinition(doc, model.VariableBlockName, model.Variable, logs);
    }
}
```

---

### Task 5: Insert Current Scene Block Instances

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add block insertion helper**

Add:

```csharp
private Guid AddBlockInstance(
    RhinoDoc doc,
    string blockName,
    Transform transform,
    int layerIndex,
    string objectName)
{
    int definitionIndex = FindInstanceDefinition(doc, blockName);
    if (definitionIndex < 0)
        throw new InvalidOperationException("Block definition not found: " + blockName);

    ObjectAttributes attr = new ObjectAttributes();
    attr.LayerIndex = layerIndex;
    attr.Name = objectName;
    attr.MaterialSource = ObjectMaterialSource.MaterialFromParent;

    Guid id = doc.Objects.AddInstanceObject(definitionIndex, transform, attr);
    if (id == Guid.Empty)
        throw new InvalidOperationException("Failed to add block instance: " + blockName);

    return id;
}
```

- [ ] **Step 2: Add scene preview builder**

Add:

```csharp
private int RebuildBlockPreview(
    RhinoDoc doc,
    List<PlacementResult> results,
    Dictionary<string, ModelGeometry> models,
    string layerName,
    List<string> logs)
{
    int layerIndex = EnsureLayer(doc, layerName);
    int cleared = ClearObjectsOnLayer(doc, layerName);
    int inserted = 0;

    foreach (PlacementResult result in results)
    {
        ModelGeometry model;
        if (!models.TryGetValue(result.Placement.ModelId, out model))
            continue;

        Transform placementTransform = BuildPlacementTransform(result.Placement.Point, result.Placement.AngleDeg);
        Transform internalTransform = BuildInternalVariableTransform(model, result.State);
        Transform variableTransform = placementTransform * internalTransform;

        AddBlockInstance(
            doc,
            model.GroupBlockName,
            placementTransform,
            layerIndex,
            result.Placement.ModelId + "::GROUP");
        inserted++;

        AddBlockInstance(
            doc,
            model.VariableBlockName,
            variableTransform,
            layerIndex,
            result.Placement.ModelId + "::VARIABLE");
        inserted++;
    }

    doc.Views.Redraw();
    logs.Add("block preview layer=" + layerName + " cleared=" + cleared.ToString(CultureInfo.InvariantCulture) + " inserted=" + inserted.ToString(CultureInfo.InvariantCulture));
    return inserted;
}
```

- [ ] **Step 3: Call block preview after collision result is built**

After `FillPreviewTrees(...)`, add:

```csharp
if (clearBlockPreview && RhinoDocument != null)
{
    int cleared = ClearObjectsOnLayer(RhinoDocument, resolvedBlockPreviewLayer);
    logs.Add("block preview manually cleared: " + cleared.ToString(CultureInfo.InvariantCulture));
}

if (blockPreviewEnabled && RhinoDocument != null && results != null)
{
    EnsureModelBlockDefinitions(RhinoDocument, models, logs);
    RebuildBlockPreview(RhinoDocument, results, models, resolvedBlockPreviewLayer, logs);
}
```

Place this after `results` has been collision-resolved so failed intermediate attempts are not displayed.

- [ ] **Step 4: Guard against missing Rhino document**

If `blockPreviewEnabled=true` but `RhinoDocument == null`, add:

```csharp
logs.Add("block preview skipped: RhinoDocument is null.");
```

Do not fail the sampler just because the visual preview cannot be inserted.

---

### Task 6: GH Injection And Controls

**Files / Tools:**
- Modify active GH document through Rhino MCP.
- Modify: `gha/5points.gh`

- [ ] **Step 1: Inject updated script**

Use the verified Rhino 8 C# Script flow from `AGENTS.md`:

```text
Find component type: RhinoCodePluginGH.Components.CSharpComponent
Call SetSource(string) with full room/scene_sampler.cs
Call SetParametersFromScript()
Call VariableParameterMaintenance()
If needed, create ScriptVariableParam via CreateParameter(...)
Register with comp.Params.RegisterInputParam(...) / RegisterOutputParam(...)
Set tree outputs to GH_ParamAccess.tree
```

- [ ] **Step 2: Add real controls**

Add or connect:

```text
block_preview_enabled  Boolean Toggle, default true
clear_block_preview    Boolean Toggle, default false
block_preview_layer_name Panel, default "__SCENE_SAMPLER_BLOCK_PREVIEW__"
```

Keep existing controls:

```text
refresh_cache
run
randomize_each_run
use_recorded_state
recorded_scene_state_json
```

- [ ] **Step 3: Save GH document**

Use:

```csharp
var io = new GH_DocumentIO(doc);
io.SaveQuiet(doc.FilePath);
```

Do not use `GH_Document.Write(string, bool)`; that is not the correct Rhino 8 API.

---

### Task 7: Verification

**Files / Tools:**
- Rhino MCP slot.
- Active GH canvas.

- [ ] **Step 1: Compile verification**

Run a GH solve through MCP.

Expected:

```text
error_count=0
outputs include scene_state_json
notes contains cache=reused or cache=refreshed
```

- [ ] **Step 2: Block definition verification**

With:

```text
block_preview_enabled=true
run=true
```

Query Rhino document instance definitions.

Expected:

```text
10 definitions exist for 5 models:
SceneSampler::M01::<name>::GROUP
SceneSampler::M01::<name>::VARIABLE
...
SceneSampler::M05::<name>::GROUP
SceneSampler::M05::<name>::VARIABLE
```

- [ ] **Step 3: Block instance verification**

Query objects on:

```text
__SCENE_SAMPLER_BLOCK_PREVIEW__
```

Expected:

```text
8 InstanceObject objects exist
4 GROUP instances
4 VARIABLE instances
```

Because one of the five models and one of the five points are excluded per scene.

- [ ] **Step 4: Material/texture verification**

For at least one inserted block instance derived from a textured model, inspect nested definition objects.

Expected:

```text
At least one nested definition object material has a non-empty bitmap texture file path
Texture file path exists on disk
```

This proves the block-definition path can preserve texture references better than `preview_color`.

- [ ] **Step 5: Transform verification**

Change `angle_1_slider`.

Expected:

```text
scene_state_json angle_sliders[0] changes
preview layer is rebuilt
the same number of block instances remains
at least one instance transform changes
```

- [ ] **Step 6: Relative position verification**

Pick one model with both GROUP and VARIABLE visible.

Expected:

```text
When variable state is origin, GROUP and VARIABLE instances align exactly as in the source .3dm.
When variable state is non-origin, VARIABLE moves/rotates relative to GROUP according to state label.
```

Use visual inspection in Rhino viewport plus object transform printout.

---

### Task 8: Notes And Checkpoint

**Files:**
- Modify: `notes/variable-state-collision-layouttask-note.md` if a short user note is helpful.
- Modify: `AGENTS.md` only if implementation discovers new RhinoCommon API facts.

- [ ] **Step 1: Add concise note**

Append:

```markdown
## Block Instance Preview

The material-preserving preview path uses Rhino document block instances, not exploded baked geometry. Each source model becomes two sibling block definitions with the same WorldXY origin base point: `<model>::GROUP` and `<model>::VARIABLE`. The runtime preview layer `__SCENE_SAMPLER_BLOCK_PREVIEW__` is cleared and rebuilt on each enabled solve.
```

- [ ] **Step 2: Save change description**

Use jj:

```powershell
jj describe -m "Add block instance preview plan for material-preserving sampler"
jj status
```

Do not create a new change unless the user asks.

---

## Self-Review

- Spec coverage:
  - Preserves GROUP/VARIABLE relative location by shared WorldXY block base.
  - Avoids exploded geometry bake.
  - Uses real Rhino block instances for material and texture preservation.
  - Keeps existing random state, replay, collision, and JSON behavior.
  - Leaves screenshot/recording to the user's downstream generator.
- Placeholder scan:
  - No unresolved TODO/TBD sections.
  - RhinoCommon overload uncertainty is handled by explicit verification instructions and AGENTS.md update requirement.
- Type consistency:
  - New toggles are `object` inputs and use existing `ToBool(...)`.
  - Block names live on `ModelGeometry`.
  - Visual object insertion happens after `PlacementResult` generation and collision resolving.
