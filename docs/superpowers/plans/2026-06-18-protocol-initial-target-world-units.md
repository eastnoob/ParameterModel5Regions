# Protocol Initial/Target World Units Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Correct the LayoutTask protocol export so object initial state and target state are separate, world units are explicit, and batch output carries a global `shared.world`.

**Architecture:** Keep scoring out of this change. Update the three existing protocol emitters in place: `FurnitureProtocolFormatter` writes initial object pose and explicit `initial` blocks, `RoomProtocolFormatter` annotates `world` with Rhino millimeter units, and `assemble_protocol_batch_from_stimuli_csv.py` promotes a common trial world into `shared.world` with default stage settings. Use lightweight Python regression tests that inspect C# source contracts and exercise the batch assembler with a fixture.

**Tech Stack:** Rhino 8 Grasshopper C# Script source files, Python standard library tests, project Pixi environment via `pixi run python`.

---

## File Structure

- Modify `room/protocol/FurnitureProtocolFormatter.cs`: keep `objects[].x/y/rotation` as reconstruction initial pose, add explicit `initial`, keep `target.absolute` as correct/final stimulus state, keep `target.relative` as step delta.
- Modify `room/protocol/RoomProtocolFormatter.cs`: add explicit world unit metadata to `world_json`.
- Modify `scripts/assemble_protocol_batch_from_stimuli_csv.py`: promote the first trial's `world` into `shared.world`, remove duplicate per-trial `world` when all trial worlds match, add default `shared.stage`.
- Create `tests/test_protocol_initial_target_world_units.py`: regression tests for formatter source contracts and assembler output.
- No scoring fields are added in this plan.

## Required Semantics

For each VARIABLE object:

```text
objects[].x/y/rotation = initial pose shown to the participant for reconstruction
objects[].initial = explicit copy of that initial pose
objects[].target.relative = dx/dy/rotation step delta from initial to correct state
objects[].target.absolute = correct/final stimulus pose after applying target.relative
```

For each GROUP object:

```text
objects[].x/y/rotation = fixed initial pose
objects[].initial = explicit copy of that fixed pose
target is omitted
```

World units:

```json
{
  "world": {
    "unit": "mm",
    "coordinate_source": "rhino",
    "unit_scale": 1
  }
}
```

Batch output:

```json
{
  "shared": {
    "world": {},
    "stage": { "fit": "contain", "max_height_ratio": 0.72, "padding": 16 }
  }
}
```

---

### Task 1: Add Failing Regression Tests

**Files:**
- Create: `tests/test_protocol_initial_target_world_units.py`
- Test: `tests/test_protocol_initial_target_world_units.py`

- [ ] **Step 1: Create the test file**

Create `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_protocol_initial_target_world_units.py` with:

