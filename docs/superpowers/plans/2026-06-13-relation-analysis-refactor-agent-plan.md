# Relation Analysis Refactor Agent Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Prepare the first-stage refactor of the existing `IsPictureEnough/versions/v4` relation-analysis scripts into a downstream, service-shaped analysis boundary for `ParameterModel5Regions`.

**Architecture:** Do not rewrite algorithms first. Audit the existing GH C# scripts, extract stable contracts, then introduce a service-shaped boundary around scene packages, proxy packages, relation packages, and metric packages. GH C# components remain adapters; core relation logic should become movable later into a GHA, CLI worker, Rhino.Compute worker, or local HTTP service.

**Tech Stack:** Rhino 8, Grasshopper C# Script, RhinoCommon, GH `DataTree<T>`, JSON scene packages, optional future GHA/microservice.

---

## Non-Negotiable Constraints

- Do not modify `gha/5points.gh` in this phase.
- Do not modify `room/scene_sampler.cs` unless a later task explicitly says so.
- Do not change relation-analysis algorithms.
- Do not convert anything to BIM/IFC in this phase.
- Do not bake analysis geometry into visible Rhino layers.
- Treat the existing `IsPictureEnough/versions/v4` scripts as source references, not as files to casually edit.
- Keep all new documentation and extracted boundary notes in `docs/relation-analysis-refactor/` unless explicitly instructed otherwise.
- Ignore these untracked large files unless the user explicitly asks:
  - `room/room.3dm`
  - `room/room.3dmbak`

## Source Context

Current project:

```text
D:\PROJECTS\RhinoGH\ParameterModel5Regions
```

Existing relation-analysis source project:

```text
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4
```

Most relevant source folders:

```text
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\relation_visibility
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\focus_graph_voxel_region
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\feature_visibility
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\occlusion_context
```

Most relevant source files:

```text
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\FurnitureProxySimplifier_v4.cs
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\relation_visibility\generators\FurnitureFocusGraphGatedCanvasRegionGenerator_v4.cs
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\focus_graph_voxel_region\FurnitureFocusGraphVoxelRegionGenerator_v4.cs
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\relation_visibility\adapters\RelationRegionPackageAdapter_v4.cs
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\relation_visibility\RelationRegionVisibilityEvaluator_v4.cs
D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\relation_visibility\FurnitureRelationCuePipelineEvaluator_v4.cs
```

Existing design spec in this repo:

```text
docs/superpowers/specs/2026-06-13-relation-analysis-plugin-boundary-design.md
```

## Target Boundary

The refactor should aim for this separation:

```text
Scene Sampler
  -> ScenePackage
  -> ProxyPackage
  -> RelationAnalyzer
  -> RelationPackage
  -> Visibility/Cue Metrics
  -> Optional Export Adapter
```

The scene sampler owns random sampling and placement.

The relation analyzer owns proxy generation, relation geometry, visibility, and cue scoring.

Future BIM/IFC support should be an export adapter, not the computation core.

## Task 1: Create Audit Workspace

**Files:**
- Create: `docs/relation-analysis-refactor/README.md`
- Create: `docs/relation-analysis-refactor/source-inventory.md`

- [ ] **Step 1: Create the docs folder**

Run:

```powershell
New-Item -ItemType Directory -Force docs\relation-analysis-refactor
```

Expected: folder exists.

- [ ] **Step 2: Create `README.md`**

Write:

```markdown
# Relation Analysis Refactor

This folder records the first-stage refactor of the `IsPictureEnough/versions/v4`
relation-analysis chain into a downstream, service-shaped boundary for
`ParameterModel5Regions`.

The first phase is audit and contract extraction only. It should not rewrite
algorithms or modify Grasshopper definitions.
```

- [ ] **Step 3: Create `source-inventory.md`**

Write a table with these columns:

```markdown
| Source file | Role | Inputs | Outputs | Notes |
| --- | --- | --- | --- | --- |
```

Include at least the six source files listed in "Source Context".

- [ ] **Step 4: Verify**

Run:

```powershell
Test-Path docs\relation-analysis-refactor\README.md
Test-Path docs\relation-analysis-refactor\source-inventory.md
```

Expected: both print `True`.

## Task 2: Audit Existing Component Contracts

**Files:**
- Modify: `docs/relation-analysis-refactor/source-inventory.md`
- Create: `docs/relation-analysis-refactor/component-contracts.md`

- [ ] **Step 1: Inspect RunScript signatures**

Run:

```powershell
rg -n "private void RunScript|ref object|DataTree<|List<" D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\FurnitureProxySimplifier_v4.cs D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\relation_visibility D:\PROJECTS\RhinoGH\IsPictureEnough\versions\v4\focus_graph_voxel_region
```

Expected: output lists component inputs and outputs.

- [ ] **Step 2: Fill `source-inventory.md`**

For each source file, record:

- component role;
- GH inputs;
- GH outputs;
- whether it is a generator, adapter, evaluator, or pipeline combiner;
- any path contract, such as `{group; focus; context; region}`.

- [ ] **Step 3: Create `component-contracts.md`**

Use this structure:

```markdown
# Component Contracts

## FurnitureProxySimplifier_v4

Role:

Inputs:

Outputs:

DataTree path meaning:

Notes:

## FurnitureFocusGraphGatedCanvasRegionGenerator_v4

Role:

Inputs:

Outputs:

DataTree path meaning:

Notes:

## FurnitureFocusGraphVoxelRegionGenerator_v4

Role:

Inputs:

Outputs:

DataTree path meaning:

Notes:

## RelationRegionPackageAdapter_v4

Role:

Inputs:

Outputs:

DataTree path meaning:

Notes:

## RelationRegionVisibilityEvaluator_v4

Role:

Inputs:

Outputs:

DataTree path meaning:

Notes:

## FurnitureRelationCuePipelineEvaluator_v4

Role:

Inputs:

Outputs:

DataTree path meaning:

Notes:
```

- [ ] **Step 4: Verify no placeholder remains**

Run:

```powershell
rg -n "TBD|TODO|fill|unknown|\\?\\?" docs\relation-analysis-refactor\component-contracts.md
```

Expected: no output. If there is output, replace vague placeholders with explicit uncertainty notes like:

```text
Not confirmed from static read; requires GH runtime test.
```

## Task 3: Define Service-Shaped Contracts

**Files:**
- Create: `docs/relation-analysis-refactor/service-contracts.md`

- [ ] **Step 1: Create `service-contracts.md`**

Write the first stable contract draft with these sections:

```markdown
# Service-Shaped Contracts

## ScenePackage

Purpose:

Required fields:

Example:

## ProxyPackage

Purpose:

Required fields:

GH representation:

Future service representation:

## RelationPackage

Purpose:

Required fields:

GH representation:

Future service representation:

## MetricPackage

Purpose:

Required fields:

GH representation:

Future service representation:

## Hidden Analysis Geometry Policy

Default:

Debug mode:

Persistent mode:
```

- [ ] **Step 2: Use this `ScenePackage` example**

Include this JSON exactly as the minimum example:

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

- [ ] **Step 3: Define GH and future service representations**

Use these mappings:

```text
ScenePackage:
  GH: string JSON
  Service: JSON request body

ProxyPackage:
  GH: DataTree<GeometryBase> + labels/metrics
  Service: serialized mesh/brep references or file-backed geometry ids

RelationPackage:
  GH: DataTree<GeometryBase>, DataTree<double>, DataTree<string>
  Service: relation_result_json + optional geometry payload

MetricPackage:
  GH: DataTree<string> metric records
  Service: JSON metrics array
```

- [ ] **Step 4: Verify**

Run:

```powershell
rg -n "ScenePackage|ProxyPackage|RelationPackage|MetricPackage|__SCENE_SAMPLER_ANALYSIS__" docs\relation-analysis-refactor\service-contracts.md
```

Expected: all contract names and the hidden layer policy are present.

## Task 4: Identify Extraction Seams

**Files:**
- Create: `docs/relation-analysis-refactor/extraction-seams.md`

