# GH Block Proxy Extractor Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a GH-accessible proxy extraction path for the current embedded-block furniture scene without changing scene generation, StimuliGenerator, protocol output, or source `.3dm` files.

**Architecture:** Keep `SceneSampler` as the only scene-state owner. Add one lightweight JSON output, `block_context_json`, that names the active block definitions and final transforms; add one Py3 `BlockProxyExtractor` component that recursively extracts named proxy geometry from those definitions on demand.

**Tech Stack:** Rhino 8, Grasshopper 1, RhinoMCP, GH C# Script, GH Python 3 Script, project Pixi Python for text tests only.

---

## File Structure

- Modify: `room/scene_sampler.cs`
  - Only after extracting/confirming the active GH `SceneSampler` source.
  - Add `block_context_json` output and helper serialization.
- Create: `room/block_proxy_extractor.py`
  - Source for the GH Python 3 Script component.
  - Based on fast Py3 logic from `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\funitures\group (2)\select proxy.gh`.
- Modify: `scripts/deploy_active_gh_scene_pipeline.cs`
  - Add `block_context_json` output spec.
  - Add/update `BlockProxyExtractor` Py3 component.
  - Wire `SceneSampler.block_context_json` and `proxy_group_BODY_PROXY`.
- Create: `tests/test_block_proxy_extractor_source.py`
  - Text-level guard tests for the new output, deploy wiring, and Py3 script assumptions.
- External GH file, backed up before editing:
  - `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617-4 in 5.gh`

## Task 1: Confirm Branch And Back Up Active GH

**Files:**
- External backup: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617-4 in 5.backup-YYYYMMDD-HHMMSS.gh`

- [ ] **Step 1: Confirm branch**

Run:

```powershell
git status --short --branch
```

Expected:

```text
## gh-block-proxy-extractor
```

- [ ] **Step 2: Create timestamped GH backup**

Run:

```powershell
$src = 'D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617-4 in 5.gh'
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$dst = "D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617-4 in 5.backup-$stamp.gh"
Copy-Item -LiteralPath $src -Destination $dst
Write-Output $dst
```

Expected: printed backup path exists. Do not delete older backups.

- [ ] **Step 3: Confirm RhinoMCP slot**

Use `mcp__rhino.list_slots`.

Expected: at least one Rhino 8 slot. If none exists, start Rhino 8 with:

```powershell
& 'D:\PROSW\Rhino 8\System\Rhino.exe' /nosplash /runscript='_McpStart _Enter'
```

Do not kill user-owned Rhino sessions with unsaved work.

## Task 2: Extract Current Active `SceneSampler` Source

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Read current GH source via RhinoMCP**

Run an MCP C# script against the active GH file:

```csharp
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Grasshopper;
using Grasshopper.Kernel;