```python
import csv
import json
import tempfile
import unittest
from pathlib import Path

from scripts.assemble_protocol_batch_from_stimuli_csv import assemble, load_rows


ROOT = Path(__file__).resolve().parents[1]


class ProtocolInitialTargetWorldUnitsTests(unittest.TestCase):
    def test_furniture_formatter_writes_variable_initial_pose_separate_from_target(self):
        source = (ROOT / "room" / "protocol" / "FurnitureProtocolFormatter.cs").read_text(encoding="utf-8")

        self.assertIn('["initial"] = new JsonObject', source)
        self.assertIn('["x"] = basePoint.X', source)
        self.assertIn('["y"] = basePoint.Y', source)
        self.assertIn('["rotation_deg"] = angleDeg', source)
        self.assertIn('["x"] = variableX', source)
        self.assertIn('["y"] = variableY', source)
        self.assertIn('["rotation_deg"] = variableRotation', source)
        self.assertNotIn('["x"] = variableX,\n                    ["y"] = variableY,\n                    ["rotation"] = variableRotation', source)
        self.assertNotIn('["scoring"]', source)

    def test_room_formatter_declares_rhino_mm_world_units(self):
        source = (ROOT / "room" / "protocol" / "RoomProtocolFormatter.cs").read_text(encoding="utf-8")

        self.assertIn('["unit"] = "mm"', source)
        self.assertIn('["coordinate_source"] = "rhino"', source)
        self.assertIn('["unit_scale"] = 1.0', source)

    def test_assembler_promotes_matching_trial_world_to_shared_world(self):
        fixture = ROOT / "scripts" / "fixtures" / "stimuli_protocol_minimal.csv"
        rows = load_rows(fixture)

        batch, object_assets, background_assets = assemble(rows, "parameter_model_5regions_v1", "Parameter Model 5 Regions")

        self.assertEqual(batch["schema"], "layouttask.batch.v1")
        self.assertIn("world", batch["shared"])
        self.assertEqual(batch["shared"]["world"]["viewBox"]["width"], 8000)
        self.assertEqual(batch["shared"]["world"].get("unit"), "mm")
        self.assertEqual(batch["shared"]["stage"], {"fit": "contain", "max_height_ratio": 0.72, "padding": 16})
        self.assertNotIn("world", batch["trials"][0])
        self.assertEqual(object_assets["schema"], "layouttask.assets.objects.v1")
        self.assertEqual(background_assets["schema"], "layouttask.assets.backgrounds.v1")


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Run the test to verify red**

Run:

```powershell
pixi run python tests\test_protocol_initial_target_world_units.py
```

Expected: failures for missing `initial`, missing world unit fields, and missing `shared.world`.

---

### Task 2: Fix VARIABLE Initial Pose And Add Explicit Initial Blocks

**Files:**
- Modify: `room/protocol/FurnitureProtocolFormatter.cs`
- Test: `tests/test_protocol_initial_target_world_units.py`

- [ ] **Step 1: Add a reusable initial pose object helper**

In `room/protocol/FurnitureProtocolFormatter.cs`, add this helper near the other private helpers:

```csharp
private JsonObject BuildPose(double x, double y, double rotationDeg)
{
    return new JsonObject
    {
        ["x"] = x,
        ["y"] = y,
        ["rotation_deg"] = rotationDeg
    };
}
```

- [ ] **Step 2: Add `initial` to GROUP objects**

In the GROUP object `objects.Add(new JsonObject { ... })`, after `["rotation"] = angleDeg,` add:

```csharp
["initial"] = BuildPose(basePoint.X, basePoint.Y, angleDeg),
```

The GROUP object should keep:

```csharp
["x"] = basePoint.X,
["y"] = basePoint.Y,
["rotation"] = angleDeg,
```

- [ ] **Step 3: Change VARIABLE object pose to initial state**

In the VARIABLE object `objects.Add(new JsonObject { ... })`, replace:

```csharp
["x"] = variableX,
["y"] = variableY,
["rotation"] = variableRotation,
```

with:

```csharp
["x"] = basePoint.X,
["y"] = basePoint.Y,
["rotation"] = angleDeg,
["initial"] = BuildPose(basePoint.X, basePoint.Y, angleDeg),
```

Leave the existing `target.relative` and `target.absolute` values as:

```csharp
["target"] = new JsonObject
{
    ["relative"] = new JsonObject
    {
        ["dx_steps"] = dxSteps,
        ["dy_steps"] = dySteps,
        ["rotation_steps"] = rotationSteps
    },
    ["absolute"] = new JsonObject
    {
        ["x"] = variableX,
        ["y"] = variableY,
        ["rotation_deg"] = variableRotation
    }
},
```

- [ ] **Step 4: Run focused tests**

Run:

```powershell
pixi run python tests\test_protocol_initial_target_world_units.py
```

Expected: furniture formatter test passes; room formatter and assembler tests may still fail.

---

### Task 3: Add Explicit World Unit Metadata

**Files:**
- Modify: `room/protocol/RoomProtocolFormatter.cs`
- Test: `tests/test_protocol_initial_target_world_units.py`

- [ ] **Step 1: Add unit fields to `world`**

In `room/protocol/RoomProtocolFormatter.cs`, inside the `JsonObject world = new JsonObject` initializer, add these fields before `["viewBox"]`:

```csharp
["unit"] = "mm",
["coordinate_source"] = "rhino",
["unit_scale"] = 1.0,
```

The start of the world object should become:

```csharp
JsonObject world = new JsonObject
{
    ["unit"] = "mm",
    ["coordinate_source"] = "rhino",
    ["unit_scale"] = 1.0,
    ["viewBox"] = new JsonObject
    {
        ["x"] = bbox.Min.X,
        ["y"] = bbox.Min.Y,
        ["width"] = width,
        ["height"] = height
    },
```

- [ ] **Step 2: Run focused tests**

Run:

```powershell
pixi run python tests\test_protocol_initial_target_world_units.py
```

Expected: furniture and room formatter tests pass; assembler test may still fail.

---

### Task 4: Promote Trial World To Shared World In Batch Assembly

**Files:**
- Modify: `scripts/assemble_protocol_batch_from_stimuli_csv.py`
- Modify: `scripts/fixtures/stimuli_protocol_minimal.csv`
- Test: `tests/test_protocol_initial_target_world_units.py`

- [ ] **Step 1: Add world normalization helpers**

In `scripts/assemble_protocol_batch_from_stimuli_csv.py`, after `replace_scene_placeholder`, add:

```python
def with_default_world_units(world):
    if not isinstance(world, dict):
        return world
    result = dict(world)
    result.setdefault("unit", "mm")
    result.setdefault("coordinate_source", "rhino")
    result.setdefault("unit_scale", 1)
    return result


def extract_shared_world(trials):
    worlds = [trial.get("world") for trial in trials if isinstance(trial.get("world"), dict)]
    if not worlds:
        return None
    normalized = [with_default_world_units(world) for world in worlds]
    first = normalized[0]
    if all(world == first for world in normalized):
        for trial in trials:
            trial.pop("world", None)
        return first
    for trial, world in zip([t for t in trials if isinstance(t.get("world"), dict)], normalized):
        trial["world"] = world
    return None
```

- [ ] **Step 2: Use the helpers in `assemble`**

In `assemble`, after all rows have been appended to `trials` and before `return`, add:

```python
    shared_world = extract_shared_world(trials)
    shared = {
        "asset_library": "assets/objects.json",
        "background_library": "assets/backgrounds.json",
        "behavior_library": "behaviors/behaviors.json",
        "flow": {"mode": "direct_reconstruction"},
        "stage": {"fit": "contain", "max_height_ratio": 0.72, "padding": 16},
    }
    if shared_world is not None:
        shared["world"] = shared_world
```

Then replace the current inline `shared` object in the returned batch:

```python
        "shared": {
            "asset_library": "assets/objects.json",
            "background_library": "assets/backgrounds.json",
            "behavior_library": "behaviors/behaviors.json",
            "flow": {"mode": "direct_reconstruction"},
        },
```

with:

```python
        "shared": shared,
```

- [ ] **Step 3: Update the fixture world with explicit unit fields**

In `scripts/fixtures/stimuli_protocol_minimal.csv`, update the embedded `trial_protocol_json.world` object to include:

```json
"unit":"mm","coordinate_source":"rhino","unit_scale":1
```

The world fragment in the CSV should start as:

```json
"world":{"unit":"mm","coordinate_source":"rhino","unit_scale":1,"viewBox":{"x":0,"y":0,"width":8000,"height":8000},"origin":{"x":0,"y":0},"grid":{"size":500,"visible":true,"snap":true}}
```

- [ ] **Step 4: Run focused tests**

Run:

```powershell
pixi run python tests\test_protocol_initial_target_world_units.py
```

Expected: all tests pass.

---

### Task 5: Run Existing Regression Tests

**Files:**
- Test: `tests/test_scene_state_replay_compat.py`
- Test: `tests/test_train_shift_scene_sampler.py`
- Test: `tests/test_protocol_initial_target_world_units.py`

- [ ] **Step 1: Run protocol tests**

Run:

```powershell
pixi run python tests\test_protocol_initial_target_world_units.py
```

Expected:

```text
OK
```

- [ ] **Step 2: Run scene replay compatibility tests**

Run:

```powershell
pixi run python tests\test_scene_state_replay_compat.py
```

Expected:

```text
OK
```

- [ ] **Step 3: Run train shift tests**

Run:

```powershell
pixi run python tests\test_train_shift_scene_sampler.py
```

Expected:

```text
OK
```

- [ ] **Step 4: Compile all Python tests touched by this work**

Run:

```powershell
pixi run python -m py_compile tests\test_protocol_initial_target_world_units.py tests\test_scene_state_replay_compat.py tests\test_train_shift_scene_sampler.py scripts\assemble_protocol_batch_from_stimuli_csv.py
```

Expected: exit code `0`.

---

### Task 6: Validate Assembled Fixture Shape

**Files:**
- Test: `scripts/fixtures/stimuli_protocol_minimal.csv`
- Test: `scripts/assemble_protocol_batch_from_stimuli_csv.py`

- [ ] **Step 1: Assemble fixture output**

Run:

```powershell
$out = Join-Path $env:TEMP "pm5regions-protocol-initial-target-world-units"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
pixi run python scripts\assemble_protocol_batch_from_stimuli_csv.py --csv scripts\fixtures\stimuli_protocol_minimal.csv --out $out --experiment-id parameter_model_5regions_v1 --title "Parameter Model 5 Regions"
```

Expected output:

```text
batch.json written
assets/objects.json written
assets/backgrounds.json written
```

- [ ] **Step 2: Inspect assembled batch for global world**

Run:

```powershell
$out = Join-Path $env:TEMP "pm5regions-protocol-initial-target-world-units"
pixi run python -c "import json, os; p=os.path.join(os.environ['TEMP'], 'pm5regions-protocol-initial-target-world-units', 'batch.json'); b=json.load(open(p, encoding='utf-8')); assert b['shared']['world']['unit']=='mm'; assert b['shared']['stage']['fit']=='contain'; assert 'world' not in b['trials'][0]; print('batch world ok')"
```

Expected output:

```text
batch world ok
```

---

### Task 7: Optional Rhino/GH Deployment Check

**Files:**
- Active GH file if RhinoMCP is connected: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh`

- [ ] **Step 1: Check RhinoMCP slot availability**

Run MCP `list_slots`.

Expected: at least one Rhino 8 slot is available. If no slot is available, skip this task and report that source-level verification passed but GH deployment was not checked.

- [ ] **Step 2: Update formatter sources in active GH**

Use RhinoMCP `run_csharp` to update:

```text
RoomProtocolFormatter       <- room\protocol\RoomProtocolFormatter.cs
FurnitureProtocolFormatter  <- room\protocol\FurnitureProtocolFormatter.cs
TrialProtocolAssembler      <- room\protocol\TrialProtocolAssembler.cs
```

Expected: all three components report `errors=0`.

- [ ] **Step 3: Verify protocol output fields**

Use RhinoMCP `run_csharp` to inspect component outputs.

Expected:

```text
world_json contains "unit":"mm"
objects_json contains "initial"
objects_json does not contain "scoring"
trial_protocol_json contains "metadata"
```

- [ ] **Step 4: Save active GH file**

Use:

```csharp
var io = new GH_DocumentIO(doc);
io.SaveQuiet(doc.FilePath);
```

Expected: save returns `true`.

---

### Task 8: Final Checkpoint

**Files:**
- Modified source, tests, fixture, and this plan

- [ ] **Step 1: Inspect working copy**

Run:

```powershell
jj status
```

Expected: changes are limited to protocol formatter files, assembler, tests, fixture, plan docs, and any explicitly updated GH file. Do not revert unrelated user-owned files.

- [ ] **Step 2: Describe current jj change**

Run:

```powershell
jj describe -m "protocol initial target world units"
```

Expected: current change description is updated.

## Self-Review

- Spec coverage: the plan covers initial pose, target absolute, target relative, explicit world mm units, `shared.world`, default `shared.stage`, tests, fixture assembly, and optional GH deployment.
- Placeholder scan: no placeholder instructions are present; every edit step includes exact paths and concrete code.
- Type consistency: field names are consistent with `layouttask.batch.schema.json`: `world`, `unit`, `coordinate_source`, `unit_scale`, `stage`, `initial`, `target.relative`, and `target.absolute`.
- Scope check: scoring, preview flow, messages, recording, and behavior library generation are explicitly excluded from this focused change.
