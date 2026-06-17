# Local Rhino BBox Asset Dimensions Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Measure each furniture GROUP / VARIABLE asset once from untransformed local Rhino geometry bbox in millimeters and emit those dimensions as `default_width/default_height` in the LayoutTask object asset library.

**Architecture:** `room/scene_sampler.cs` is the only place that reads the source `.3dm` geometry, so it owns local bbox measurement and model-level caching. `scene_state_json` carries the cached dimensions in a model/asset keyed object, and `room/protocol/FurnitureProtocolFormatter.cs` copies those values into `object_assets_json`; trial objects still never emit per-instance `width/height`.

**Tech Stack:** Rhino 8, Grasshopper GH8 C# Script, RhinoCommon `File3dm` / `GeometryBase.GetBoundingBox(true)`, `System.Text.Json`, project Pixi Python test runner.

---

## File Structure

- Modify `room/scene_sampler.cs`
  - Add per-model cached local dimensions to `ModelGeometry`.
  - Compute dimensions once inside `LoadModels()` after GROUP / VARIABLE source geometry is loaded.
  - Serialize dimensions into `scene_state_json.asset_dimensions`.
- Modify `room/protocol/FurnitureProtocolFormatter.cs`
  - Parse `scene_state_json.asset_dimensions`.
  - Write `default_width/default_height` only when Rhino-measured dimensions are available for the matching asset key.
  - Keep `objects[]` free of `width/height`.
- Modify `scripts/deploy_active_gh_scene_pipeline.cs`
  - Do not seed dimensions in `asset_config_json`; dimensions come from `scene_state_json`.
- Modify `scripts/deploy_protocol_formatters_to_gh.cs`
  - Same as above for the protocol-only deployment path.
- Modify `tests/test_protocol_initial_target_world_units.py`
  - Reverse the temporary “no default dimensions anywhere” assertion.
  - Assert formatter writes asset dimensions from scene state, not from asset config placeholders.
- Create `tests/test_scene_sampler_local_bbox_dimensions.py`
  - Source-level guard tests for local bbox caching and JSON shape.

---

### Task 1: Add Failing Tests For Local BBox Dimension Contract

**Files:**
- Create: `tests/test_scene_sampler_local_bbox_dimensions.py`
- Modify: `tests/test_protocol_initial_target_world_units.py`

- [ ] **Step 1: Create source-level scene sampler contract test**

Create `tests/test_scene_sampler_local_bbox_dimensions.py`:

```python
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class SceneSamplerLocalBBoxDimensionsTests(unittest.TestCase):
    def test_scene_sampler_caches_dimensions_from_local_source_geometry(self):
        source = (ROOT / "room" / "scene_sampler.cs").read_text(encoding="utf-8")

        self.assertIn("public double GroupWidth", source)
        self.assertIn("public double GroupHeight", source)
        self.assertIn("public double VariableWidth", source)
        self.assertIn("public double VariableHeight", source)
        self.assertIn("ComputeLocalLayerDimensions(model.Group)", source)
        self.assertIn("ComputeLocalLayerDimensions(model.Variable)", source)
        self.assertIn("Geometry.GetBoundingBox(true)", source)
        self.assertIn("local Rhino layer geometry bbox", source)

    def test_scene_state_json_exports_asset_dimensions_once_per_model(self):
        source = (ROOT / "room" / "scene_sampler.cs").read_text(encoding="utf-8")

        self.assertIn('"asset_dimensions"', source)
        self.assertIn('"group_asset"', source)
        self.assertIn('"variable_asset"', source)
        self.assertIn('"width"', source)
        self.assertIn('"height"', source)
        self.assertIn('"unit"', source)
        self.assertIn('"mm"', source)
        self.assertLess(source.index('"asset_dimensions"'), source.index('"placements"'))


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Update formatter test to expect Rhino-derived asset dimensions**

In `tests/test_protocol_initial_target_world_units.py`, replace the two assertions:

```python
self.assertNotIn("default_width", source)
self.assertNotIn("default_height", source)
```

with:

```python
self.assertIn("ReadAssetDimensions(sceneRoot)", source)
self.assertIn('["default_width"] = dims.Width', source)
self.assertIn('["default_height"] = dims.Height', source)
self.assertIn("local Rhino bbox dimensions", source)
```

Keep these assertions unchanged:

```python
self.assertNotIn('["width"] = defaultWidth', source)
self.assertNotIn('["height"] = defaultHeight', source)
```

- [ ] **Step 3: Run tests and verify they fail for the intended reason**

Run:

```powershell
pixi run python tests\test_scene_sampler_local_bbox_dimensions.py
pixi run python tests\test_protocol_initial_target_world_units.py
```

Expected:

- `test_scene_sampler_local_bbox_dimensions.py` fails because dimension fields/methods do not exist yet.
- `test_protocol_initial_target_world_units.py` fails because `FurnitureProtocolFormatter.cs` does not read/write scene-state dimensions yet.

- [ ] **Step 4: Commit failing tests**

```powershell
git add tests\test_scene_sampler_local_bbox_dimensions.py tests\test_protocol_initial_target_world_units.py
git commit -m "test: specify local rhino bbox asset dimensions"
```

---

### Task 2: Cache Local GROUP / VARIABLE Dimensions In SceneSampler

**Files:**
- Modify: `room/scene_sampler.cs`
- Test: `tests/test_scene_sampler_local_bbox_dimensions.py`

- [ ] **Step 1: Extend `ModelGeometry`**

In `room/scene_sampler.cs`, update `private class ModelGeometry`:

```csharp
private class ModelGeometry
{
    public ModelSpec Spec;
    public List<SourceGeometry> Group = new List<SourceGeometry>();
    public List<SourceGeometry> Variable = new List<SourceGeometry>();

