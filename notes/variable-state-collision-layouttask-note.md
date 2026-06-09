# VARIABLE State Collision Notes

Date: 2026-06-09

## Problem

The project needs to batch test all possible final states for the `VARIABLE` layer objects in each furniture `.3dm` file under:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group
```

Objects on the `VARIABLE` layer must be treated as one movable group. All other layers are static environment geometry for collision checking.

## Requirements

- Move only the `VARIABLE` group; never modify source `.3dm` files.
- Movement is in XY by 500 units per step, supporting both positive and negative directions:
  - `x-1`, `x+1`, `y-1`, `y+1`, etc.
- Rotation is by 45 degrees per step:
  - `R+1`, `R+2`, `L+1`, `L+2`.
- Include the zero state:
  - `origin`, equivalent to `x_steps=0`, `y_steps=0`, `rotation_steps=0`.
- Generate states where:

```text
abs(x_steps) + abs(y_steps) + abs(rotation_steps) <= MAX_STEPS
```

- Default `MAX_STEPS = 4`, which currently generates 93 states per file.
- Output must be CSV-first and easy to map into `LayoutTask_Player` JSON.

## Solution

Main script:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\batch_variable_state_collision_layouttask_csv.py
```

This is a Rhino 8 / RhinoCommon Python script. It reads `.3dm` files in memory with `File3dm.Read`, duplicates and transforms `VARIABLE` geometry, then checks collisions against static environment objects.

Default Rhino 8 path:

```text
D:\PROSW\Rhino 8\System\Rhino.exe
```

The project memory file also records this path:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\AGENTS.md
```

## Collision Strategy

- Build an `RTree` from static environment object bounding boxes.
- For each candidate state:
  - copy `VARIABLE` geometry;
  - rotate around the whole group bounding-box center;
  - translate by step offsets;
  - query nearby environment objects through `RTree`;
  - run exact checks for Brep / Extrusion / Surface / Mesh.
- Curves were found to create false-looking failures, especially this helper line:

```text
4d7786a8-81f0-41b7-8ea0-1abd4a18194a
```

That object is a `LineCurve` on the `Default` layer in `armchairAndTeatable.3dm`. The current LayoutTask CSV run now reports only Brep collision failures.

## LayoutTask Alignment

`LayoutTask_Player` uses relative final state JSON in this shape:

```json
{
  "chair_01": {
    "dx_steps": 1,
    "dy_steps": 0,
    "rotation_steps": 0
  }
}
```

Relevant source files:

```text
D:\PROJECTS\web\LayoutTask\LayoutTask_Player\src\types\result.ts
D:\PROJECTS\web\LayoutTask\LayoutTask_Player\src\schemas\result.schema.ts
D:\PROJECTS\web\LayoutTask\LayoutTask_Player\src\core\encoder.ts
D:\PROJECTS\web\LayoutTask\LayoutTask_Player\tools\decoder\decoder-utils.ts
```

Important sign convention:

- `LayoutTask` uses `rotate_cw => rotation_steps + 1`.
- `LayoutTask` uses `rotate_ccw => rotation_steps - 1`.
- Therefore, the Rhino state label maps as:
  - `R+1` -> `rotation_steps = 1`
  - `L+1` -> `rotation_steps = -1`

## Output

Primary CSV output:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group\variable_state_collision_layouttask_style.csv
```

Current columns:

```csv
file_name,state_label,object,x_steps,y_steps,rotation_steps,final_state_mode,final_state_json,passed,notes
```

Example row:

```csv
armchairAndTeatable.3dm,"x-2,y-1,R+1",variable_group,-2,-1,1,relative,"{""variable_group"":{""dx_steps"":-2,""dy_steps"":-1,""rotation_steps"":1}}",False,collision:brep:...
```

This row maps directly to:

```json
{
  "variable_group": {
    "dx_steps": -2,
    "dy_steps": -1,
    "rotation_steps": 1
  }
}
```

## Current Run Summary

Latest LayoutTask CSV run:

```text
states per file: 93
total rows: 465
passed: 335
failed: 130
script error rows: 0
failure type: collision:brep
```

## Notes

- `origin` is included for every `.3dm` file.
- If desired, state ordering can be improved so `origin` appears first, followed by total step count.
- Rhino MCP automatic discovery did not find the custom Rhino install path; starting Rhino 8 manually from the registry path and sending `MCPStart` restored the MCP slot.

## First Scene Sampler Plan

This is still in brainstorming/design. Do not implement before the user confirms the remaining details.

### Goal

Create a Grasshopper-controllable scene sampler. Each scene places 4 of the 5 furniture models on 4 of the 5 points, leaves 1 point empty, applies per-model overall rotation, randomly samples each model's internal passed `VARIABLE` state, checks scene-level collisions, and only outputs/records the scene after all selected models pass.

### Minimal Script Count

Use 2 scripts for the first version:

1. Existing preprocessing script:

```text
scripts\batch_variable_state_collision_layouttask_csv.py
```

It produces each model's internal passed states.

2. New GH runtime sampler script, likely one of:

```text
room\scene_sampler.cs
scripts\gh_scene_sampler.py
```

It should handle slider decoding, model loading, state sampling, placement transforms, collision checks, preview output, and scene CSV records.

Avoid splitting into many helper scripts until the first version works.

### GH Controls

Recommended first-version sliders:

```text
empty_point_slider: 1-5
missing_model_slider: 1-5
permutation_slider: 1-24
angle_1_deg: degree value for occupied slot 1
angle_2_deg: degree value for occupied slot 2
angle_3_deg: degree value for occupied slot 3
angle_4_deg: degree value for occupied slot 4
random_seed_slider: integer
preview_geometry_enabled: false by default when block preview is used
```

