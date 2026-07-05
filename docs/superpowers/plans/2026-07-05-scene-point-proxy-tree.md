# Scene Point Proxy Tree Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a GH Python script node that automatically outputs five stable point-indexed proxy trees, split into `GROUP` and `VARIABLE`, so downstream region generators can consume the whole current scene without manual point selection.

**Architecture:** Keep `SceneSampler` as the only scene-state owner and read only its existing `block_context_json`. Add a separate `ScenePointProxyTree` script component that loops over point indices `1..5`, extracts proxies by optional `proxy_name`, and emits empty branches for empty points. The new Python script must include necessary comments explaining the tree contract and proxy matching rules.

**Tech Stack:** Rhino 8, Grasshopper Python 3 script component, RhinoCommon, DataTree, RhinoMCP for GH deployment, project Pixi Python only (`pixi run python ...`) for tests.

---

## File Structure

- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_point_proxy_tree.py`
  - Inputs: `block_context_json`, `proxy_name`.
  - Outputs: `group_proxy_tree`, `variable_proxy_tree`, `all_proxy_tree`, `proxy_metadata_json`, `notes`.
  - Must contain short comments documenting `{point}` and `{point;part}` tree paths.
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_scene_point_proxy_tree_source.py`
  - Source-level tests for interface, comments, fixed five-point loop, empty-branch behavior, part split, proxy-name filtering, metadata, and deployment wiring.
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\deploy_active_gh_scene_pipeline.cs`
  - Create/update `ScenePointProxyTree`.
  - Wire `SceneSampler.block_context_json`.
  - Add a `scene_point_proxy_tree_name` panel defaulting to `BODY_PROXY`.
  - Keep `PointProxySelector` and `BlockProxyExtractor` unchanged.
- Back up active GH file before deployment:
  - `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\<active-file>.backup-scene-point-proxy-tree-YYYYMMDD-HHMMSS.gh`

---

### Task 1: Add Source-Level Tests

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\tests\test_scene_point_proxy_tree_source.py`

- [ ] **Step 1: Create the failing test file**

Create `tests\test_scene_point_proxy_tree_source.py`:

```python
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
TREE = ROOT / "room" / "scene_point_proxy_tree.py"
DEPLOY = ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs"


class ScenePointProxyTreeSourceTests(unittest.TestCase):
    def test_tree_script_declares_interface_and_comments(self):
        source = TREE.read_text(encoding="utf-8")

        self.assertIn("block_context_json", source)
        self.assertIn("proxy_name", source)
        self.assertIn("group_proxy_tree", source)
        self.assertIn("variable_proxy_tree", source)
        self.assertIn("all_proxy_tree", source)
        self.assertIn("proxy_metadata_json", source)
        self.assertIn("notes", source)
        self.assertIn("# Tree contract:", source)
        self.assertIn("# Proxy matching:", source)

    def test_tree_script_loops_over_five_points_and_creates_empty_branches(self):
        source = TREE.read_text(encoding="utf-8")

        self.assertIn("for point in range(1, 6):", source)
        self.assertIn("ensure_branch(group_proxy_tree, GH_Path(point))", source)
        self.assertIn("ensure_branch(variable_proxy_tree, GH_Path(point))", source)
        self.assertIn("ensure_branch(all_proxy_tree, GH_Path(point, 0))", source)
        self.assertIn("ensure_branch(all_proxy_tree, GH_Path(point, 1))", source)

    def test_tree_script_splits_group_and_variable_outputs(self):
        source = TREE.read_text(encoding="utf-8")

        self.assertIn('if part == "GROUP":', source)
        self.assertIn("group_proxy_tree.Add(row[\"geometry\"], GH_Path(point))", source)
        self.assertIn('elif part == "VARIABLE":', source)
        self.assertIn("variable_proxy_tree.Add(row[\"geometry\"], GH_Path(point))", source)
        self.assertIn("all_proxy_tree.Add(row[\"geometry\"], GH_Path(point, branch_part))", source)

    def test_tree_script_supports_proxy_name_filter_and_metadata(self):
        source = TREE.read_text(encoding="utf-8")

        self.assertIn("wanted_proxy = str(proxy_name or '').strip()", source)
        self.assertIn("if not wanted:", source)
        self.assertIn('"point_index"', source)
        self.assertIn('"point_id"', source)
        self.assertIn('"model_id"', source)
        self.assertIn('"part"', source)
        self.assertIn('"proxy_name"', source)
        self.assertIn('"nested_block_path"', source)
        self.assertIn('"world_bbox"', source)

    def test_tree_script_recurses_nested_block_instances(self):
        source = TREE.read_text(encoding="utf-8")

        self.assertIn("InstanceReferenceGeometry", source)
        self.assertIn("Transform.Multiply(xform, geom.Xform)", source)
        self.assertIn("path + [child.Name]", source)
        self.assertIn('attrs.GetUserString("Role") == "Proxy"', source)
        self.assertIn('attrs.GetUserString("ProxyGroup")', source)

    def test_deploy_script_places_and_wires_scene_point_proxy_tree(self):
        source = DEPLOY.read_text(encoding="utf-8")

        self.assertIn('"ScenePointProxyTree"', source)
        self.assertIn(r'@"room\scene_point_proxy_tree.py"', source)
        self.assertIn('ParamSpec.Input("block_context_json"', source)
        self.assertIn('ParamSpec.Input("proxy_name"', source)
        self.assertIn('ParamSpec.Output("group_proxy_tree"', source)
        self.assertIn('ParamSpec.Output("variable_proxy_tree"', source)
        self.assertIn('ParamSpec.Output("all_proxy_tree"', source)
        self.assertIn('"scene_point_proxy_tree_name"', source)
        self.assertIn('Wire(sampler, "block_context_json", scenePointProxyTree, "block_context_json");', source)


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Run the new test and confirm it fails**

Run:

```powershell
pixi run python tests\test_scene_point_proxy_tree_source.py
```

Expected:

```text
FAILED
```

The failure should be because `room\scene_point_proxy_tree.py` does not exist and deployment wiring is absent.

---

### Task 2: Add `ScenePointProxyTree` GH Python Source

**Files:**
- Create: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_point_proxy_tree.py`

