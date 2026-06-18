# LayoutTask Coordinate Protocol Update Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Update the Rhino/GH to LayoutTask export pipeline to match the revised LayoutTask coordinate protocol while preserving Rhino local bbox dimensions as the default object size source.

**Architecture:** Keep GH C# responsible for emitting trial fragments and Rhino-derived asset metadata. Keep `scripts/assemble_protocol_batch_from_stimuli_csv.py` responsible for post-capture normalization, behavior-library generation, optional SVG-viewBox trust mode, asset copying, and final package assembly. Default behavior must preserve `object_assets_json.objects.*.default_width/default_height` from Rhino local bbox; SVG viewBox may only remove explicit dimensions when the caller opts into `--trust-svg-viewbox`.

**Tech Stack:** Rhino 8, Grasshopper GH8 C# Script components, Python via project Pixi (`pixi run python ...` only), Python `unittest`, LayoutTask protocol files under `D:\PROJECTS\web\LayoutTask\LayoutTask_Player\protocol`.

---

## File Structure

- Modify: `scripts/assemble_protocol_batch_from_stimuli_csv.py`
  - Add protocol-adaptor behavior from `D:\PROJECTS\web\LayoutTask\LayoutTask_Player\protocol\adaptor\assemble_protocol_batch_from_stimuli_csv.py`.
  - Preserve this project script's static asset and display-image copying behavior.
  - Default to Rhino bbox dimensions; only strip SVG dimensions with `--trust-svg-viewbox`.
- Modify: `tests/test_assemble_protocol_from_sg_export.py`
  - Update behavior-template expectations.
  - Add tests proving Rhino bbox dimensions are preserved by default.
  - Add tests proving `--trust-svg-viewbox` strips SVG object dimensions and background placement.
  - Add tests proving `target.relative` is preserved and no new `target.absolute` is synthesized.
- Modify: `tests/test_protocol_initial_target_world_units.py`
  - Keep assertions that local bbox dimensions are read from `scene_state_json.asset_dimensions`.
  - Add/keep assertions that the assembler does not synthesize scoring or absolute target data.
- Review and optionally modify: `room/protocol/FurnitureProtocolFormatter.cs`
  - Only edit if comments or emitted fields conflict with the revised protocol.
  - Keep local bbox dimension flow unchanged: `ReadAssetDimensions(sceneRoot)` -> `default_width/default_height`.
- Review and optionally modify: `room/protocol/RoomProtocolFormatter.cs`
  - Only edit if world fields conflict with revised protocol.
- Modify: `notes/gh-protocol-json-pipeline.md`
  - Document that default export trusts Rhino local bbox dimensions and `--trust-svg-viewbox` is opt-in.

## Protocol Decisions

- `objects[].x/y/rotation` are reconstruction initial pose in world coordinates.
- `target.relative` is canonical and must pass through unchanged.
- `target.absolute` is optional analysis data. GH may emit it because it already knows the value, but the Python assembler must not synthesize it.
- Object dimensions in the default package come from Rhino local bbox dimensions captured in `scene_state_json.asset_dimensions`.
- Local bbox means source model layer geometry before placement, train shift, global rotation, or VARIABLE action transforms.
- `--trust-svg-viewbox` means: for SVG object/background assets, strip explicit size/placement overrides so the Player infers from SVG root viewBox.
- Default behavior template should become `button500_rotate45_limited`; legacy `drag500_rotate45_limited` captured from existing GH rows should be normalized in the assembler.

---

### Task 1: Write Failing Tests For Revised Assembler Behavior

