# XSlot Region Batch Part-Aware Rewrite Spec

## Audience

This spec is for the plugin agent working in:

`C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout`

Do not implement this in the Rhino/GH parameter model repo. The change belongs in the `AnalyzerForFurnitureLayout` Grasshopper plugin.

## Problem

`XSlot Region Batch` currently collapses each slot input to one aggregate bbox before region generation.

Current source:

`C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\XSlotRegionBatchComponent.cs`

The current implementation calls `CollectSlotBoxes(...)`, then builds each slot as a single `GatedCanvasBox`. This is wrong for the intended contract. If the user inputs `BODY_PROXY` geometry, the region generator should calculate from that proxy geometry, not from one union bbox.

The working reference behavior is in:

`C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\GraphGatedCanvasRegionGeneratorComponent.cs`

`Graph Gated Canvas Region` takes input geometry branches, turns them into part evidence, and runs graph-gated carrier-minus-hole region generation. The slot batch component should be the same logic, repeated per slot, while preserving XSlot paths and JSON summary.

## Required Behavior

Rewrite `XSlot Region Batch` as a thin five-slot batch wrapper around the graph-gated region logic.

Keep the public GH component name and I/O contract:

- Component name: `XSlot Region Batch`
- Inputs:
  - `VariableProxyGeometry`
  - `GroupProxyGeometry`
  - `SlotIdentityJson`
  - `VoxelSize`
  - `MinRegionArea`
  - `DistanceTolerance`
  - `IncludeHorizontal`
  - `IncludeSideFaces`
  - `IncludeBottom`
  - `ActionParticipationLabels`
- Outputs:
  - `RelationGeometry`
  - `RegionWeights`
  - `RegionLabels`
  - `RegionMetrics`
  - `BoundaryPreview`
  - `RegionSummaryJson`
  - `Warnings`

For each non-empty slot:

1. Read that slot's `VariableProxyGeometry` branch as focus geometry.
2. Read that slot's `GroupProxyGeometry` branch as context geometry.
3. Preserve all geometry items as parts. Do not union them into one bbox before creating `GatedCanvasFurnitureRecord`.
4. Generate relation regions using the same service path as `Graph Gated Canvas Region`.
5. Write output paths as `{0;slot;slot;region}`.
6. Prefix warnings with the slot id, for example `P03: ...`.

For each empty slot or slot missing either variable/group geometry:

- emit no region geometry;
- set that slot's `region_count` to `0` in `RegionSummaryJson`;
- warning only if the slot is marked non-empty but geometry is missing.

## Important Semantics

The component must obey: input geometry is calculation geometry.

Examples:

- If the input is `BODY_PROXY`, use body proxy parts.
- If the input is `BBOX`, use bbox parts.
- If the input is detailed Breps, use detailed Brep bboxes/parts.

Do not silently replace the input with a union bbox except for the group-level bounding area required internally by the graph-gated algorithm. The generated carrier may still need a group box, but the focus/context records must retain per-part `GatedCanvasProxyPart` records.

## Self-Exclusion

For XSlot relation generation, each slot is a pair:

- focus = that slot's VARIABLE
- context = that slot's GROUP

There is no cross-slot context for relation region generation in this component. Self-exclusion for occlusion/visibility is handled elsewhere, for example by `Per Target Occlusion Context`; do not mix that responsibility into `XSlot Region Batch`.

## Paths And IDs

Keep the existing XSlot output path rule:

`{0;slot;slot;region}`

The first path segment remains `0` for legacy relation group compatibility.

Labels and metrics should keep graph-gated fields such as:

- `generatorKind=graphGatedCanvas`
- `focusIndex=<slot>`
- `allowedContextIds=<slot>`
- `regionKind=...`
- `direction=...`
- `componentIndex=...`

## Suggested Implementation

Smallest acceptable change:

1. Delete or bypass `CollectSlotBoxes(...)` in `XSlotRegionBatchComponent`.
2. Add a collector that returns per-slot lists of `GeometryBase` or `GatedCanvasProxyPart`.
3. Reuse existing helper/service types:
   - `GatedCanvasProxyPart`
   - `GatedCanvasFurnitureRecord`
   - `GatedCanvasRegionRequest`
   - `GatedCanvasRegionGeneratorService`
   - `GatedCanvasParameterDefaults`
   - existing bbox extraction helpers where possible
4. For each slot, build:
   - one focus `GatedCanvasFurnitureRecord` with all VARIABLE parts;
   - one context `GatedCanvasFurnitureRecord` with all GROUP parts;
   - one group box from focus + context aggregate bbox, only as algorithm frame.
5. Call `GatedCanvasRegionGeneratorService.Generate(...)` once per non-empty slot.
6. Remap returned region paths to `{0;slot;slot;region}`.

Do not create a new component unless the existing GH contract cannot be preserved. The intended fix is to replace the incorrect implementation behind the existing component.

## Acceptance Tests

Add/update tests in:

`C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\tests\AnalyzerForFurnitureLayout.Tests`

Minimum tests:

1. `XSlot Region Batch preserves input parts`
   - Create one slot with VARIABLE containing 2 separated proxy boxes and GROUP containing 3 proxy boxes.
   - Run the batch generation path.
   - Assert generated metrics show graph-gated generation and do not behave as if VARIABLE/GROUP were one single part.
   - Prefer asserting internal request records have part counts `2` and `3` if test structure allows it.

2. `XSlot Region Batch writes stable slot paths`
   - Use slot 3 only.
   - Assert all relation output paths start with `{0;3;3;...}`.

3. `XSlot Region Batch skips empty slots`
   - Mark slots empty or provide no geometry.
   - Assert no geometry output and `RegionSummaryJson` reports `region_count=0`.

4. `XSlot Region Batch keeps public contract`
   - Assert component input/output names remain unchanged.

## GH Smoke Check

After deployment, verify in Rhino/Grasshopper:

1. Place `XSlot Region Batch`.
2. Feed one slot with real `BODY_PROXY` VARIABLE/GROUP geometry.
3. Confirm output no longer matches the old single-union-bbox behavior.
4. Confirm warnings are slot-prefixed and no runtime errors occur.

The existing comparison canvas showed:

- direct detailed geometry: VARIABLE 16 Breps, GROUP 72 Breps;
- real `BODY_PROXY`: VARIABLE 6 Breps, GROUP 23 Breps;
- old `XSlot Region Batch` produced nearly identical 6 side-carrier regions in both cases.

After this fix, `BODY_PROXY` should influence the part evidence instead of being collapsed to the same union bbox.

## Out Of Scope

- Do not change `Graph Gated Canvas Region` unless a shared helper must be extracted.
- Do not change `Per Target Occlusion Context`.
- Do not change protocol JSON export.
- Do not add cross-slot context behavior to relation region generation.
- Do not create a new public node unless preserving `XSlot Region Batch` is impossible.
