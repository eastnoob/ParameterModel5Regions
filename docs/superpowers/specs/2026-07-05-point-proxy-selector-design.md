# Point Proxy Selector Design

Date: 2026-07-05

## Goal

Add a lightweight Grasshopper-side selector that can retrieve the current block instance context for a numbered point, then extract named proxy geometry from that point's `GROUP` and/or `VARIABLE` block instances.

This supports both current scene modes:

- five furniture on five points;
- four furniture on five points, with one point empty.

## Existing Context

`SceneSampler` is already the source of truth for the active scene. It outputs `block_context_json`, where each placed furniture has separate entries for `GROUP` and `VARIABLE`, including point id/index, model id, block definition name, and final transform.

`room/block_proxy_extractor.py` already proves the right extraction strategy: parse `block_context_json`, recursively enter block definitions, match proxy names/groups, transform geometry into world space, and output GH geometry.

## Design

Keep `SceneSampler` responsible only for scene generation and current block context. Do not add point/proxy query logic to it.

Add an independent script component, tentatively named `PointProxySelector`, with these inputs:

```text
block_context_json
point_index
part
proxy_name
```

Input meanings:

- `point_index`: integer only, `1..5`.
- `part`: `GROUP`, `VARIABLE`, or `BOTH`; default `BOTH`.
- `proxy_name`: empty means all proxies; non-empty matches proxy/block name case-insensitively, for example `BODY_PROXY`.

Outputs:

```text
selected_instance_context_json
proxy_geometry
proxy_metadata_json
selector_notes
```

Output meanings:

- `selected_instance_context_json`: the matching context entries for this point. In `BOTH` mode this can contain the point's `GROUP` and `VARIABLE` entries. Empty point returns an empty list plus a note.
- `proxy_geometry`: a GH data tree of extracted proxy geometry. Recommended paths:
  - `{point_index;0}` for `GROUP`;
  - `{point_index;1}` for `VARIABLE`.
- `proxy_metadata_json`: one record per extracted proxy, including `point_index`, `point_id`, `model_id`, `file_name`, `part`, `proxy_name`, `block_definition_name`, `nested_block_path` when available, and world bbox.
- `selector_notes`: compact diagnostics for missing point, missing block definition, no matching proxy, and extraction counts.

## Matching Rules

The selector first filters `block_context_json` by exact numeric `point_index`.

Then it filters by `part`:

- `GROUP`: only `part == "GROUP"`;
- `VARIABLE`: only `part == "VARIABLE"`;
- `BOTH` or empty: both entries.

Then it recursively walks each matching block definition. A proxy is included when either:

- the object's attributes mark it as proxy and its proxy group/name matches `proxy_name`; or
- the recursion enters a nested block whose definition name/group matches `proxy_name`.

When `proxy_name` is empty, all proxy-tagged geometry and proxy block contents are returned.

## Data Flow

```text
SceneSampler.block_context_json
        |
        v
PointProxySelector
  point_index + part + proxy_name
        |
        +--> selected_instance_context_json
        +--> proxy_geometry
        +--> proxy_metadata_json
        +--> selector_notes
```

Downstream relation-analysis components should consume `proxy_geometry` and, when identity matters, use `proxy_metadata_json` to map each branch/item back to point, model, and part.

## Behavior In Four-In-Five Mode

If the requested `point_index` is empty, the selector returns:

```json
[]
```

for `selected_instance_context_json`, no proxy geometry, and a note such as:

```text
P03 empty
```

No exception should be thrown for an empty point. Empty point is a valid scene state.

## Non-Goals

- Do not move model assignment, train-shift logic, random pass selection, or replay logic out of `SceneSampler`.
- Do not bake geometry.
- Do not modify source `.3dm` files or block definitions.
- Do not output real render geometry by default; the selector is for proxy geometry and instance context.

## Verification

Minimal checks:

1. With a point containing furniture, selecting `point_index=1`, `part=BOTH`, `proxy_name=BODY_PROXY` outputs `GROUP` and/or `VARIABLE` proxy geometry if those proxies exist.
2. Changing train shift changes which model appears for the same `point_index`.
3. In four-in-five mode, selecting the empty point returns no geometry but does not error.
4. `proxy_metadata_json` contains enough identity fields to trace every output item back to point, model, part, and proxy name.

## Open Implementation Choice

The selector can either be a new script component or a small extension of the existing `BlockProxyExtractor` script. Prefer a new `PointProxySelector` if keeping bulk extraction and indexed extraction visually separate makes the GH canvas easier to understand.
