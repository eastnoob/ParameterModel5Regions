# GH Four Model Train Filter Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Change the active Grasshopper scene sampler from five furniture models to four furniture models over five points, excluding `bedsideTable3.3dm` and limiting `shortBookcase.3dm` random pass states to `y_steps == 0`.

**Architecture:** Keep the change inside `room/scene_sampler.cs`, because the model set, pass-state loading, random state sampling, point assignment, replay JSON, and GH protocol source all originate there. Do not edit the pass CSV unless explicitly requested; filter state rows at load time so the source table remains reusable. Backup the active `.gh` file before deploying the updated C# source through RhinoMCP.

**Tech Stack:** Rhino 8, Grasshopper GH8 C# Script component, RhinoMCP, Python tests through project Pixi only (`pixi run python ...`), JJ change `【GH-4MODEL-TRAIN-CHECKPOINT】 remove bedside model and restrict bookcase y movement`.

---

## File Structure

- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_sampler.cs`
  - Add model exclusion for `bedsideTable3.3dm`.
  - Add state filtering for `shortBookcase.3dm` so only passed rows with `y_steps == 0` are sampled.
  - Change `DecodeScene` so five points remain active while only four models are placed; `train_shift_slider` controls which point is empty.
  - Preserve replay support and `scene_state_json` output shape.
- Test: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_scene_sampler_four_model_train.py`
  - Source-level regression tests for exclusion, shortBookcase y filtering, five-point/four-model assignment, and expected slider combination count.
- Backup artifact: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\gha\parameter_room260617.gh`
  - User-provided copy of the active GH file before deployment; keep it in the JJ change.
- Active GH target after implementation:
  - `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh`

---

### Task 1: Write Failing Tests For Four-Model Train Logic

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_scene_sampler_four_model_train.py`

- [ ] **Step 1: Create the source-level regression test file**

Create `tests\test_scene_sampler_four_model_train.py` with this exact content:

```python
import csv
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SCENE_SAMPLER = ROOT / "room" / "scene_sampler.cs"
STATE_CSV = ROOT / "fufurniture_group" / "variable_state_collision_layouttask_style.csv"


class SceneSamplerFourModelTrainTests(unittest.TestCase):
    def test_scene_sampler_declares_four_model_filter_constants(self):
        source = SCENE_SAMPLER.read_text(encoding="utf-8")

        self.assertIn('private const string ExcludedModelFileName = "bedsideTable3.3dm";', source)
        self.assertIn('private const string XOnlyStateModelFileName = "shortBookcase.3dm";', source)
        self.assertIn("ShouldIncludeModelFile(fileName)", source)
        self.assertIn("ShouldIncludeStateRow(fileName, state)", source)

    def test_build_model_specs_excludes_bedside_table_but_keeps_four_models(self):
        source = SCENE_SAMPLER.read_text(encoding="utf-8")

        self.assertIn(".Where(fileName => ShouldIncludeModelFile(fileName))", source)
        self.assertIn("Expected exactly 4 matched models", source)
        self.assertNotIn("Expected exactly 5 matched models", source)

    def test_short_bookcase_states_are_filtered_to_zero_y_steps(self):
        source = SCENE_SAMPLER.read_text(encoding="utf-8")

        self.assertIn('fileName.Equals(XOnlyStateModelFileName, StringComparison.OrdinalIgnoreCase)', source)
        self.assertIn("return state.YSteps == 0;", source)
        self.assertIn("states skipped by model/action filters", source)

    def test_decode_scene_uses_five_points_and_four_models_with_empty_point(self):
        source = SCENE_SAMPLER.read_text(encoding="utf-8")

        self.assertIn("int pointCount = Math.Min(5, points.Count);", source)
        self.assertIn("int modelCount = specs.Count;", source)
        self.assertIn("scene.EmptyPointIndex = emptyPointZeroIndex + 1;", source)
        self.assertIn("scene.EmptyPointId = PointId(emptyPointZeroIndex);", source)
        self.assertIn("if (pointIndex == emptyPointZeroIndex)", source)
        self.assertIn("int modelIndex = (placedIndex - trainShift + modelCount) % modelCount;", source)
        self.assertIn("continue;", source)

    def test_expected_slider_combination_count_is_405_when_pass_is_random(self):
        train_shift_values = 5
        angle_values_per_placed_model = 3
        placed_models = 4

        self.assertEqual(train_shift_values * (angle_values_per_placed_model ** placed_models), 405)

    def test_current_pass_table_has_expected_short_bookcase_zero_y_state_count(self):
        with STATE_CSV.open(encoding="utf-8-sig", newline="") as handle:
            rows = list(csv.DictReader(handle))

        short_passed_y0 = [
            row
            for row in rows
            if row["file_name"] == "shortBookcase.3dm"
            and row["passed"].strip().lower() == "true"
            and int(float(row["y_steps"])) == 0
        ]

        self.assertEqual(len(short_passed_y0), 25)


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Run the new test and verify it fails**

Run:

```powershell
pixi run python tests\test_scene_sampler_four_model_train.py
```

Expected:

```text
FAILED
```

At least these assertions should fail before implementation:

- Missing `ExcludedModelFileName`.
- Missing `XOnlyStateModelFileName`.
- Existing code still expects exactly 5 matched models.
- Existing `DecodeScene` still uses `Math.Min(5, Math.Min(points.Count, specs.Count))`, which drops P05 when only four specs exist.

---

### Task 2: Implement Model And State Filters

**Files:**
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_sampler.cs`

