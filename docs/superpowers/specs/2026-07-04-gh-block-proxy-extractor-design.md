# GH Block Proxy Extractor Design

Date: 2026-07-04

## Goal

Expose the current parameterized furniture block state to Grasshopper so downstream GH tools can extract named proxy geometry from the active block definitions after every slider-driven scene update.

The current furniture scene behavior must stay unchanged:

- 5 furniture models fill 5 placement points.
- Existing train shift, point/model angle sliders, random passed state selection, replay fields, and protocol outputs remain unchanged.
- StimuliGenerator wiring and combination space are not part of this change.
- No model file cleanup, material cleanup, proxy deletion, or block definition rewriting.

## Current Context

Active GH file:

```text
D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617-4 in 5.gh
```

Core component:

```text
SceneSampler
```

Current mode observed through MCP:

```text
embedded-block mode
model_folder ignored
Rhino document block definitions are source of geometry
```

Useful reference file:

```text
D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\funitures\group (2)\select proxy.gh
```

That file contains a fast Py3 proxy selection script and a slower C# equivalent. The Py3 logic is the preferred basis.

## Design

### 1. Add `block_context_json` to `SceneSampler`

Add one output to `SceneSampler`:

```text
block_context_json
```

This output is a JSON array. It describes the current scene's block references without expanding block geometry.

Each current furniture placement emits two entries:

- one `GROUP`
- one `VARIABLE`

Shape:

```json
[
  {
    "model_id": "M01",
    "file_name": "armchairAndTeatable.3dm",
    "point_id": "P03",
    "point_index": 3,
    "part": "GROUP",
    "block_definition_name": "IPE::M01::GROUP",
    "final_transform": [1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1],
    "variable_state_label": "x+2,y-2"
  }
]
```

`final_transform` is a 16-number row-major Rhino transform. It is the current world transform for that block part after point placement, train shift, angle, and variable movement are applied.

For `GROUP`, `final_transform` is the group placement transform.

For `VARIABLE`, `final_transform` is the group placement transform plus the selected variable state movement/rotation.

### 2. Add a Py3 `BlockProxyExtractor`

Add one GH Python 3 Script component:

```text
BlockProxyExtractor
```

Inputs:

```text
block_context_json
proxy_group
```

Default `proxy_group`:

```text
BODY_PROXY
```

Outputs:

```text
proxy_geometry
proxy_notes
```

Behavior:

1. Parse `block_context_json`.
2. For each context entry, find `RhinoDoc.ActiveDoc.InstanceDefinitions` by `block_definition_name`.
3. Recursively traverse the instance definition.
4. If a nested object is another `InstanceReferenceGeometry`, recurse into the nested block and multiply transforms.
5. Keep only objects whose attributes contain:

```text
Role = Proxy
ProxyGroup = <proxy_group>
```

6. Duplicate matching geometry.
7. Apply nested transform and the context `final_transform`.
8. Output geometry in a GH data tree, grouped by context entry.

No block definitions are modified.

### 3. Reuse Existing Fast Logic

Use the Py3 logic from:

```text
D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\funitures\group (2)\select proxy.gh
```

Keep the recursive traversal pattern, but remove the fragile fixed input dependency:

```python
BLOCK_PARAM_ID = Guid("3aa90204-db41-4cd1-a399-7797fdf2f648")
```

The new extractor must not depend on a specific manual Block Instance parameter. It should use only:

```text
block_context_json
proxy_group
RhinoDoc.ActiveDoc
```

## Backup Requirement

Before modifying GH or deploying scripts:

1. Copy the active GH file:

```text
D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617-4 in 5.gh
```

2. Save backup beside it with timestamp:

```text
parameter_room260617-4 in 5.backup-YYYYMMDD-HHMMSS.gh
```

3. If Rhino/GH blocks file writes, Codex may close only the dedicated Rhino instance it started. Do not kill user-owned Rhino sessions with unsaved work.

## Deployment

Use RhinoMCP against the active Rhino 8 slot.

Minimum deployment actions:

1. Update `SceneSampler` source and GH output parameters.
2. Place or update `BlockProxyExtractor` as a Python 3 Script component near `SceneSampler`.
3. Add a Panel named:

```text
proxy_group_BODY_PROXY
```

with text:

```text
BODY_PROXY
```

4. Wire:

```text
SceneSampler.block_context_json -> BlockProxyExtractor.block_context_json
proxy_group_BODY_PROXY -> BlockProxyExtractor.proxy_group
```

5. Save the GH file.

## Verification

After deployment:

1. `SceneSampler.scene_state_json` still passes and keeps the same placement logic.
2. `SceneSampler.block_context_json` is non-empty.
3. It contains 10 entries for the current 5 furniture setup:

```text
5 GROUP + 5 VARIABLE
```

4. `BlockProxyExtractor.proxy_geometry` is non-empty for `BODY_PROXY`.
5. Changing angle/train-shift sliders changes extracted proxy geometry locations.
6. StimuliGenerator `Vars` and `Record Data` are unchanged.

## Non-Goals

Do not:

- Change 5-furniture scene logic.
- Change StimuliGenerator wiring.
- Change protocol formatter output.
- Expand whole block definitions every solve.
- Clean or deduplicate materials.
- Delete proxy objects.
- Delete `.tmp`, `.3dmbak`, hidden, or proxy-related model sidecar files.
- Rewrite source `.3dm` furniture files.

## Rollback

If anything breaks:

1. Restore the timestamped `.gh` backup.
2. Leave Rhino model block definitions untouched.
3. Remove only the new `BlockProxyExtractor` component and `block_context_json` output if manual cleanup is needed.

## Open Decision

Default proxy group is:

```text
BODY_PROXY
```

Add more proxy groups later only when needed by downstream analysis.