**Files:**
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_assemble_protocol_from_sg_export.py`

- [ ] **Step 1: Update imports if needed**

Keep the current imports; no new third-party dependencies are required.

- [ ] **Step 2: Update fixture dimensions to make the failure obvious**

In `write_sg_csv`, change the object asset dimensions from `500x500` to Rhino-like local bbox dimensions:

```python
"default_width": 600,
"default_height": 830,
```

Keep the SVG fixture in `test_main_copies_referenced_static_svg_assets` as:

```python
object_svg.write_text("<svg id=\"object\" viewBox=\"0 0 1200 300\" />", encoding="utf-8")
```

This makes it obvious whether the assembler wrongly overwrites Rhino bbox dimensions with SVG viewBox dimensions.

- [ ] **Step 3: Replace the behavior-template assertion**

In `test_assemble_accepts_sg_metric_columns_and_enriches_trials`, replace the old behavior assertion:

```python
self.assertEqual(
    behavior_library["behaviors"]["drag500_rotate45_limited"]["movement"],
    {"mode": "drag", "step": 500, "max_left": 2, "max_right": 2, "max_up": 2, "max_down": 2},
)
```

with:

```python
self.assertEqual(
    batch["trials"][0]["objects"][0]["behavior"]["template"],
    "button500_rotate45_limited",
)
self.assertEqual(
    behavior_library["behaviors"]["button500_rotate45_limited"]["movement"],
    {"mode": "button", "step": 500, "max_left": 2, "max_right": 2, "max_up": 2, "max_down": 2},
)
self.assertFalse(behavior_library["behaviors"]["button500_rotate45_limited"]["free_drag"]["enabled"])
```

- [ ] **Step 4: Add a test that default assembly preserves Rhino local bbox dimensions**

Add this method to `AssembleProtocolFromSgExportTests`:

```python
def test_main_preserves_rhino_local_bbox_dimensions_by_default(self):
    with tempfile.TemporaryDirectory() as tmp:
        csv_path = Path(tmp) / "data.csv"
        asset_root = Path(tmp) / "source_assets"
        out_dir = Path(tmp) / "out"
        write_sg_csv(csv_path)

        object_svg = asset_root / "assets" / "objects" / "m01_variable.svg"
        background_svg = asset_root / "assets" / "backgrounds" / "room_scene_0001_bg.svg"
        object_svg.parent.mkdir(parents=True)
        background_svg.parent.mkdir(parents=True)
        object_svg.write_text("<svg id=\"object\" viewBox=\"0 0 1200 300\" />", encoding="utf-8")
        background_svg.write_text("<svg id=\"background\" viewBox=\"0 0 35000 14000\" />", encoding="utf-8")

        old_argv = sys.argv
        try:
            sys.argv = [
                "assemble_protocol_batch_from_stimuli_csv.py",
                "--csv",
                str(csv_path),
                "--out",
                str(out_dir),
                "--experiment-id",
                "parameter_model_5regions_v1",
                "--title",
                "Parameter Model 5 Regions",
                "--asset-root",
                str(asset_root),
            ]
            main()
        finally:
            sys.argv = old_argv

        object_library = json.loads((out_dir / "assets" / "objects.json").read_text(encoding="utf-8"))
        batch = json.loads((out_dir / "batch.json").read_text(encoding="utf-8"))

        self.assertEqual(object_library["objects"]["m01_variable"]["default_width"], 600)
        self.assertEqual(object_library["objects"]["m01_variable"]["default_height"], 830)
        self.assertEqual(batch["trials"][0]["background"]["width"], 35000)
        self.assertEqual(batch["trials"][0]["background"]["height"], 14000)
```

- [ ] **Step 5: Add a test for opt-in SVG viewBox trust mode**

Add this method:

```python
def test_main_trust_svg_viewbox_strips_svg_dimensions_and_background_placement(self):
    with tempfile.TemporaryDirectory() as tmp:
        csv_path = Path(tmp) / "data.csv"
        asset_root = Path(tmp) / "source_assets"
        out_dir = Path(tmp) / "out"
        write_sg_csv(csv_path)

        object_svg = asset_root / "assets" / "objects" / "m01_variable.svg"
        background_svg = asset_root / "assets" / "backgrounds" / "room_scene_0001_bg.svg"
        object_svg.parent.mkdir(parents=True)
        background_svg.parent.mkdir(parents=True)
        object_svg.write_text("<svg id=\"object\" viewBox=\"0 0 1200 300\" />", encoding="utf-8")
        background_svg.write_text("<svg id=\"background\" viewBox=\"0 0 35000 14000\" />", encoding="utf-8")

        old_argv = sys.argv
        try:
            sys.argv = [
                "assemble_protocol_batch_from_stimuli_csv.py",
                "--csv",
                str(csv_path),
                "--out",
                str(out_dir),
                "--experiment-id",
                "parameter_model_5regions_v1",
                "--title",
                "Parameter Model 5 Regions",
                "--asset-root",
                str(asset_root),
                "--trust-svg-viewbox",
            ]
            main()
        finally:
            sys.argv = old_argv

        object_library = json.loads((out_dir / "assets" / "objects.json").read_text(encoding="utf-8"))
        batch = json.loads((out_dir / "batch.json").read_text(encoding="utf-8"))
        asset = object_library["objects"]["m01_variable"]
        background = batch["trials"][0]["background"]

        self.assertNotIn("default_width", asset)
        self.assertNotIn("default_height", asset)
        for key in ("x", "y", "width", "height"):
            self.assertNotIn(key, background)
