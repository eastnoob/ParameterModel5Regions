# Point Proxy Selector Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a Grasshopper script component that indexes the current scene by numeric point and extracts named proxy geometry from that point's active `GROUP` and/or `VARIABLE` block instances.

**Architecture:** Keep `SceneSampler` as the only scene-state owner and keep using its existing `block_context_json`. Add a separate GH Python script, `PointProxySelector`, that filters that context by `point_index`, `part`, and `proxy_name`, then recursively extracts proxy geometry from the matching block definitions. Back up the active `.gh` file before deploying the component with RhinoMCP.

**Tech Stack:** Rhino 8, Grasshopper GH8 C# Script deployment helper, Grasshopper Python 3 script component, RhinoCommon, project Pixi Python only (`pixi run python ...`) for tests.

---

## File Structure

- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\point_proxy_selector.py`
  - Independent GH Python script component source.
  - Inputs: `block_context_json`, `point_index`, `part`, `proxy_name`.
  - Outputs: `selected_instance_context_json`, `proxy_geometry`, `proxy_metadata_json`, `selector_notes`.
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_point_proxy_selector_source.py`
  - Source-level tests for interface names, point filtering, part filtering, empty-point behavior, metadata output, and recursive block traversal.
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\deploy_active_gh_scene_pipeline.cs`
  - Create/update `PointProxySelector` component.
  - Add selector control panels: `proxy_selector_point_index`, `proxy_selector_part`, `proxy_selector_name`.
  - Wire `SceneSampler.block_context_json` into `PointProxySelector.block_context_json`.
  - Keep existing `BlockProxyExtractor` untouched.
- Backup active GH file before deployment:
  - `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\<active-file>.backup-point-proxy-selector-YYYYMMDD-HHMMSS.gh`

---

### Task 1: Add Source-Level Tests

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_point_proxy_selector_source.py`

- [ ] **Step 1: Create the failing test file**

Create `tests\test_point_proxy_selector_source.py`:

```python
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SELECTOR = ROOT / "room" / "point_proxy_selector.py"
DEPLOY = ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs"


class PointProxySelectorSourceTests(unittest.TestCase):
    def test_selector_script_declares_expected_inputs_and_outputs(self):
        source = SELECTOR.read_text(encoding="utf-8")

        self.assertIn("block_context_json", source)
        self.assertIn("point_index", source)
        self.assertIn("part", source)
        self.assertIn("proxy_name", source)
        self.assertIn("selected_instance_context_json", source)
        self.assertIn("proxy_geometry", source)
        self.assertIn("proxy_metadata_json", source)
        self.assertIn("selector_notes", source)

    def test_selector_filters_by_numeric_point_and_part(self):
        source = SELECTOR.read_text(encoding="utf-8")

        self.assertIn("wanted_point = to_int(point_index, 1)", source)
        self.assertIn('int(context.get("point_index", 0)) != wanted_point', source)
        self.assertIn('wanted_part = norm(part or "BOTH")', source)
        self.assertIn('wanted_part not in ("", "BOTH")', source)
        self.assertIn('norm(context.get("part", "")) != wanted_part', source)

    def test_selector_supports_empty_proxy_name_as_all_proxies(self):
        source = SELECTOR.read_text(encoding="utf-8")

        self.assertIn("wanted_proxy = str(proxy_name or '').strip()", source)
        self.assertIn("if wanted and", source)
        self.assertIn("if not wanted:", source)

    def test_selector_outputs_point_part_tree_paths_and_metadata(self):
        source = SELECTOR.read_text(encoding="utf-8")

        self.assertIn('part_index(context.get("part", ""))', source)
        self.assertIn("GH_Path(wanted_point, branch_part)", source)
        self.assertIn('"point_index"', source)
        self.assertIn('"point_id"', source)
        self.assertIn('"model_id"', source)
        self.assertIn('"file_name"', source)
        self.assertIn('"part"', source)
        self.assertIn('"proxy_name"', source)
        self.assertIn('"nested_block_path"', source)
        self.assertIn('"world_bbox"', source)

    def test_selector_recurses_nested_block_instances(self):
        source = SELECTOR.read_text(encoding="utf-8")

        self.assertIn("InstanceReferenceGeometry", source)
        self.assertIn("Transform.Multiply(xform, geom.Xform)", source)
        self.assertIn("path + [child.Name]", source)
        self.assertIn('attrs.GetUserString("Role") == "Proxy"', source)
        self.assertIn('attrs.GetUserString("ProxyGroup")', source)

    def test_deploy_script_places_and_wires_point_proxy_selector(self):
        source = DEPLOY.read_text(encoding="utf-8")

        self.assertIn('"PointProxySelector"', source)
        self.assertIn(r'@"room\point_proxy_selector.py"', source)
        self.assertIn('ParamSpec.Input("point_index"', source)
        self.assertIn('ParamSpec.Input("part"', source)
        self.assertIn('ParamSpec.Input("proxy_name"', source)
        self.assertIn('ParamSpec.Output("selected_instance_context_json"', source)
        self.assertIn('ParamSpec.Output("proxy_metadata_json"', source)
        self.assertIn('"proxy_selector_point_index"', source)
        self.assertIn('"proxy_selector_part"', source)
        self.assertIn('"proxy_selector_name"', source)
        self.assertIn('Wire(sampler, "block_context_json", pointProxySelector, "block_context_json");', source)


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Run the new test and confirm it fails**

Run:

```powershell
pixi run python tests\test_point_proxy_selector_source.py
```

Expected:

```text
FAILED
```

The failure should be because `room\point_proxy_selector.py` does not exist and the deploy script does not mention `PointProxySelector`.

---

### Task 2: Add `PointProxySelector` GH Python Source

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\point_proxy_selector.py`
- Test: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_point_proxy_selector_source.py`

- [ ] **Step 1: Create the selector script**

Create `room\point_proxy_selector.py`:

```python
import json