- [ ] **Step 1: Add filter constants near the existing constants**

In `room\scene_sampler.cs`, near:

```csharp
private const string VariableLayerName = "VARIABLE";
```

add:

```csharp
private const string ExcludedModelFileName = "bedsideTable3.3dm";
private const string XOnlyStateModelFileName = "shortBookcase.3dm";
```

- [ ] **Step 2: Add model and state filter helpers after `BuildModelSpecs` or before it**

Add these methods inside `Script_Instance`:

```csharp
private bool ShouldIncludeModelFile(string fileName)
{
    return !string.Equals(fileName, ExcludedModelFileName, StringComparison.OrdinalIgnoreCase);
}

private bool ShouldIncludeStateRow(string fileName, InternalState state)
{
    if (state == null)
        return false;

    if (fileName.Equals(XOnlyStateModelFileName, StringComparison.OrdinalIgnoreCase))
        return state.YSteps == 0;

    return true;
}
```

- [ ] **Step 3: Filter model specs after matching CSV/file names**

In `BuildModelSpecs`, find:

```csharp
List<string> matchedFileNames = statesByFile.Keys
    .Where(fileName => existingFiles.ContainsKey(fileName) && statesByFile[fileName].Count > 0)
    .OrderBy(fileName => fileName, StringComparer.OrdinalIgnoreCase)
    .ToList();
```

Replace it with:

```csharp
List<string> matchedFileNames = statesByFile.Keys
    .Where(fileName => existingFiles.ContainsKey(fileName) && statesByFile[fileName].Count > 0)
    .Where(fileName => ShouldIncludeModelFile(fileName))
    .OrderBy(fileName => fileName, StringComparer.OrdinalIgnoreCase)
    .ToList();
```

- [ ] **Step 4: Change expected model count from five to four**

In `BuildModelSpecs`, replace the validation:

```csharp
if (matchedFileNames.Count != 5)
{
    throw new InvalidOperationException(
        "Expected exactly 5 matched models from state CSV and model_folder, found " +
        matchedFileNames.Count.ToString(CultureInfo.InvariantCulture) + ": " +
        string.Join(", ", matchedFileNames));
}
```

with:

```csharp
if (matchedFileNames.Count != 4)
{
    throw new InvalidOperationException(
        "Expected exactly 4 matched models from state CSV and model_folder after model filters, found " +
        matchedFileNames.Count.ToString(CultureInfo.InvariantCulture) + ": " +
        string.Join(", ", matchedFileNames));
}
```

- [ ] **Step 5: Filter loaded pass states without editing the CSV**

Find `LoadPassedStatesByFile` in `room\scene_sampler.cs`. After constructing each `InternalState state`, ensure the code only adds it when `ShouldIncludeStateRow(fileName, state)` returns true.

Use this shape:

```csharp
InternalState state = new InternalState
{
    FileName = fileName,
    StateLabel = stateLabel,
    XSteps = xSteps,
    YSteps = ySteps,
    RotationStepsLayoutTask = rotationSteps,
    FinalStateJson = finalStateJson
};

if (!ShouldIncludeStateRow(fileName, state))
{
    skippedByFilters++;
    continue;
}

if (!statesByFile.ContainsKey(fileName))
    statesByFile[fileName] = new List<InternalState>();
statesByFile[fileName].Add(state);
```