```

- [ ] **Step 6: Add a test for canonical relative targets**

Add this method:

```python
def test_assembler_preserves_relative_target_and_does_not_synthesize_absolute(self):
    with tempfile.TemporaryDirectory() as tmp:
        csv_path = Path(tmp) / "data.csv"
        write_sg_csv(csv_path)
        rows = load_rows(csv_path)

        trial = json.loads(rows[0]["metric_trial_protocol_json"])
        trial["objects"][0]["target"].pop("absolute")
        rows[0]["metric_trial_protocol_json"] = json.dumps(trial)

        batch, _object_assets, _background_assets, _behavior_library = assemble(
            rows,
            "parameter_model_5regions_v1",
            "Parameter Model 5 Regions",
        )

        target = batch["trials"][0]["objects"][0]["target"]
        self.assertEqual(target["relative"], {"dx_steps": 1, "dy_steps": -1, "rotation_steps": 2})
        self.assertNotIn("absolute", target)
```

- [ ] **Step 7: Run the test and verify it fails for the expected reason**

Run:

```powershell
pixi run python tests\test_assemble_protocol_from_sg_export.py
```

Expected:
- At least one failure showing current code writes SVG viewBox dimensions `1200x300` over Rhino dimensions `600x830`.
- At least one failure showing `button500_rotate45_limited` is missing.
- At least one failure if `--trust-svg-viewbox` is not recognized.

---

### Task 2: Implement Revised Python Assembler

**Files:**
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\assemble_protocol_batch_from_stimuli_csv.py`

- [ ] **Step 1: Add behavior constants near `PLACEHOLDER_TASK_ID`**

Add:

```python
LEGACY_DEFAULT_BEHAVIOR_TEMPLATE = "drag500_rotate45_limited"
DEFAULT_BEHAVIOR_TEMPLATE = "button500_rotate45_limited"
```

- [ ] **Step 2: Add `--trust-svg-viewbox` argument**

Inside `parse_args`, add:

```python
parser.add_argument(
    "--trust-svg-viewbox",
    action="store_true",
    help="Omit SVG object/background dimensions so the Player infers absolute size from SVG viewBox.",
)
```

Keep `--asset-root`; this project still needs asset copying.

- [ ] **Step 3: Add behavior-template normalization**

Add this function after `apply_display_image`:

```python
def normalize_default_behavior_template(value):
    if isinstance(value, list):
        return [normalize_default_behavior_template(item) for item in value]
    if isinstance(value, dict):
        result = {key: normalize_default_behavior_template(item) for key, item in value.items()}
        if result.get("template") == LEGACY_DEFAULT_BEHAVIOR_TEMPLATE:
            result["template"] = DEFAULT_BEHAVIOR_TEMPLATE
        return result
    return value
```

- [ ] **Step 4: Replace `default_behavior_library`**

Replace the existing `drag500_rotate45_limited` behavior with:

```python
def default_behavior_library():
    return {
        "schema": "layouttask.behaviors.v1",
        "behaviors": {
            DEFAULT_BEHAVIOR_TEMPLATE: {
                "movement": {
                    "mode": "button",
                    "step": 500,
                    "max_left": 2,
                    "max_right": 2,
                    "max_up": 2,
                    "max_down": 2,
                },
                "rotation": {
                    "step": 45,
                    "max_cw": 2,
                    "max_ccw": 2,
                },
                "free_drag": {
                    "enabled": False,
                    "snap": True,
                },
            }
        },
    }
```

- [ ] **Step 5: Add SVG asset helpers**

Add these functions before `assemble`:

```python
def is_svg_asset(value):
    if not isinstance(value, dict):
        return False
    asset_type = str(value.get("type") or "").lower()
    src = str(value.get("src") or "").lower().split("?", 1)[0].split("#", 1)[0]
    return asset_type == "svg" or src.endswith(".svg")


def strip_svg_asset_dimensions(assets):
    for asset in assets.values():
        if not is_svg_asset(asset):
            continue
        asset.pop("default_width", None)
        asset.pop("default_height", None)


def strip_trial_svg_dimensions(trial, object_assets, background_assets):
    for obj in trial.get("objects") or []:
        if not isinstance(obj, dict):
            continue
        if is_svg_asset(object_assets.get(str(obj.get("asset") or ""))):
            obj.pop("width", None)
            obj.pop("height", None)

    background = trial.get("background")
    if not isinstance(background, dict):
        return
    if not is_svg_asset(background_assets.get(str(background.get("asset") or ""))):
        return

    for key in ("x", "y", "width", "height"):
        background.pop(key, None)
```

- [ ] **Step 6: Update `assemble` signature and body**

Change:

```python
def assemble(rows, experiment_id, title):
```

to:

```python
def assemble(rows, experiment_id, title, trust_svg_viewbox=False):
```

Inside the row loop, after `apply_display_image(...)`, add:

```python
trial = normalize_default_behavior_template(trial)
```

After parsing `object_library` and `background_library`, add:

```python
if trust_svg_viewbox:
    strip_svg_asset_dimensions(object_library.get("objects", {}))
    strip_trial_svg_dimensions(
        trial,
        object_library.get("objects", {}),
        background_library.get("backgrounds", {}),
    )
```

This preserves Rhino local bbox dimensions by default and strips them only when requested.

- [ ] **Step 7: Stop applying SVG viewBox dimensions by default**

In `main`, replace:

```python
batch, object_library, background_library, behavior_library = assemble(rows, args.experiment_id, args.title)
out_dir = Path(args.out)
resized_objects = apply_svg_viewbox_object_dimensions(args.asset_root, batch, object_library)
```

with:

```python
batch, object_library, background_library, behavior_library = assemble(
    rows,
    args.experiment_id,
    args.title,
    args.trust_svg_viewbox,
)
out_dir = Path(args.out)
```

Remove this print line:

```python
print(f"object svg dimensions applied: {resized_objects}")
```

Leave static asset copying and display-image copying intact.

- [ ] **Step 8: Remove now-unused SVG viewBox parsing code**

Remove these now-unused names and functions unless another call remains:

```python
SVG_VIEWBOX = re.compile(...)
parse_svg_viewbox_size
as_json_number
apply_svg_viewbox_object_dimensions
```

Keep `re` because `TASK_ID_SAFE` still uses it.

- [ ] **Step 9: Run the assembler test**

Run:

```powershell
pixi run python tests\test_assemble_protocol_from_sg_export.py
```

Expected: all tests pass.

---

### Task 3: Verify GH C# Protocol Output Against Revised Coordinate Semantics

**Files:**
- Review: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\FurnitureProtocolFormatter.cs`
- Review: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\RoomProtocolFormatter.cs`
- Modify only if tests fail or comments contradict the revised protocol.

- [ ] **Step 1: Confirm local bbox dimension flow remains unchanged**

Open `room/protocol/FurnitureProtocolFormatter.cs` and confirm it contains:

```csharp
Dictionary<string, AssetDimensions> assetDimensions = ReadAssetDimensions(sceneRoot);
```

and:

```csharp
asset["default_width"] = dims.Width;
asset["default_height"] = dims.Height;
```

