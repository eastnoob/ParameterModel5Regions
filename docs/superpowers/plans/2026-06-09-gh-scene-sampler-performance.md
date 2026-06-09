# GH Scene Sampler Performance Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the Grasshopper scene sampler responsive while dragging controls by adding live-preview collision controls and updating block preview instances in place.

**Architecture:** Keep the existing single-file GH C# sampler in `room/scene_sampler.cs`. Add two runtime controls, `collision_enabled` and `collision_mode`, so live interaction can use no collision or fast bounding-box collision while final generation can use the current exact collision path. Optimize Rhino document preview by reusing existing block instances on the preview layer when the same model/block slots are still present, updating their transforms instead of deleting and reinserting all eight objects each solve.

**Tech Stack:** Rhino 8, Grasshopper 8 C# Script component, RhinoCommon, Rhino MCP for GH source injection and verification, jj for change management.

---

## File Structure

- Modify `room/scene_sampler.cs`: add runtime controls, collision mode routing, bbox-only collision path, block preview update path, and JSON/notes reporting.
- Modify `gha/5points.gh`: inject the updated C# source and add visible controls for `collision_enabled` and `collision_mode`.
- Modify `notes/variable-state-collision-layouttask-note.md`: record the performance controls and recommended live/final settings.
- Do not modify `scripts/prepare_model_blocks.py`: block definition creation remains a separate preprocessing step.

---

### Task 1: Add Collision Runtime Controls

**Files:**
- Modify: `room/scene_sampler.cs`
- Modify: `gha/5points.gh`

- [ ] **Step 1: Update `RunScript` signature**

In `room/scene_sampler.cs`, add two inputs immediately after `external_context` and before `randomize_each_run`:

```csharp
List<GeometryBase> external_context,
object collision_enabled,
object collision_mode,
bool randomize_each_run,
```

Inside `RunScript`, parse them near the existing `refreshCache` / `blockPreviewEnabled` block:

```csharp
bool collisionEnabled = ToBoolDefault(collision_enabled, true);
string resolvedCollisionMode = NormalizeCollisionMode(ToText(collision_mode));
```

- [ ] **Step 2: Add helper methods**

Add these helpers near `ToBool(...)`:

```csharp
private bool ToBoolDefault(object value, bool fallback)
{
    if (value == null)
        return fallback;
    string text = value.ToString();
    if (string.IsNullOrWhiteSpace(text))
        return fallback;
    if (value is bool)
        return (bool)value;

    bool parsed;
    if (bool.TryParse(text, out parsed))
        return parsed;

    int intValue;
    if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue))
        return intValue != 0;

    return fallback;
}

private string NormalizeCollisionMode(string value)
{
    string mode = string.IsNullOrWhiteSpace(value) ? "bbox_fast" : value.Trim().ToLowerInvariant();
    if (mode == "bbox" || mode == "fast")
        return "bbox_fast";
    if (mode == "exact")
        return "exact";
    return "bbox_fast";
}
```

- [ ] **Step 3: Thread controls into scene resolution**

Change the `ResolveSceneByResampling(...)` call from:

```csharp
ok = ResolveSceneByResampling(
    results,
    statesByFile,
    models,
    context,
    effectiveSeed,
    maxModelAttempts,
    maxSceneAttempts,
    out attemptsTotal,
    out resolveNotes);
```

to:

```csharp
ok = ResolveSceneByResampling(
    results,
    statesByFile,
    models,
    context,
    collisionEnabled,
    resolvedCollisionMode,
    effectiveSeed,
    maxModelAttempts,
    maxSceneAttempts,
    out attemptsTotal,
    out resolveNotes);
```

- [ ] **Step 4: Add controls to GH canvas**

Using Rhino MCP, update `gha/5points.gh` so the C# component has:

```text
collision_enabled:item
collision_mode:item
```

Add visible sources:

```text
collision_enabled panel/toggle: true
collision_mode panel: bbox_fast
```

Expected after injection:

```text
inputs include collision_enabled:item:src1
inputs include collision_mode:item:src1
```

---

### Task 2: Implement Collision Modes

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Update `ResolveSceneByResampling` signature**

Change the method signature from:

