# GH Scene Sampler Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a Grasshopper-controllable scene sampler that places 4 of 5 `.3dm` furniture models on 4 of 5 points, samples each selected model's passed internal `VARIABLE` state, rejects colliding samples, and outputs preview geometry plus a reusable `scene_state_json`.

**Architecture:** Use the existing preprocessing CSV as the internal state source, then add one GH C# script for runtime sampling. The GH script decodes sliders, reads the 3dm models into model-scoped branches, applies placement and internal variable transforms, checks collision against all other geometry plus external context, and emits a compact reusable state object. The first version stays in-memory for GH preview; material fidelity can be tested after implementation.

**Tech Stack:** Rhino 8, Grasshopper C# Script, RhinoCommon `File3dm`, `GeometryBase`, `Brep`, `Mesh`, `Curve`, `RTree`, CSV parsing with .NET APIs, JSON via `System.Text.Json` if available or manual JSON string building if the GH runtime blocks it.

---

## File Structure

- Existing source: `scripts/batch_variable_state_collision_layouttask_csv.py`
  - Produces `fufurniture_group/variable_state_collision_layouttask_style.csv`.
  - No changes required for the first scene sampler.
- Create: `room/scene_sampler.cs`
  - GH C# script source to paste into a C# Script component.
  - Owns slider decoding, model loading, internal state sampling, transforms, collision checks, preview outputs, and `scene_state_json`.
- Optional after first pass: `notes/scene-sampler-usage.md`
  - Short user-facing mapping of GH inputs/outputs if the script becomes stable.

## GH Component Inputs

The first version should use these inputs:

```csharp
List<Point3d> points;                  // 5 target placement points, P01-P05 by index
int empty_point_slider;                // 1-5
int missing_model_slider;              // 1-5
int permutation_slider;                // 1-24
int angle_1_slider;                    // 1-12
int angle_2_slider;                    // 1-12
int angle_3_slider;                    // 1-12
int angle_4_slider;                    // 1-12
int random_seed_slider;                // any integer
int max_attempts_per_model;            // default 50 if <= 0
int max_attempts_per_scene;            // default 100 if <= 0
List<GeometryBase> external_context;   // optional obstacles from user/GH
bool use_recorded_state;               // false = sample; true = replay
string recorded_scene_state_json;      // required only when replaying
bool run;                              // prevents expensive recompute when false
```

## GH Component Outputs

The first version should output:

```csharp
object preview_geometry;  // DataTree<GeometryBase>, final scene geometry
object model_ids;         // DataTree<string>, same paths/counts as preview geometry where practical
bool passed;
string notes;
string scene_state_json;
```

## Shared Constants

Use these constants inside `room/scene_sampler.cs`:

```csharp
const string ModelFolder = @"D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group";
const string StateCsvPath = @"D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group\variable_state_collision_layouttask_style.csv";
const double MoveUnit = 500.0;
const double RotationStepDegrees = 45.0;
const string VariableLayerName = "VARIABLE";
```

Model table for first version:

```csharp
M01 -> armchairAndTeatable.3dm
M02 -> bedsideTable3.3dm
M03 -> dining tablle.3dm
M04 -> shortBookcase.3dm
M05 -> sofaAndTeatable.3dm
```

---

### Task 1: Add Pure Slider Decode Logic

**Files:**
- Create: `room/scene_sampler.cs`

- [ ] **Step 1: Create the GH script skeleton**

Add `room/scene_sampler.cs` with a standard `GH_ScriptInstance` structure. The `RunScript` signature should include the inputs and outputs listed above.

```csharp
// Grasshopper Script Instance
#region Usings
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Rhino;
using Rhino.Geometry;
using Rhino.FileIO;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
#endregion

public class Script_Instance : GH_ScriptInstance
{
    private void RunScript(
        List<Point3d> points,
        int empty_point_slider,
        int missing_model_slider,
        int permutation_slider,
        int angle_1_slider,
        int angle_2_slider,
        int angle_3_slider,
        int angle_4_slider,
        int random_seed_slider,
        int max_attempts_per_model,
        int max_attempts_per_scene,
        List<GeometryBase> external_context,
        bool use_recorded_state,
        string recorded_scene_state_json,
        bool run,
        ref object preview_geometry,
        ref object model_ids,
        ref object passed,
        ref object notes,
        ref object scene_state_json)
    {
        preview_geometry = new DataTree<GeometryBase>();
        model_ids = new DataTree<string>();
        passed = false;
        notes = "not implemented";
        scene_state_json = "";
    }
}
```

- [ ] **Step 2: Run the GH component with `run=false`**

