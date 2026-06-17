# Scene State Replay Compatibility Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the five-furniture SceneSampler compatible with first-run random pass generation and later strict replay from StimuliGenerator records.

**Architecture:** Keep the parameterized model self-contained. First-run generation records `scene_state_json` as an SG metric; strict replay uses StimuliGenerator's `SG Record Reader` and `SG Replay Value` to feed the recorded JSON back into `SceneSampler`.

**Tech Stack:** Rhino 8, Grasshopper C# Script, RhinoCommon, StimuliGenerator GH plugin, Pixi Python test runner.

---

### Task 1: Add Regression Tests

**Files:**
- Create: `tests/test_scene_state_replay_compat.py`

- [ ] **Step 1: Write the failing tests**

```python
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def test_scene_sampler_replay_uses_current_model_count():
    source = (ROOT / "room" / "scene_sampler.cs").read_text(encoding="utf-8")
    assert "return results.Count == 4;" not in source
    assert "return results.Count == specs.Count;" in source


def test_deploy_script_records_scene_state_json_for_stimuli_generator():
    source = (ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs").read_text(encoding="utf-8")
    assert '"scene_state_json"' in source
    assert "SceneSampler.scene_state_json" in source
```

- [ ] **Step 2: Run tests to verify they fail before implementation**

Run:

```powershell
pixi run python -m pytest tests/test_scene_state_replay_compat.py -q
```

Expected: at least the replay-count assertion fails before the code change.

### Task 2: Fix SceneSampler Replay Count

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Replace the hard-coded count**

Replace:

```csharp
return results.Count == 4;
```

with:

```csharp
return results.Count == specs.Count;
```

- [ ] **Step 2: Run the regression test**

Run:

```powershell
pixi run python -m pytest tests/test_scene_state_replay_compat.py -q
```

Expected: replay-count test passes; deploy test may still fail until Task 3.

### Task 3: Update Future GH Deployment Wiring

**Files:**
- Modify: `scripts/deploy_active_gh_scene_pipeline.cs`

- [ ] **Step 1: Ensure deployments create a capture param named `scene_state_json`**

Add the standalone String Param near the existing capture params:

```csharp
var sceneStateCapture = EnsureParam(gh, "scene_state_json", "scene_state_json", "String", captureX, captureY + 225);
Wire(sampler, "scene_state_json", sceneStateCapture, "");
```

- [ ] **Step 2: Ensure SG Runner record data includes `scene_state_json`**

When creating or updating SG Runner wiring, include `sceneStateCapture` in the `Record Data` sources after `protocol_notes`.

- [ ] **Step 3: Run the regression test**

Run:

```powershell
pixi run python -m pytest tests/test_scene_state_replay_compat.py -q
```

Expected: all tests pass.

### Task 4: Update Active GH File With MCP

**Files:**
- Active GH file: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617.gh`

- [ ] **Step 1: Add or reuse a String Param named `scene_state_json`**

Place it near the other Generator capture fields in the right-side capture area.

- [ ] **Step 2: Wire `SceneSampler.scene_state_json` to the param**

The param must have exactly one source and one item.

- [ ] **Step 3: Wire the param into `SG_Runner_Fixed5_Capture / Record Data`**

Set the SG Runner `Record Data` input mapping to `Flatten` so mixed GH paths do not duplicate rows.

- [ ] **Step 4: Verify via MCP**

Expected:

```text
scene_state_json sources=1 items=1
SG Runner Vars sources=5
SG Runner Record Data sources=6
sg_total_count=3125
sg_status=idle
```

### Task 5: Save and Checkpoint

**Files:**
- Modified source files from Tasks 1-3
- Active GH file from Task 4

- [ ] **Step 1: Save the active GH file**

Use `GH_DocumentIO.SaveQuiet(doc.FilePath)`.

- [ ] **Step 2: Run verification**

Run:

```powershell
pixi run python -m pytest tests/test_scene_state_replay_compat.py -q
pixi run python -m py_compile tests/test_scene_state_replay_compat.py
```

Expected: tests pass and Python compile succeeds.

- [ ] **Step 3: Check status and create jj checkpoint**

Run:

```powershell
jj status
jj describe -m "scene state replay compatibility"
```

Expected: changes are visible and the current jj change has the final description.