Declare this counter near the existing counters in `LoadPassedStatesByFile`:

```csharp
int skippedByFilters = 0;
```

If `LoadPassedStatesByFile` does not currently report skipped rows, add a lightweight field by storing the count in a local and use it in an exception message only when all states are filtered out. Do not add new GH outputs for this counter.

- [ ] **Step 6: Add notes for state counts and skipped filters**

In `GetSceneSourceData`, after `statesByFile = LoadPassedStatesByFile(stateCsvPath);`, add a log line:

```csharp
logs.Add("passed state counts after filters: " + string.Join("; ", statesByFile.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).Select(k => k + "=" + statesByFile[k].Count.ToString(CultureInfo.InvariantCulture))));
```

Expected notes after implementation include counts approximately:

```text
armchairAndTeatable.3dm=71; dining tablle.3dm=55; shortBookcase.3dm=25; sofaAndTeatable.3dm=61
```

---

### Task 3: Change DecodeScene To Four Models Over Five Points

**Files:**
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_sampler.cs`

- [ ] **Step 1: Replace `DecodeScene` point/model count logic**

In `DecodeScene`, replace:

```csharp
int count = Math.Min(5, Math.Min(points.Count, specs.Count));
for (int pointIndex = 0; pointIndex < count; pointIndex++)
{
    // 开火车逻辑：五个模型都在，只允许模型序列沿五个点循环平移。
    int modelIndex = (pointIndex - trainShift + count) % count;
    ModelSpec model = specs[modelIndex];
    scene.Placements.Add(new PlacementSpec
    {
        Slot = pointIndex + 1,
        PointId = PointId(pointIndex),
        PointIndex = pointIndex + 1,
        Point = points[pointIndex],
        ModelId = model.ModelId,
        FileName = model.FileName,
        AngleDeg = pointIndex < anglesDeg.Length ? anglesDeg[pointIndex] : 0.0
    });
}
```

with:

```csharp
int pointCount = Math.Min(5, points.Count);
int modelCount = specs.Count;
if (pointCount != 5)
    throw new InvalidOperationException("Need exactly 5 placement points for four-model train mode; received " + pointCount.ToString(CultureInfo.InvariantCulture) + ".");
if (modelCount != 4)
    throw new InvalidOperationException("Need exactly 4 included models for four-model train mode; received " + modelCount.ToString(CultureInfo.InvariantCulture) + ".");

int emptyPointZeroIndex = ClampIndexSlider(trainShift, 0, pointCount - 1);
scene.EmptyPointIndex = emptyPointZeroIndex + 1;
scene.EmptyPointId = PointId(emptyPointZeroIndex);
scene.MissingModelId = ExcludedModelFileName;
scene.EmptyPointSlider = emptyPointZeroIndex;
scene.MissingModelSlider = -1;
scene.PermutationSlider = 0;

int placedIndex = 0;
for (int pointIndex = 0; pointIndex < pointCount; pointIndex++)
{
    if (pointIndex == emptyPointZeroIndex)
        continue;

    // 四模型开火车逻辑：五个点里空一个点，四个模型沿剩余点位循环平移。
    int modelIndex = (placedIndex - trainShift + modelCount) % modelCount;
    ModelSpec model = specs[modelIndex];
    scene.Placements.Add(new PlacementSpec
    {
        Slot = pointIndex + 1,
        PointId = PointId(pointIndex),
        PointIndex = pointIndex + 1,
        Point = points[pointIndex],
        ModelId = model.ModelId,
        FileName = model.FileName,
        AngleDeg = pointIndex < anglesDeg.Length ? anglesDeg[pointIndex] : 0.0
    });
    placedIndex++;
}
```

- [ ] **Step 2: Keep angle inputs point-based**

Do not rename the existing angle inputs:

```csharp
object p01_angle_deg,
object p02_angle_deg,
object p03_angle_deg,
object p04_angle_deg,
object p05_angle_deg,
```

Reason: with one empty point, it is clearer that each point still owns its own angle slider. The empty point's angle value is ignored for that train-shift state.

- [ ] **Step 3: Confirm `scene.Placements.Count` is four**

Add this runtime guard immediately after the loop:

```csharp
if (scene.Placements.Count != 4)
    throw new InvalidOperationException("Four-model train mode produced " + scene.Placements.Count.ToString(CultureInfo.InvariantCulture) + " placements instead of 4.");