Expected: the component compiles and outputs `passed=false`, `notes="not implemented"`, and no preview geometry.

- [ ] **Step 3: Add model and scene descriptor classes**

Add these nested classes inside `Script_Instance`:

```csharp
private class ModelSpec
{
    public string ModelId;
    public string FileName;
    public string FilePath;
}

private class PlacementSpec
{
    public int Slot;
    public string PointId;
    public int PointIndex;
    public string ModelId;
    public string FileName;
    public int AngleSlider;
    public double AngleDeg;
}

private class DecodedScene
{
    public string EmptyPointId;
    public int EmptyPointIndex;
    public string MissingModelId;
    public List<PlacementSpec> Placements = new List<PlacementSpec>();
}
```

- [ ] **Step 4: Add pure decode helpers**

Implement:

```csharp
private List<ModelSpec> BuildModelSpecs()
private int ClampIndexSlider(int value, int min, int max)
private double AngleFromSlider(int value)
private List<int[]> BuildPermutations4()
private DecodedScene DecodeScene(List<Point3d> points, int emptySlider, int missingSlider, int permutationSlider, int[] angleSliders)
```

Rules:

```text
empty_point_slider 1-5 -> P01-P05
missing_model_slider 1-5 -> M01-M05
angle slider 1 -> 0°, 12 -> 330°
permutation_slider 1-24 chooses one of the 24 permutations of the 4 selected models over the 4 non-empty points
```

- [ ] **Step 5: Manually verify decode output through `notes`**

Temporarily set `notes` to a readable decode summary:

```text
empty=P05 missing=M02 placements=M01@P01:0|M03@P02:90|M04@P03:180|M05@P04:270
```

Expected: changing sliders changes only the appropriate fields.

---

### Task 2: Read Internal Passed States CSV

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add internal state record class**

```csharp
private class InternalState
{
    public string FileName;
    public string StateLabel;
    public int XSteps;
    public int YSteps;
    public int RotationStepsLayoutTask;
    public string FinalStateJson;
}
```

- [ ] **Step 2: Add a small CSV parser**

Implement:

```csharp
private List<string> ParseCsvLine(string line)
private Dictionary<string, List<InternalState>> LoadPassedStatesByFile(string csvPath)
```

Required behavior:

- Read header row.
- Find columns by name:
  - `file_name`
  - `state_label`
  - `x_steps`
  - `y_steps`
  - `rotation_steps`
  - `final_state_json`
  - `passed`
- Keep rows where `passed` equals `True` or `true`.
- Key dictionary by `file_name`.

- [ ] **Step 3: Verify state counts in GH notes**

When `run=true`, set notes to include state counts:

```text
armchairAndTeatable.3dm=71; bedsideTable3.3dm=83; ...
```

Expected with latest CSV:

```text
total states = 335 passed states across all files
```

---

### Task 3: Load 3dm Models Into Model-Scoped Geometry

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add model geometry classes**

```csharp
private class SourceGeometry
{
    public GeometryBase Geometry;
    public string SourceLayer;
    public bool IsVariable;
}

private class ModelGeometry
{
    public ModelSpec Spec;
    public List<SourceGeometry> Group = new List<SourceGeometry>();
    public List<SourceGeometry> Variable = new List<SourceGeometry>();
}
```

- [ ] **Step 2: Implement model loading**

Implement:

```csharp
private Dictionary<string, ModelGeometry> LoadModels(List<ModelSpec> specs)
```

Behavior:

- `File3dm.Read(spec.FilePath)`.
- Find layer where `Name.Equals("VARIABLE", StringComparison.OrdinalIgnoreCase)`.
- Duplicate each object's geometry.
- If its layer index is the VARIABLE layer, add to `Variable`; otherwise add to `Group`.
- Preserve model ownership by storing under `model_id`, not by global layer name.

- [ ] **Step 3: Verify model geometry counts**

Set notes to include:

```text
M01 group=29 variable=1; M04 group=804 variable=402
```

Expected counts can differ slightly if curves are included, but no model should have zero variable geometry.

---

### Task 4: Apply Placement and Internal State Transforms

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add transform helpers**

Implement:

```csharp
private Point3d GetModelAnchor(ModelGeometry model)
private Transform BuildPlacementTransform(Point3d targetPoint, double angleDeg)
private Transform BuildInternalVariableTransform(ModelGeometry model, InternalState state)
private GeometryBase DuplicateTransformed(GeometryBase geometry, Transform transform)
```

Rules:

- Anchor is the model source world origin for first version: `Point3d.Origin`.
- Placement transform means rotate around source origin by `angleDeg`, then translate source origin to target point.
- Internal variable transform uses state CSV:
  - `x_steps * 500`
  - `y_steps * 500`
  - `rotation_steps` must be converted back from LayoutTask convention:

```text
Rhino CCW internal steps = -state.RotationStepsLayoutTask
```

- Rotate internal VARIABLE around the model's local VARIABLE group bounding-box center, matching preprocessing.

- [ ] **Step 2: Build final geometry for one placement**

Implement:

```csharp
private void AddPlacedModelGeometry(
    DataTree<GeometryBase> geometryTree,
    DataTree<string> idTree,
    GH_Path path,
    ModelGeometry model,
    PlacementSpec placement,
    InternalState state)
```

Behavior:

```text
GROUP_final    = placement_transform * GROUP_original
VARIABLE_final = placement_transform * internal_action_transform * VARIABLE_original
```

- [ ] **Step 3: Verify preview output**

In GH, connect the first 5 points and set a fixed state per model temporarily. Expected: four model groups appear on four points, one point remains empty, and angle sliders rotate each placed model.

---

### Task 5: Add Random Sampling and Single-Model Resampling

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add deterministic sampler helper**

Implement:

```csharp
private InternalState PickState(
    Dictionary<string, List<InternalState>> statesByFile,
    string fileName,
    int seed,
    string modelId,
    int attempt)
```

Use deterministic seed mixing:

```csharp
int mixed = seed;
mixed = mixed * 397 ^ modelId.GetHashCode();
mixed = mixed * 397 ^ attempt;
Random rng = new Random(mixed);
```

Select from `statesByFile[fileName]`.

- [ ] **Step 2: Add placement result class**

```csharp
private class PlacementResult
{
    public PlacementSpec Placement;
    public InternalState State;
    public int Attempts;
    public bool Passed;
    public string Notes;
    public List<GeometryBase> FinalGroup = new List<GeometryBase>();
    public List<GeometryBase> FinalVariable = new List<GeometryBase>();
}
```

- [ ] **Step 3: Implement sampling loop structure**

Implement:

```csharp
private List<PlacementResult> SampleInitialPlacementResults(...)
```

Each selected model gets one sampled internal state first.

---

### Task 6: Implement Scene-Level Collision Checker

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add collision geometry record**

```csharp
private class CollisionRecord
{
    public GeometryBase Geometry;
    public string OwnerModelId;
    public string Role; // GROUP, VARIABLE, EXTERNAL
    public BoundingBox BBox;
}
```

- [ ] **Step 2: Implement broad-phase and narrow-phase helpers**

Implement:

```csharp
private bool BBoxIntersects(BoundingBox a, BoundingBox b, double tolerance)
private Brep ToBrep(GeometryBase geometry)
private Mesh ToMesh(GeometryBase geometry)
private bool GeometryCollides(GeometryBase a, GeometryBase b, double tolerance, out string method)
```

First version should include curves because the user wants to keep them:

- Curve vs Brep: `Intersection.CurveBrep`.
- Curve vs Curve: `Intersection.CurveCurve`.
- Brep vs Brep: `Intersection.BrepBrep` plus containment checks.
- Mesh vs Mesh: `Intersection.MeshMeshFast`.

- [ ] **Step 3: Implement variable-vs-all-other collision rule**

Implement:

```csharp
private bool SceneHasCollisionForModel(
    PlacementResult target,
    List<PlacementResult> allResults,
    List<GeometryBase> externalContext,
    double tolerance,
    out string collisionNote)
```

Rule:

```text
target.FinalVariable
vs
target.FinalGroup + other.FinalGroup + other.FinalVariable + external_context
```

If any collision is found, return false for the sampled state and include a note like:

```text
M02 VARIABLE collision with M04 GROUP via brep
```

- [ ] **Step 4: Implement resampling loop**

Implement:

```csharp
private bool ResolveSceneByResampling(
    List<PlacementResult> results,
    Dictionary<string, List<InternalState>> statesByFile,
    Dictionary<string, ModelGeometry> models,
    List<GeometryBase> externalContext,
    int seed,
    int maxAttemptsPerModel,
    int maxAttemptsPerScene,
    out string notes)
```

Behavior:

- Check each model.
- If a model fails, resample only that model.
- Rebuild only that model's final geometry.
- Restart checking from the beginning after a resample.
- Stop when all pass.
- Stop and return failed after max attempts.

---

### Task 7: Emit Reusable Scene State JSON

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Implement JSON escaping helper**

If `System.Text.Json` is unavailable in GH C# Script, add:

```csharp
private string JsonEscape(string value)
```

- [ ] **Step 2: Build scene state JSON manually**

Implement:

```csharp
private string BuildSceneStateJson(
    DecodedScene scene,
    List<PlacementResult> results,
    int randomSeed,
    int attemptsTotal,
    bool passed,
    string notes)
```

Output shape:

```json
{
  "schema": "parameter_model_scene.v1",
  "scene": {
    "empty_point": "P05",
    "missing_model": "M02",
    "seed": 12345,
    "attempts_total": 7,
    "passed": true
  },
  "sliders": {
    "empty_point_slider": 5,
    "missing_model_slider": 2,
    "permutation_slider": 13,
    "angle_sliders": [1, 4, 7, 10],
    "random_seed_slider": 12345
  },
  "placements": [
    {
      "slot": 1,
      "model_id": "M01",
      "file_name": "armchairAndTeatable.3dm",
      "point_id": "P01",
      "point_index": 1,
      "angle_slider": 4,
      "angle_deg": 90,
      "variable_state_label": "x-1,y+2,R+1",
      "final_state_json": {
        "variable_group": {
          "dx_steps": -1,
          "dy_steps": 2,
          "rotation_steps": 1
        }
      },
      "attempts": 1,
      "passed": true
    }
  ],
  "collision": {
    "checked": true,
    "mode": "variable_vs_all_other",
    "external_context_included": true,
    "notes": []
  }
}
```

- [ ] **Step 3: Verify `scene_state_json` can be saved**

Copy the output string into a local JSON validator or save it through a panel. Expected: it parses as valid JSON and contains the sampled `variable_state_label` for all 4 placements.

---

### Task 8: Add Replay Mode From Recorded Scene State

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Implement minimal replay parser**

Implement:

```csharp
private bool TryParseRecordedSceneState(
    string json,
    out List<PlacementSpec> placements,
    out Dictionary<string, InternalState> statesByModel,
    out string error)
```

First version can use simple extraction because the JSON is produced by this same component. Required extracted fields:

- `model_id`
- `file_name`
- `point_id`
- `point_index`
- `angle_slider`
- `angle_deg`
- `variable_state_label`
- `dx_steps`
- `dy_steps`
- `rotation_steps`

- [ ] **Step 2: Wire replay branch in `RunScript`**

Behavior:

```text
if use_recorded_state:
    ignore random sampling
    reconstruct placements and internal states from recorded_scene_state_json
else:
    sample and resample normally
```

- [ ] **Step 3: Verify replay stability**

Run once in sampling mode, copy `scene_state_json`, then set `use_recorded_state=true` and paste the JSON. Expected: preview geometry matches the sampled scene and no new random state is selected.

---

### Task 9: Final GH Output Wiring and Diagnostics

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Assemble final preview trees**

Use one branch per placement:

```text
{slot;0} GROUP geometry
{slot;1} VARIABLE geometry
```

Add matching model ID branches where practical:

```text
M01:GROUP
M01:VARIABLE
```

- [ ] **Step 2: Set final outputs**

Rules:

- `preview_geometry`: final scene geometry if passed, or latest failed attempt geometry with notes if not passed.
- `model_ids`: matching ownership labels.
- `passed`: true only if all selected models pass.
- `notes`: readable summary including attempts and collision notes.
- `scene_state_json`: complete reusable state when passed; failed state may still include debug information, but downstream generator should save only passed states.

- [ ] **Step 3: Manual verification checklist**

Run GH with these cases:

```text
run=false -> no expensive work, no crash
empty_point_slider changes -> one different point empty
missing_model_slider changes -> one different model omitted
permutation_slider changes -> model-to-point mapping changes
angle sliders change -> only corresponding placed model rotates
random_seed_slider changes -> internal variable states change
use_recorded_state=true -> random seed no longer changes output
external_context includes blocking Brep -> sampler resamples or fails after max attempts
```

Expected: no script errors, stable preview output, and valid `scene_state_json`.

---

## Self-Review

Spec coverage:

- GH slider control is covered by Tasks 1 and 9.
- Existing internal pass-state CSV is covered by Task 2.
- 3dm loading with model/layer separation is covered by Task 3.
- Transform order and internal state application are covered by Task 4.
- Random internal sampling and per-model retry are covered by Task 5 and Task 6.
- External context collision input is covered by Task 6.
- Reusable record/replay state is covered by Task 7 and Task 8.
- Output interface for generator integration is covered by Task 9.

Residual risks:

- GH C# availability of `System.Text.Json` is uncertain, so the plan includes manual JSON fallback.
- Material fidelity is intentionally deferred until preview testing.
- Full `.3dm` layer/material preservation may require a future block/temporary bake version if GH preview is insufficient.
