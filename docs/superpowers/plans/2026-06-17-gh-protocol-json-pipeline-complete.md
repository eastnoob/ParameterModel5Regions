# GH Protocol JSON Pipeline Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a complete Rhino/Grasshopper-side protocol JSON output pipeline whose string outputs can be captured by `StimuliGenerator` and later assembled into `LayoutTask_Player`-compatible `layouttask.batch.v1` JSON.

**Architecture:** Keep `LayoutTask_Player` unchanged. Add small GH C# script operators that output protocol-native JSON fragments with stable output nicknames, then add a post-capture assembler that reads `StimuliGenerator` CSV rows and merges captured `trial_protocol_json` / asset-library fragments into a complete batch. The JSON shapes must match `D:\PROJECTS\web\LayoutTask\LayoutTask_Player\protocol\schemas\layouttask.batch.schema.json`.

**Tech Stack:** Rhino 8, Grasshopper C# Script, RhinoCommon, `System.Text.Json`, `StimuliGenerator` Record Data capture, optional Python post-capture batch assembler, existing `LayoutTask_Player` `validate-batch` command.

---

## Plan Scope

This is the complete end-to-end plan, not a first-version-only plan.

The work is complete only after the Rhino/GH parameter model can emit protocol-shaped JSON, `StimuliGenerator` can capture stable single-string fields, the captured rows can be assembled into a `layouttask.batch.v1` package, and the existing `LayoutTask_Player` validator accepts the result.

The plan is intentionally split into stages so each stage can be tested independently:

1. Add protocol formatter source files.
2. Add a post-capture CSV-to-batch assembler.
3. Validate with a local fixture before touching the GH canvas.
4. Deploy the formatter components into `gha\5points.gh`.
5. Capture one real row through `StimuliGenerator`.
6. Assemble the captured row into a LayoutTask package.
7. Validate the package with `LayoutTask_Player`.
8. Document the final connection map and operating commands.

No stage is considered the final deliverable by itself.

## Current Context

Main GH file:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\gha\5points.gh
```

Existing room generator:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\divide.cs
```

Existing furniture scene sampler:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_sampler.cs
```

LayoutTask protocol reference:

```text
D:\PROJECTS\web\LayoutTask\LayoutTask_Player\protocol
D:\PROJECTS\web\LayoutTask\LayoutTask_Player\protocol\schemas\layouttask.batch.schema.json
D:\PROJECTS\web\LayoutTask\LayoutTask_Player\protocol\rhino.md
```

StimuliGenerator capture rule:

```text
C:\Users\tianf\source\repos\StimuliGenerator\GrasshopperParameterAdapters\RecordDataProbeService.cs
```

It captures connected GH output params by:

- using output `NickName` as the CSV/SQLite metric column name;
- using each value's `ToString()` as the stored value;
- flattening lists into `name_0`, `name_1`, etc.

Therefore every protocol output that should stay atomic must be a single string item.

## Non-Negotiable Constraints

- Do not modify `LayoutTask_Player` task tools.
- Do not require Rhino/GH to run TypeScript.
- Do not output a custom protocol that needs later field translation.
- Do not bake visible protocol/debug geometry.
- Do not add `room\room.3dm` or `room\room.3dmbak`.
- Keep JSON fragments valid standard JSON, not JSON5.
- Keep `trial_protocol_json` directly shaped as a `layouttask.batch.v1` trial object.
- Keep object asset libraries directly shaped as `layouttask.assets.objects.v1`.
- Keep background asset libraries directly shaped as `layouttask.assets.backgrounds.v1`.

## Final Data Flow

```text
divide.cs
  -> RoomProtocolFormatter
  -> world_json
  -> background_json
  -> collision_json
  -> background_assets_json

scene_sampler.cs + points + asset config
  -> FurnitureProtocolFormatter
  -> objects_json
  -> object_assets_json
  -> furniture_notes

world_json + background_json + collision_json + objects_json + task_id/qid
  -> TrialProtocolAssembler
  -> trial_protocol_json
  -> protocol_status
  -> protocol_notes