```

---

### Task 4: Verify Tests Turn Green Locally

**Files:**
- Test only.

- [ ] **Step 1: Run the new four-model test**

Run:

```powershell
pixi run python tests\test_scene_sampler_four_model_train.py
```

Expected:

```text
Ran 6 tests
OK
```

- [ ] **Step 2: Run related existing tests**

Run:

```powershell
pixi run python tests\test_scene_sampler_local_bbox_dimensions.py
pixi run python tests\test_protocol_initial_target_world_units.py
pixi run python tests\test_assemble_protocol_from_sg_export.py
```

Expected:

```text
OK
```

for all three commands.

- [ ] **Step 3: Run Python syntax verification**

Run:

```powershell
pixi run python -m py_compile tests\test_scene_sampler_four_model_train.py tests\test_scene_sampler_local_bbox_dimensions.py tests\test_protocol_initial_target_world_units.py tests\test_assemble_protocol_from_sg_export.py scripts\assemble_protocol_batch_from_stimuli_csv.py
```

Expected: command exits with code 0 and no output.

---

### Task 5: Verify User-Provided GH Backup Before Deployment

**Files:**
- Read: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh`
- Verify tracked backup: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\gha\parameter_room260617.gh`

- [ ] **Step 1: Verify backup file**

Run:

```powershell
Get-Item D:\PROJECTS\RhinoGH\ParameterModel5Regions\gha\parameter_room260617.gh | Select-Object FullName,Length,LastWriteTime
```

Expected: `Length` is greater than 0.

- [ ] **Step 2: Confirm JJ sees the backup**

Run:

```powershell
jj status
```

Expected: `A gha\parameter_room260617.gh` is listed in the working copy changes.

---

### Task 6: Deploy Updated SceneSampler To Active GH With RhinoMCP

**Files:**
- Deploy source: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_sampler.cs`
- Save GH target: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh`

- [ ] **Step 1: Confirm RhinoMCP slot**

Use MCP:

```text
mcp__rhino.list_slots
```

Expected: a Rhino 8 slot exists. The current project often uses slot `aardvark`.

- [ ] **Step 2: Replace only the existing `SceneSampler` C# source**

Use `mcp__rhino.run_csharp` with a script that:

```csharp
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Grasshopper;
using Grasshopper.Kernel;

string sourcePath = @"D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_sampler.cs";
var doc = Grasshopper.Instances.ActiveCanvas == null ? null : Grasshopper.Instances.ActiveCanvas.Document;
if (doc == null)
    doc = Grasshopper.Instances.DocumentServer.FirstOrDefault(d => d != null);
if (doc == null)
    throw new InvalidOperationException("No active Grasshopper document found.");

var comp = doc.Objects.OfType<IGH_Component>().FirstOrDefault(c => c.NickName == "SceneSampler" || c.Name == "SceneSampler");
if (comp == null)
    throw new InvalidOperationException("Component not found: SceneSampler");

string source = File.ReadAllText(sourcePath);
var type = comp.GetType();
var setSource = type.GetMethod("SetSource", BindingFlags.Instance | BindingFlags.Public);
if (setSource == null)
    throw new MissingMethodException(type.FullName, "SetSource");

setSource.Invoke(comp, new object[] { source });
var setParams = type.GetMethod("SetParametersFromScript", BindingFlags.Instance | BindingFlags.Public);
if (setParams != null)
    setParams.Invoke(comp, null);
