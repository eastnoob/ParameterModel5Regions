# Service-Shaped Contracts

## ScenePackage

Purpose:

Compact upstream sampler output that describes selected models, placement points, final rotations, and internal variable state without embedding relation-analysis internals.

Required fields:

- `schema`
- `placements`
- For each placement: `model_id`, `file_name`, `point_id`, `angle_deg`, `variable_state_label`, `final_state_json`

Example:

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

GH representation:

`string` JSON.

Future service representation:

JSON request body.

## ProxyPackage

Purpose:

Analysis geometry package derived from scene placements and source model geometry. It provides simplified geometry suitable for relation generation while leaving scene sampling ownership upstream.

Required fields:

- Proxy geometry grouped by furniture item.
- Furniture/group ids that can be related back to `ScenePackage.placements`.
- Per-branch labels or metrics describing simplification mode and source/proxy part counts.

GH representation:

`DataTree<GeometryBase>` plus labels/metrics.

Future service representation:

Serialized mesh/brep references or file-backed geometry ids.

## RelationPackage

Purpose:

Stable downstream package for generated relation regions, weights, labels, and metric strings.

Required fields:

- Relation geometry.
- Region weights.
- Relation labels.
- Relation metric records.
- Stable path identity equivalent to `{group; focus; context; region}`.

GH representation:

`DataTree<GeometryBase>`, `DataTree<double>`, `DataTree<string>`.

Future service representation:

`relation_result_json` plus optional geometry payload.

## MetricPackage

Purpose:

Container for visibility, legibility, cue, and diagnostic metrics produced after relation region generation.

Required fields:

- Metric names or keyed metric records.
- Metric values.
- Labels that identify semantic source and component.
- Path identity matching the originating relation package path.

GH representation:

`DataTree<string>` metric records.

Future service representation:

JSON metrics array.

## Hidden Analysis Geometry Policy

Default:

Do not bake visible relation-analysis geometry from the sampler. Keep geometry as GH downstream output or transient service payload.

Debug mode:

Allow preview output from downstream components, but keep it separate from sampler preview and avoid treating it as scene geometry.

Persistent mode:

If persistence is required, write analysis objects to a dedicated hidden layer named `__SCENE_SAMPLER_ANALYSIS__` and attach metadata as JSON/user text. BIM/IFC should remain an optional export adapter, not the computation core.