- [ ] **Step 1: Create extraction seam notes**

Write sections for:

```markdown
# Extraction Seams

## Safe To Extract First

## Must Stay As GH Adapter For Now

## Runtime Tests Needed Before Extraction

## Risks

## Recommended First Code Extraction
```

- [ ] **Step 2: Classify code areas**

Use this initial classification:

```text
Safe To Extract First:
- data contract records
- metric parsing helpers
- label parsing helpers
- path convention helpers
- JSON serialization helpers

Must Stay As GH Adapter For Now:
- RunScript signatures
- DataTree construction
- GH_Path emission
- direct preview output

Runtime Tests Needed Before Extraction:
- relation generator geometry output
- visibility evaluator camera behavior
- occluder exclusion rules

Risks:
- changing DataTree paths breaks downstream GH chains
- changing metric keys breaks cue pipeline
- relation regions must not become occluders for each other
- GH C# Script may force some code duplication until a GHA exists
```

- [ ] **Step 3: Recommend the first code extraction**

Recommend this first extraction:

```text
Extract a relation contract/helper library in documentation first, then code:
- RelationPath
- RelationMetricRecord
- RelationLabelRecord
- ScenePlacementRecord
```

Do not implement it yet in this task.

- [ ] **Step 4: Verify no algorithm rewrites are proposed**

Run:

```powershell
rg -n "rewrite algorithm|replace algorithm|new algorithm|optimize geometry" docs\relation-analysis-refactor\extraction-seams.md
```

Expected: no output.

## Task 5: Produce New-Conversation Handoff

**Files:**
- Create: `docs/relation-analysis-refactor/new-agent-handoff.md`

- [ ] **Step 1: Write handoff summary**

Include:

```markdown
# New Agent Handoff

## Objective

Audit and prepare the first-stage refactor of `IsPictureEnough/versions/v4`
relation-analysis scripts into a downstream service-shaped boundary.

## Must Not Do

- Do not modify GH files.
- Do not rewrite algorithms.
- Do not bake geometry.
- Do not introduce IFC/BIM as computation core.

## Must Read

- docs/superpowers/specs/2026-06-13-relation-analysis-plugin-boundary-design.md
- docs/superpowers/plans/2026-06-13-relation-analysis-refactor-agent-plan.md
- docs/relation-analysis-refactor/source-inventory.md
- docs/relation-analysis-refactor/component-contracts.md
- docs/relation-analysis-refactor/service-contracts.md
- docs/relation-analysis-refactor/extraction-seams.md

## Expected Output

- Updated docs only.
- A clear recommendation for the first implementation phase.
- No algorithm changes.
```

- [ ] **Step 2: Add current repo caveat**

Add:

```markdown
The repository may show untracked large Rhino files under `room/`. Do not add them.
```

- [ ] **Step 3: Verify**

Run:

```powershell
rg -n "Do not modify GH files|Do not rewrite algorithms|Do not add them" docs\relation-analysis-refactor\new-agent-handoff.md
```

Expected: all phrases present.

## Task 6: Final Review

**Files:**
- Review all files under `docs/relation-analysis-refactor/`

- [ ] **Step 1: Check created docs**

Run:

```powershell
Get-ChildItem docs\relation-analysis-refactor
```

Expected files:

```text
README.md
source-inventory.md
component-contracts.md
service-contracts.md
extraction-seams.md
new-agent-handoff.md
```

- [ ] **Step 2: Placeholder scan**

Run:

```powershell
rg -n "TBD|TODO|FIXME|\\?\\?" docs\relation-analysis-refactor
```

Expected: no output.

- [ ] **Step 3: Status check**

Run:

```powershell
jj status
```

Expected:

- docs under `docs/relation-analysis-refactor/` are tracked in the current change;
- no `.3dm` or `.3dmbak` files are added.

- [ ] **Step 4: Summarize**

Return a short summary with:

- the files created;
- the recommended first implementation phase;
- any open questions that require the user's decision.

Do not continue into code refactoring until the user approves the documents.

