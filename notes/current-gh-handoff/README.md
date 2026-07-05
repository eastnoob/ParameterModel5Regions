# Current GH Handoff

Last updated: 2026-07-02

This note is for a new agent/model taking over the current Grasshopper scene sampler work.

## Quick Access

- Repo root: `D:\PROJECTS\RhinoGH\ParameterModel5Regions`
- Active GH file observed through RhinoMCP: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617 [Jun-19 '26, 0041].gh`
- Repo GH backup/candidate: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\gha\parameter_room260617.gh`
- Rhino 8 executable: `D:\PROSW\Rhino 8\System\Rhino.exe`
- Use Python only through Pixi from repo root: `pixi run python ...`

## Current Canvas Fact

The latest RhinoMCP inspection showed the active GH canvas is currently a **5 points / 5 furniture** setup.

Important observed values:

```text
SG_Runner_Fixed5_Capture Vars sources = 6
Vars:
  sampler_p01_angle_index_slider
  sampler_p02_angle_index_slider
  sampler_p03_angle_index_slider
  sampler_p04_angle_index_slider
  sampler_p05_angle_index_slider
  sampler_train_shift_slider

SG Total Count = 1215
scene_state_json model_id_count = 5
scene_state_json model ids = M04,M05,M01,M02,M03
empty_point = ""
missing_model = ""
bedsideTable3.3dm is still present in scene_state_json
```

So the current visible state count is:

```text
3^5 angle states * 5 train shifts = 1215
```

There is **no empty-slot angle redundancy right now**, because all five points have furniture.

## Intended Newer Source State

The checked-in source currently points toward a **4 models / 5 points train-shift** version, but this is not what the active GH canvas showed.

Relevant source:

- `room/scene_sampler.cs`
  - `ExcludedModelFileName = "bedsideTable3.3dm"` at line 29.
  - `XOnlyStateModelFileName = "shortBookcase.3dm"` at line 30.
  - `BuildModelSpecs(...)` expects exactly 4 matched models after filters.
  - `ShouldIncludeModelFile(...)` excludes `bedsideTable3.3dm`.
  - `ShouldIncludeStateRow(...)` filters `shortBookcase.3dm` to `YSteps == 0`.
  - `DecodeScene(...)` creates train placement.
  - `BuildSceneStateJson(...)` emits `asset_dimensions`, `placements`, `scene.empty_point`, `scene.missing_model`, and slider metadata.

- `room/angle_step_decoder.cs`
  - Intended inputs are model-angle sliders: `m01_angle_index_slider`, `m03_angle_index_slider`, `m04_angle_index_slider`, `m05_angle_index_slider`.
  - It decodes `0..2` to degrees with `unit = 45.0`.

- `scripts/deploy_active_gh_scene_pipeline.cs`
  - Intended deploy script for the active GH canvas.
  - It removes old point-angle sliders including `sampler_p01_angle_index_slider` to `sampler_p05_angle_index_slider`.
  - It creates/uses:
    - `sampler_train_shift_slider`
    - `sampler_m01_angle_index_slider`
    - `sampler_m03_angle_index_slider`
    - `sampler_m04_angle_index_slider`
    - `sampler_m05_angle_index_slider`
  - It rewires SG Runner `Vars` to:

```text
sampler_train_shift_slider
sampler_m01_angle_index_slider
sampler_m03_angle_index_slider
sampler_m04_angle_index_slider
sampler_m05_angle_index_slider
```

That intended compact space is:

```text
5 train shifts * 3^4 model angle states = 405
```

## Main GH Structure

The GH file is conceptually split into four areas:

1. Original room and point construction
   - User-owned, mostly left side.
   - Stable interface nodes expected by deploy script:
     - `ROOM_BOUNDARY`
     - `ROOM_COARSE_CELLS`
     - `P01`, `P02`, `P03`, `P04`, `P05`
   - Avoid editing the original generator area directly.

2. Scene sampler
   - Component nickname: `SceneSampler`
   - Source: `room/scene_sampler.cs`
   - Important inputs:
     - `points`
     - `train_shift_slider`
     - angle inputs
     - `model_folder`
     - `state_csv_path`
     - collision/random/replay/block-preview toggles
   - Important output:
     - `scene_state_json`

3. Angle decoder
   - Component nickname: `AngleStepDecoder`
   - Source: `room/angle_step_decoder.cs`
   - Converts integer sliders to degree values.

4. Protocol + StimuliGenerator area
   - `RoomProtocolFormatter`: `room/protocol/RoomProtocolFormatter.cs`
   - `FurnitureProtocolFormatter`: `room/protocol/FurnitureProtocolFormatter.cs`
   - `TrialProtocolAssembler`: `room/protocol/TrialProtocolAssembler.cs`
   - `SG_Runner_Fixed5_Capture`: StimuliGenerator runner.
   - SG `Record Data` should capture at least:
     - `trial_protocol_json`
     - `object_assets_json`
     - `background_assets_json`
     - `protocol_status`
     - `protocol_notes`
     - `scene_state_json`

## Protocol Notes

`FurnitureProtocolFormatter.cs` reads `scene_state_json` and emits LayoutTask-style objects/assets.

Important details:

- `scene_state_json.asset_dimensions` is local Rhino bbox data in mm.
- Object assets get:
  - `intrinsic_unit: "mm"`
  - `default_width`
  - `default_height`
  - `model_id`
  - `source_file`
- Trial objects include:
  - initial pose: `x`, `y`, `rotation`, and `initial`
  - variable target:
    - `target.relative.dx_steps`
    - `target.relative.dy_steps`
    - `target.relative.rotation_steps`
    - `target.absolute.x`
    - `target.absolute.y`
    - `target.absolute.rotation_deg`

Post-processing script:

- `scripts/assemble_protocol_batch_from_stimuli_csv.py`
  - Reads StimuliGenerator CSV/SQLite outputs.
  - Can fill unique `task_id` / `qid` from combination id.
  - Can attach display image paths.
  - Has optional collider SVG sidecar support.

## Block Preview / Materials

Rhino preview uses real block instances for material preservation.

Preprocess script:

- `scripts/prepare_model_blocks.py`
  - Run inside Rhino via MCP Python.
  - Creates block definitions named like:
    - `SceneSampler::Mxx::<model>::GROUP`
    - `SceneSampler::Mxx::<model>::VARIABLE`
  - Uses layer names `GROUP` and `VARIABLE` from source `.3dm`.
  - Cleans/reuses `SceneSampler_*` materials to avoid duplicate material buildup.

Scene preview layer:

```text
__SCENE_SAMPLER_BLOCK_PREVIEW__
```

## Combo Count Cheat Sheet

Current active canvas:

```text
5 visible furniture * 5 point angles * train shift
3^5 * 5 = 1215
```

If naively adding "hide one of five" to current point-angle setup:

```text
5 hidden-slot choices * 3^5 point angles * 5 train shifts = 6075
```

But this has redundant empty-point angle states.

Cleaner 5-pick-4 setup:

```text
5 hidden-slot choices * 3^4 visible-furniture angles * 5 train shifts = 2025
```

Fixed 4-model train setup:

```text
3^4 model angles * 5 train shifts = 405
```

Current recommendation from discussion:

```text
Prefer 405 first if the goal is lower visual/cognitive load.
Use 2025 only if variable hidden model/empty point is experimentally needed.
Avoid 6075 unless redundant sampling is acceptable.
```

## Minimal Next Step

Do not guess from source alone. First inspect the active GH canvas again with RhinoMCP:

1. Confirm active GH file path.
2. Inspect `SG_Runner_Fixed5_Capture.Vars`.
3. Inspect `SceneSampler` input names.
4. Inspect `scene_state_json`:
   - `model_id` count
   - `empty_point`
   - `missing_model`
   - presence of `bedsideTable3.3dm`

If the goal is the checked-in 405 version, run/deploy:

```text
scripts/deploy_active_gh_scene_pipeline.cs
```

Then verify SG `Vars` is exactly:

```text
sampler_train_shift_slider
sampler_m01_angle_index_slider
sampler_m03_angle_index_slider
sampler_m04_angle_index_slider
sampler_m05_angle_index_slider
```

and SG Total Count is:

```text
405
```

## Verification Commands

Use Pixi only:

```powershell
pixi run python tests\test_scene_sampler_four_model_train.py
pixi run python tests\test_train_shift_scene_sampler.py
pixi run python tests\test_prepare_model_blocks_material_cleanup.py
pixi run python tests\test_assemble_protocol_from_sg_export.py
pixi run python tests\test_protocol_initial_target_world_units.py
pixi run python -m py_compile scripts\prepare_model_blocks.py scripts\assemble_protocol_batch_from_stimuli_csv.py
```

## Known Caveat

There is a real mismatch between current active GH canvas and checked-in source/deploy intent:

- Active GH last observed: 5 furniture, point-angle sliders, 1215.
- Checked-in deploy/source intent: 4 furniture, model-angle sliders, 405.

Resolve this mismatch before generating a serious batch.
