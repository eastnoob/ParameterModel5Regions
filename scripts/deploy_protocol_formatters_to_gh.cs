// Deploy protocol formatter components into the active Grasshopper document.
// Intended runner: RhinoMCP run_csharp after RhinoMCP is available again.
// It can also be pasted into Rhino's C# script editor if needed.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Special;
using Rhino.Geometry;

var projectRoot = @"D:\PROJECTS\RhinoGH\ParameterModel5Regions";
var ghPath = Path.Combine(projectRoot, @"gha\5points.gh");
var formatterDir = Path.Combine(projectRoot, @"room\protocol");
var scriptGuid = new Guid("b6ba1144-02d6-4a2d-b53c-ec62e290eeb7");

var gh = Grasshopper.Instances.ActiveCanvas == null ? null : Grasshopper.Instances.ActiveCanvas.Document;
if (gh == null)
{
    var io = new GH_DocumentIO();
    if (!io.Open(ghPath))
    {
        Console.WriteLine("ERROR: could not open GH file: " + ghPath);
        return;
    }
    gh = io.Document;
    if (Grasshopper.Instances.ActiveCanvas != null)
        Grasshopper.Instances.ActiveCanvas.Document = gh;
}

Console.WriteLine("GH document: " + (string.IsNullOrWhiteSpace(gh.FilePath) ? "(unsaved active document)" : gh.FilePath));

// ===== 1. 创建或更新房间生成器 =====
var divide = EnsureScriptComponent(
    gh,
    scriptGuid,
    "RoomGridGenerator",
    Path.Combine(projectRoot, @"room\divide.cs"),
    720,
    260,
    new[]
    {
        ParamSpec.Input("xCount", "Coarse grid X cell count", typeof(int)),
        ParamSpec.Input("yCount", "Coarse grid Y cell count", typeof(int)),
        ParamSpec.Input("cellSizeX", "Coarse grid cell width", typeof(double)),
        ParamSpec.Input("cellSizeY", "Coarse grid cell height", typeof(double)),
        ParamSpec.Input("subCellSize", "Fine grid target cell size", typeof(double)),
        ParamSpec.Input("origin", "Room grid origin", typeof(Point3d))
    },
    new[]
    {
        ParamSpec.Output("framework", "Two-level grid framework", null, GH_ParamAccess.tree),
        ParamSpec.Output("coarseGrid", "Coarse grid lines", null, GH_ParamAccess.tree),
        ParamSpec.Output("coarseCells", "Coarse grid cells", null, GH_ParamAccess.tree),
        ParamSpec.Output("fineGrid", "Fine grid lines", null, GH_ParamAccess.tree),
        ParamSpec.Output("boundary", "Outer room boundary", typeof(Curve)),
        ParamSpec.Output("coarsePoints", "Coarse grid points", null, GH_ParamAccess.tree),
        ParamSpec.Output("finePoints", "Fine grid points", null, GH_ParamAccess.tree),
        ParamSpec.Output("warnings", "Diagnostic warnings", typeof(string), GH_ParamAccess.list)
    });

// ===== 2. 找现有家具采样器 =====
// 通过输出名定位，避免依赖画布里组件的 GUID。
var samplerComp = FindComponentByOutputs(gh, "scene_state_json");

if (samplerComp == null)
    Console.WriteLine("WARN: scene sampler component with output scene_state_json not found; Furniture/Trial formatters will be placed but not fully wired.");

// ===== 3. 创建或更新三个 formatter =====
var room = EnsureScriptComponent(
    gh,
    scriptGuid,
    "RoomProtocolFormatter",
    Path.Combine(formatterDir, "RoomProtocolFormatter.cs"),
    1320,
    320,
    new[]
    {
        ParamSpec.Input("boundary", "room/divide.cs boundary curve", typeof(Curve)),
        ParamSpec.Input("coarseCells", "room/divide.cs coarse cells", null, GH_ParamAccess.tree),
        ParamSpec.Input("room_id", "LayoutTask room id", typeof(string)),
        ParamSpec.Input("background_asset_key", "LayoutTask background asset key", typeof(string)),
        ParamSpec.Input("background_asset_src", "LayoutTask background asset path", typeof(string)),
        ParamSpec.Input("grid_size", "LayoutTask grid size", typeof(double)),
        ParamSpec.Input("include_collision", "Emit room collision fragment", typeof(bool))
    },
    new[]
    {
        ParamSpec.Output("world_json", "trial.world fragment", typeof(string)),
        ParamSpec.Output("background_json", "trial.background fragment", typeof(string)),
        ParamSpec.Output("collision_json", "trial.collision fragment", typeof(string)),
        ParamSpec.Output("background_assets_json", "background assets fragment", typeof(string)),
        ParamSpec.Output("room_protocol_status", "ok/error", typeof(string)),
        ParamSpec.Output("room_protocol_notes", "diagnostic notes", typeof(string))
    });

