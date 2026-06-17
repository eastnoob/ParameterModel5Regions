# Train Shift Scene Sampler Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a compact "train shift" placement mode: all five furniture models exist, all five points are occupied, the model order only circularly shifts through the five points, and each point has three angle choices.

**Architecture:** Keep the current fixed-five sampler architecture and add one placement control, `sampler_train_shift_slider`, with range `0..4`. The five angle sliders remain point-based (`sampler_p01_angle_index_slider` through `sampler_p05_angle_index_slider`) but shrink to `0..2`, decoded as `0, 45, 90` degrees. StimuliGenerator should receive six Vars: one train shift slider plus five point angle sliders, yielding `5 * 3^5 = 1215` combinations.

**Tech Stack:** Rhino 8, Grasshopper C# Script, RhinoCommon, StimuliGenerator GH plugin, Pixi Python standard-library tests.

---

## File Structure

- Modify `room/scene_sampler.cs`: add `train_shift_slider` input and map points to models through circular shift.
- Modify `room/angle_step_decoder.cs`: change angle index range from `0..4` to `0..2`.
- Modify `scripts/deploy_active_gh_scene_pipeline.cs`: add train shift slider, wire it to `SceneSampler`, shrink angle sliders, and remove obsolete missing/empty/permutation controls.
- Create `tests/test_train_shift_scene_sampler.py`: text-level regression tests for the GH C# script files and deploy script.
- Active GH file to update via MCP after code changes: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh`.

## Required Semantics

Train shift uses point slots as the readable UI frame:

```text
shift 0: P01=M01, P02=M02, P03=M03, P04=M04, P05=M05
shift 1: P01=M05, P02=M01, P03=M02, P04=M03, P05=M04
shift 2: P01=M04, P02=M05, P03=M01, P04=M02, P05=M03
shift 3: P01=M03, P02=M04, P03=M05, P04=M01, P05=M02
shift 4: P01=M02, P02=M03, P03=M04, P04=M05, P05=M01
```

Angle sliders are point-based:

```text
sampler_p01_angle_index_slider controls the angle at P01
sampler_p02_angle_index_slider controls the angle at P02
sampler_p03_angle_index_slider controls the angle at P03
sampler_p04_angle_index_slider controls the angle at P04
sampler_p05_angle_index_slider controls the angle at P05
```

Each angle slider has:

```text
0 -> 0 degrees
1 -> 45 degrees
2 -> 90 degrees
```

Final StimuliGenerator count:

```text
5 train shifts * 3^5 point-angle states = 1215
```

---

### Task 1: Add Failing Regression Tests

**Files:**
- Create: `tests/test_train_shift_scene_sampler.py`

- [ ] **Step 1: Create the test file**

```python
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class TrainShiftSceneSamplerTests(unittest.TestCase):
    def test_scene_sampler_has_train_shift_input_and_mapping(self):
        source = (ROOT / "room" / "scene_sampler.cs").read_text(encoding="utf-8")

        self.assertIn("object train_shift_slider", source)
        self.assertIn("DecodeScene(", source)
        self.assertIn("int trainShift = ClampIndexSlider(ToInt(train_shift_slider), 0, 4);", source)
        self.assertIn("int modelIndex = (pointIndex - trainShift + count) % count;", source)
        self.assertIn('AppendProp(sb, "train_shift_slider"', source)

    def test_angle_decoder_uses_three_point_angle_choices(self):
        source = (ROOT / "room" / "angle_step_decoder.cs").read_text(encoding="utf-8")

        self.assertIn("int maxIndex = 2;", source)
        self.assertIn('angle_decoder_notes = "angle_index=0..2, unit_deg=45, max_deg=90";', source)
        self.assertNotIn("int maxIndex = 4;", source)
        self.assertNotIn("angle_index=0..4", source)

    def test_deploy_script_wires_train_shift_and_six_runner_vars(self):
        source = (ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs").read_text(encoding="utf-8")

        self.assertIn('ParamSpec.Input("train_shift_slider"', source)
        self.assertIn('EnsureSlider(gh, "sampler_train_shift_slider", 0, 0, 4', source)
        self.assertIn('Wire(trainShift, "", sampler, "train_shift_slider");', source)
        self.assertIn('EnsureSlider(gh, "sampler_p01_angle_index_slider", 0, 0, 2', source)
        self.assertIn('"sampler_missing_model_slider"', source)
        self.assertIn('"sampler_empty_point_slider"', source)
        self.assertIn('"sampler_model_to_point_permutation_slider"', source)


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Run the tests to verify red**

Run:

```powershell
pixi run python tests\test_train_shift_scene_sampler.py
```

Expected: failures for missing `train_shift_slider` and old angle max index.

---

### Task 2: Add Train Shift To `SceneSampler`

**Files:**
- Modify: `room/scene_sampler.cs`
- Test: `tests/test_train_shift_scene_sampler.py`

- [ ] **Step 1: Add the input**

In `RunScript(...)`, add the new input after `points` and before `p01_angle_deg`:

```csharp
object train_shift_slider,
```

- [ ] **Step 2: Decode the input**

Near `resolvedAngles`, add:

```csharp
int trainShift = ClampIndexSlider(ToInt(train_shift_slider), 0, 4);
```

- [ ] **Step 3: Pass it into `DecodeScene`**

Replace:

```csharp
scene = DecodeScene(
    points,
    specs,
    resolvedAngles);
```

with:

```csharp
scene = DecodeScene(
    points,
    specs,
    resolvedAngles,
    trainShift);
```

- [ ] **Step 4: Update `DecodeScene` signature and mapping**

Replace:

```csharp
private DecodedScene DecodeScene(List<Point3d> points, List<ModelSpec> specs, double[] anglesDeg)
```

with:

```csharp
private DecodedScene DecodeScene(List<Point3d> points, List<ModelSpec> specs, double[] anglesDeg, int trainShift)
```

Inside the loop, replace:

```csharp
for (int index = 0; index < count; index++)
{
    ModelSpec model = specs[index];
    scene.Placements.Add(new PlacementSpec
    {
        Slot = index + 1,
        PointId = PointId(index),
        PointIndex = index + 1,
        Point = points[index],
        ModelId = model.ModelId,
        FileName = model.FileName,
        AngleDeg = index < anglesDeg.Length ? anglesDeg[index] : 0.0
    });
}
```

with:

```csharp
for (int pointIndex = 0; pointIndex < count; pointIndex++)
{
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

- [ ] **Step 5: Record train shift in `scene_state_json`**

Add a field to `BuildSceneStateJson(...)` by passing `trainShift` into the method and appending:

```csharp
AppendProp(sb, "train_shift_slider", trainShift); sb.Append(",");
```

inside the `"sliders"` object before `angles_deg`.

- [ ] **Step 6: Run focused tests**

Run:

```powershell
pixi run python tests\test_train_shift_scene_sampler.py
```

Expected: `test_scene_sampler_has_train_shift_input_and_mapping` passes after this task; angle/deploy tests may still fail.

---

### Task 3: Reduce Angle Choices To 0/45/90

**Files:**
- Modify: `room/angle_step_decoder.cs`
- Modify: `scripts/deploy_active_gh_scene_pipeline.cs`
- Test: `tests/test_train_shift_scene_sampler.py`

- [ ] **Step 1: Update decoder comments and max index**

In `room/angle_step_decoder.cs`, replace:

```csharp
pNN_angle_index_slider   P01-P05 各自的角度索引，0..4
```

with:

```csharp
pNN_angle_index_slider   P01-P05 各自的角度索引，0..2
```

Replace:

```csharp
int maxIndex = 4;
```

with:

```csharp
int maxIndex = 2;
```

Replace:

```csharp
angle_decoder_notes = "angle_index=0..4, unit_deg=45, max_deg=180";
```

with:

```csharp
angle_decoder_notes = "angle_index=0..2, unit_deg=45, max_deg=90";
```

- [ ] **Step 2: Shrink slider ranges in deployment script**

In `scripts/deploy_active_gh_scene_pipeline.cs`, replace each angle slider max:

```csharp
EnsureSlider(gh, "sampler_p01_angle_index_slider", 0, 0, 4
EnsureSlider(gh, "sampler_p02_angle_index_slider", 0, 0, 4
EnsureSlider(gh, "sampler_p03_angle_index_slider", 0, 0, 4
EnsureSlider(gh, "sampler_p04_angle_index_slider", 0, 0, 4
EnsureSlider(gh, "sampler_p05_angle_index_slider", 0, 0, 4
```

with:

```csharp
EnsureSlider(gh, "sampler_p01_angle_index_slider", 0, 0, 2
EnsureSlider(gh, "sampler_p02_angle_index_slider", 0, 0, 2
EnsureSlider(gh, "sampler_p03_angle_index_slider", 0, 0, 2
EnsureSlider(gh, "sampler_p04_angle_index_slider", 0, 0, 2
EnsureSlider(gh, "sampler_p05_angle_index_slider", 0, 0, 2
```

- [ ] **Step 3: Run focused tests**

Run:

```powershell
pixi run python tests\test_train_shift_scene_sampler.py
```

Expected: scene sampler and angle decoder tests pass; deploy test may still fail until Task 4.

---

### Task 4: Update Deployment Script For Train Shift

**Files:**
- Modify: `scripts/deploy_active_gh_scene_pipeline.cs`
- Test: `tests/test_train_shift_scene_sampler.py`

- [ ] **Step 1: Add SceneSampler input spec**

In the SceneSampler input list, add after `points`:

```csharp
ParamSpec.Input("train_shift_slider", "Circular train shift: 0..4", typeof(int)),
```

- [ ] **Step 2: Create train shift slider**

Add before the point angle sliders:

```csharp
var trainShift = EnsureSlider(gh, "sampler_train_shift_slider", 0, 0, 4, baseX - 260, topY + 65);
```

Then move the five angle sliders down if needed to avoid visual overlap.

- [ ] **Step 3: Wire train shift into SceneSampler**

Before the angle decoder wires, add:

```csharp
Wire(trainShift, "", sampler, "train_shift_slider");
```

- [ ] **Step 4: Keep obsolete controls removed**

Ensure `RemoveObjectsByNick(...)` still contains:

```csharp
"sampler_empty_point_slider",
"sampler_empty_point_position_slider",
"sampler_permutation_slider",
"sampler_model_to_point_permutation_slider",
"sampler_missing_model_slider",
```

These controls must not participate in the train-shift mode.

- [ ] **Step 5: Run focused tests**

Run:

```powershell
pixi run python tests\test_train_shift_scene_sampler.py
```

Expected: all tests pass.

---

### Task 5: Deploy To Active GH With MCP

**Files:**
- Active GH file: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh`

- [ ] **Step 1: Update GH8 C# script sources**

Use RhinoMCP to update:

```text
SceneSampler        <- room\scene_sampler.cs
AngleStepDecoder    <- room\angle_step_decoder.cs
```

- [ ] **Step 2: Add `sampler_train_shift_slider`**

Create or reuse a Number Slider named:

```text
sampler_train_shift_slider
```

Set:

```text
min=0
value=0
max=4
integer
```

Wire it to:

```text
SceneSampler.train_shift_slider
```

- [ ] **Step 3: Shrink the five angle sliders**

Set each to:

```text
min=0
max=2
integer
```

for:

```text
sampler_p01_angle_index_slider
sampler_p02_angle_index_slider
sampler_p03_angle_index_slider
sampler_p04_angle_index_slider
sampler_p05_angle_index_slider
```

- [ ] **Step 4: Update SG Runner Vars**

Set `SG_Runner_Fixed5_Capture / Vars` sources to exactly:

```text
sampler_train_shift_slider
sampler_p01_angle_index_slider
sampler_p02_angle_index_slider
sampler_p03_angle_index_slider
sampler_p04_angle_index_slider
sampler_p05_angle_index_slider
```

Keep `Record Data` sources as:

```text
trial_protocol_json
object_assets_json
background_assets_json
protocol_status
protocol_notes
scene_state_json
```

- [ ] **Step 5: Verify with MCP**

Expected output:

```text
SG Runner Vars sources=6
sg_total_count=1215
sg_status=idle
scene_state_json contains "train_shift_slider"
SceneSampler has 0 runtime errors
```

- [ ] **Step 6: Save GH file**

Use:

```csharp
var io = new GH_DocumentIO(doc);
io.SaveQuiet(doc.FilePath);
```

Expected file:

```text
D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh
```

---

### Task 6: Final Verification And Checkpoint

**Files:**
- Modified source and test files
- Active GH file saved externally

- [ ] **Step 1: Run train shift tests**

Run:

```powershell
pixi run python tests\test_train_shift_scene_sampler.py
```

Expected:

```text
OK
```

- [ ] **Step 2: Run replay compatibility tests**

Run:

```powershell
pixi run python tests\test_scene_state_replay_compat.py
```

Expected:

```text
OK
```

- [ ] **Step 3: Compile test files**

Run:

```powershell
pixi run python -m py_compile tests\test_train_shift_scene_sampler.py tests\test_scene_state_replay_compat.py
```

Expected: exit code `0`.

- [ ] **Step 4: Inspect jj status**

Run:

```powershell
jj status
```

Expected: source/test/plan changes are visible. Do not revert any pre-existing user change such as `gha\5points.gh`.

- [ ] **Step 5: Describe checkpoint**

Run:

```powershell
jj describe -m "train shift scene sampler"
```

Expected: current change is named `train shift scene sampler`.

## Self-Review

- Spec coverage: train shift placement, three-angle point sliders, StimuliGenerator Vars count, GH deployment, and tests are all covered.
- Placeholder scan: no TBD/TODO/fill-in steps remain.
- Type consistency: `train_shift_slider`, `sampler_train_shift_slider`, `DecodeScene(..., int trainShift)`, and `scene_state_json` are consistently named.
