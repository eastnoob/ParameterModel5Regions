# Analysis Capture Pipeline Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add stable JSON capture outputs for point occupancy, analysis identity, same-group region results, and per-variable feature results, then verify the active Grasshopper document in Rhino.

**Architecture:** Keep StimuliGenerator capture-only: Grasshopper emits single-string JSON params and SG records those columns. The Analyzer plugin gets one narrow compatibility upgrade: `Per Target Occlusion Context` can use explicit target/occluder IDs while preserving path-derived fallback behavior.

**Tech Stack:** Rhino 8, Grasshopper GH8 C# Script, GH Python 3, RhinoMCP, C#/.NET Analyzer plugin tests, project Pixi Python environment.

---

## File Structure

- Modify `C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\PerTargetOcclusionContextComponent.cs`: add optional ID/group inputs and ID tree outputs to the existing GH component.
- Modify `C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\RelationAnalysis\Gh\GhOcclusionContextComponentContract.cs`: keep contract metadata aligned with the component.
- Modify `C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\tests\AnalyzerForFurnitureLayout.Tests\Program.cs`: add/adjust contract tests for explicit ID ports.
- Create `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\analysis_capture_formatter.py`: GH Python formatter that converts `scene_state_json`, `block_context_json`, proxy metadata, and optional analysis result trees into four single-string JSON outputs.
- Create `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_analysis_capture_formatter_source.py`: source-level smoke tests for formatter schema names and required comments.
- Modify `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\deploy_active_gh_scene_pipeline.cs`: place/update `AnalysisCaptureFormatter`, create named capture params, and wire them into `SG_Runner_Fixed5_Capture.Record Data`.

---

### Task 1: Analyzer Explicit ID Ports

**Files:**
- Modify: `C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\tests\AnalyzerForFurnitureLayout.Tests\Program.cs`
- Modify: `C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\RelationAnalysis\Gh\GhOcclusionContextComponentContract.cs`
- Modify: `C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\PerTargetOcclusionContextComponent.cs`

- [ ] **Step 1: Update contract test expectations**

Change the `GhOcclusionContextComponentContract defines per target context metadata` test to expect these ordered inputs:

```csharp
new[]
{
    "TargetGeometry",
    "SceneOccluderGeometry",
    "ExtraOccluderGeometry",
    "SameGroupOnly",
    "TargetIds",
    "SceneOccluderIds",
    "ExtraOccluderIds",
    "TargetGroupIds",
    "SceneGroupIds",
}
```

and these ordered outputs:

```csharp
new[]
{
    "TargetGeometryOut",
    "PerTargetContextOccluderGeometry",
    "ContextLabels",
    "ContextMetrics",
    "Warnings",
    "TargetIdsOut",
    "ContextOccluderIdsOut",
}
```

- [ ] **Step 2: Run plugin tests and confirm the contract test fails**

Run:

```powershell
dotnet test C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\tests\AnalyzerForFurnitureLayout.Tests\AnalyzerForFurnitureLayout.Tests.csproj
```

Expected before implementation: test failure mentioning `GhOcclusionContextComponentContract`.

- [ ] **Step 3: Update the contract metadata**

Append optional text tree/list parameters in `GhOcclusionContextComponentContract.cs` using the exact names above. Keep the first four legacy inputs in the same order.

- [ ] **Step 4: Update `PerTargetOcclusionContextComponent` ports and collection logic**

Add text-tree inputs after `SameGroupOnly`:

```csharp
pManager.AddTextParameter("TargetIds", "TI", "Optional explicit IDs aligned with TargetGeometry branches.", GH_ParamAccess.tree);
pManager.AddTextParameter("SceneOccluderIds", "SI", "Optional explicit IDs aligned with SceneOccluderGeometry branches.", GH_ParamAccess.tree);
pManager.AddTextParameter("ExtraOccluderIds", "EI", "Optional explicit IDs aligned with ExtraOccluderGeometry branches.", GH_ParamAccess.tree);
pManager.AddTextParameter("TargetGroupIds", "TG", "Optional group IDs aligned with TargetGeometry branches.", GH_ParamAccess.tree);
pManager.AddTextParameter("SceneGroupIds", "SG", "Optional group IDs aligned with SceneOccluderGeometry branches.", GH_ParamAccess.tree);
```

Add text-tree outputs:

```csharp
pManager.AddTextParameter("TargetIdsOut", "TI", "Resolved target IDs aligned with TargetGeometryOut.", GH_ParamAccess.tree);
pManager.AddTextParameter("ContextOccluderIdsOut", "CI", "Resolved context occluder IDs aligned with PerTargetContextOccluderGeometry.", GH_ParamAccess.tree);
```

In `SolveInstance`, read the optional ID/group trees. Build records by branch index:

- target ID fallback: first item from `TargetIds` branch, then `FormatBranchId(path)`;
- target group fallback: first item from `TargetGroupIds` branch, then `FormatGroupId(path)`;
- scene ID fallback: first item from `SceneOccluderIds` branch, then `FormatBranchId(path)`;
- scene group fallback: first item from `SceneGroupIds` branch, then `FormatGroupId(path)`;
- extra ID fallback: first item from `ExtraOccluderIds` branch, then `FormatBranchId(path)`;
- extra group fallback remains `FormatGroupId(path)`.

Store geometry by resolved ID so output geometry lookup follows explicit IDs, not branch strings.

- [ ] **Step 5: Run plugin tests and build**

Run:

```powershell
dotnet test C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout\tests\AnalyzerForFurnitureLayout.Tests\AnalyzerForFurnitureLayout.Tests.csproj
dotnet build C:\Users\tianf\source\repos\AnalyzerForFurnitureLayout
```