import Rhino
from Grasshopper import DataTree
from Grasshopper.Kernel.Data import GH_Path


doc = Rhino.RhinoDoc.ActiveDoc


def norm(text):
    return (text or "").strip().upper().replace("-", "_")


def to_int(value, default):
    try:
        return int(float(value))
    except Exception:
        return default


def part_index(part_name):
    return 0 if norm(part_name) == "GROUP" else 1


def definition_group(name):
    return (name or "").split("::")[-1]


def transform_from_values(values):
    xform = Rhino.Geometry.Transform.Identity
    if not values or len(values) != 16:
        return xform

    values = [float(value) for value in values]
    xform.M00, xform.M01, xform.M02, xform.M03 = values[0], values[1], values[2], values[3]
    xform.M10, xform.M11, xform.M12, xform.M13 = values[4], values[5], values[6], values[7]
    xform.M20, xform.M21, xform.M22, xform.M23 = values[8], values[9], values[10], values[11]
    xform.M30, xform.M31, xform.M32, xform.M33 = values[12], values[13], values[14], values[15]
    return xform


def find_definition(name):
    if doc is None or not name:
        return None
    return doc.InstanceDefinitions.Find(name, True)


def bbox_record(geom):
    bbox = geom.GetBoundingBox(True)
    if not bbox.IsValid:
        return None
    return {
        "min": [bbox.Min.X, bbox.Min.Y, bbox.Min.Z],
        "max": [bbox.Max.X, bbox.Max.Y, bbox.Max.Z],
    }


def include_proxy(attrs, idef_name, wanted):
    if not wanted:
        return True

    group = attrs.GetUserString("ProxyGroup") or ""
    name = attrs.Name or ""
    return (
        norm(group) == norm(wanted)
        or norm(name) == norm(wanted)
        or norm(definition_group(idef_name)) == norm(wanted)
    )