```csharp
private bool ResolveSceneByResampling(
    List<PlacementResult> results,
    Dictionary<string, List<InternalState>> statesByFile,
    Dictionary<string, ModelGeometry> models,
    List<GeometryBase> externalContext,
    int seed,
    int maxAttemptsPerModel,
    int maxAttemptsPerScene,
    out int attemptsTotal,
    out string notes)
```

to:

```csharp
private bool ResolveSceneByResampling(
    List<PlacementResult> results,
    Dictionary<string, List<InternalState>> statesByFile,
    Dictionary<string, ModelGeometry> models,
    List<GeometryBase> externalContext,
    bool collisionEnabled,
    string collisionMode,
    int seed,
    int maxAttemptsPerModel,
    int maxAttemptsPerScene,
    out int attemptsTotal,
    out string notes)
```

- [ ] **Step 2: Fast-path when collision is disabled**

At the top of `ResolveSceneByResampling`, after validating `results`, add:

```csharp
if (!collisionEnabled)
{
    foreach (PlacementResult result in results)
    {
        result.Passed = true;
        result.Notes = "";
    }
    attemptsTotal = results.Sum(r => r.Attempts);
    notes = "collision disabled; attempts_total=" + attemptsTotal.ToString(CultureInfo.InvariantCulture);
    return true;
}
```

- [ ] **Step 3: Pass collision mode into collision checks**

Change:

```csharp
if (SceneHasCollisionForModel(results[i], results, externalContext, tolerance, out collisionNote))
```

to:

```csharp
if (SceneHasCollisionForModel(results[i], results, externalContext, tolerance, collisionMode, out collisionNote))
```

- [ ] **Step 4: Update `SceneHasCollisionForModel` signature**

Change:

```csharp
private bool SceneHasCollisionForModel(PlacementResult target, List<PlacementResult> allResults, List<GeometryBase> externalContext, double tolerance, out string collisionNote)
```

to:

```csharp
private bool SceneHasCollisionForModel(PlacementResult target, List<PlacementResult> allResults, List<GeometryBase> externalContext, double tolerance, string collisionMode, out string collisionNote)
```

- [ ] **Step 5: Add bbox-only behavior**

Inside the nested bbox loop in `SceneHasCollisionForModel`, replace:

```csharp
string method;
if (GeometryCollides(variable, other.Item1, tolerance, out method))
{
    collisionNote = target.Placement.ModelId + " VARIABLE collision with " + other.Item2 + " via " + method;
    return true;
}
```

with:

```csharp
if (collisionMode == "bbox_fast")
{
    collisionNote = target.Placement.ModelId + " VARIABLE bbox overlap with " + other.Item2;
    return true;
}

string method;
if (GeometryCollides(variable, other.Item1, tolerance, out method))
{
    collisionNote = target.Placement.ModelId + " VARIABLE collision with " + other.Item2 + " via " + method;
    return true;
}
```

- [ ] **Step 6: Include collision settings in JSON**

Update `BuildSceneStateJson(...)` signature to accept:

```csharp
bool collisionEnabled,
string collisionMode,
```

In the `"collision"` JSON object, replace:

```csharp
AppendProp(sb, "checked", true); sb.Append(",");
AppendProp(sb, "mode", "variable_vs_all_other"); sb.Append(",");
```

with:

```csharp
AppendProp(sb, "checked", collisionEnabled); sb.Append(",");
AppendProp(sb, "mode", collisionMode); sb.Append(",");
```

The `BuildSceneStateJson(...)` call in `RunScript` must pass:

```csharp
collisionEnabled,
resolvedCollisionMode,
```

---

### Task 3: Update Block Preview In Place

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add preview object naming helpers**

Add these helpers near the block preview methods:

```csharp
private string PreviewObjectName(PlacementResult result, string kind)
{
    return BlockPrefix + "::PREVIEW::S" +
           result.Placement.Slot.ToString("00", CultureInfo.InvariantCulture) +
           "::" + result.Placement.ModelId + "::" + kind;
}

private InstanceObject FindPreviewInstance(RhinoDoc doc, string layerName, string objectName)
{
    foreach (RhinoObject obj in doc.Objects)
    {
        if (obj == null || obj.Attributes == null)
            continue;
        if (obj.ObjectType != ObjectType.InstanceReference)
            continue;
        if (!string.Equals(obj.Attributes.Name, objectName, StringComparison.Ordinal))
            continue;
        int layerIndex = obj.Attributes.LayerIndex;
        if (layerIndex < 0 || layerIndex >= doc.Layers.Count)
            continue;
        if (!string.Equals(doc.Layers[layerIndex].FullPath, layerName, StringComparison.Ordinal))
            continue;
        return obj as InstanceObject;
    }
    return null;
}
```

- [ ] **Step 2: Replace always-clear behavior in `RebuildBlockPreview`**

Change the start of `RebuildBlockPreview` from:

```csharp
int cleared = ClearObjectsOnLayer(doc, layerName);
int inserted = 0;
```

to:

```csharp
int updated = 0;
int inserted = 0;
int deleted = 0;
HashSet<Guid> keepIds = new HashSet<Guid>();
```

Add `using System.Collections.Generic;` already exists, so no new using is needed.

- [ ] **Step 3: Update or insert each GROUP / VARIABLE preview instance**

In the loop where GROUP and VARIABLE instances are inserted, replace direct `doc.Objects.AddInstanceObject(...)` calls with:

```csharp
string groupName = PreviewObjectName(result, "GROUP");
if (UpsertPreviewInstance(doc, layerIndex, groupName, groupDef.Index, result.PlacementTransform, keepIds))
    inserted++;
else
    updated++;

string variableName = PreviewObjectName(result, "VARIABLE");
Transform variableTransform = result.PlacementTransform * result.InternalVariableTransform;
if (UpsertPreviewInstance(doc, layerIndex, variableName, variableDef.Index, variableTransform, keepIds))
    inserted++;
else
    updated++;
```

Add this helper:

```csharp
private bool UpsertPreviewInstance(RhinoDoc doc, int layerIndex, string objectName, int definitionIndex, Transform transform, HashSet<Guid> keepIds)
{
    string layerName = doc.Layers[layerIndex].FullPath;
    InstanceObject existing = FindPreviewInstance(doc, layerName, objectName);
    if (existing != null && existing.InstanceDefinition != null && existing.InstanceDefinition.Index == definitionIndex)
    {
        Transform delta = transform * Transform.TryGetInverse(existing.InstanceXform, out Transform inverse) ? Transform.Identity : Transform.Identity;
        doc.Objects.Transform(existing.Id, transform * InverseOrIdentity(existing.InstanceXform), true);
        keepIds.Add(existing.Id);
        return false;
    }

    if (existing != null)
        doc.Objects.Delete(existing.Id, true);

    ObjectAttributes attributes = new ObjectAttributes();
    attributes.LayerIndex = layerIndex;
    attributes.Name = objectName;
    Guid id = doc.Objects.AddInstanceObject(definitionIndex, transform, attributes);
    if (id != Guid.Empty)
        keepIds.Add(id);
    return true;
}
```

Because C# expression syntax around `Transform.TryGetInverse` is easy to get wrong, implement the inverse helper separately:

```csharp
private Transform InverseOrIdentity(Transform transform)
{
    Transform inverse;
    if (transform.TryGetInverse(out inverse))
        return inverse;
    return Transform.Identity;
}
```

Then the transform update line must be:

```csharp
doc.Objects.Transform(existing.Id, transform * InverseOrIdentity(existing.InstanceXform), true);
```

- [ ] **Step 4: Delete stale preview instances**

After all expected instances are upserted, delete instance objects on the preview layer not in `keepIds`:

```csharp
foreach (RhinoObject obj in doc.Objects.ToList())
{
    if (obj == null || obj.Attributes == null)
        continue;
    int objLayer = obj.Attributes.LayerIndex;
    if (objLayer < 0 || objLayer >= doc.Layers.Count)
        continue;
    if (!string.Equals(doc.Layers[objLayer].FullPath, layerName, StringComparison.Ordinal))
        continue;
    if (obj.ObjectType != ObjectType.InstanceReference)
        continue;
    if (keepIds.Contains(obj.Id))
        continue;

    if (doc.Objects.Delete(obj.Id, true))
        deleted++;
}
```