StimuliGenerator Record Data
  captures:
    trial_protocol_json
    object_assets_json
    background_assets_json
    protocol_status
    protocol_notes

Post-capture assembler
  reads StimuliGenerator CSV/SQLite export
  -> batch.json
  -> assets/objects.json
  -> assets/backgrounds.json

LayoutTask_Player existing validator
  validates batch.json
```

## Files To Create

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\RoomProtocolFormatter.cs
D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\FurnitureProtocolFormatter.cs
D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\TrialProtocolAssembler.cs
D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\assemble_protocol_batch_from_stimuli_csv.py
D:\PROJECTS\RhinoGH\ParameterModel5Regions\notes\gh-protocol-json-pipeline.md
```

Files to modify only when deploying to GH:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\gha\5points.gh
```

## Stable Output Nicknames

These output nicknames must be used exactly, because `StimuliGenerator` records them as column names:

```text
world_json
background_json
collision_json
objects_json
object_assets_json
background_assets_json
trial_protocol_json
protocol_status
protocol_notes
```

The recommended `Record Data` inputs are:

```text
trial_protocol_json
object_assets_json
background_assets_json
protocol_status
protocol_notes
```

Intermediate outputs may stay unconnected to `Record Data`.

---

## Task 1: Create Protocol Folder And Notes

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\.gitkeep`
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\notes\gh-protocol-json-pipeline.md`

- [ ] **Step 1: Create the folder**

Run:

```powershell
New-Item -ItemType Directory -Force D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol
```

Expected: folder exists.

- [ ] **Step 2: Add `.gitkeep`**

Create:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\.gitkeep
```

Content:

```text
Protocol formatter C# script sources live in this folder.
```

- [ ] **Step 3: Add the pipeline note**

Create:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\notes\gh-protocol-json-pipeline.md
```

Content:

```markdown
# GH Protocol JSON Pipeline

The Rhino/GH side outputs protocol-native JSON strings for `StimuliGenerator` to capture.

The output fragments must match `LayoutTask_Player/protocol` shapes:

- `trial_protocol_json`: one `layouttask.batch.v1` trial object.
- `object_assets_json`: one `layouttask.assets.objects.v1` object library fragment.
- `background_assets_json`: one `layouttask.assets.backgrounds.v1` background library fragment.

`StimuliGenerator` records connected output nicknames as metric column names, so output nicknames are part of the contract.

The LayoutTask tools are not modified. They are used only later for validation/compilation.
```

- [ ] **Step 4: Verify**

Run:

```powershell
Test-Path D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\.gitkeep
Test-Path D:\PROJECTS\RhinoGH\ParameterModel5Regions\notes\gh-protocol-json-pipeline.md
```

Expected: both print `True`.

---

## Task 2: Implement `RoomProtocolFormatter.cs`

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\RoomProtocolFormatter.cs`

**Purpose:** Convert `divide.cs` room geometry outputs into protocol-native `world`, `background`, `collision`, and background asset JSON strings.

**RunScript inputs:**

```text
Curve boundary
object coarseCells
string room_id
string background_asset_key
string background_asset_src
double grid_size
bool include_collision
```

**RunScript outputs:**

```text
world_json
background_json
collision_json
background_assets_json
room_protocol_status
room_protocol_notes
```

- [ ] **Step 1: Create standard GH C# script shell**

Create `RoomProtocolFormatter.cs` with standard GH C# usings:

```csharp
// Grasshopper Script Instance
#region Usings
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Rhino;
using Rhino.Geometry;

using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
#endregion
```

Use this `JsonSerializerOptions` inside `Script_Instance`:

```csharp
private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
{
    WriteIndented = false
};
```

- [ ] **Step 2: Implement `RunScript` signature**

Use this exact signature:

```csharp
private void RunScript(
    Curve boundary,
    object coarseCells,
    string room_id,
    string background_asset_key,
    string background_asset_src,
    double grid_size,
    bool include_collision,
    ref object world_json,
    ref object background_json,
    ref object collision_json,
    ref object background_assets_json,
    ref object room_protocol_status,
    ref object room_protocol_notes)
```