def collect(idef, xform, wanted, rows, stack, path, inside_proxy=False):
    if idef is None or idef.Id in stack:
        return

    stack.add(idef.Id)
    current_group = definition_group(idef.Name)
    inside_proxy = inside_proxy or (wanted and norm(current_group) == norm(wanted))

    for obj in idef.GetObjects() or []:
        geom = obj.Geometry
        attrs = obj.Attributes

        if isinstance(geom, Rhino.Geometry.InstanceReferenceGeometry):
            child = doc.InstanceDefinitions.FindId(geom.ParentIdefId) if doc else None
            if child is not None:
                collect(
                    child,
                    Rhino.Geometry.Transform.Multiply(xform, geom.Xform),
                    wanted,
                    rows,
                    stack,
                    path + [child.Name],
                    inside_proxy,
                )
            continue

        role_proxy = attrs.GetUserString("Role") == "Proxy"
        if not inside_proxy and not role_proxy:
            continue
        if role_proxy and not include_proxy(attrs, idef.Name, wanted):
            continue

        dup = geom.Duplicate()
        dup.Transform(xform)
        proxy_group = attrs.GetUserString("ProxyGroup") or current_group
        proxy_label = attrs.Name or proxy_group or current_group
        rows.append({
            "geometry": dup,
            "proxy_name": proxy_label,
            "nested_block_path": list(path),
            "world_bbox": bbox_record(dup),
        })

    stack.remove(idef.Id)


proxy_geometry = DataTree[object]()
metadata = []
notes = []

wanted_point = to_int(point_index, 1)
wanted_part = norm(part or "BOTH")
wanted_proxy = str(proxy_name or "").strip()

try:
    contexts = json.loads(block_context_json or "[]")
    selected = []
    for context in contexts:
        if int(context.get("point_index", 0)) != wanted_point:
            continue
        if wanted_part not in ("", "BOTH") and norm(context.get("part", "")) != wanted_part:
            continue
        selected.append(context)

    selected_instance_context_json = json.dumps(selected, ensure_ascii=False)

    if not selected:
        notes.append("P{:02d} empty or no matching part".format(wanted_point))

    for context in selected:
        name = context.get("block_definition_name", "")
        idef = find_definition(name)
        if idef is None:
            notes.append("missing definition: {}".format(name))
            continue

        rows = []
        collect(
            idef,
            transform_from_values(context.get("final_transform")),
            wanted_proxy,
            rows,
            set(),
            [name],
        )

        branch_part = part_index(context.get("part", ""))
        path = GH_Path(wanted_point, branch_part)
        for row in rows:
            proxy_geometry.Add(row["geometry"], path)
            metadata.append({
                "point_index": context.get("point_index"),
                "point_id": context.get("point_id"),
                "model_id": context.get("model_id"),
                "file_name": context.get("file_name"),
                "part": context.get("part"),
                "block_definition_name": name,
                "proxy_name": row["proxy_name"],
                "nested_block_path": row["nested_block_path"],
                "world_bbox": row["world_bbox"],
            })

        notes.append("{} {} {} -> {}".format(
            context.get("point_id", ""),
            context.get("part", ""),
            name,
            len(rows),
        ))

    proxy_metadata_json = json.dumps(metadata, ensure_ascii=False)
except Exception as exc:
    selected_instance_context_json = "[]"
    proxy_metadata_json = "[]"
    notes.append("ERROR: {}".format(exc))

selector_notes = "\n".join(notes)
```

- [ ] **Step 2: Run the source test**

Run:

```powershell
pixi run python tests\test_point_proxy_selector_source.py
```

Expected:

```text
FAILED
```

The remaining failure should be only the deploy-script assertions.

- [ ] **Step 3: Syntax-check the Python source through Pixi**

Run:

```powershell
pixi run python -m py_compile tests\test_point_proxy_selector_source.py
```

Expected: exit code 0.

Do not run `room\point_proxy_selector.py` through CPython because it imports Rhino and Grasshopper modules only available inside Rhino/GH.

---

### Task 3: Deploy Component Wiring Support

**Files:**
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\deploy_active_gh_scene_pipeline.cs`
- Test: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_point_proxy_selector_source.py`

- [ ] **Step 1: Add the `PointProxySelector` component after `BlockProxyExtractor`**

In `scripts\deploy_active_gh_scene_pipeline.cs`, immediately after the existing `var proxyExtractor = EnsureScriptComponent(...)` block, add:

```csharp
var pointProxySelector = EnsureScriptComponent(
    gh,
    python3Guid,
    "PointProxySelector",
    Path.Combine(projectRoot, @"room\point_proxy_selector.py"),
    baseX + 420,
    topY + 40,
    new[]
    {
        ParamSpec.Input("block_context_json", "SceneSampler.block_context_json", typeof(string)),
        ParamSpec.Input("point_index", "Numeric point index 1..5", typeof(int)),
        ParamSpec.Input("part", "GROUP, VARIABLE, or BOTH", typeof(string)),
        ParamSpec.Input("proxy_name", "Proxy name/group; empty means all proxies", typeof(string))
    },
    new[]
    {
        ParamSpec.Output("selected_instance_context_json", "Selected point instance context JSON", typeof(string)),
        ParamSpec.Output("proxy_geometry", "Selected proxy geometry", typeof(GeometryBase), GH_ParamAccess.tree),
        ParamSpec.Output("proxy_metadata_json", "Selected proxy metadata JSON", typeof(string)),
        ParamSpec.Output("selector_notes", "Selector diagnostics", typeof(string))
    });