    // Measured once from untransformed local Rhino layer geometry bbox, in model units (mm for this project).
    public double GroupWidth;
    public double GroupHeight;
    public double VariableWidth;
    public double VariableHeight;
}
```

- [ ] **Step 2: Add local bbox helper**

Add this helper near `GetVariableGroupCenter()`:

```csharp
private Size2d ComputeLocalLayerDimensions(List<SourceGeometry> sources)
{
    // IMPORTANT: this uses source geometry before point placement, model rotation,
    // train shift, or VARIABLE action transforms. Do not replace with world bbox.
    BoundingBox bbox = BoundingBox.Empty;
    foreach (SourceGeometry source in sources)
    {
        if (source == null || source.Geometry == null)
            continue;
        bbox.Union(source.Geometry.GetBoundingBox(true));
    }

    if (!bbox.IsValid)
        return new Size2d(0, 0);
    return new Size2d(Math.Max(0, bbox.Max.X - bbox.Min.X), Math.Max(0, bbox.Max.Y - bbox.Min.Y));
}

private struct Size2d
{
    public double Width;
    public double Height;

    public Size2d(double width, double height)
    {
        Width = width;
        Height = height;
    }
}
```

- [ ] **Step 3: Compute dimensions once in `LoadModels()`**

After all source objects have been added to `model.Group` / `model.Variable`, before logging:

```csharp
Size2d groupSize = ComputeLocalLayerDimensions(model.Group);
Size2d variableSize = ComputeLocalLayerDimensions(model.Variable);
model.GroupWidth = groupSize.Width;
model.GroupHeight = groupSize.Height;
model.VariableWidth = variableSize.Width;
model.VariableHeight = variableSize.Height;

logs.Add(spec.ModelId + " group=" + model.Group.Count +
         " variable=" + model.Variable.Count +
         " local_bbox_mm group=" + FormatSize(groupSize) +
         " variable=" + FormatSize(variableSize));
```

Add helper:

```csharp
private string FormatSize(Size2d size)
{
    return size.Width.ToString("0.###", CultureInfo.InvariantCulture) +
           "x" +
           size.Height.ToString("0.###", CultureInfo.InvariantCulture);
}
```

Remove or replace the old shorter `logs.Add(spec.ModelId + " group=..." )` line so logs do not duplicate.

- [ ] **Step 4: Run focused test**

```powershell
pixi run python tests\test_scene_sampler_local_bbox_dimensions.py
```

Expected: still fails because `asset_dimensions` JSON serialization has not been added.

---

### Task 3: Emit Asset Dimensions In `scene_state_json`

**Files:**
- Modify: `room/scene_sampler.cs`
- Test: `tests/test_scene_sampler_local_bbox_dimensions.py`

- [ ] **Step 1: Pass model cache into `BuildSceneStateJson()`**

Find the call that assigns `stateJson = BuildSceneStateJson(...)`. Add the `models` dictionary argument before `results`:

```csharp
string stateJson = BuildSceneStateJson(
    scene,
    models,
    results,
    randomSeed,
    effectiveSeed,
    randomizeEachRun,
    attemptsTotal,
    ok,
    note,
    collisionEnabled,
    collisionMode,
    anglesDeg,
    externalContextIncluded);
