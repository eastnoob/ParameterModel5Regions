# Recompute Blockbase Pass Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Recompute variable action `passed` values for the current block-base furniture models and compare them with the old CSV.

**Architecture:** Reuse the existing pass rules and CSV schema from `batch_variable_state_collision_layouttask_csv.py`. Add one wrapper script that expands block instances from `group_instance_semantic_replaced_20260724`, classifies expanded geometry by layer, writes a new timestamped CSV/JSON, then compare old/new rows by `file_name + state_label`.

**Tech Stack:** Rhino 8 MCP, RhinoCommon Python, stdlib CSV/JSON.

---

### Task 1: Recompute And Compare

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\batch_variable_state_collision_layouttask_csv_blockbase_20260724.py`
- Output: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group\variable_state_collision_layouttask_style_20260724.csv`
- Output: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group\variable_state_collision_layouttask_style_20260724.json`
- Output: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group\variable_state_collision_layouttask_style_20260724_diff.csv`

- [ ] **Step 1: Inspect File3dm block instance API**

Run a tiny Rhino MCP Python probe on one current `.3dm` and confirm how to resolve instance reference geometry to instance definition objects and transforms.

- [ ] **Step 2: Write wrapper script**

Load the original script without running `main()`, reuse its state generation, collision, and CSV helpers. Replace `process_file()` with a block-expanding version that recursively expands `InstanceReferenceGeometry` and applies accumulated transforms.

- [ ] **Step 3: Run recompute**

Run the wrapper through Rhino MCP. Expected output includes `rows=465`.

- [ ] **Step 4: Compare old/new**

Compare old `variable_state_collision_layouttask_style.csv` and new `variable_state_collision_layouttask_style_20260724.csv` by `file_name,state_label`, and write changed rows to the diff CSV.

- [ ] **Step 5: Verify**

Check row count, per-model pass counts, and changed pass counts. Do not modify GH until the user reviews the new table.