- [ ] **Step 3: Implement fallback-safe room bounds**

Inside `RunScript`, compute a valid bbox from `boundary`:

```csharp
List<string> notes = new List<string>();
try
{
    if (boundary == null)
        throw new InvalidOperationException("boundary is required.");

    BoundingBox bbox = boundary.GetBoundingBox(true);
    if (!bbox.IsValid)
        throw new InvalidOperationException("boundary bbox is invalid.");

    string roomId = SafeId(room_id, "room_001");
    string bgKey = SafeId(background_asset_key, roomId + "_bg");
    string bgSrc = string.IsNullOrWhiteSpace(background_asset_src)
        ? "assets/backgrounds/" + bgKey + ".svg"
        : background_asset_src.Trim().Replace("\\", "/");

    double width = bbox.Max.X - bbox.Min.X;
    double height = bbox.Max.Y - bbox.Min.Y;
    if (width <= RhinoMath.ZeroTolerance || height <= RhinoMath.ZeroTolerance)
        throw new InvalidOperationException("boundary bbox has non-positive width or height.");

    double resolvedGrid = grid_size > RhinoMath.ZeroTolerance ? grid_size : 500.0;
```

- [ ] **Step 4: Emit `world_json`**

Build exactly:

```csharp
JsonObject world = new JsonObject
{
    ["viewBox"] = new JsonObject
    {
        ["x"] = bbox.Min.X,
        ["y"] = bbox.Min.Y,
        ["width"] = width,
        ["height"] = height
    },
    ["origin"] = new JsonObject
    {
        ["x"] = bbox.Min.X,
        ["y"] = bbox.Min.Y
    },
    ["grid"] = new JsonObject
    {
        ["size"] = resolvedGrid,
        ["visible"] = true,
        ["snap"] = true,
        ["origin"] = new JsonObject
        {
            ["x"] = bbox.Min.X,
            ["y"] = bbox.Min.Y
        }
    }
};
```

- [ ] **Step 5: Emit `background_json`**

Build exactly:

```csharp
JsonObject background = new JsonObject
{
    ["asset"] = bgKey,
    ["x"] = bbox.Min.X,
    ["y"] = bbox.Min.Y,
    ["width"] = width,
    ["height"] = height
};
```

- [ ] **Step 6: Emit `collision_json`**

If `include_collision` is true, emit a minimal contain polygon from `boundary.TryGetPolyline(...)`. If the boundary cannot produce a closed polyline, emit an empty string and add a note.

Expected collision object:

```json
{
  "enabled": true,
  "mode": "discrete",
  "areas": [
    {
      "id": "room_contain",
      "type": "contain",
      "shape": "polygon",
      "points": [
        { "x": 0, "y": 0 }
      ]
    }
  ]
}
```

Use `"shape": "rect"` only if a later test confirms rectangle collision is preferred.

- [ ] **Step 7: Emit `background_assets_json`**

Build exactly:

```csharp
JsonObject backgroundLibrary = new JsonObject
{
    ["schema"] = "layouttask.assets.backgrounds.v1",
    ["backgrounds"] = new JsonObject
    {
        [bgKey] = new JsonObject
        {
            ["type"] = "svg",
            ["src"] = bgSrc,
            ["intrinsic_unit"] = "cad_unit"
        }
    }
};
```

- [ ] **Step 8: Set outputs**

On success:

```csharp
world_json = world.ToJsonString(JsonOptions);
background_json = background.ToJsonString(JsonOptions);
collision_json = include_collision && collision != null ? collision.ToJsonString(JsonOptions) : "";
background_assets_json = backgroundLibrary.ToJsonString(JsonOptions);
room_protocol_status = "ok";
room_protocol_notes = string.Join("\n", notes);
```

On exception:

```csharp
world_json = "";
background_json = "";
collision_json = "";
background_assets_json = "";
room_protocol_status = "error";
room_protocol_notes = ex.Message;
```

- [ ] **Step 9: Add helper `SafeId`**