This keeps bbox dimensions coming from `scene_state_json.asset_dimensions`, which was computed from local Rhino layer geometry.

- [ ] **Step 2: Confirm trial pose semantics**

Confirm variable objects still set initial pose from `basePoint`:

```csharp
["x"] = basePoint.X,
["y"] = basePoint.Y,
["rotation"] = angleDeg,
["initial"] = BuildPose(basePoint.X, basePoint.Y, angleDeg),
```

Confirm `target.relative` is present:

```csharp
["relative"] = new JsonObject
{
    ["dx_steps"] = dxSteps,
    ["dy_steps"] = dySteps,
    ["rotation_steps"] = rotationSteps
}
```

The optional `target.absolute` may remain because GH has the value; the Python adaptor must not synthesize it.

- [ ] **Step 3: Confirm room world unit semantics**

Open `room/protocol/RoomProtocolFormatter.cs` and confirm:

```csharp
["unit"] = "mm",
["coordinate_source"] = "rhino",
["unit_scale"] = 1.0,
```

and that `world.viewBox` comes from the room boundary bbox in world coordinates.

- [ ] **Step 4: Run protocol semantic tests**

Run:

```powershell
pixi run python tests\test_protocol_initial_target_world_units.py
pixi run python tests\test_scene_sampler_local_bbox_dimensions.py
```

Expected: all tests pass.

If a test fails because comments or string assertions are stale, update the minimal affected code or assertion. Do not change bbox semantics from local to world.

---

### Task 4: Update Documentation

**Files:**
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\notes\gh-protocol-json-pipeline.md`

- [ ] **Step 1: Add a protocol update subsection**

Under `2026-06-19 Asset Dimensions`, add:

```markdown
## 2026-06-19 LayoutTask Coordinate Protocol Alignment

- `objects[].x/y/rotation` are reconstruction initial pose in Rhino/world mm coordinates.
- `target.relative` is the canonical answer and is preserved by the Python assembler.
- `target.absolute` is optional analysis data; the Python assembler does not synthesize it.
- Default package assembly preserves Rhino local bbox `default_width/default_height` from `object_assets_json`.
- `--trust-svg-viewbox` is an explicit opt-in mode that strips SVG object dimensions and SVG background placement so the Player infers them from SVG root `viewBox`.
- Local bbox means source model layer geometry before point placement, train shift, global rotation, or VARIABLE action transforms.
```

- [ ] **Step 2: Verify the note does not claim SVG viewBox is the default size source**

Search:

```powershell
rg "viewBox.*default|default.*viewBox|SVG viewBox" notes\gh-protocol-json-pipeline.md
```

Expected: any mention of SVG viewBox says it is opt-in or fallback, not the default Rhino asset size source.

---

### Task 5: Full Local Verification

**Files:**
- Verify only.

- [ ] **Step 1: Run all directly affected tests**

Run:

```powershell
pixi run python tests\test_assemble_protocol_from_sg_export.py
pixi run python tests\test_protocol_initial_target_world_units.py
pixi run python tests\test_scene_sampler_local_bbox_dimensions.py
```

Expected:
- `test_assemble_protocol_from_sg_export.py`: all tests pass.
- `test_protocol_initial_target_world_units.py`: all tests pass.
- `test_scene_sampler_local_bbox_dimensions.py`: all tests pass.

- [ ] **Step 2: Run Python syntax verification**

Run:

```powershell
pixi run python -m py_compile scripts\assemble_protocol_batch_from_stimuli_csv.py tests\test_assemble_protocol_from_sg_export.py tests\test_protocol_initial_target_world_units.py tests\test_scene_sampler_local_bbox_dimensions.py
```

Expected: command exits with code 0 and no output.

- [ ] **Step 3: Optional package smoke test with recent SG export**

If `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\sg_output_2\data.csv` exists, run:

```powershell
pixi run python scripts\assemble_protocol_batch_from_stimuli_csv.py --csv D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\sg_output_2\data.csv --out D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\sg_output_2_layouttask_protocol_check --experiment-id parameter_model_5regions_v1 --title "Parameter Model 5 Regions"
```

Expected:
- `batch.json written`
- `assets/objects.json written`
- `assets/backgrounds.json written`
- `behaviors/behaviors.json written`
- The generated `assets/objects.json` still contains Rhino bbox dimensions such as `m01_variable.default_width = 600` and `m01_variable.default_height = 830`.

---

### Task 6: Deploy GH Only If C# Files Changed

**Files:**
- Deploy only if `room/protocol/FurnitureProtocolFormatter.cs` or `room/protocol/RoomProtocolFormatter.cs` changed.
- Active GH target: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh`