var furniture = EnsureScriptComponent(
    gh,
    scriptGuid,
    "FurnitureProtocolFormatter",
    Path.Combine(formatterDir, "FurnitureProtocolFormatter.cs"),
    1320,
    620,
    new[]
    {
        ParamSpec.Input("scene_state_json", "room/scene_sampler.cs scene state JSON", typeof(string)),
        ParamSpec.Input("points", "Placement points", typeof(Point3d), GH_ParamAccess.list),
        ParamSpec.Input("asset_config_json", "Object asset config JSON", typeof(string)),
        ParamSpec.Input("variable_behavior_template", "LayoutTask behavior template", typeof(string)),
        ParamSpec.Input("move_step", "Variable move step distance", typeof(double)),
        ParamSpec.Input("rotation_step", "Variable rotation step angle", typeof(double))
    },
    new[]
    {
        ParamSpec.Output("objects_json", "trial.objects fragment", typeof(string)),
        ParamSpec.Output("object_assets_json", "object assets fragment", typeof(string)),
        ParamSpec.Output("furniture_protocol_status", "ok/error", typeof(string)),
        ParamSpec.Output("furniture_protocol_notes", "diagnostic notes", typeof(string))
    });

var trial = EnsureScriptComponent(
    gh,
    scriptGuid,
    "TrialProtocolAssembler",
    Path.Combine(formatterDir, "TrialProtocolAssembler.cs"),
    1660,
    480,
    new[]
    {
        ParamSpec.Input("qid", "LayoutTask question id", typeof(string)),
        ParamSpec.Input("task_id", "LayoutTask task id", typeof(string)),
        ParamSpec.Input("world_json", "RoomProtocolFormatter.world_json", typeof(string)),
        ParamSpec.Input("background_json", "RoomProtocolFormatter.background_json", typeof(string)),
        ParamSpec.Input("collision_json", "RoomProtocolFormatter.collision_json", typeof(string)),
        ParamSpec.Input("objects_json", "FurnitureProtocolFormatter.objects_json", typeof(string)),
        ParamSpec.Input("scene_state_json", "Raw scene sampler state JSON", typeof(string)),
        ParamSpec.Input("display_image_src", "Optional display image path", typeof(string))
    },
    new[]
    {
        ParamSpec.Output("trial_protocol_json", "Single LayoutTask trial JSON", typeof(string)),
        ParamSpec.Output("protocol_status", "ok/error", typeof(string)),
        ParamSpec.Output("protocol_notes", "diagnostic notes", typeof(string))
    });

// ===== 4. 常量面板 =====
// Panel 只承载静态文本/数字，后续用户仍可替换成自己的上游参数。
var roomXCount = EnsurePanel(gh, "protocol_room_xCount", "10", 500, 260);
var roomYCount = EnsurePanel(gh, "protocol_room_yCount", "10", 500, 290);
var roomCellSizeX = EnsurePanel(gh, "protocol_room_cellSizeX", "1000", 500, 320);
var roomCellSizeY = EnsurePanel(gh, "protocol_room_cellSizeY", "1000", 500, 350);
var roomSubCellSize = EnsurePanel(gh, "protocol_room_subCellSize", "500", 500, 380);
var roomOrigin = EnsurePanel(gh, "protocol_room_origin", "-5000,-5000,0", 500, 410);

var roomId = EnsurePanel(gh, "protocol_room_id", "room_001", 1040, 440);
var bgKey = EnsurePanel(gh, "protocol_background_asset_key", "room_scene_0001_bg", 1040, 470);
var bgSrc = EnsurePanel(gh, "protocol_background_asset_src", "assets/backgrounds/room_scene_0001_bg.svg", 1040, 500);
var gridSize = EnsurePanel(gh, "protocol_grid_size", "500", 1040, 530);
var includeCollision = EnsurePanel(gh, "protocol_include_collision", "False", 1040, 560);