```

Update the method signature:

```csharp
private string BuildSceneStateJson(
    DecodedScene scene,
    Dictionary<string, ModelGeometry> models,
    List<PlacementResult> results,
    int randomSeed,
    int effectiveSeed,
    bool randomizeEachRun,
    int attemptsTotal,
    bool ok,
    string note,
    bool collisionEnabled,
    string collisionMode,
    double[] anglesDeg,
    bool externalContextIncluded)
```

- [ ] **Step 2: Add `asset_dimensions` before `placements`**

Inside `BuildSceneStateJson()`, after the `sliders` object and before `placements`, add:

```csharp
sb.Append("\"asset_dimensions\":{");
List<string> modelIds = models == null
    ? new List<string>()
    : models.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
for (int i = 0; i < modelIds.Count; i++)
{
    if (i > 0) sb.Append(",");
    string modelId = modelIds[i];
    ModelGeometry model = models[modelId];
    AppendString(sb, modelId); sb.Append(":{");
    AppendProp(sb, "group_asset", modelId.ToLowerInvariant() + "_group"); sb.Append(",");
    AppendProp(sb, "variable_asset", modelId.ToLowerInvariant() + "_variable"); sb.Append(",");
    sb.Append("\"group\":{");
    AppendProp(sb, "width", model.GroupWidth); sb.Append(",");
    AppendProp(sb, "height", model.GroupHeight); sb.Append(",");
    AppendProp(sb, "unit", "mm");
    sb.Append("},");
    sb.Append("\"variable\":{");
    AppendProp(sb, "width", model.VariableWidth); sb.Append(",");
    AppendProp(sb, "height", model.VariableHeight); sb.Append(",");
    AppendProp(sb, "unit", "mm");
    sb.Append("}");
    sb.Append("}");
}
sb.Append("},");
```

This JSON is model-level and stable across scene combinations; it must not depend on point assignment, angle slider, train shift, or action state.

- [ ] **Step 3: Run focused test**

```powershell
pixi run python tests\test_scene_sampler_local_bbox_dimensions.py
```

Expected: PASS.

- [ ] **Step 4: Commit scene sampler dimension cache**

```powershell
git add room\scene_sampler.cs tests\test_scene_sampler_local_bbox_dimensions.py
git commit -m "feat: cache local rhino bbox asset dimensions"
```

---

### Task 4: Write Rhino Dimensions Into Object Asset Library

**Files:**
- Modify: `room/protocol/FurnitureProtocolFormatter.cs`
- Test: `tests/test_protocol_initial_target_world_units.py`

- [ ] **Step 1: Add dimension DTO**

Inside `Script_Instance`, near other helper methods:

```csharp
private class AssetDimensions
{
    public double Width;
    public double Height;
}
```

- [ ] **Step 2: Read dimensions from scene state**

Add helper:

```csharp
private Dictionary<string, AssetDimensions> ReadAssetDimensions(JsonNode sceneRoot)
{
    Dictionary<string, AssetDimensions> dimensions = new Dictionary<string, AssetDimensions>(StringComparer.OrdinalIgnoreCase);
    JsonObject root = sceneRoot == null ? null : sceneRoot["asset_dimensions"] as JsonObject;
    if (root == null)
        return dimensions;

    foreach (KeyValuePair<string, JsonNode> pair in root)
    {
        JsonObject model = pair.Value as JsonObject;
        if (model == null)
            continue;

        AddAssetDimensions(dimensions, model, "group_asset", "group");
        AddAssetDimensions(dimensions, model, "variable_asset", "variable");
    }

    return dimensions;
}

private void AddAssetDimensions(Dictionary<string, AssetDimensions> dimensions, JsonObject model, string assetKeyName, string sectionName)
{
    string assetKey = GetString(model, assetKeyName, "");
    JsonObject section = model[sectionName] as JsonObject;
    if (string.IsNullOrWhiteSpace(assetKey) || section == null)
        return;

    double width = GetDouble(section, "width", 0.0);
    double height = GetDouble(section, "height", 0.0);
    if (width <= RhinoMath.ZeroTolerance || height <= RhinoMath.ZeroTolerance)
        return;

    dimensions[assetKey] = new AssetDimensions { Width = width, Height = height };
}
```

- [ ] **Step 3: Apply dimensions only to object asset library**

After parsing `sceneRoot`, add:

```csharp
Dictionary<string, AssetDimensions> assetDimensions = ReadAssetDimensions(sceneRoot);
```

When building `objectAssets[groupAsset]`, replace inline object construction with:

```csharp
JsonObject groupAssetJson = BuildObjectAsset(
    groupAsset,
    NormalizeAssetPath(GetString(model, "group_src", "assets/objects/" + groupAsset + ".svg")),
    anchor,
    assetDimensions);