Use:

```csharp
private string SafeId(string value, string fallback)
{
    string raw = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    List<char> chars = new List<char>();
    foreach (char ch in raw)
    {
        if (char.IsLetterOrDigit(ch) || ch == '_' || ch == '-')
            chars.Add(char.ToLowerInvariant(ch));
        else if (char.IsWhiteSpace(ch) || ch == '.')
            chars.Add('_');
    }
    string result = new string(chars.ToArray()).Trim('_');
    return string.IsNullOrWhiteSpace(result) ? fallback : result;
}
```

- [ ] **Step 10: Static verify**

Run:

```powershell
rg -n "layouttask.assets.backgrounds.v1|world_json|background_json|collision_json|SafeId" D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\RoomProtocolFormatter.cs
```

Expected: all terms are present.

---

## Task 3: Implement `FurnitureProtocolFormatter.cs`

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\FurnitureProtocolFormatter.cs`

**Purpose:** Convert `scene_sampler.cs` `scene_state_json` and placement points into protocol-native object array JSON and object asset library JSON.

**RunScript inputs:**

```text
string scene_state_json
List<Point3d> points
string asset_config_json
string variable_behavior_template
double move_step
double rotation_step
```

**RunScript outputs:**

```text
objects_json
object_assets_json
furniture_protocol_status
furniture_protocol_notes
```

- [ ] **Step 1: Implement expected asset config format**

Document inside the file header that `asset_config_json` must be:

```json
{
  "schema": "parameter_model_assets.v1",
  "models": {
    "M01": {
      "group_asset": "m01_armchair_group",
      "variable_asset": "m01_armchair_variable",
      "group_src": "assets/objects/m01_armchair_group.svg",
      "variable_src": "assets/objects/m01_armchair_variable.svg",
      "default_width": 1200,
      "default_height": 800,
      "anchor": "center"
    }
  }
}
```

- [ ] **Step 2: Parse `scene_state_json` as `JsonNode`**

Use `JsonNode.Parse(scene_state_json)` and require:

```text
placements
```

If missing, output `furniture_protocol_status = "error"`.

- [ ] **Step 3: For each placement, resolve model and point**

Read these fields from each placement:

```text
model_id
file_name
point_id
point_index
angle_deg
variable_state_label
variable_state.dx_steps
variable_state.dy_steps
variable_state.rotation_steps
```

If `point_index` is 1-based, map to `points[point_index - 1]`.

- [ ] **Step 4: Emit GROUP object**

For each placement, emit:

```json
{
  "id": "scene_from_runner_m01_group",
  "role": "fixed",
  "group_id": "scene_from_runner_m01",
  "asset": "m01_armchair_group",
  "x": 1000,
  "y": 2000,
  "rotation": 30,
  "anchor": "center",
  "behavior": {
    "config": {
      "movement": { "mode": "none" },
      "free_drag": { "enabled": false }
    }
  },
  "collision": { "enabled": true, "shape": "box", "padding": 0 }
}
```

Use placeholder scene prefix:

```text
scene_from_runner
```

The final `task_id`/scene id may be replaced after `StimuliGenerator` knows `CombinationId`.

- [ ] **Step 5: Emit VARIABLE object**

Compute:

```text
variable_x = point.X + dx_steps * move_step
variable_y = point.Y + dy_steps * move_step
variable_rotation = angle_deg + rotation_steps * rotation_step
```

Emit:

```json
{
  "id": "scene_from_runner_m01_variable",
  "role": "variable",
  "group_id": "scene_from_runner_m01",
  "asset": "m01_armchair_variable",
  "x": 1500,
  "y": 2000,
  "rotation": 75,
  "anchor": "center",
  "behavior": { "template": "drag500_rotate45_limited" },
  "initial_state_label": "x+1,y-2,L+1",
  "target": {
    "relative": {
      "dx_steps": 1,
      "dy_steps": -2,
      "rotation_steps": -1
    },
    "absolute": {
      "x": 1500,
      "y": 2000,
      "rotation_deg": 75
    }
  },
  "collision": { "enabled": true, "shape": "box", "padding": 0 }
}
```

- [ ] **Step 6: Emit object asset library**

For each model in `asset_config_json`, emit both group and variable assets:

```json
{
  "schema": "layouttask.assets.objects.v1",
  "objects": {
    "m01_armchair_group": {
      "type": "svg",
      "src": "assets/objects/m01_armchair_group.svg",
      "default_width": 1200,
      "default_height": 800,
      "anchor": "center"
    },
    "m01_armchair_variable": {
      "type": "svg",
      "src": "assets/objects/m01_armchair_variable.svg",
      "default_width": 1200,
      "default_height": 800,
      "anchor": "center"
    }
  }
}
```

- [ ] **Step 7: Set outputs**

On success:

```csharp
objects_json = objectsArray.ToJsonString(JsonOptions);
object_assets_json = objectLibrary.ToJsonString(JsonOptions);
furniture_protocol_status = "ok";
furniture_protocol_notes = string.Join("\n", notes);
```

On exception, emit empty JSON strings and status `error`.

- [ ] **Step 8: Static verify**

Run:

```powershell
rg -n "layouttask.assets.objects.v1|objects_json|object_assets_json|drag500_rotate45_limited|scene_from_runner" D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\FurnitureProtocolFormatter.cs
```

Expected: all terms are present.

---

## Task 4: Implement `TrialProtocolAssembler.cs`

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\TrialProtocolAssembler.cs`