var assetConfig = EnsurePanel(gh, "protocol_asset_config_json", DefaultAssetConfigJson(), 1040, 760);
var behavior = EnsurePanel(gh, "protocol_behavior_template", "drag500_rotate45_limited", 1040, 790);
var moveStep = EnsurePanel(gh, "protocol_move_step", "500", 1040, 820);
var rotationStep = EnsurePanel(gh, "protocol_rotation_step", "45", 1040, 850);

var qid = EnsurePanel(gh, "protocol_qid", "Q_FROM_RUNNER", 1460, 700);
var taskId = EnsurePanel(gh, "protocol_task_id", "scene_from_runner", 1460, 730);
var displayImage = EnsurePanel(gh, "protocol_display_image_src", "", 1460, 760);

// ===== 5. 接线 =====
// AddSource 前先清除 formatter 目标输入，保证多次运行脚本是幂等的。
Wire(roomXCount, "", divide, "xCount");
Wire(roomYCount, "", divide, "yCount");
Wire(roomCellSizeX, "", divide, "cellSizeX");
Wire(roomCellSizeY, "", divide, "cellSizeY");
Wire(roomSubCellSize, "", divide, "subCellSize");
Wire(roomOrigin, "", divide, "origin");

Wire(divide, "boundary", room, "boundary");
Wire(divide, "coarseCells", room, "coarseCells");
Wire(roomId, "", room, "room_id");
Wire(bgKey, "", room, "background_asset_key");
Wire(bgSrc, "", room, "background_asset_src");
Wire(gridSize, "", room, "grid_size");
Wire(includeCollision, "", room, "include_collision");

if (samplerComp != null)
{
    Wire(samplerComp, "scene_state_json", furniture, "scene_state_json");
    WireSameSources(samplerComp, "points", furniture, "points");
}
Wire(assetConfig, "", furniture, "asset_config_json");
Wire(behavior, "", furniture, "variable_behavior_template");
Wire(moveStep, "", furniture, "move_step");
Wire(rotationStep, "", furniture, "rotation_step");

Wire(qid, "", trial, "qid");
Wire(taskId, "", trial, "task_id");
Wire(room, "world_json", trial, "world_json");
Wire(room, "background_json", trial, "background_json");
Wire(room, "collision_json", trial, "collision_json");
Wire(furniture, "objects_json", trial, "objects_json");
if (samplerComp != null)
    Wire(samplerComp, "scene_state_json", trial, "scene_state_json");
Wire(displayImage, "", trial, "display_image_src");

// ===== 6. 求解和保存 =====
gh.NewSolution(false);
var savePath = string.IsNullOrWhiteSpace(gh.FilePath) ? ghPath : gh.FilePath;
var saveIo = new GH_DocumentIO(gh);
var saved = saveIo.SaveQuiet(savePath);
Console.WriteLine("saved=" + saved + " path=" + savePath);
PrintComponentStatus(divide);
PrintComponentStatus(room);
PrintComponentStatus(furniture);
PrintComponentStatus(trial);

IGH_Component FindComponentByOutputs(GH_Document doc, params string[] outputNames)
{
    foreach (var comp in doc.Objects.OfType<IGH_Component>())
    {
        var names = new HashSet<string>(comp.Params.Output.SelectMany(p => new[] { p.Name, p.NickName }).Where(s => !string.IsNullOrWhiteSpace(s)));
        if (outputNames.All(names.Contains))
            return comp;
    }
    return null;
}

IGH_Component EnsureScriptComponent(GH_Document doc, Guid componentGuid, string nickname, string sourcePath, float x, float y, ParamSpec[] inputs, ParamSpec[] outputs)
{
    var existing = doc.Objects
        .OfType<IGH_Component>()
        .FirstOrDefault(c => c.NickName == nickname || c.Name == nickname);

    IGH_Component comp = existing;
    if (comp == null)
    {
        var obj = Grasshopper.Instances.ComponentServer.EmitObject(componentGuid);
        comp = obj as IGH_Component;
        if (comp == null)
            throw new InvalidOperationException("Could not create GH8 C# Script component.");

        comp.CreateAttributes();
        comp.Attributes.Pivot = new System.Drawing.PointF(x, y);
        doc.AddObject(comp, false);
    }

    comp.NickName = nickname;
    SetGh8ScriptSource(comp, File.ReadAllText(sourcePath));
    ForceScriptParams(comp, inputs, outputs);
    return comp;
}