```

- [ ] **Step 2: Add selector control panels after `proxyGroup`**

Find:

```csharp
var proxyGroup = EnsurePanel(gh, "proxy_group_BODY_PROXY", "BODY_PROXY", baseX + 180, topY - 45);
```

Add:

```csharp
var proxySelectorPoint = EnsureSlider(gh, "proxy_selector_point_index", 1, 1, 5, baseX + 180, topY + 35);
var proxySelectorPart = EnsurePanel(gh, "proxy_selector_part", "BOTH", baseX + 180, topY + 70);
var proxySelectorName = EnsurePanel(gh, "proxy_selector_name", "BODY_PROXY", baseX + 180, topY + 100);
```

- [ ] **Step 3: Wire selector inputs after existing proxy extractor wiring**

Find:

```csharp
Wire(sampler, "block_context_json", proxyExtractor, "block_context_json");
Wire(proxyGroup, "", proxyExtractor, "proxy_group");
```

Add:

```csharp
Wire(sampler, "block_context_json", pointProxySelector, "block_context_json");
Wire(proxySelectorPoint, "", pointProxySelector, "point_index");
Wire(proxySelectorPart, "", pointProxySelector, "part");
Wire(proxySelectorName, "", pointProxySelector, "proxy_name");
```

- [ ] **Step 4: Add selector status printing**

Find:

```csharp
PrintStatus(proxyExtractor);
```

Add after it:

```csharp
PrintStatus(pointProxySelector);
```

- [ ] **Step 5: Run tests**

Run:

```powershell
pixi run python tests\test_point_proxy_selector_source.py
pixi run python tests\test_block_proxy_extractor_source.py
```

Expected:

```text
OK
```

for both commands.

---

### Task 4: Back Up Active GH File Before MCP Deployment

**Files:**
- Read active GH file from RhinoMCP.
- Create backup beside the active file.

- [ ] **Step 1: Confirm RhinoMCP has an active Grasshopper document**

Use RhinoMCP `run_csharp` with:

```csharp
using System;
using System.Linq;
using Grasshopper;

var gh = Grasshopper.Instances.ActiveCanvas == null ? null : Grasshopper.Instances.ActiveCanvas.Document;
if (gh == null)
    gh = Grasshopper.Instances.DocumentServer.FirstOrDefault(d => d != null);
if (gh == null)
    throw new InvalidOperationException("No active Grasshopper document found.");

Console.WriteLine("GH_FILE=" + gh.FilePath);
```

Expected:

```text
GH_FILE=<non-empty .gh path>
```

If this returns no document, stop and ask the user to open the intended GH file. Do not clear the canvas.

- [ ] **Step 2: Back up the active GH file**

Use RhinoMCP `run_csharp` with:

```csharp
using System;
using System.IO;
using System.Linq;
using Grasshopper;

var gh = Grasshopper.Instances.ActiveCanvas == null ? null : Grasshopper.Instances.ActiveCanvas.Document;
if (gh == null)
    gh = Grasshopper.Instances.DocumentServer.FirstOrDefault(d => d != null);
if (gh == null)
    throw new InvalidOperationException("No active Grasshopper document found.");