**Purpose:** Merge protocol-native fragments into one valid `layouttask.batch.v1` trial object JSON string.

**RunScript inputs:**

```text
string qid
string task_id
string world_json
string background_json
string collision_json
string objects_json
string scene_state_json
string display_image_src
```

**RunScript outputs:**

```text
trial_protocol_json
protocol_status
protocol_notes
```

- [ ] **Step 1: Use exact `RunScript` signature**

```csharp
private void RunScript(
    string qid,
    string task_id,
    string world_json,
    string background_json,
    string collision_json,
    string objects_json,
    string scene_state_json,
    string display_image_src,
    ref object trial_protocol_json,
    ref object protocol_status,
    ref object protocol_notes)
```

- [ ] **Step 2: Parse required fragments**

Require:

```text
world_json
background_json
objects_json
```

Allow `collision_json`, `scene_state_json`, and `display_image_src` to be empty.

- [ ] **Step 3: Resolve `task_id`**

If `task_id` is empty, use:

```text
scene_from_runner
```

Sanitize with the same filename-safe pattern:

```text
^[A-Za-z0-9_-]+$
```

Do not use random IDs here.

- [ ] **Step 4: Resolve `qid`**

If `qid` is empty, use:

```text
Q_FROM_RUNNER
```

- [ ] **Step 5: Build trial object**

Emit:

```json
{
  "qid": "Q_FROM_RUNNER",
  "task_id": "scene_from_runner",
  "world": {},
  "background": {},
  "objects": [],
  "metadata": {
    "source": "rhino",
    "scene_state_json": "..."
  }
}
```

Important: `metadata.scene_state_json` must be a string because current LayoutTask schema only allows scalar metadata values.

- [ ] **Step 6: Add optional collision**

If `collision_json` parses to an object, add:

```json
"collision": { ... }
```

- [ ] **Step 7: Add optional display image**

If `display_image_src` is non-empty, add:

```json
"display_image": {
  "enabled": true,
  "src": "assets/display-images/example.svg",
  "alt": "Reference image"
}
```

- [ ] **Step 8: Static verify**

Run:

```powershell
rg -n "trial_protocol_json|scene_state_json|Q_FROM_RUNNER|scene_from_runner|display_image" D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\protocol\TrialProtocolAssembler.cs
```

Expected: all terms are present.

---