- [ ] **Step 1: Create the tree script with necessary comments**

Create `room\scene_point_proxy_tree.py`:

```python
import json

import Rhino
from Grasshopper import DataTree
from Grasshopper.Kernel.Data import GH_Path


doc = Rhino.RhinoDoc.ActiveDoc

# Tree contract:
# group_proxy_tree / variable_proxy_tree use {point}, where point is 1..5.
# all_proxy_tree uses {point;0}=GROUP and {point;1}=VARIABLE.
# Empty scene points still get empty branches so downstream nodes keep P01-P05 alignment.

# Proxy matching:
# Empty proxy_name returns every proxy-tagged geometry and every geometry inside a proxy block.
# Non-empty proxy_name matches ProxyGroup, object name, or nested block definition suffix.


def norm(text):
    return (text or "").strip().upper().replace("-", "_")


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


def ensure_branch(tree, path):
    tree.EnsurePath(path)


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
    if wanted and norm(current_group) == norm(wanted):
        inside_proxy = True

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


group_proxy_tree = DataTree[object]()
variable_proxy_tree = DataTree[object]()
all_proxy_tree = DataTree[object]()
metadata = []
log = []
wanted_proxy = str(proxy_name or '').strip()

try:
    contexts = json.loads(block_context_json or "[]")
    by_point = {}
    for context in contexts:
        point = int(context.get("point_index", 0))
        if 1 <= point <= 5:
            by_point.setdefault(point, []).append(context)

    for point in range(1, 6):
        ensure_branch(group_proxy_tree, GH_Path(point))
        ensure_branch(variable_proxy_tree, GH_Path(point))
        ensure_branch(all_proxy_tree, GH_Path(point, 0))
        ensure_branch(all_proxy_tree, GH_Path(point, 1))

        point_contexts = by_point.get(point, [])
        if not point_contexts:
            log.append("P{:02d} empty".format(point))
            continue

        for context in point_contexts:
            part = norm(context.get("part", ""))
            name = context.get("block_definition_name", "")
            idef = find_definition(name)
            if idef is None:
                log.append("missing definition: {}".format(name))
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

            branch_part = part_index(part)
            for row in rows:
                if part == "GROUP":
                    group_proxy_tree.Add(row["geometry"], GH_Path(point))
                elif part == "VARIABLE":
                    variable_proxy_tree.Add(row["geometry"], GH_Path(point))
                all_proxy_tree.Add(row["geometry"], GH_Path(point, branch_part))
                metadata.append({
                    "point_index": point,
                    "point_id": context.get("point_id"),
                    "model_id": context.get("model_id"),
                    "file_name": context.get("file_name"),
                    "part": context.get("part"),
                    "block_definition_name": name,
                    "proxy_name": row["proxy_name"],
                    "nested_block_path": row["nested_block_path"],
                    "world_bbox": row["world_bbox"],
                })

            log.append("{} {} {} -> {}".format(
                context.get("point_id", ""),
                context.get("part", ""),
                name,
                len(rows),
            ))

    proxy_metadata_json = json.dumps(metadata, ensure_ascii=False)
except Exception as exc:
    proxy_metadata_json = "[]"
    log.append("ERROR: {}".format(exc))

notes = "\n".join(log)
```

