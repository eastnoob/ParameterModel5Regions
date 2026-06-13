# Relation Analysis Plugin Boundary Design

Date: 2026-06-13

## Goal

Split the current scene sampler and relation-analysis work into a cleaner downstream boundary.

The scene sampler should stay lightweight:

- choose scene placements;
- resolve per-model final transforms and internal states;
- emit a compact scene package;
- keep preview fast.

The relation-analysis layer should live downstream:

- read the scene package;
- build proxy / analysis geometry;
- generate furniture-to-furniture relation regions;
- evaluate relation visibility / cues;
- optionally export hidden analysis objects or external data.

## Why

The current stack is already useful, but it is too coupled to keep growing inside one sampler component.
The new boundary makes it easier to:

- replace relation generators later;
- move analysis to a plugin or service;
- keep the sampler responsive;
- add BIM/IFC export only when it is actually needed.

## Proposed Boundary

### Upstream: Scene Sampler

Inputs:

- model selection
- point assignment
- placement rotation
- internal VARIABLE state

Outputs:

- `scene_state_json`
- optional proxy geometry package
- optional debug preview

The sampler should not know relation-region internals.

### Downstream: Relation Analyzer

Inputs:

- scene package
- scene proxy geometry
- optional external obstacles

Outputs:

- relation geometry
- relation labels / metrics
- visibility / cue results
- optional hidden analysis geometry

The analyzer should not own random sampling or scene composition.

## Data Contract

Recommended scene package shape:

```json
{
  "schema": "parameter_model_scene.v1",
  "placements": [
    {
      "model_id": "M01",
      "file_name": "armchairAndTeatable.3dm",
      "point_id": "P01",
      "angle_deg": 30,
      "variable_state_label": "x+1,y-2,L+1",
      "final_state_json": {
        "variable_group": {
          "dx_steps": 1,
          "dy_steps": -2,
          "rotation_steps": -1
        }
      }
    }
  ]
}
```

This contract is compact enough for CSV/JSON persistence and stable enough for downstream replay.

## Analysis Geometry Policy

The relation analyzer should treat its geometry as analysis-only by default.

Preferred behavior:

- do not bake visible geometry in the sampler;
- keep analysis objects hidden unless debugging;
- use a dedicated hidden layer only when persistence is needed;
- attach metadata by JSON or user text, not BIM first.

Recommended hidden layer name:

```text
__SCENE_SAMPLER_ANALYSIS__
```

## Plugin / Service Roadmap

### Stage 1

Keep analysis as a GH downstream component chain.

### Stage 2

Wrap the analyzer into a plugin boundary with stable inputs/outputs.

### Stage 3

Move the analyzer core to a headless worker or microservice if needed.

### Stage 4

Add BIM/IFC export only as an optional delivery format.

## Recommendation

Use `scene_state_json` as the contract between sampler and analysis.
Keep relation geometry downstream.
Avoid IFC/BIM as the core analysis representation for now.

