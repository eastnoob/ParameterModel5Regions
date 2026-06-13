# Extraction Seams

## Safe To Extract First

- Data contract records.
- Metric parsing helpers.
- Label parsing helpers.
- Path convention helpers.
- JSON serialization helpers.

These areas are mostly contract and parsing logic. They can be documented and tested without changing relation geometry behavior.

## Must Stay As GH Adapter For Now

- `RunScript` signatures.
- `DataTree<T>` construction.
- `GH_Path` emission.
- Direct preview output.

These areas define the live Grasshopper interface and should remain in GH C# script adapters until the package contract is validated.

## Runtime Tests Needed Before Extraction

- Relation generator geometry output.
- Visibility evaluator camera behavior.
- Occluder exclusion rules.

The static source read confirms signatures and metric/path conventions, but geometry and camera behavior need Rhino/GH runtime tests before moving generator or evaluator bodies.

## Risks

- Changing `DataTree` paths breaks downstream GH chains.
- Changing metric keys breaks the cue pipeline.
- Relation regions must not become occluders for each other.
- GH C# Script may force some code duplication until a GHA exists.
- Raw generator paths such as `{regionIndex; component}` and package paths such as `{group; focus; context; region}` must not be mixed without the adapter boundary.

## Recommended First Code Extraction

Extract a relation contract/helper library in documentation first, then code:

- `RelationPath`
- `RelationMetricRecord`
- `RelationLabelRecord`
- `ScenePlacementRecord`

Do not implement this extraction until the documentation contract is approved and a GH runtime test confirms current path and metric behavior.
