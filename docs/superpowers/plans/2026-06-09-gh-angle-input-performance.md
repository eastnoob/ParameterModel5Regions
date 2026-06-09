# GH Angle Input Performance Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let the Grasshopper sampler consume four external degree-angle inputs directly and reduce live-preview cost when block preview is enabled.

**Architecture:** Keep the existing single GH C# sampler and preserve the four original angle control positions, but change their meaning from angle index to literal degree values: `angle_1_deg` through `angle_4_deg`. Add `preview_geometry_enabled` so the script can skip heavy GH geometry/color/id tree output while still inserting Rhino block instances and outputting `scene_state_json`.

**Tech Stack:** Rhino 8, Grasshopper 8 C# Script component, RhinoCommon, existing MCP-driven GH source injection.

---

### Task 1: Update C# Sampler Interface

**Files:**
- Modify: `room/scene_sampler.cs`

- [x] **Step 1: Replace angle slider inputs with degree inputs**

Change `RunScript` to take `object angle_1_deg`, `object angle_2_deg`, `object angle_3_deg`, and `object angle_4_deg` instead of `angle_1_slider` through `angle_4_slider`. Convert each with `ToDouble(...)` inside the script because manually created GH8 script params may arrive as `object`.

- [x] **Step 2: Add preview output gate**

Add `object preview_geometry_enabled` input, parse with `ToBool`, and call `FillPreviewTrees(...)` only when enabled.

- [x] **Step 3: Build angle array**

Build `resolvedAngles` from the four one-to-one inputs:

```csharp
double[] resolvedAngles = new double[] {
    ToDouble(angle_1_deg),
    ToDouble(angle_2_deg),
    ToDouble(angle_3_deg),
    ToDouble(angle_4_deg)
};
```

- [x] **Step 4: Update state JSON**

Replace `angle_sliders` JSON with a four-value `angles_deg` array, keep per-placement `angle_deg`, and keep replay compatible with older JSON by reading `angle_slider` only as a fallback.

### Task 2: Update GH Definition

**Files:**
- Modify: `gha/5points.gh`

- [ ] **Step 1: Inject updated source into the Rhino 8 C# component**

Use Rhino MCP to call `SetSource(string)`, `SetParametersFromScript()`, and `VariableParameterMaintenance()`.

- [ ] **Step 2: Ensure tree outputs remain tree access**

Set `preview_geometry`, `preview_color`, and `model_ids` output access to `GH_ParamAccess.tree`.

- [x] **Step 3: Add/verify `preview_geometry_enabled` defaults false**

Wire or set a boolean toggle/panel to false so block-preview mode does not emit the heavy GH geometry tree by default.

### Task 3: Verify

**Files:**
- Read: `room/scene_sampler.cs`
- Read/verify through Rhino MCP: `gha/5points.gh`

- [ ] **Step 1: Compile/source verification**

Inject the script into GH and verify the component has no runtime error.

- [ ] **Step 2: Angle behavior verification**

Run one solve with a single angle value and one with changed angle value; confirm block instance transforms change.

- [ ] **Step 3: Performance gate verification**

Confirm `preview_geometry_enabled=false` leaves `preview_geometry` empty while block instances and `scene_state_json` still update.