- [ ] **Step 2: Run source tests**

Run:

```powershell
pixi run python tests\test_scene_point_proxy_tree_source.py
```

Expected:

```text
FAILED
```

Only deployment wiring assertions should still fail.

- [ ] **Step 3: Syntax-check only the test file**

Run:

```powershell
pixi run python -m py_compile tests\test_scene_point_proxy_tree_source.py
```

Expected: exit code 0.

Do not run `room\scene_point_proxy_tree.py` with normal CPython because it imports Rhino and Grasshopper modules.

---

### Task 3: Add Deployment Wiring

**Files:**
- Modify: `D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\deploy_active_gh_scene_pipeline.cs`

- [ ] **Step 1: Add `ScenePointProxyTree` after `PointProxySelector` creation**

In `scripts\deploy_active_gh_scene_pipeline.cs`, after the `pointProxySelector` component block, add:

```csharp
var scenePointProxyTree = EnsureScriptComponent(
    gh,
    python3Guid,
    "ScenePointProxyTree",
    Path.Combine(projectRoot, @"room\scene_point_proxy_tree.py"),
    baseX + 760,
    topY + 40,
    new[]
    {
        ParamSpec.Input("block_context_json", "SceneSampler.block_context_json", typeof(string)),
        ParamSpec.Input("proxy_name", "Proxy name/group; empty means all proxies", typeof(string))
    },
    new[]
    {
        ParamSpec.Output("group_proxy_tree", "GROUP proxy tree by point {1}..{5}", typeof(GeometryBase), GH_ParamAccess.tree),
        ParamSpec.Output("variable_proxy_tree", "VARIABLE proxy tree by point {1}..{5}", typeof(GeometryBase), GH_ParamAccess.tree),
        ParamSpec.Output("all_proxy_tree", "All proxies by {point;part}", typeof(GeometryBase), GH_ParamAccess.tree),
        ParamSpec.Output("proxy_metadata_json", "Proxy metadata JSON", typeof(string)),
        ParamSpec.Output("notes", "Tree extraction notes", typeof(string))
    });
```

- [ ] **Step 2: Add proxy-name panel after existing selector panels**

After:

```csharp
var proxySelectorName = EnsurePanel(gh, "proxy_selector_name", "BODY_PROXY", baseX + 180, topY + 100);
```

add:

```csharp
var scenePointProxyTreeName = EnsurePanel(gh, "scene_point_proxy_tree_name", "BODY_PROXY", baseX + 520, topY + 100);
```

- [ ] **Step 3: Wire tree component after selector wiring**

After:

```csharp
Wire(proxySelectorName, "", pointProxySelector, "proxy_name");
```

add:

```csharp
Wire(sampler, "block_context_json", scenePointProxyTree, "block_context_json");
Wire(scenePointProxyTreeName, "", scenePointProxyTree, "proxy_name");
```

- [ ] **Step 4: Print component status**

After:

```csharp
PrintStatus(pointProxySelector);
```

add:

```csharp
PrintStatus(scenePointProxyTree);
```

- [ ] **Step 5: Run source tests**

Run:

```powershell
pixi run python tests\test_scene_point_proxy_tree_source.py
pixi run python tests\test_point_proxy_selector_source.py
```

Expected: both commands exit 0 with `OK`.

---

### Task 4: Back Up Active GH File Before Deployment

**Files:**
- Active GH document only.

- [ ] **Step 1: Confirm active GH file**

Use RhinoMCP `run_csharp`:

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

Expected: non-empty `.gh` path.

- [ ] **Step 2: Create backup beside active GH file**

Use RhinoMCP `run_csharp`:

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
    throw new InvalidOperationException("Active Grasshopper document is unsaved.");

string src = gh.FilePath;
string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
string dst = Path.Combine(
    Path.GetDirectoryName(src),
    Path.GetFileNameWithoutExtension(src) + ".backup-scene-point-proxy-tree-" + stamp + Path.GetExtension(src));