## Task 5: Implement Post-Capture Batch Assembler

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\assemble_protocol_batch_from_stimuli_csv.py`

**Purpose:** Read a `StimuliGenerator` CSV export and combine captured protocol JSON columns into complete `batch.json`, `assets/objects.json`, and `assets/backgrounds.json`.

This script is outside Rhino/GH. It does not modify `LayoutTask_Player`.

**Inputs:**

```text
--csv <StimuliGenerator data.csv path>
--out <output folder>
--experiment-id <id>
--title <title>
```

**Required CSV columns:**

```text
trial_protocol_json
object_assets_json
background_assets_json
```

- [ ] **Step 1: Create CLI skeleton**

Create the file with:

```python
import argparse
import csv
import json
import os
from pathlib import Path


def parse_args():
    parser = argparse.ArgumentParser()
    parser.add_argument("--csv", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--experiment-id", required=True)
    parser.add_argument("--title", default="")
    return parser.parse_args()
```

- [ ] **Step 2: Read rows and parse JSON columns**

Implement:

```python
def load_rows(csv_path):
    with open(csv_path, "r", encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def parse_json_cell(row, name, required=True):
    value = (row.get(name) or "").strip()
    if not value:
        if required:
            raise ValueError(f"Missing required column value: {name}")
        return None
    return json.loads(value)
```

- [ ] **Step 3: Replace placeholder task IDs using row identity**

For each row, compute:

```python
task_id = "scene_" + first available of:
  CombinationId
  combination_id
  RowIndex
  row index formatted as 000001
```

If `trial["task_id"]` is `"scene_from_runner"`, replace it.

Also replace object IDs and group IDs containing `"scene_from_runner"` with the resolved `task_id`.

- [ ] **Step 4: Merge asset libraries**

Merge all `object_assets_json.objects` into one dictionary.

Merge all `background_assets_json.backgrounds` into one dictionary.

If duplicate keys have identical JSON, keep one.

If duplicate keys have conflicting JSON, raise an error.

- [ ] **Step 5: Write output package**

Write:

```text
<out>\batch.json
<out>\assets\objects.json
<out>\assets\backgrounds.json
```

`batch.json` must be:

```json
{
  "schema": "layouttask.batch.v1",
  "experiment_id": "...",
  "title": "...",
  "shared": {
    "asset_library": "assets/objects.json",
    "background_library": "assets/backgrounds.json",
    "behavior_library": "behaviors/behaviors.json",
    "flow": { "mode": "direct_reconstruction" }
  },
  "trials": []
}
```

Do not create or modify behavior files in this task.

- [ ] **Step 6: Add command example to script docstring**

Include:

```text
pixi run python scripts\assemble_protocol_batch_from_stimuli_csv.py --csv C:\runs\data.csv --out C:\runs\layouttask-source --experiment-id parameter_model_5regions_v1 --title "Parameter Model 5 Regions"
```

- [ ] **Step 7: Static verify**

Run:

```powershell
rg -n "trial_protocol_json|object_assets_json|background_assets_json|layouttask.batch.v1|scene_from_runner" D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\assemble_protocol_batch_from_stimuli_csv.py
```

Expected: all terms are present.

---

## Task 6: Add A Minimal Local Fixture Test

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\fixtures\stimuli_protocol_minimal.csv`

- [ ] **Step 1: Create fixture folder**

Run:

```powershell
New-Item -ItemType Directory -Force D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\fixtures
```

- [ ] **Step 2: Create one-row fixture CSV**

Create a CSV with columns:

```text
CombinationId,trial_protocol_json,object_assets_json,background_assets_json
```

Use one valid trial JSON string containing:

```json
{
  "qid": "Q_FROM_RUNNER",
  "task_id": "scene_from_runner",
  "world": {
    "viewBox": { "x": 0, "y": 0, "width": 8000, "height": 8000 },
    "origin": { "x": 0, "y": 0 },
    "grid": { "size": 500, "visible": true, "snap": true }
  },
  "background": { "asset": "room_scene_0001_bg", "x": 0, "y": 0, "width": 8000, "height": 8000 },
  "objects": [
    {
      "id": "scene_from_runner_m01_variable",
      "asset": "m01_armchair_variable",
      "x": 1000,
      "y": 2000,
      "rotation": 0,
      "behavior": { "template": "drag500_rotate45_limited" },
      "role": "variable",
      "group_id": "scene_from_runner_m01"
    }
  ]
}
```

- [ ] **Step 3: Run assembler on fixture**

Run:

```powershell
pixi run python D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\assemble_protocol_batch_from_stimuli_csv.py --csv D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\fixtures\stimuli_protocol_minimal.csv --out D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\fixtures\layouttask-source --experiment-id parameter_model_5regions_v1 --title "Parameter Model 5 Regions"
```

Expected:

```text
batch.json written
assets/objects.json written
assets/backgrounds.json written
```

- [ ] **Step 4: Validate with LayoutTask existing tool**

Run from:

```text
D:\PROJECTS\web\LayoutTask\LayoutTask_Player
```

Command:

```powershell
pixi run validate-batch --input D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\fixtures\layouttask-source\batch.json
```

Expected: JSON output with `"valid": true`.

---

## Task 7: Deploy Operators To GH Canvas

**Files:**
- Modify via Rhino/Grasshopper: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\gha\5points.gh`

**Purpose:** Add three C# Script components and connect them after `divide.cs` and `scene_sampler.cs`.

- [ ] **Step 1: Place `RoomProtocolFormatter`**

Inputs:

```text
boundary
coarseCells
room_id
background_asset_key
background_asset_src
grid_size
include_collision
```

Outputs:

```text
world_json
background_json
collision_json
background_assets_json
room_protocol_status
room_protocol_notes
```

Connect:

```text
divide.cs boundary -> boundary
divide.cs coarseCells -> coarseCells
Panel "room_001" -> room_id
Panel "room_scene_0001_bg" -> background_asset_key
Panel "assets/backgrounds/room_scene_0001_bg.svg" -> background_asset_src
Slider 500 -> grid_size
Boolean false or true -> include_collision
```

- [ ] **Step 2: Place `FurnitureProtocolFormatter`**

Inputs:

```text
scene_state_json
points
asset_config_json
variable_behavior_template
move_step
rotation_step
```

Connect:

```text
scene_sampler.cs scene_state_json -> scene_state_json
same five placement points used by scene_sampler.cs -> points
Panel asset config JSON -> asset_config_json
Panel "drag500_rotate45_limited" -> variable_behavior_template
Slider 500 -> move_step
Slider 45 -> rotation_step
```

Outputs:

```text
objects_json
object_assets_json
furniture_protocol_status
furniture_protocol_notes
```

- [ ] **Step 3: Place `TrialProtocolAssembler`**

Inputs:

```text
qid
task_id
world_json
background_json
collision_json
objects_json
scene_state_json
display_image_src
```

Connect:

```text
Panel "Q_FROM_RUNNER" -> qid
Panel "scene_from_runner" -> task_id
RoomProtocolFormatter world_json -> world_json
RoomProtocolFormatter background_json -> background_json
RoomProtocolFormatter collision_json -> collision_json
FurnitureProtocolFormatter objects_json -> objects_json
scene_sampler.cs scene_state_json -> scene_state_json
Panel "" -> display_image_src
```

Outputs:

```text
trial_protocol_json
protocol_status
protocol_notes
```

- [ ] **Step 4: Connect to StimuliGenerator Record Data**

Connect these output params to `StimuliGenerator` `Record Data`:

```text
trial_protocol_json
object_assets_json
background_assets_json
protocol_status
protocol_notes
```

Do not connect intermediate list outputs if they would flatten into many CSV columns.

- [ ] **Step 5: Save GH file**

Save:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\gha\5points.gh
```

---

## Task 8: Runtime GH Verification

**Files:**
- Read/verify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\gha\5points.gh`

- [ ] **Step 1: Solve GH canvas**

Use Rhino MCP or manually solve Grasshopper.

Expected:

```text
protocol_status = ok
trial_protocol_json is non-empty
object_assets_json is non-empty
background_assets_json is non-empty
```

- [ ] **Step 2: Copy `trial_protocol_json` to a temporary file**

Save captured string as:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\fixtures\single_trial_from_gh.json
```

- [ ] **Step 3: Parse JSON**

Run:

```powershell
pixi run python -m json.tool D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\fixtures\single_trial_from_gh.json
```

Expected: formatted JSON prints without parse errors.

- [ ] **Step 4: Run one StimuliGenerator capture**

Use `StimuliGenerator` to run one row and ensure the output CSV/SQLite contains columns:

```text
trial_protocol_json
object_assets_json
background_assets_json
protocol_status
protocol_notes
```

- [ ] **Step 5: Assemble batch from captured CSV**

Run:

```powershell
pixi run python D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\assemble_protocol_batch_from_stimuli_csv.py --csv <captured-data.csv> --out <captured-output>\layouttask-source --experiment-id parameter_model_5regions_v1 --title "Parameter Model 5 Regions"
```

Expected:

```text
batch.json
assets/objects.json
assets/backgrounds.json
```

- [ ] **Step 6: Validate assembled batch**

Run from `D:\PROJECTS\web\LayoutTask\LayoutTask_Player`:

```powershell
pixi run validate-batch --input <captured-output>\layouttask-source\batch.json
```

Expected: `"valid": true`.

---

## Task 9: Documentation And Handoff

**Files:**
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\notes\gh-protocol-json-pipeline.md`

- [ ] **Step 1: Add final connection map**

Append:

```markdown
## GH Connection Map

`StimuliGenerator Record Data` should capture only stable single-string JSON outputs:

- `trial_protocol_json`
- `object_assets_json`
- `background_assets_json`
- `protocol_status`
- `protocol_notes`

Do not connect list-valued intermediate data to `Record Data`, because StimuliGenerator flattens list values into numbered columns.
```

- [ ] **Step 2: Add post-capture command**

Append:

```markdown
## Post-Capture Batch Assembly

After a StimuliGenerator run, assemble protocol output with:

```powershell
pixi run python D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\assemble_protocol_batch_from_stimuli_csv.py --csv <data.csv> --out <layouttask-source> --experiment-id parameter_model_5regions_v1 --title "Parameter Model 5 Regions"
```

Then validate with the existing LayoutTask tool:

```powershell
cd D:\PROJECTS\web\LayoutTask\LayoutTask_Player
pixi run validate-batch --input <layouttask-source>\batch.json
```
```

- [ ] **Step 3: Record known limitations**

Append:

```markdown
## Known Limitations

- `scene_from_runner` is a placeholder and should be replaced by the post-capture assembler using `CombinationId`.
- Metadata must stay scalar in the current LayoutTask schema; nested source data should be stringified.
- Asset SVG files are referenced but not generated by this formatter pipeline.
- Y-axis mapping is assumed to match the current LayoutTask world convention; verify visually before production use.
```

- [ ] **Step 4: Final status check**

Run:

```powershell
jj status
```

Expected:

- new protocol formatter files are tracked;
- new assembler script is tracked;
- notes are tracked;
- `room\room.3dm` and `room\room.3dmbak` are still not added.

---

## Completion Criteria

The pipeline is complete when all are true:

- `RoomProtocolFormatter` emits valid `world_json`, `background_json`, `background_assets_json`.
- `FurnitureProtocolFormatter` emits valid `objects_json`, `object_assets_json`.
- `TrialProtocolAssembler` emits valid `trial_protocol_json`.
- `StimuliGenerator` captures protocol JSON outputs as stable columns.
- The post-capture assembler builds `batch.json`, `assets/objects.json`, and `assets/backgrounds.json`.
- `LayoutTask_Player` existing `validate-batch` accepts the assembled `batch.json`.
- No changes are required in `LayoutTask_Player`.

## Execution Recommendation

Use inline execution if deploying directly into the active GH canvas in the same session.

Use subagent-driven execution only for the non-GH tasks:

- implementing the three `.cs` formatter source files;
- implementing the CSV post-capture assembler;
- writing fixture tests and documentation.

The final GH wiring should be done by the main agent or the user, because it depends on the live `5points.gh` canvas state and exact component positions.