- [ ] **Step 1: Check RhinoMCP slot**

Run via MCP:

```text
mcp__rhino.list_slots
```

Expected: a Rhino 8 slot is available, usually `aardvark`.

- [ ] **Step 2: Deploy changed formatter source only**

If only `FurnitureProtocolFormatter.cs` changed, use MCP `run_csharp` to find the component with `NickName == "FurnitureProtocolFormatter"` and call public `SetSource(string)` with the full file source, then call `SetParametersFromScript()` and `VariableParameterMaintenance()`.

If only `RoomProtocolFormatter.cs` changed, do the same for `NickName == "RoomProtocolFormatter"`.

Do not run a full canvas deployment script unless required. Do not clear the canvas.

- [ ] **Step 3: Verify GH runtime status**

After deployment, solve the active GH document and print runtime status for touched components.

Expected:

```text
FurnitureProtocolFormatter: errors=0 warnings=0
RoomProtocolFormatter: errors=0 warnings=0
```

Only the changed component must be checked if just one changed.

- [ ] **Step 4: Save GH file**

Save the active GH file with `GH_DocumentIO.SaveQuiet(gh.FilePath)`.

Expected:

```text
saved=True path=D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh
```

---

### Task 7: Final Review And Commit

**Files:**
- Review all modified files.

- [ ] **Step 1: Inspect git status**

Run:

```powershell
git status --short
```

Expected:
- Modified files are limited to the assembler, tests, notes, and any intentionally touched GH C# files.
- Existing unrelated large files under `fufurniture_group/testForBIM/` remain untracked and are not staged.

- [ ] **Step 2: Inspect relevant diff**

Run:

```powershell
git diff -- scripts\assemble_protocol_batch_from_stimuli_csv.py tests\test_assemble_protocol_from_sg_export.py tests\test_protocol_initial_target_world_units.py notes\gh-protocol-json-pipeline.md room\protocol\FurnitureProtocolFormatter.cs room\protocol\RoomProtocolFormatter.cs
```

Expected:
- No global Python or `uv` usage.
- No SVG viewBox overwrite in default assembly path.
- `--trust-svg-viewbox` only strips dimensions when explicitly set.
- Behavior library uses `button500_rotate45_limited`.
- Rhino local bbox comments remain explicit.

- [ ] **Step 3: Commit with jj or git according to current repo workflow**

If using jj in the current change:

```powershell
jj describe -m "Align LayoutTask coordinate protocol export"
```

If using git directly:

```powershell
git add scripts\assemble_protocol_batch_from_stimuli_csv.py tests\test_assemble_protocol_from_sg_export.py tests\test_protocol_initial_target_world_units.py notes\gh-protocol-json-pipeline.md
git commit -m "Align LayoutTask coordinate protocol export"
```

Only add GH C# files if they changed intentionally.

---

## Self-Review

- Spec coverage: The plan covers new LayoutTask coordinate semantics, default Rhino local bbox dimensions, opt-in SVG viewBox inference, canonical `target.relative`, behavior template normalization, tests, docs, optional GH deployment, and verification.
- Placeholder scan: No implementation step uses unresolved placeholders. Paths and commands are concrete.
- Type consistency: Python function names used in tests and implementation steps match: `assemble`, `main`, `normalize_default_behavior_template`, `strip_svg_asset_dimensions`, `strip_trial_svg_dimensions`, and `is_svg_asset`.
- Scope check: This is one focused update to the protocol export path. It does not modify LayoutTask_Player itself and does not redesign GH model placement.