File.Copy(src, dst, false);
Console.WriteLine("BACKUP=" + dst);
```

Expected: backup path printed.

---

### Task 5: Deploy And Runtime Verify With RhinoMCP

**Files:**
- Active GH document only.

- [ ] **Step 1: Deploy using direct MCP script**

Use a focused RhinoMCP `run_csharp` script that creates/updates only `ScenePointProxyTree`, reusing the helper methods from the previous `PointProxySelector` deployment or the checked-in deploy script.

Required behavior:

```text
ScenePointProxyTree: errors=0 warnings=0
saved=True path=<active .gh path>
```

If the full checked-in deployment script is used instead, verify it does not remove existing user components and that it preserves `PointProxySelector`.

- [ ] **Step 2: Verify component ports and sources**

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

var comp = gh.Objects.OfType<IGH_Component>().FirstOrDefault(c => c.NickName == "ScenePointProxyTree");
if (comp == null)
    throw new InvalidOperationException("ScenePointProxyTree not found.");

foreach (var input in comp.Params.Input)
    Console.WriteLine("INPUT " + input.Name + " sources=" + input.Sources.Count);
foreach (var output in comp.Params.Output)
    Console.WriteLine("OUTPUT " + output.Name);

var errors = comp.RuntimeMessages(GH_RuntimeMessageLevel.Error).ToList();
Console.WriteLine("errors=" + errors.Count);
foreach (var e in errors) Console.WriteLine("ERROR " + e);
```

Expected:

```text
INPUT block_context_json sources=1
INPUT proxy_name sources=1
OUTPUT group_proxy_tree
OUTPUT variable_proxy_tree
OUTPUT all_proxy_tree
OUTPUT proxy_metadata_json
OUTPUT notes
errors=0
```

- [ ] **Step 3: Verify five stable point branches**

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

var comp = gh.Objects.OfType<IGH_Component>().First(c => c.NickName == "ScenePointProxyTree");
var group = comp.Params.Output.First(p => p.Name == "group_proxy_tree");
var variable = comp.Params.Output.First(p => p.Name == "variable_proxy_tree");
var all = comp.Params.Output.First(p => p.Name == "all_proxy_tree");
var notes = comp.Params.Output.First(p => p.Name == "notes");

string Sample(IGH_Param param)
{
    if (param.VolatileDataCount == 0)
        return "";
    foreach (var item in param.VolatileData.AllData(true))
        return item == null ? "" : item.ToString();
    return "";
}

Console.WriteLine("group_branches=" + group.VolatileData.PathCount);
Console.WriteLine("variable_branches=" + variable.VolatileData.PathCount);
Console.WriteLine("all_branches=" + all.VolatileData.PathCount);
Console.WriteLine("group_items=" + group.VolatileDataCount);
Console.WriteLine("variable_items=" + variable.VolatileDataCount);
Console.WriteLine("notes=" + Sample(notes));
```

Expected:

```text
group_branches=5
variable_branches=5
all_branches=10
```

Item counts may be zero for empty points, but branch counts must stay stable.

---

### Task 6: Final Verification And JJ Mark

**Files:**
- Review only.

- [ ] **Step 1: Run focused tests**

Run:

```powershell
pixi run python tests\test_scene_point_proxy_tree_source.py
pixi run python tests\test_point_proxy_selector_source.py
pixi run python tests\test_block_proxy_extractor_source.py
pixi run python -m py_compile tests\test_scene_point_proxy_tree_source.py
```

Expected: all commands exit 0.

- [ ] **Step 2: Mark JJ change**

Run:

```powershell
jj describe -m "【SCENE-POINT-PROXY-TREE】 add five-point proxy tree output"
```

Expected: command exits 0. Existing unrelated working-copy changes may remain.

---

## Self-Review

- Spec coverage: The plan adds one independent batch node, supports proxy-name filtering, emits five stable point branches, splits `GROUP` and `VARIABLE`, preserves empty point branches, and leaves `SceneSampler` plus existing selectors untouched.
- Comment requirement: The script body includes required comments for tree contract and proxy matching.
- Backup coverage: The active GH file is backed up before deployment.
- Type consistency: Names are consistent: `ScenePointProxyTree`, `scene_point_proxy_tree.py`, `group_proxy_tree`, `variable_proxy_tree`, `all_proxy_tree`, `proxy_metadata_json`, `notes`.
- No placeholder scan: No unresolved `TBD`, `TODO`, or undefined implementation details remain.