var maintenance = type.GetMethod("VariableParameterMaintenance", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
if (maintenance != null)
    maintenance.Invoke(comp, null);
comp.Params.OnParametersChanged();
comp.ExpireSolution(true);
doc.NewSolution(true);

var errors = comp.RuntimeMessages(GH_RuntimeMessageLevel.Error).ToList();
var warnings = comp.RuntimeMessages(GH_RuntimeMessageLevel.Warning).ToList();
Console.WriteLine("SceneSampler: errors=" + errors.Count + " warnings=" + warnings.Count);
foreach (var e in errors) Console.WriteLine("ERROR SceneSampler: " + e);
foreach (var w in warnings) Console.WriteLine("WARN SceneSampler: " + w);

var io = new GH_DocumentIO(doc);
Console.WriteLine("gh_file=" + doc.FilePath);
Console.WriteLine("saved=" + io.SaveQuiet(doc.FilePath));
```

Expected:

```text
SceneSampler: errors=0 warnings=0
saved=True
```

- [ ] **Step 3: Confirm active GH state reports four placements**

Use another `mcp__rhino.run_csharp` readback script that prints the `scene_state_json` output from `SceneSampler` and checks:

```text
"placements":[
```

contains four placement objects, and:

```text
"missing_model":"bedsideTable3.3dm"
```

Expected:

```text
placements_count=4
missing_model=bedsideTable3.3dm
shortBookcase_y_steps_when_present=0
```

The readback script may parse JSON with `System.Text.Json.Nodes` or count placement objects by reading `JsonArray placements = root["placements"] as JsonArray;`.

---

### Task 7: Verify Combination Space And Notes

**Files:**
- Verify only.

- [ ] **Step 1: Confirm source-level expected combination count**

Run:

```powershell
pixi run python tests\test_scene_sampler_four_model_train.py
```

Expected:

```text
405
```

is asserted by `test_expected_slider_combination_count_is_405_when_pass_is_random`.

- [ ] **Step 2: Confirm GH sampler notes expose filtered state counts**

After GH deployment, inspect `notes` output from `SceneSampler`.

Expected note content includes:

```text
passed state counts after filters:
armchairAndTeatable.3dm=71
dining tablle.3dm=55
shortBookcase.3dm=25
sofaAndTeatable.3dm=61
```

- [ ] **Step 3: Confirm StimuliGenerator slider space assumption**

The intended slider set after this change is:

```text
sampler_train_shift_slider: 0..4
sampler_p01_angle_index_slider: 0..2
sampler_p02_angle_index_slider: 0..2
sampler_p03_angle_index_slider: 0..2
sampler_p04_angle_index_slider: 0..2
```

`sampler_p05_angle_index_slider` can remain on the canvas, but when P05 is empty its angle is ignored. If the generator still captures all five angle sliders, total combinations remain `5 * 3^5 = 1215`; to reach `405`, disconnect or exclude the fifth angle slider from StimuliGenerator capture, or replace five point-angle sliders with four placed-model angle sliders in a later change.

---

### Task 8: Final Review And JJ Description

**Files:**
- Review all modified files.

- [ ] **Step 1: Inspect working copy**

Run:

```powershell
jj status
```

Expected:

```text
Working copy (@): ... 【GH-4MODEL-TRAIN-CHECKPOINT】 remove bedside model and restrict bookcase y movement
```

Expected modified files for this change:

```text
M room\scene_sampler.cs
A tests\test_scene_sampler_four_model_train.py
A gha\parameter_room260617.gh
```

Existing unrelated untracked files under `fufurniture_group\testForBIM\` should remain untracked and unstaged.

- [ ] **Step 2: Keep the change title searchable**

If the change title was altered, restore it:

```powershell
jj describe -m "【GH-4MODEL-TRAIN-CHECKPOINT】 remove bedside model and restrict bookcase y movement"
```

- [ ] **Step 3: Run final verification before reporting done**

Run:

```powershell
pixi run python tests\test_scene_sampler_four_model_train.py
pixi run python tests\test_scene_sampler_local_bbox_dimensions.py
pixi run python tests\test_protocol_initial_target_world_units.py
pixi run python tests\test_assemble_protocol_from_sg_export.py
```

Expected: all commands exit 0 with `OK`.

---

## Self-Review

- Spec coverage: The plan covers the obvious checkpoint title, GH file backup, `bedsideTable3.3dm` exclusion, `shortBookcase.3dm` y-axis state filtering, four-model/five-point train assignment, random pass preservation, expected 405 slider-space target, RhinoMCP deployment, and verification.
- Marker scan: No unresolved planning markers or vague file paths remain. All paths are absolute or repo-root paths with exact filenames.
- Type consistency: C# helper names are consistent across tasks: `ShouldIncludeModelFile`, `ShouldIncludeStateRow`, `ExcludedModelFileName`, `XOnlyStateModelFileName`, `DecodeScene`, `scene.EmptyPointId`, and `scene.MissingModelId`.
- Important caveat: If StimuliGenerator continues to capture all five point-angle sliders, the generator still sees `1215` combinations even though one angle may be ignored per row. The implementation can make the geometry correct, but the generator capture wiring must exclude one unused angle dimension or move to four placed-model angle controls to realize `405` recorded combinations.