- [ ] **Step 5: Update preview notes**

Replace the old log line:

```csharp
logs.Add("block preview layer=" + layerName + " cleared=" + cleared.ToString(CultureInfo.InvariantCulture) + " inserted=" + inserted.ToString(CultureInfo.InvariantCulture));
```

with:

```csharp
logs.Add("block preview layer=" + layerName +
         " updated=" + updated.ToString(CultureInfo.InvariantCulture) +
         " inserted=" + inserted.ToString(CultureInfo.InvariantCulture) +
         " deleted=" + deleted.ToString(CultureInfo.InvariantCulture));
```

---

### Task 4: Update GH Definition And Notes

**Files:**
- Modify: `gha/5points.gh`
- Modify: `notes/variable-state-collision-layouttask-note.md`

- [ ] **Step 1: Inject source into GH**

Use Rhino MCP on slot `aardvark`:

```csharp
string source = File.ReadAllText(@"D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_sampler.cs");
setSource.Invoke(comp, new object[] { source });
```

Ensure the C# component inputs include:

```text
collision_enabled:item:src1
collision_mode:item:src1
```

- [ ] **Step 2: Add visible GH controls**

Add a boolean toggle or panel named:

```text
collision_enabled
```

with default:

```text
true
```

Add a panel named:

```text
collision_mode
```

with default:

```text
bbox_fast
```

- [ ] **Step 3: Update notes**

In `notes/variable-state-collision-layouttask-note.md`, add:

```markdown
### Performance Controls

- `collision_enabled=false`: fastest live preview; skips scene-level collision retries.
- `collision_enabled=true`, `collision_mode=bbox_fast`: live collision guard using bounding boxes only.
- `collision_enabled=true`, `collision_mode=exact`: slower final validation using Brep/Mesh/Curve checks.
- Block preview now reuses existing Rhino instance objects when possible, updating transforms instead of deleting and reinserting every solve.
```

---

### Task 5: Verification

**Files / Tools:**
- Rhino MCP slot `aardvark`
- Active GH file `D:\PROJECTS\RhinoGH\ParameterModel5Regions\gha\5points.gh`

- [ ] **Step 1: Verify default live mode**

Run a GH solve through MCP and print:

```text
errors
warnings
passed
notes
preview_geometry_count
block_instances
scene_state_json collision section
```

Expected:

```text
errors=0
warnings=0
passed=True
preview_geometry_count=0
block_instances=8
notes contains collision mode bbox_fast or collision disabled/exact depending controls
```

- [ ] **Step 2: Verify `collision_enabled=false`**

Set the visible `collision_enabled` source to false through MCP, solve, and inspect `notes`.

Expected:

```text
errors=0
passed=True
notes contains collision disabled
scene_state_json contains "checked":false
```

- [ ] **Step 3: Verify `collision_mode=exact`**

Set `collision_enabled=true`, `collision_mode=exact`, solve, and inspect `notes`.

Expected:

```text
errors=0
scene_state_json contains "mode":"exact"
```

Runtime may be slower than `bbox_fast`; that is expected.

- [ ] **Step 4: Verify block preview update path**

Run two consecutive solves without changing selected models enough to require replacement.

Expected first or later solve:

```text
block preview layer=__SCENE_SAMPLER_BLOCK_PREVIEW__ updated=8 inserted=0 deleted=0
```

If model selection changes through `missing_model_slider` or `permutation_slider`, inserted/deleted counts may be nonzero.

- [ ] **Step 5: Verify angle pipeline still works**

Set `angle_divisor_slider=8`, solve, and inspect JSON.

Expected:

```text
"angles_deg":[45,45,45,45]
```

Restore `angle_divisor_slider=12` after verification.

---

## Self-Review

- Spec coverage: plan covers live collision off, bbox/exact modes, block preview transform updates, GH controls, notes, and verification.
- Placeholder scan: no TBD/TODO placeholders remain.
- Type consistency: `collision_enabled` and `collision_mode` are `object` GH inputs parsed by helper methods; `collisionMode` is a normalized string passed through collision and JSON functions.