if (string.IsNullOrWhiteSpace(gh.FilePath))
    throw new InvalidOperationException("Active Grasshopper document is unsaved; save it before deployment.");

string src = gh.FilePath;
string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
string dst = Path.Combine(
    Path.GetDirectoryName(src),
    Path.GetFileNameWithoutExtension(src) + ".backup-point-proxy-selector-" + stamp + Path.GetExtension(src));
File.Copy(src, dst, false);
Console.WriteLine("BACKUP=" + dst);
```

Expected:

```text
BACKUP=<active-file>.backup-point-proxy-selector-YYYYMMDD-HHMMSS.gh
```

Do not add this external backup file to git.

---

### Task 5: Deploy To Active GH With RhinoMCP

**Files:**
- Deploy source: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\deploy_active_gh_scene_pipeline.cs`
- GH target: active GH document from Task 4.

- [ ] **Step 1: Run the deployment script through RhinoMCP**

Use RhinoMCP `run_csharp` with:

```csharp
using System;
using System.IO;

string path = @"D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\deploy_active_gh_scene_pipeline.cs";
string code = File.ReadAllText(path);
Microsoft.CodeAnalysis.Scripting.ScriptOptions options = Microsoft.CodeAnalysis.Scripting.ScriptOptions.Default
    .WithReferences(AppDomain.CurrentDomain.GetAssemblies())
    .WithImports("System", "System.IO", "System.Linq");
Microsoft.CodeAnalysis.CSharp.Scripting.CSharpScript.EvaluateAsync(code, options).Wait();
```

Expected deployment output includes:

```text
PointProxySelector: errors=0 warnings=0
saved=True path=<active .gh path>
```

If the `CSharpScript` wrapper is unavailable in the MCP environment, run the checked-in deploy script using the project's existing RhinoMCP run-csharp workflow; do not paste-edit the GH canvas manually.

- [ ] **Step 2: Verify the component exists and is wired**

Use RhinoMCP `run_csharp`:

```csharp
using System;
using System.Linq;
using Grasshopper;
using Grasshopper.Kernel;

var gh = Grasshopper.Instances.ActiveCanvas == null ? null : Grasshopper.Instances.ActiveCanvas.Document;
if (gh == null)
    gh = Grasshopper.Instances.DocumentServer.FirstOrDefault(d => d != null);
if (gh == null)
    throw new InvalidOperationException("No active Grasshopper document found.");

var selector = gh.Objects.OfType<IGH_Component>().FirstOrDefault(c => c.NickName == "PointProxySelector");
if (selector == null)
    throw new InvalidOperationException("PointProxySelector not found.");

foreach (var input in selector.Params.Input)
    Console.WriteLine("INPUT " + input.Name + " sources=" + input.Sources.Count);
foreach (var output in selector.Params.Output)
    Console.WriteLine("OUTPUT " + output.Name);

var errors = selector.RuntimeMessages(GH_RuntimeMessageLevel.Error).ToList();
var warnings = selector.RuntimeMessages(GH_RuntimeMessageLevel.Warning).ToList();
Console.WriteLine("errors=" + errors.Count + " warnings=" + warnings.Count);
foreach (var e in errors) Console.WriteLine("ERROR " + e);
foreach (var w in warnings) Console.WriteLine("WARN " + w);
```

Expected:

```text
INPUT block_context_json sources=1
INPUT point_index sources=1
INPUT part sources=1
INPUT proxy_name sources=1
OUTPUT selected_instance_context_json
OUTPUT proxy_geometry
OUTPUT proxy_metadata_json
OUTPUT selector_notes
errors=0
```

Warnings are acceptable only if they are harmless no-data warnings caused by the current point having no matching proxy.

---

### Task 6: Verify Runtime Selector Output

**Files:**
- Active GH document only.

- [ ] **Step 1: Read selector output counts**

Use RhinoMCP `run_csharp`:

```csharp
using System;
using System.Linq;
using Grasshopper;
using Grasshopper.Kernel;

var gh = Grasshopper.Instances.ActiveCanvas == null ? null : Grasshopper.Instances.ActiveCanvas.Document;
if (gh == null)
    gh = Grasshopper.Instances.DocumentServer.FirstOrDefault(d => d != null);
if (gh == null)
    throw new InvalidOperationException("No active Grasshopper document found.");

gh.NewSolution(false);

var selector = gh.Objects.OfType<IGH_Component>().FirstOrDefault(c => c.NickName == "PointProxySelector");
if (selector == null)
    throw new InvalidOperationException("PointProxySelector not found.");

string Sample(IGH_Param param)
{
    if (param.VolatileDataCount == 0)
        return "";
    foreach (var item in param.VolatileData.AllData(true))
        return item == null ? "" : item.ToString();
    return "";
}

var selected = selector.Params.Output.First(p => p.Name == "selected_instance_context_json");
var geometry = selector.Params.Output.First(p => p.Name == "proxy_geometry");
var metadata = selector.Params.Output.First(p => p.Name == "proxy_metadata_json");
var notes = selector.Params.Output.First(p => p.Name == "selector_notes");

Console.WriteLine("selected_len=" + Sample(selected).Length);
Console.WriteLine("proxy_branches=" + geometry.VolatileData.PathCount);
Console.WriteLine("proxy_items=" + geometry.VolatileDataCount);
Console.WriteLine("metadata_len=" + Sample(metadata).Length);
Console.WriteLine("notes=" + Sample(notes));
```

Expected for a non-empty selected point:

```text
selected_len > 2
proxy_branches >= 1
metadata_len > 2
notes=<contains Pxx and extraction count>
```

If the current point is empty in four-in-five mode, expected:

```text
proxy_items=0
notes=Pxx empty or no matching part
```

- [ ] **Step 2: Confirm train-shift linkage**

Use the GH canvas or RhinoMCP to change `sampler_train_shift_slider`, solve again, and rerun Step 1.

Expected: `selected_instance_context_json` changes for the same `proxy_selector_point_index` unless the same model returns to that point. This confirms the selector follows current scene state rather than a fixed block name.

---

### Task 7: Final Verification And Change Notes

**Files:**
- Review only.

- [ ] **Step 1: Run focused Python tests**

Run:

```powershell
pixi run python tests\test_point_proxy_selector_source.py
pixi run python tests\test_block_proxy_extractor_source.py
pixi run python -m py_compile tests\test_point_proxy_selector_source.py
```

Expected: all commands exit 0.

- [ ] **Step 2: Check working copy without touching unrelated files**

Run:

```powershell
git status --short
jj status
```

Expected new or modified files for this feature:

```text
A docs\superpowers\plans\2026-07-05-point-proxy-selector.md
A docs\superpowers\specs\2026-07-05-point-proxy-selector-design.md
A room\point_proxy_selector.py
A tests\test_point_proxy_selector_source.py
M scripts\deploy_active_gh_scene_pipeline.cs
```

There may be pre-existing unrelated changes and large untracked `.3dm` files. Do not remove them and do not stage them unless the user explicitly asks.

- [ ] **Step 3: Describe the JJ change with a searchable marker**

Run:

```powershell
jj describe -m "【POINT-PROXY-SELECTOR】 add indexed GH proxy selector"
```

Expected: command exits 0.

Do not create a git commit unless the user asks for a git commit. This repository currently uses JJ change descriptions heavily during GH iteration.

---

## Self-Review

- Spec coverage: The plan implements numeric-only `point_index`, `GROUP`/`VARIABLE`/`BOTH`, name-based proxy filtering, empty-point behavior, instance context output, proxy geometry output, metadata output, and selector notes.
- Backup coverage: Task 4 backs up the active GH file beside the original before deployment.
- Boundary check: `SceneSampler` remains the scene-state owner. The new selector is independent and does not alter train shift, random pass, replay, block preview, `.3dm` files, or source block definitions.
- Type consistency: The interface names are consistent across spec, tests, script source, deploy script, and verification: `block_context_json`, `point_index`, `part`, `proxy_name`, `selected_instance_context_json`, `proxy_geometry`, `proxy_metadata_json`, `selector_notes`.
- No placeholder scan: No `TBD`, `TODO`, or undefined implementation steps remain.