objectAssets[groupAsset] = groupAssetJson;

JsonObject variableAssetJson = BuildObjectAsset(
    variableAsset,
    NormalizeAssetPath(GetString(model, "variable_src", "assets/objects/" + variableAsset + ".svg")),
    anchor,
    assetDimensions);
objectAssets[variableAsset] = variableAssetJson;
```

Add helper:

```csharp
private JsonObject BuildObjectAsset(string assetKey, string src, string anchor, Dictionary<string, AssetDimensions> assetDimensions)
{
    JsonObject asset = new JsonObject
    {
        ["type"] = "svg",
        ["src"] = src,
        ["anchor"] = anchor
    };

    AssetDimensions dims;
    if (assetDimensions != null && assetDimensions.TryGetValue(assetKey, out dims))
    {
        // These are local Rhino bbox dimensions measured once in scene_sampler.cs, in mm.
        asset["default_width"] = dims.Width;
        asset["default_height"] = dims.Height;
    }

    return asset;
}
```

- [ ] **Step 4: Run formatter test**

```powershell
pixi run python tests\test_protocol_initial_target_world_units.py
```

Expected: PASS.

- [ ] **Step 5: Commit formatter changes**

```powershell
git add room\protocol\FurnitureProtocolFormatter.cs tests\test_protocol_initial_target_world_units.py
git commit -m "feat: emit rhino bbox asset dimensions"
```

---

### Task 5: Keep Deployment Asset Config Dimension-Free

**Files:**
- Modify only if needed: `scripts/deploy_active_gh_scene_pipeline.cs`
- Modify only if needed: `scripts/deploy_protocol_formatters_to_gh.cs`
- Test: `tests/test_protocol_initial_target_world_units.py`

- [ ] **Step 1: Confirm deployment defaults still do not seed dimensions**

Run:

```powershell
rg -n "default_width|default_height" scripts\deploy_active_gh_scene_pipeline.cs scripts\deploy_protocol_formatters_to_gh.cs
```

Expected: no matches.

- [ ] **Step 2: If matches exist, remove only those asset config keys**

Use this JSON shape in both deployment scripts:

```csharp
""m01"":{""group_asset"":""m01_group"",""variable_asset"":""m01_variable"",""group_src"":""assets/objects/m01_group.svg"",""variable_src"":""assets/objects/m01_variable.svg"",""anchor"":""center""}
```

Do not add `default_width/default_height` to `asset_config_json`; they must come from `scene_state_json.asset_dimensions`.

- [ ] **Step 3: Run deployment guard test**

```powershell
pixi run python tests\test_protocol_initial_target_world_units.py
```

Expected: PASS.

---

### Task 6: Deploy Updated GH C# Components Via RhinoMCP

**Files:**
- Source: `room/scene_sampler.cs`
- Source: `room/protocol/FurnitureProtocolFormatter.cs`
- Target GH file: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh`

- [ ] **Step 1: Confirm RhinoMCP slot**

Use `mcp__rhino.list_slots`.

Expected: a Rhino 8 slot such as `aardvark` is available. If none exists, start Rhino 8 with:

```powershell
D:\PROSW\Rhino 8\System\Rhino.exe /nosplash /runscript="_McpStart _Enter"
```

- [ ] **Step 2: Set source on `SceneSampler` and `FurnitureProtocolFormatter`**

Use RhinoMCP `run_csharp` to:

1. Find active GH document at `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh`.
2. Find components by nickname:
   - `SceneSampler`
   - `FurnitureProtocolFormatter`
3. Call public `SetSource(string)` with the matching checked-in source file.
4. Call `SetParametersFromScript()` and `VariableParameterMaintenance()`.
5. Do not clear or rearrange the canvas.

Use this C# pattern for each component:

```csharp
var comp = gh.Objects.OfType<IGH_Component>().FirstOrDefault(c => c.NickName == "SceneSampler");
var source = File.ReadAllText(@"D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_sampler.cs");
var setSource = comp.GetType().GetMethod("SetSource", BindingFlags.Public | BindingFlags.Instance, null, new Type[] { typeof(string) }, null);
setSource.Invoke(comp, new object[] { source });
comp.GetType().GetMethod("SetParametersFromScript", BindingFlags.Public | BindingFlags.Instance)?.Invoke(comp, null);
comp.GetType().GetMethod("VariableParameterMaintenance", BindingFlags.Public | BindingFlags.Instance)?.Invoke(comp, null);
comp.ExpireSolution(true);
```

- [ ] **Step 3: Solve and save**

After both components are updated:

```csharp
gh.NewSolution(false);
var io = new GH_DocumentIO(gh);
Console.WriteLine("saved=" + io.SaveQuiet(gh.FilePath));
```

Expected: `saved=True`.

- [ ] **Step 4: Verify GH runtime status**

Use RhinoMCP `run_csharp` to print:

```csharp
Console.WriteLine("SceneSampler errors=" + sceneSampler.RuntimeMessages(GH_RuntimeMessageLevel.Error).Count());
Console.WriteLine("SceneSampler warnings=" + sceneSampler.RuntimeMessages(GH_RuntimeMessageLevel.Warning).Count());
Console.WriteLine("FurnitureProtocolFormatter errors=" + furniture.RuntimeMessages(GH_RuntimeMessageLevel.Error).Count());
Console.WriteLine("FurnitureProtocolFormatter warnings=" + furniture.RuntimeMessages(GH_RuntimeMessageLevel.Warning).Count());
```

Expected:

```text
SceneSampler errors=0
FurnitureProtocolFormatter errors=0
```

Warnings should be reviewed; do not ignore warnings that mention missing `asset_dimensions`, parse errors, or invalid bbox dimensions.

---

### Task 7: Full Verification

**Files:**
- All modified files

- [ ] **Step 1: Run all focused tests**

```powershell
pixi run python tests\test_scene_sampler_local_bbox_dimensions.py
pixi run python tests\test_protocol_initial_target_world_units.py
pixi run python tests\test_assemble_protocol_from_sg_export.py
pixi run python -m py_compile scripts\assemble_protocol_batch_from_stimuli_csv.py tests\test_scene_sampler_local_bbox_dimensions.py tests\test_protocol_initial_target_world_units.py tests\test_assemble_protocol_from_sg_export.py
```

Expected:

- All unittest files report `OK`.
- `py_compile` exits 0.

- [ ] **Step 2: Check source invariants**

```powershell
rg -n '"width" =|\"width\"\\]|\"height\"\\]' room\protocol\FurnitureProtocolFormatter.cs
rg -n "default_width|default_height" room\protocol\FurnitureProtocolFormatter.cs
rg -n "default_width|default_height" scripts\deploy_active_gh_scene_pipeline.cs scripts\deploy_protocol_formatters_to_gh.cs
```

Expected:

- `FurnitureProtocolFormatter.cs` contains `default_width/default_height`.
- `FurnitureProtocolFormatter.cs` does not contain object-instance width/height assignment.
- Deployment scripts do not contain `default_width/default_height`.

- [ ] **Step 3: Optional sample export sanity check**

If a fresh StimuliGenerator row is available, inspect `metric_trial_protocol_json` and `metric_object_assets_json`:

- `trial.objects[]` has no `width` / `height`.
- `object_assets_json.objects.*` has `default_width/default_height` from Rhino local bbox.
- Values remain the same when angle sliders or train shift slider change.

- [ ] **Step 4: Commit verification state**

```powershell
git add room\scene_sampler.cs room\protocol\FurnitureProtocolFormatter.cs tests\test_scene_sampler_local_bbox_dimensions.py tests\test_protocol_initial_target_world_units.py
git commit -m "test: verify local bbox asset dimensions pipeline"
```

---

## Self-Review

- Spec coverage: The plan implements one-time local Rhino bbox measurement, caches it in `ModelGeometry`, exports it in `scene_state_json`, and writes asset-level `default_width/default_height` without adding object-instance dimensions.
- Placeholder scan: No unresolved placeholder markers remain.
- Type consistency: The plan consistently uses `asset_dimensions`, `group_asset`, `variable_asset`, `group.width/height`, `variable.width/height`, `AssetDimensions.Width/Height`, and `default_width/default_height`.
- Important invariant: all bbox calculations use source geometry before placement, rotation, train shift, or VARIABLE action transforms.