void SetGh8ScriptSource(IGH_Component comp, string source)
{
    var type = comp.GetType();
    var setSource = type.GetMethod("SetSource", BindingFlags.Instance | BindingFlags.Public);
    if (setSource == null)
        throw new MissingMethodException(type.FullName, "SetSource");

    setSource.Invoke(comp, new object[] { source });

    var setParams = type.GetMethod("SetParametersFromScript", BindingFlags.Instance | BindingFlags.Public);
    if (setParams != null)
        setParams.Invoke(comp, null);

    var maintenance = type.GetMethod("VariableParameterMaintenance", BindingFlags.Instance | BindingFlags.Public);
    if (maintenance != null)
        maintenance.Invoke(comp, null);

    comp.ExpireSolution(false);
}

void ForceScriptParams(IGH_Component comp, ParamSpec[] inputs, ParamSpec[] outputs)
{
    // GH8 C# components sometimes keep x/y/out/a after SetParametersFromScript().
    // Explicit registration makes this deployment deterministic.
    var type = comp.GetType();
    var createParameter = type.GetMethod("CreateParameter", BindingFlags.Instance | BindingFlags.Public);
    if (createParameter == null)
        throw new MissingMethodException(type.FullName, "CreateParameter");

    SetBoolProperty(comp, "UsingStandardOutputParam", false);
    SetBoolProperty(comp, "UsingScriptInputParam", true);
    SetBoolProperty(comp, "UsingScriptOutputParam", true);

    for (int i = comp.Params.Input.Count - 1; i >= 0; i--)
        comp.Params.UnregisterInputParameter(comp.Params.Input[i], true);
    for (int i = comp.Params.Output.Count - 1; i >= 0; i--)
        comp.Params.UnregisterOutputParameter(comp.Params.Output[i], true);

    for (int i = 0; i < inputs.Length; i++)
        comp.Params.RegisterInputParam(CreateScriptParam(comp, createParameter, GH_ParameterSide.Input, i, inputs[i]), i);
    for (int i = 0; i < outputs.Length; i++)
        comp.Params.RegisterOutputParam(CreateScriptParam(comp, createParameter, GH_ParameterSide.Output, i, outputs[i]), i);

    var maintenance = type.GetMethod("VariableParameterMaintenance", BindingFlags.Instance | BindingFlags.Public);
    if (maintenance != null)
        maintenance.Invoke(comp, null);

    var changed = comp.Params.GetType().GetMethod("OnParametersChanged", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
    if (changed != null)
        changed.Invoke(comp.Params, null);

    comp.ExpireSolution(false);
}

IGH_Param CreateScriptParam(IGH_Component comp, MethodInfo createParameter, GH_ParameterSide side, int index, ParamSpec spec)
{
    var param = createParameter.Invoke(comp, new object[] { side, index }) as IGH_Param;
    if (param == null)
        throw new InvalidOperationException("CreateParameter returned null for " + comp.NickName + "." + spec.Name);

    param.Name = spec.Name;
    param.NickName = spec.Name;
    param.Description = spec.Description;
    param.Access = spec.Access;
    param.Optional = spec.Optional;
    SetPropertyIfExists(param, "VariableName", spec.Name);
    SelectTypeHint(param, spec.Type);
    return param;
}

void SelectTypeHint(IGH_Param param, Type hintType)
{
    if (hintType == null)
        return;

    var hints = param.GetType().GetProperty("TypeHints", BindingFlags.Instance | BindingFlags.Public)?.GetValue(param);
    var select = hints == null ? null : hints.GetType().GetMethod("Select", new[] { typeof(Type) });
    if (select != null)
        select.Invoke(hints, new object[] { hintType });
}

void SetPropertyIfExists(object target, string name, object value)
{
    var prop = target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
    if (prop != null && prop.CanWrite)
        prop.SetValue(target, value);
}

void SetBoolProperty(object target, string name, bool value)
{
    var prop = target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
    if (prop != null && prop.CanWrite)
        prop.SetValue(target, value);
}

GH_Panel EnsurePanel(GH_Document doc, string nickname, string text, float x, float y)
{
    var panel = doc.Objects.OfType<GH_Panel>().FirstOrDefault(p => p.NickName == nickname);
    if (panel == null)
    {
        panel = new GH_Panel();
        panel.CreateAttributes();
        panel.Attributes.Pivot = new System.Drawing.PointF(x, y);
        doc.AddObject(panel, false);
    }

    panel.NickName = nickname;
    panel.UserText = text;
    panel.ExpireSolution(false);
    return panel;
}

void Wire(IGH_DocumentObject sourceObj, string sourceName, IGH_Component targetComp, string targetName)
{
    var dst = FindInput(targetComp, targetName);
    if (dst == null)
    {
        Console.WriteLine("WARN: input not found: " + targetComp.NickName + "." + targetName);
        return;
    }

    var src = FindOutput(sourceObj, sourceName);
    if (src == null)
    {
        Console.WriteLine("WARN: output not found: " + sourceObj.NickName + "." + sourceName);
        return;
    }

    dst.RemoveAllSources();
    dst.AddSource(src);
    dst.ExpireSolution(false);
}

void WireSameSources(IGH_Component sourceComp, string sourceInputName, IGH_Component targetComp, string targetInputName)
{
    var srcInput = FindInput(sourceComp, sourceInputName);
    var dstInput = FindInput(targetComp, targetInputName);
    if (srcInput == null || dstInput == null)
    {
        Console.WriteLine("WARN: cannot mirror sources from " + sourceInputName + " to " + targetInputName);
        return;
    }

    dstInput.RemoveAllSources();
    foreach (var src in srcInput.Sources)
        dstInput.AddSource(src);
}

IGH_Param FindInput(IGH_Component comp, string name)
{
    return comp.Params.Input.FirstOrDefault(p => p.Name == name || p.NickName == name);
}

IGH_Param FindOutput(IGH_DocumentObject obj, string name)
{
    var comp = obj as IGH_Component;
    if (comp != null)
        return comp.Params.Output.FirstOrDefault(p => p.Name == name || p.NickName == name);

    var panel = obj as GH_Panel;
    if (panel != null)
        return panel;

    return null;
}

void PrintComponentStatus(IGH_Component comp)
{
    var active = comp as IGH_ActiveObject;
    if (active == null)
        return;

    var errors = active.RuntimeMessages(GH_RuntimeMessageLevel.Error).ToList();
    var warnings = active.RuntimeMessages(GH_RuntimeMessageLevel.Warning).ToList();
    Console.WriteLine(comp.NickName + ": errors=" + errors.Count + " warnings=" + warnings.Count);
    foreach (var e in errors)
        Console.WriteLine("ERROR " + comp.NickName + ": " + e);
    foreach (var w in warnings)
        Console.WriteLine("WARN " + comp.NickName + ": " + w);
}

string DefaultAssetConfigJson()
{
    return @"{""schema"":""parameter_model_assets.v1"",""models"":{
""m01"":{""group_asset"":""m01_group"",""variable_asset"":""m01_variable"",""group_src"":""assets/objects/m01_group.svg"",""variable_src"":""assets/objects/m01_variable.svg"",""default_width"":500,""default_height"":500,""anchor"":""center""},
""m02"":{""group_asset"":""m02_group"",""variable_asset"":""m02_variable"",""group_src"":""assets/objects/m02_group.svg"",""variable_src"":""assets/objects/m02_variable.svg"",""default_width"":500,""default_height"":500,""anchor"":""center""},
""m03"":{""group_asset"":""m03_group"",""variable_asset"":""m03_variable"",""group_src"":""assets/objects/m03_group.svg"",""variable_src"":""assets/objects/m03_variable.svg"",""default_width"":500,""default_height"":500,""anchor"":""center""},
""m04"":{""group_asset"":""m04_group"",""variable_asset"":""m04_variable"",""group_src"":""assets/objects/m04_group.svg"",""variable_src"":""assets/objects/m04_variable.svg"",""default_width"":500,""default_height"":500,""anchor"":""center""},
""m05"":{""group_asset"":""m05_group"",""variable_asset"":""m05_variable"",""group_src"":""assets/objects/m05_group.svg"",""variable_src"":""assets/objects/m05_variable.svg"",""default_width"":500,""default_height"":500,""anchor"":""center""}
}}";
}

class ParamSpec
{
    public string Name;
    public string Description;
    public Type Type;
    public GH_ParamAccess Access;
    public bool Optional;

    public static ParamSpec Input(string name, string description, Type type = null, GH_ParamAccess access = GH_ParamAccess.item)
    {
        return new ParamSpec { Name = name, Description = description, Type = type, Access = access, Optional = true };
    }

    public static ParamSpec Output(string name, string description, Type type = null, GH_ParamAccess access = GH_ParamAccess.item)
    {
        return new ParamSpec { Name = name, Description = description, Type = type, Access = access, Optional = false };
    }
}