var expected = @"D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617-4 in 5.gh";
var gh = Grasshopper.Instances.ActiveCanvas?.Document;
Console.WriteLine("GH=" + (gh == null ? "null" : gh.FilePath));
if (gh == null || !string.Equals(gh.FilePath, expected, StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Wrong active GH document.");

var comp = gh.Objects.OfType<IGH_Component>().FirstOrDefault(c => c.NickName == "SceneSampler");
if (comp == null) throw new InvalidOperationException("SceneSampler not found.");

var method = comp.GetType().GetMethod("TryGetSource", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
object[] args = new object[] { null };
if (method == null || !(bool)method.Invoke(comp, args))
    throw new InvalidOperationException("Could not read SceneSampler source.");

File.WriteAllText(@"D:\PROJECTS\RhinoGH\ParameterModel5Regions\room\scene_sampler.cs", (string)args[0]);
Console.WriteLine("SceneSampler source extracted.");
```

Expected:

```text
SceneSampler source extracted.
```

- [ ] **Step 2: Verify extracted source is embedded-block version**

Run:

```powershell
rg -n "embedded-block mode|Rhino document block definitions are the source of geometry|IPE::" room\scene_sampler.cs
```

Expected: at least one match. If no match, stop and inspect the active GH file before editing.

- [ ] **Step 3: Commit extracted source only if it changed**

Run:

```powershell
git diff -- room\scene_sampler.cs
```

Expected: diff reflects current active GH source. If large but correct, commit only this file:

```powershell
git add room\scene_sampler.cs
git commit -m "chore: sync active embedded SceneSampler source"
```

## Task 3: Add Text Tests For Proxy Context Contract

**Files:**
- Create: `tests/test_block_proxy_extractor_source.py`

- [ ] **Step 1: Add failing tests**

Create `tests/test_block_proxy_extractor_source.py`:

```python
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class BlockProxyExtractorSourceTests(unittest.TestCase):
    def test_scene_sampler_exposes_block_context_json_output(self):
        source = (ROOT / "room" / "scene_sampler.cs").read_text(encoding="utf-8")

        self.assertIn("ref object block_context_json", source)
        self.assertIn("block_context_json = \"\";", source)
        self.assertIn("BuildBlockContextJson(", source)
        self.assertIn('"block_definition_name"', source)
        self.assertIn('"final_transform"', source)

    def test_deploy_script_places_proxy_extractor_without_touching_sg_vars(self):
        source = (ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs").read_text(encoding="utf-8")

        self.assertIn('ParamSpec.Output("block_context_json"', source)
        self.assertIn('"BlockProxyExtractor"', source)
        self.assertIn('"proxy_group_BODY_PROXY"', source)
        self.assertIn('Wire(sampler, "block_context_json"', source)
        self.assertIn("StimuliGenerator Vars rewired", source)

    def test_proxy_extractor_script_uses_context_json_not_fixed_block_param(self):
        source = (ROOT / "room" / "block_proxy_extractor.py").read_text(encoding="utf-8")

        self.assertIn("block_context_json", source)
        self.assertIn("proxy_group", source)
        self.assertIn("InstanceReferenceGeometry", source)
        self.assertIn('GetUserString("Role")', source)
        self.assertIn('GetUserString("ProxyGroup")', source)
        self.assertNotIn("BLOCK_PARAM_ID", source)


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Run tests and confirm failure**

Run:

```powershell
pixi run python tests\test_block_proxy_extractor_source.py
```

Expected: FAIL because `block_context_json` and `room/block_proxy_extractor.py` do not exist yet.

## Task 4: Add `block_context_json` To `SceneSampler`

**Files:**
- Modify: `room/scene_sampler.cs`

- [ ] **Step 1: Add output parameter to `RunScript`**

Add one output after `scene_state_json`:

```csharp
ref object scene_state_json,
ref object block_context_json)
```

Initialize it with the other outputs:

```csharp
scene_state_json = "";
block_context_json = "";
```

In the catch block, also reset:

```csharp
block_context_json = "";
```

- [ ] **Step 2: Assign block context after results are built**

Near the current `scene_state_json = stateJson;` assignment, add:

```csharp
block_context_json = BuildBlockContextJson(results ?? new List<PlacementResult>(), models);
```

- [ ] **Step 3: Add transform serialization helpers**

Add these helpers near the existing JSON helpers:

```csharp
private string BuildBlockContextJson(List<PlacementResult> results, Dictionary<string, ModelGeometry> models)
{
    StringBuilder sb = new StringBuilder();
    sb.Append("[");
    int count = 0;
    foreach (PlacementResult result in results ?? new List<PlacementResult>())
    {
        ModelGeometry model;
        if (models == null || !models.TryGetValue(result.Placement.ModelId, out model))
            continue;

        AppendBlockContextEntry(sb, ref count, result, "GROUP", model.Spec.ModelId + "::GROUP", Transform.Identity);
        AppendBlockContextEntry(sb, ref count, result, "VARIABLE", model.Spec.ModelId + "::VARIABLE", BuildVariableStateTransform(result.State, model));
    }
    sb.Append("]");
    return sb.ToString();
}

private void AppendBlockContextEntry(StringBuilder sb, ref int count, PlacementResult result, string part, string fallbackName, Transform localTransform)
{
    if (count > 0) sb.Append(",");
    count++;

    Transform placement = Transform.Rotation(RhinoMath.ToRadians(result.Placement.AngleDeg), Vector3d.ZAxis, Point3d.Origin);
    placement = Transform.Translation(result.Placement.Point - Point3d.Origin) * placement;
    Transform final = placement * localTransform;

    sb.Append("{");
    AppendProp(sb, "model_id", result.Placement.ModelId); sb.Append(",");
    AppendProp(sb, "file_name", result.Placement.FileName); sb.Append(",");
    AppendProp(sb, "point_id", result.Placement.PointId); sb.Append(",");
    AppendProp(sb, "point_index", result.Placement.PointIndex); sb.Append(",");
    AppendProp(sb, "part", part); sb.Append(",");
    AppendProp(sb, "block_definition_name", ResolveEmbeddedBlockName(result.Placement.ModelId, part, fallbackName)); sb.Append(",");
    AppendProp(sb, "variable_state_label", result.State == null ? "" : result.State.StateLabel); sb.Append(",");
    AppendString(sb, "final_transform"); sb.Append(":");
    AppendTransformArray(sb, final);
    sb.Append("}");
}

private Transform BuildVariableStateTransform(InternalState state, ModelGeometry model)
{
    if (state == null || model == null)
        return Transform.Identity;

    int rhinoRotationSteps = -state.RotationStepsLayoutTask;
    Point3d center = new Point3d(model.VariableCenterX, model.VariableCenterY, 0.0);
    Transform rotation = Transform.Rotation(RhinoMath.ToRadians(rhinoRotationSteps * RotationStepDegrees), Vector3d.ZAxis, center);
    Transform translation = Transform.Translation(state.XSteps * MoveUnit, state.YSteps * MoveUnit, 0.0);
    return translation * rotation;
}

private string ResolveEmbeddedBlockName(string modelId, string part, string fallback)
{
    return "IPE::" + modelId + "::" + part;
}

private void AppendTransformArray(StringBuilder sb, Transform xform)
{
    sb.Append("[");
    double[] values = new double[]
    {
        xform.M00, xform.M01, xform.M02, xform.M03,
        xform.M10, xform.M11, xform.M12, xform.M13,
        xform.M20, xform.M21, xform.M22, xform.M23,
        xform.M30, xform.M31, xform.M32, xform.M33
    };
    for (int i = 0; i < values.Length; i++)
    {
        if (i > 0) sb.Append(",");
        sb.Append(values[i].ToString("0.############", CultureInfo.InvariantCulture));
    }
    sb.Append("]");
}
```

If the extracted embedded source already has exact block-definition name fields, replace `ResolveEmbeddedBlockName(...)` with those existing names instead of hardcoding `IPE::`.

- [ ] **Step 4: Run text test**

Run:

```powershell
pixi run python tests\test_block_proxy_extractor_source.py
```

Expected: still FAIL only because `room/block_proxy_extractor.py` and deploy wiring are not done.

- [ ] **Step 5: Commit**

Run:

```powershell
git add room\scene_sampler.cs tests\test_block_proxy_extractor_source.py
git commit -m "feat: expose scene block context json"
```

## Task 5: Add Py3 `BlockProxyExtractor` Source

**Files:**
- Create: `room/block_proxy_extractor.py`

- [ ] **Step 1: Create script source**

Create `room/block_proxy_extractor.py`:

```python
import json
import Rhino
from Grasshopper import DataTree
from Grasshopper.Kernel.Data import GH_Path


doc = Rhino.RhinoDoc.ActiveDoc


def norm(text):
    return (text or "").strip().upper().replace("-", "_")


def transform_from_values(values):
    x = Rhino.Geometry.Transform.Identity
    if not values or len(values) != 16:
        return x
    x.M00, x.M01, x.M02, x.M03 = values[0], values[1], values[2], values[3]
    x.M10, x.M11, x.M12, x.M13 = values[4], values[5], values[6], values[7]
    x.M20, x.M21, x.M22, x.M23 = values[8], values[9], values[10], values[11]
    x.M30, x.M31, x.M32, x.M33 = values[12], values[13], values[14], values[15]
    return x


def collect(idef, xform, wanted, rows, seen):
    if idef is None or idef.Id in seen:
        return
    seen.add(idef.Id)

    for obj in idef.GetObjects() or []:
        geom = obj.Geometry
        attrs = obj.Attributes

        if isinstance(geom, Rhino.Geometry.InstanceReferenceGeometry):
            child = doc.InstanceDefinitions.FindId(geom.ParentIdefId)
            collect(child, Rhino.Geometry.Transform.Multiply(xform, geom.Xform), wanted, rows, seen)
            continue

        if attrs.GetUserString("Role") != "Proxy":
            continue

        group = attrs.GetUserString("ProxyGroup") or ""
        if wanted and norm(group) != norm(wanted):
            continue

        dup = geom.Duplicate()
        dup.Transform(xform)
        rows.append((dup, group))


tree = DataTree[object]()
notes = []
wanted = str(proxy_group).strip() if proxy_group else "BODY_PROXY"

try:
    contexts = json.loads(block_context_json or "[]")
    for i, context in enumerate(contexts):
        name = context.get("block_definition_name", "")
        idef = doc.InstanceDefinitions.Find(name) if doc else None
        if idef is None:
            notes.append("missing definition: {}".format(name))
            continue

        rows = []
        collect(idef, transform_from_values(context.get("final_transform")), wanted, rows, set())
        path = GH_Path(i)
        for geom, group in rows:
            tree.Add(geom, path)
        notes.append("{} {} {} -> {}".format(
            context.get("model_id", ""),
            context.get("part", ""),
            name,
            len(rows),
        ))
except Exception as exc:
    notes.append("ERROR: {}".format(exc))

proxy_geometry = tree
proxy_notes = "\n".join(notes)
```

- [ ] **Step 2: Run text test**

Run:

```powershell
pixi run python tests\test_block_proxy_extractor_source.py
```

Expected: FAIL only on deploy script assertions.

- [ ] **Step 3: Commit**

Run:

```powershell
git add room\block_proxy_extractor.py tests\test_block_proxy_extractor_source.py
git commit -m "feat: add GH Python block proxy extractor source"
```

## Task 6: Update Deploy Script

**Files:**
- Modify: `scripts/deploy_active_gh_scene_pipeline.cs`

- [ ] **Step 1: Add `block_context_json` output to `SceneSampler` spec**

In the `SceneSampler` output specs, change:

```csharp
ParamSpec.Output("scene_state_json", "Scene state JSON", typeof(string))
```

to:

```csharp
ParamSpec.Output("scene_state_json", "Scene state JSON", typeof(string)),
ParamSpec.Output("block_context_json", "Current block definition names and transforms for proxy extraction", typeof(string))
```

- [ ] **Step 2: Add Python 3 component creation helper**

Reuse `EnsureScriptComponent(...)` pattern. Add a minimal Python helper near the C# helper:

```csharp
IGH_Component EnsurePython3Component(GH_Document doc, string nickname, string sourcePath, float x, float y, ParamSpec[] inputs, ParamSpec[] outputs)
{
    var existing = doc.Objects.OfType<IGH_Component>().FirstOrDefault(c => c.NickName == nickname);
    IGH_Component comp = existing;
    if (comp == null)
    {
        var obj = Grasshopper.Instances.ComponentServer.EmitObject("Python 3 Script");
        comp = obj as IGH_Component;
        if (comp == null)
            throw new InvalidOperationException("Could not create Python 3 Script component.");
        comp.CreateAttributes();
        comp.Attributes.Pivot = new System.Drawing.PointF(x, y);
        doc.AddObject(comp, false);
    }

    comp.NickName = nickname;
    SetGh8ScriptSource(comp, File.ReadAllText(sourcePath));
    ForceScriptParams(comp, inputs, outputs);
    return comp;
}
```

If `EmitObject("Python 3 Script")` fails in RhinoMCP, search/place the existing Py3 component manually by GUID and keep the rest of this plan unchanged.

- [ ] **Step 3: Create `BlockProxyExtractor` and proxy group panel**

After `SceneSampler` creation, add:

```csharp
var proxyExtractor = EnsurePython3Component(
    gh,
    "BlockProxyExtractor",
    Path.Combine(projectRoot, @"room\block_proxy_extractor.py"),
    baseX + 420,
    topY + 40,
    new[]
    {
        ParamSpec.Input("block_context_json", "SceneSampler.block_context_json", typeof(string)),
        ParamSpec.Input("proxy_group", "ProxyGroup user string to extract", typeof(string))
    },
    new[]
    {
        ParamSpec.Output("proxy_geometry", "Extracted proxy geometry", typeof(GeometryBase), GH_ParamAccess.tree),
        ParamSpec.Output("proxy_notes", "Proxy extraction notes", typeof(string))
    });

var proxyGroup = EnsurePanel(gh, "proxy_group_BODY_PROXY", "BODY_PROXY", baseX + 180, topY + 40);
```

- [ ] **Step 4: Wire extractor**

After sampler wiring, add:

```csharp
Wire(sampler, "block_context_json", proxyExtractor, "block_context_json");
Wire(proxyGroup, "", proxyExtractor, "proxy_group");
```

Do not change SG Runner `Vars` or `Record Data`.

- [ ] **Step 5: Run tests**

Run:

```powershell
pixi run python tests\test_block_proxy_extractor_source.py
```

Expected: PASS.

- [ ] **Step 6: Commit**

Run:

```powershell
git add scripts\deploy_active_gh_scene_pipeline.cs tests\test_block_proxy_extractor_source.py
git commit -m "feat: deploy GH block proxy extractor"
```

## Task 7: Deploy To Active GH And Verify

**Files:**
- External GH: `D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617-4 in 5.gh`

- [ ] **Step 1: Open correct GH**

Use RhinoMCP C#:

```csharp
using System;
using System.IO;
using Grasshopper;
using Grasshopper.Kernel;

var path = @"D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617-4 in 5.gh";
var io = new GH_DocumentIO();
if (!io.Open(path)) throw new InvalidOperationException("Failed to open " + path);
var doc = io.Document;
Grasshopper.Instances.DocumentServer.AddDocument(doc);
Grasshopper.Instances.ActiveCanvas.Document = doc;
doc.Enabled = true;
doc.NewSolution(false);
Console.WriteLine("OPENED " + doc.FilePath);
```

Expected: `OPENED ...parameter_room260617-4 in 5.gh`.

- [ ] **Step 2: Execute deploy script**

Use RhinoMCP C#:

```csharp
var path = @"D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\deploy_active_gh_scene_pipeline.cs";
var code = System.IO.File.ReadAllText(path);
Microsoft.CodeAnalysis.CSharp.Scripting.CSharpScript.RunAsync(code).Wait();
```

If RhinoMCP cannot execute this wrapper, paste/run the deploy script through `mcp__rhino.run_csharp` directly.

Expected:

```text
saved=True path=D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\parameter_room260617-4 in 5.gh
SceneSampler: errors=0
BlockProxyExtractor: errors=0
```

- [ ] **Step 3: Inspect outputs**

Use RhinoMCP C#:

```csharp
using System;
using System.Linq;
using Grasshopper;
using Grasshopper.Kernel;

var gh = Grasshopper.Instances.ActiveCanvas.Document;
var sampler = gh.Objects.OfType<IGH_Component>().First(c => c.NickName == "SceneSampler");
var extractor = gh.Objects.OfType<IGH_Component>().First(c => c.NickName == "BlockProxyExtractor");

string Sample(IGH_Param p)
{
    foreach (var path in p.VolatileData.Paths)
    {
        var b = p.VolatileData.get_Branch(path);
        if (b != null && b.Count > 0) return b[0]?.ToString() ?? "";
    }
    return "";
}

var blockContext = sampler.Params.Output.First(p => p.Name == "block_context_json");
var proxyGeo = extractor.Params.Output.First(p => p.Name == "proxy_geometry");
var proxyNotes = extractor.Params.Output.First(p => p.Name == "proxy_notes");

Console.WriteLine("block_context_len=" + Sample(blockContext).Length);
Console.WriteLine("proxy_branches=" + proxyGeo.VolatileData.PathCount);
Console.WriteLine("proxy_notes=" + Sample(proxyNotes));
```

Expected:

```text
block_context_len > 0
proxy_branches > 0
proxy_notes contains BODY_PROXY extraction counts
```

- [ ] **Step 4: Confirm SG untouched**

Use RhinoMCP C#:

```csharp
var sg = gh.Objects.OfType<IGH_Component>().FirstOrDefault(c => c.NickName == "SG_Runner_Fixed5_Capture" || c.Name == "SG Runner");
var vars = sg?.Params.Input.FirstOrDefault(p => p.Name == "Vars" || p.NickName == "Vars");
Console.WriteLine("SG_VARS=" + (vars == null ? -1 : vars.Sources.Count));
foreach (var s in vars.Sources)
    Console.WriteLine(s.Attributes.GetTopLevel.DocObject.NickName);
```

Expected: same SG variables as before deployment. Do not add proxy outputs to SG unless separately requested.

- [ ] **Step 5: Commit GH backup/deploy note only if needed**

Do not commit the external `.gh` backup. If a repo note is needed, append a short line to `notes/current-gh-handoff/README.md` and commit only that note.

## Task 8: Final Verification

**Files:**
- Test only.

- [ ] **Step 1: Run focused text tests**

Run:

```powershell
pixi run python tests\test_block_proxy_extractor_source.py
pixi run python tests\test_train_shift_scene_sampler.py
```

Expected: PASS.

- [ ] **Step 2: Run syntax checks**

Run:

```powershell
pixi run python -m py_compile room\block_proxy_extractor.py
```

Expected: no output and exit code 0.

- [ ] **Step 3: Check worktree**

Run:

```powershell
git status --short --branch
```

Expected: branch is `gh-block-proxy-extractor`; unrelated dirty files may remain, but implemented files are committed.

## Self-Review

- Spec coverage: The plan backs up GH, adds `block_context_json`, adds Py3 proxy extraction, deploys it to GH, preserves SG/protocol/model files, and verifies proxy output.
- Placeholder scan: no TODO/TBD placeholders are required for implementation.
- Type consistency: `block_context_json`, `proxy_group`, `proxy_geometry`, `proxy_notes`, `BlockProxyExtractor`, and `BODY_PROXY` are consistently named.