Expected: both exit 0.

---

### Task 2: Analysis Capture Formatter

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\analysis_capture_formatter.py`
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_analysis_capture_formatter_source.py`

- [ ] **Step 1: Write formatter source test**

Create a simple Pixi-run source test that verifies:

```python
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "room" / "analysis_capture_formatter.py"


def test_formatter_declares_capture_schemas():
    text = SOURCE.read_text(encoding="utf-8")
    assert "parameter_model_point_occupancy.v1" in text
    assert "parameter_model_analysis_identity.v1" in text
    assert "parameter_model_region_results.v1" in text
    assert "parameter_model_var_feature_results.v1" in text


def test_formatter_documents_gh_capture_contract():
    text = SOURCE.read_text(encoding="utf-8")
    assert "StimuliGenerator" in text
    assert "single-string JSON" in text
```

- [ ] **Step 2: Run source test and confirm it fails**

Run:

```powershell
pixi run python tests\test_analysis_capture_formatter_source.py
```

Expected before implementation: failure because `room\analysis_capture_formatter.py` does not exist.

- [ ] **Step 3: Implement GH Python formatter**

Create `room\analysis_capture_formatter.py` with inputs:

```text
scene_state_json
block_context_json
region_labels
region_metrics
region_geometry_trace
region_weights
feature_labels
feature_metrics
feature_warnings
```

and outputs:

```text
point_occupancy_json
analysis_identity_json
region_results_json
var_feature_results_json
capture_notes
```

Implementation rules:

- always emit `P01..P05`;
- build occupancy/identity from `block_context_json`;
- treat missing analysis trees as empty result arrays, not errors;
- include concise warnings in JSON and `capture_notes`;
- keep comments explaining the GH/StimuliGenerator capture contract.

- [ ] **Step 4: Run formatter tests and compile related scripts**

Run:

```powershell
pixi run python tests\test_analysis_capture_formatter_source.py
pixi run python -m py_compile room\analysis_capture_formatter.py room\scene_point_proxy_tree.py room\proxy_tree_to_fixture_rects.py
```

Expected: both commands exit 0.

---

### Task 3: Deploy Capture Formatter Into GH

**Files:**
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\deploy_active_gh_scene_pipeline.cs`

- [ ] **Step 1: Add `AnalysisCaptureFormatter` to deployment script**

Place a GH Python component using `room\analysis_capture_formatter.py` near the existing proxy/region components. Its script params must match Task 2.

- [ ] **Step 2: Add named string capture params**

Create `Param_String` nodes:

```text
point_occupancy_json
analysis_identity_json
region_results_json
var_feature_results_json
```

Wire formatter outputs to these params.

- [ ] **Step 3: Wire available inputs**

Wire:

- `SceneSampler.scene_state_json` -> formatter `scene_state_json`;
- `SceneSampler.block_context_json` -> formatter `block_context_json`;
- if `Grouped Region Generator` exists, wire its known label/metric/trace/weight outputs when matching names are found;
- leave feature analysis inputs empty until those plugin nodes are present.

- [ ] **Step 4: Wire SG capture**

When `SG_Runner_Fixed5_Capture` exists, add these four string params to `Record Data` without removing existing capture sources.

- [ ] **Step 5: Run repository tests**

Run:

```powershell
pixi run python tests\test_analysis_capture_formatter_source.py
pixi run python tests\test_scene_point_proxy_tree_source.py
pixi run python tests\test_proxy_tree_to_fixture_rects_source.py
pixi run python tests\test_assemble_protocol_from_sg_export.py
pixi run python -m py_compile scripts\assemble_protocol_batch_from_stimuli_csv.py scripts\prepare_model_blocks.py room\analysis_capture_formatter.py
```

Expected: all commands exit 0.

---

### Task 4: RhinoMCP Deployment Smoke Test

**Files:**
- Uses active Rhino/GH document only.
- Reads/executes: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\deploy_active_gh_scene_pipeline.cs`

- [ ] **Step 1: Confirm RhinoMCP is reachable**

Use RhinoMCP to inspect the active Grasshopper canvas. Do not clear the canvas.

- [ ] **Step 2: Execute the deploy script in Rhino**

Run the checked-in deployment script through RhinoMCP C# execution.

Expected console output includes:

```text
GH document:
StimuliGenerator Vars rewired
saved=True
AnalysisCaptureFormatter: errors=0
```

- [ ] **Step 3: Inspect active canvas outputs**

Verify named params exist:

```text
point_occupancy_json
analysis_identity_json
region_results_json
var_feature_results_json
```

Verify `SG_Runner_Fixed5_Capture.Record Data` contains those sources.

- [ ] **Step 4: Inspect formatter data**

Use RhinoMCP to read volatile data from the formatter/string params. Confirm:

- `point_occupancy_json` parses as JSON and has keys `P01..P05`;
- `analysis_identity_json` parses as JSON and has schema `parameter_model_analysis_identity.v1`;
- `region_results_json` parses as JSON;
- `var_feature_results_json` parses as JSON.

---

### Task 5: Save Progress

**Files:**
- All touched files from Tasks 1-4.

- [ ] **Step 1: Review diff**

Run:

```powershell
jj diff --stat
jj diff --summary
```

- [ ] **Step 2: Describe the current jj change**

Run:

```powershell
jj describe -m "【ANALYSIS-CAPTURE-PIPELINE】 implement capture JSON outputs and explicit occlusion IDs"
```

- [ ] **Step 3: Report verification evidence**

Report the exact commands that passed and the RhinoMCP smoke-test result. Do not claim completion without fresh command output.