Angle calculation belongs outside the sampler:

```text
360 constant + external GH slider/division logic -> angle_N_deg
```

The sampler does not read slider ranges and does not calculate angle steps. It receives
the final degree value directly. This keeps four one-to-one controls while allowing the
GH canvas outside the C# component to decide whether the angle comes from `360 / 12`,
`360 / 8`, a single shared angle, or any other construction. `scene_state_json` records
the resolved four values as `angles_deg` and each placement's `angle_deg`.

`preview_geometry_enabled=false` skips the heavy Grasshopper geometry/color/id trees.
The material-preserving Rhino block instance preview and `scene_state_json` still update.

### Performance Controls

- `collision_enabled=false`: fastest live preview; skips scene-level collision retries.
- `collision_enabled=true`, `collision_mode=bbox_fast`: live collision guard using bounding boxes only.
- `collision_enabled=true`, `collision_mode=exact`: slower final validation using Brep/Mesh/Curve checks.
- Block preview reuses existing Rhino instance objects when possible, updating transforms instead of deleting and reinserting every solve.

Recommended default while dragging sliders is `collision_enabled=false`. Turn collision
back on for pre-generation validation, because `bbox_fast` can be intentionally
conservative and may reject some usable arrangements due to bounding-box overlap.

### Runtime Logic

- Use GH sliders to control the external scene combination.
- Do not exhaustively combine internal action states.
- For each selected model, randomly sample from its own `passed=True` internal state list.
- If one model fails the scene-level collision check, resample only that model's internal state.
- Continue until all selected models pass, or until `max_attempts_per_model` / `max_attempts_per_scene` is reached.
- Failed intermediate attempts should not be output or recorded.

### Model Organization

Each loaded `.3dm` should be managed by `model_id + layer_name`, not layer name alone:

```text
M01:GROUP
M01:VARIABLE
M02:GROUP
M02:VARIABLE
```

This prevents different models' `VARIABLE` layers from mixing.

First version used GH data tree / in-memory geometry management for live preview. Material quality was not good enough because GH `Custom Preview` color output cannot preserve bitmap textures, so the active material-preserving path now uses Rhino block instances instead of exploded baked geometry.

### Two-Stage Block Preview

Run `scripts/prepare_model_blocks.py` in Rhino before using block preview mode. It reads the five matched `.3dm` files, splits each model into two sibling block definitions, and preserves the original WorldXY coordinate frame:

```text
SceneSampler::M01::<model-name>::GROUP
SceneSampler::M01::<model-name>::VARIABLE
```

The GH sampler then inserts temporary `InstanceObject`s on:

```text
__SCENE_SAMPLER_BLOCK_PREVIEW__
```

The preview layer is cleared and rebuilt on each enabled solve. GROUP instances use the overall placement transform. VARIABLE instances use the same placement transform plus the sampled internal action transform. This keeps the source `.3dm` GROUP/VARIABLE relative position while allowing VARIABLE to move independently.

### Transform Order

User preference for the scene sampler:

```text
overall model placement/rotation first in scene logic,
then apply the selected internal VARIABLE action in the model's local frame.
```

Implementation can represent this as:

```text
GROUP_final    = placement_transform * GROUP_original
VARIABLE_final = placement_transform * internal_action_transform * VARIABLE_original
```

This makes the internal action follow the placed model's local orientation in the final scene.

### Scene-Level Collision

The independent collision checker should test each selected model's final `VARIABLE` geometry against all "other" geometry:

- its own `GROUP`;
- other models' `GROUP`;
- other models' `VARIABLE`;
- user-supplied external obstacles/context;
- room/static GH geometry.

If any interaction/collision is detected, the sampled state is rejected.

### Scene Record

Successful scenes should be written to a scene CSV. Recommended compact columns:

```csv
scene_id,scene_index,seed,empty_point,missing_model,passed,attempts_total,scene_state,notes
```

`scene_state` should be a JSON string that records all placements:

```json
{
  "empty_point": "P05",
  "missing_model": "M02",
  "placements": [
    {
      "slot": 1,
      "point_id": "P01",
      "model_id": "M01",
      "file_name": "armchairAndTeatable.3dm",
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
      "attempts": 1
    }
  ]
}
```

### Remaining Brainstorm Questions

- Is GH preview material fidelity good enough, or must final screenshots use Rhino-rendered block/material display?
- Should collision check ignore curves by default and only treat Brep/Mesh/Extrusion as solid obstacles?
- What exact external context/obstacle input type should the GH component accept?
- What max attempt values should be exposed as sliders or inputs?
- Should failed scenes be omitted entirely, or written to a separate failure CSV for debugging?

## 2026-06-13 Incremental Progress

Current GH/block sampler version is usable and no longer feels slow in live mode.

Important runtime issue found: if a new Rhino document is opened, the GH sampler may show no furniture models even though the component is running. The root cause is that the Rhino document has no `SceneSampler::...` block definitions loaded. In that state GH reports an error like:

```text
Block definition not found: SceneSampler::M05::sofaAndTeatable::GROUP
```

Fix: run the block preparation script once in the active Rhino document before using block preview:

```text
scripts\prepare_model_blocks.py
```

After running it through MCP, the document contained 10 block definitions and the GH sampler inserted 8 preview block instances on:

```text
__SCENE_SAMPLER_BLOCK_PREVIEW__
```

Verified live settings:

```text
preview_geometry_enabled = false
block_preview_enabled = true
collision_enabled = false
collision_mode = bbox_fast
```

This mode keeps interaction fast. `collision_enabled` is the main speed switch; exact collision should only be used for final validation, not while dragging sliders.
