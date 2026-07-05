// Deploy the scene sampler + protocol formatters into the currently active GH file.
// This version intentionally uses only named interface params and does not touch
// the user's original room/point construction area.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using Grasshopper;
using Grasshopper.GUI.Base;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Rhino.Geometry;

var projectRoot = @"D:\PROJECTS\RhinoGH\ParameterModel5Regions";
var formatterDir = Path.Combine(projectRoot, @"room\protocol");
var scriptGuid = new Guid("b6ba1144-02d6-4a2d-b53c-ec62e290eeb7");
var python3Guid = new Guid("719467e6-7cf5-4848-99b0-c5dd57e5442c");

var gh = Grasshopper.Instances.ActiveCanvas == null ? null : Grasshopper.Instances.ActiveCanvas.Document;
if (gh == null)
{
    Console.WriteLine("ERROR: no active Grasshopper document.");
    return;
}

Console.WriteLine("GH document: " + (string.IsNullOrWhiteSpace(gh.FilePath) ? "(unsaved active document)" : gh.FilePath));

// ===== 1. 找用户暴露出来的稳定接口节点 =====
var roomBoundary = RequireObject(gh, "ROOM_BOUNDARY");
var roomCoarseCells = RequireObject(gh, "ROOM_COARSE_CELLS");
var p01 = RequireObject(gh, "P01");
var p02 = RequireObject(gh, "P02");
var p03 = RequireObject(gh, "P03");
var p04 = RequireObject(gh, "P04");
var p05 = RequireObject(gh, "P05");

// 新组件统一放在接口节点右侧，避免碰左侧原始生成区域。
float baseX = Math.Max(900f, MaxPivotX(roomBoundary, roomCoarseCells, p01, p02, p03, p04, p05) + 420f);
float topY = 80f;

// ===== 2. 创建 / 更新 scene sampler =====
var sampler = EnsureScriptComponent(
    gh,
    scriptGuid,
    "SceneSampler",
    Path.Combine(projectRoot, @"room\scene_sampler.cs"),
    baseX,
    topY,
    new[]
    {
        ParamSpec.Input("points", "Five placement points P01-P05", typeof(Point3d), GH_ParamAccess.list),
        ParamSpec.Input("train_shift_slider", "Circular train shift: 0..4", typeof(int)),
        ParamSpec.Input("p01_angle_deg", "Angle for point P01", typeof(double)),
        ParamSpec.Input("p02_angle_deg", "Angle for point P02", typeof(double)),
        ParamSpec.Input("p03_angle_deg", "Angle for point P03", typeof(double)),
        ParamSpec.Input("p04_angle_deg", "Angle for point P04", typeof(double)),
        ParamSpec.Input("p05_angle_deg", "Angle for point P05", typeof(double)),
        ParamSpec.Input("random_seed_slider", "Random seed", typeof(int)),
        ParamSpec.Input("max_attempts_per_model", "Max attempts per model", typeof(int)),
        ParamSpec.Input("max_attempts_per_scene", "Max attempts per scene", typeof(int)),
        ParamSpec.Input("model_folder", "Furniture 3dm folder", typeof(string)),
        ParamSpec.Input("state_csv_path", "Passed state csv path", typeof(string)),
        ParamSpec.Input("external_context", "Optional collision context geometry", typeof(GeometryBase), GH_ParamAccess.list),
        ParamSpec.Input("collision_enabled", "Enable collision check", typeof(bool)),
        ParamSpec.Input("collision_mode", "Collision mode", typeof(string)),
        ParamSpec.Input("randomize_each_run", "Randomize on every solve", typeof(bool)),
        ParamSpec.Input("use_recorded_state", "Replay recorded state JSON", typeof(bool)),
        ParamSpec.Input("recorded_scene_state_json", "Recorded scene_state_json", typeof(string)),
        ParamSpec.Input("refresh_cache", "Refresh file/cache data", typeof(bool)),
        ParamSpec.Input("block_preview_enabled", "Use Rhino block preview", typeof(bool)),
        ParamSpec.Input("clear_block_preview", "Clear block preview layer", typeof(bool)),
        ParamSpec.Input("block_preview_layer_name", "Block preview layer name", typeof(string)),
        ParamSpec.Input("preview_geometry_enabled", "Also output GH preview geometry", typeof(bool)),
        ParamSpec.Input("run", "Run sampler", typeof(bool))
    },
    new[]
    {
        ParamSpec.Output("preview_geometry", "Optional GH preview geometry", typeof(GeometryBase), GH_ParamAccess.tree),
        ParamSpec.Output("preview_color", "Optional preview colors", null, GH_ParamAccess.tree),
        ParamSpec.Output("model_ids", "Preview model ids", typeof(string), GH_ParamAccess.tree),
        ParamSpec.Output("passed", "Sampler passed", typeof(bool)),
        ParamSpec.Output("notes", "Sampler notes", typeof(string)),
        ParamSpec.Output("scene_state_json", "Scene state JSON", typeof(string)),
        ParamSpec.Output("block_context_json", "Block definitions and final transforms for proxy extraction", typeof(string))
    });

var angleDecoder = EnsureScriptComponent(
    gh,
    scriptGuid,
    "AngleStepDecoder",
    Path.Combine(projectRoot, @"room\angle_step_decoder.cs"),
    baseX - 20,
    topY + 210,
    new[]
    {
        ParamSpec.Input("p01_angle_index_slider", "Angle index for point P01", typeof(int)),
        ParamSpec.Input("p02_angle_index_slider", "Angle index for point P02", typeof(int)),
        ParamSpec.Input("p03_angle_index_slider", "Angle index for point P03", typeof(int)),
        ParamSpec.Input("p04_angle_index_slider", "Angle index for point P04", typeof(int)),
        ParamSpec.Input("p05_angle_index_slider", "Angle index for point P05", typeof(int))
    },
    new[]
    {
        ParamSpec.Output("p01_angle_deg", "Resolved degree angle for point P01", typeof(double)),
        ParamSpec.Output("p02_angle_deg", "Resolved degree angle for point P02", typeof(double)),
        ParamSpec.Output("p03_angle_deg", "Resolved degree angle for point P03", typeof(double)),
        ParamSpec.Output("p04_angle_deg", "Resolved degree angle for point P04", typeof(double)),
        ParamSpec.Output("p05_angle_deg", "Resolved degree angle for point P05", typeof(double)),
        ParamSpec.Output("angle_decoder_notes", "Angle decoding notes", typeof(string))
    });

var proxyExtractor = EnsureScriptComponent(
    gh,
    python3Guid,
    "BlockProxyExtractor",
    Path.Combine(projectRoot, @"room\block_proxy_extractor.py"),
    baseX + 420,
    topY - 70,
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

var proxyTreeToFixtureRects = EnsureScriptComponent(
    gh,
    python3Guid,
    "ProxyTreeToFixtureRects",
    Path.Combine(projectRoot, @"room\proxy_tree_to_fixture_rects.py"),
    baseX + 1040,
    topY + 40,
    new[]
    {
        ParamSpec.Input("proxy_tree", "Proxy geometry tree from ScenePointProxyTree", typeof(GeometryBase), GH_ParamAccess.tree)
    },
    new[]
    {
        ParamSpec.Output("fixture_rects", "Grouped Region fixture rect text records", typeof(string), GH_ParamAccess.tree),
        ParamSpec.Output("notes", "Adapter notes", typeof(string))
    });

var analysisCapture = EnsureScriptComponent(
    gh,
    python3Guid,
    "AnalysisCaptureFormatter",
    Path.Combine(projectRoot, @"room\analysis_capture_formatter.py"),
    baseX + 1320,
    topY + 170,
    new[]
    {
        ParamSpec.Input("scene_state_json", "SceneSampler.scene_state_json", typeof(string)),
        ParamSpec.Input("block_context_json", "SceneSampler.block_context_json", typeof(string)),
        ParamSpec.Input("region_labels", "Grouped Region Generator.RegionLabels", typeof(string), GH_ParamAccess.tree),
        ParamSpec.Input("region_metrics", "Grouped Region Generator.RegionMetrics", typeof(string), GH_ParamAccess.tree),
        ParamSpec.Input("region_geometry_trace", "Grouped Region Generator.RegionGeometryTrace", typeof(string), GH_ParamAccess.tree),
        ParamSpec.Input("region_weights", "Grouped Region Generator.RegionWeights", typeof(double), GH_ParamAccess.tree),
        ParamSpec.Input("feature_labels", "Optional feature result labels", typeof(string), GH_ParamAccess.tree),
        ParamSpec.Input("feature_metrics", "Optional feature result metrics", null, GH_ParamAccess.tree),
        ParamSpec.Input("feature_warnings", "Optional feature result warnings", typeof(string), GH_ParamAccess.tree)
    },
    new[]
    {
        ParamSpec.Output("point_occupancy_json", "Single-string point occupancy JSON for StimuliGenerator", typeof(string)),
        ParamSpec.Output("analysis_identity_json", "Single-string analysis identity JSON for StimuliGenerator", typeof(string)),
        ParamSpec.Output("region_results_json", "Single-string same-group region JSON for StimuliGenerator", typeof(string)),
        ParamSpec.Output("var_feature_results_json", "Single-string variable feature JSON for StimuliGenerator", typeof(string)),
        ParamSpec.Output("capture_notes", "Analysis capture diagnostics", typeof(string))
    });

// ===== 3. 创建 / 更新 protocol formatters =====
var room = EnsureScriptComponent(
    gh,
    scriptGuid,
    "RoomProtocolFormatter",
    Path.Combine(formatterDir, "RoomProtocolFormatter.cs"),
    baseX + 420,
    topY + 220,
    new[]
    {
        ParamSpec.Input("boundary", "ROOM_BOUNDARY", typeof(Curve)),
        ParamSpec.Input("coarseCells", "ROOM_COARSE_CELLS", null, GH_ParamAccess.tree),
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
    baseX + 420,
    topY + 560,
    new[]
    {
        ParamSpec.Input("scene_state_json", "SceneSampler.scene_state_json", typeof(string)),
        ParamSpec.Input("points", "Five placement points P01-P05", typeof(Point3d), GH_ParamAccess.list),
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
    baseX + 820,
    topY + 380,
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

// ===== 4. 常量控制节点 =====
// 组合空间必须由 slider 控制，方便 StimuliGenerator/Colibri 穷尽组合。
RemoveObjectsByNick(
    gh,
    "sampler_empty_point_slider",
    "sampler_empty_point_position_slider",
    "sampler_permutation_slider",
    "sampler_model_to_point_permutation_slider",
    "sampler_missing_model_slider",
    "sampler_angle_1_deg",
    "sampler_angle_2_deg",
    "sampler_angle_3_deg",
    "sampler_angle_4_deg",
    "sampler_angle_step_count_slider",
    "sampler_angle_1_index_slider",
    "sampler_angle_2_index_slider",
    "sampler_angle_3_index_slider",
    "sampler_angle_4_index_slider",
    "sampler_p01_angle_index_slider",
    "sampler_p02_angle_index_slider",
    "sampler_p03_angle_index_slider",
    "sampler_p04_angle_index_slider",
    "sampler_p05_angle_index_slider",
    "sampler_m01_angle_index_slider",
    "sampler_m03_angle_index_slider",
    "sampler_m04_angle_index_slider",
    "sampler_m05_angle_index_slider");
var trainShift = EnsureSlider(gh, "sampler_train_shift_slider", 0, 0, 4, baseX - 260, topY + 65);
var p01AngleIndex = EnsureSlider(gh, "sampler_p01_angle_index_slider", 0, 0, 2, baseX - 260, topY + 100);
var p02AngleIndex = EnsureSlider(gh, "sampler_p02_angle_index_slider", 0, 0, 2, baseX - 260, topY + 135);
var p03AngleIndex = EnsureSlider(gh, "sampler_p03_angle_index_slider", 0, 0, 2, baseX - 260, topY + 170);
var p04AngleIndex = EnsureSlider(gh, "sampler_p04_angle_index_slider", 0, 0, 2, baseX - 260, topY + 205);
var p05AngleIndex = EnsureSlider(gh, "sampler_p05_angle_index_slider", 0, 0, 2, baseX - 260, topY + 240);
var seed = EnsureSlider(gh, "sampler_random_seed_slider", 0, 314, 999999, baseX - 260, topY + 285);
var maxModelAttempts = EnsureSlider(gh, "sampler_max_attempts_per_model", 1, 20, 100, baseX - 260, topY + 320);
var maxSceneAttempts = EnsureSlider(gh, "sampler_max_attempts_per_scene", 1, 40, 200, baseX - 260, topY + 355);
var modelFolder = EnsurePanel(gh, "sampler_model_folder", @"D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\funitures\group_instance_replaced", baseX - 260, topY + 400);
var stateCsv = EnsurePanel(gh, "sampler_state_csv_path", Path.Combine(projectRoot, @"fufurniture_group\variable_state_collision_layouttask_style.csv"), baseX - 260, topY + 430);
var collisionEnabled = EnsurePanel(gh, "sampler_collision_enabled", "False", baseX - 260, topY + 460);
var collisionMode = EnsurePanel(gh, "sampler_collision_mode", "bbox_fast", baseX - 260, topY + 490);
var randomEachRun = EnsurePanel(gh, "sampler_randomize_each_run", "True", baseX - 260, topY + 520);
var useRecorded = EnsurePanel(gh, "sampler_use_recorded_state", "False", baseX - 260, topY + 550);
var recordedState = EnsurePanel(gh, "sampler_recorded_scene_state_json", "", baseX - 260, topY + 580);
var refreshCache = EnsurePanel(gh, "sampler_refresh_cache", "False", baseX - 260, topY + 610);
var blockPreview = EnsurePanel(gh, "sampler_block_preview_enabled", "True", baseX - 260, topY + 640);
var clearPreview = EnsurePanel(gh, "sampler_clear_block_preview", "False", baseX - 260, topY + 670);
var blockLayer = EnsurePanel(gh, "sampler_block_preview_layer_name", "__SCENE_SAMPLER_BLOCK_PREVIEW__", baseX - 260, topY + 700);
var ghPreview = EnsurePanel(gh, "sampler_preview_geometry_enabled", "False", baseX - 260, topY + 730);
var run = EnsurePanel(gh, "sampler_run", "True", baseX - 260, topY + 760);
var proxyGroup = EnsurePanel(gh, "proxy_group_BODY_PROXY", "BODY_PROXY", baseX + 180, topY - 45);
var proxySelectorPoint = EnsureSlider(gh, "proxy_selector_point_index", 1, 1, 5, baseX + 180, topY + 35);
var proxySelectorPart = EnsurePanel(gh, "proxy_selector_part", "BOTH", baseX + 180, topY + 70);
var proxySelectorName = EnsurePanel(gh, "proxy_selector_name", "BODY_PROXY", baseX + 180, topY + 100);
var scenePointProxyTreeName = EnsurePanel(gh, "scene_point_proxy_tree_name", "BODY_PROXY", baseX + 520, topY + 100);
var regionGroupId = EnsureSlider(gh, "region_group_id", 0, 1, 9999, baseX + 1320, topY - 130);
var regionFocusId = EnsureSlider(gh, "region_focus_id", 0, 2, 9999, baseX + 1320, topY - 100);
var regionContextId = EnsureSlider(gh, "region_context_id", 0, 1, 9999, baseX + 1320, topY - 70);
var regionCellSize = EnsureSlider(gh, "region_cell_size", 1, 100, 1000, baseX + 1320, topY - 40);
var regionPadding = EnsureSlider(gh, "region_padding", 0, 0, 1000, baseX + 1320, topY - 10);
var regionRadiusCells = EnsureSlider(gh, "region_radius_cells", 0, 2, 20, baseX + 1320, topY + 20);
var regionMinArea = EnsureSlider(gh, "region_min_region_area", 0, 0, 1000000, baseX + 1320, topY + 50);
var regionWeight = EnsureSlider(gh, "region_weight", 0, 1, 1000, baseX + 1320, topY + 80);
var regionFrameMode = EnsurePanel(gh, "region_frame_mode", "bbox", baseX + 1320, topY + 110);

var roomId = EnsurePanel(gh, "protocol_room_id", "room_001", baseX + 180, topY + 280);
var bgKey = EnsurePanel(gh, "protocol_background_asset_key", "room_scene_0001_bg", baseX + 180, topY + 310);
var bgSrc = EnsurePanel(gh, "protocol_background_asset_src", "assets/backgrounds/room_scene_0001_bg.svg", baseX + 180, topY + 340);
var gridSize = EnsurePanel(gh, "protocol_grid_size", "500", baseX + 180, topY + 370);
var includeCollision = EnsurePanel(gh, "protocol_include_collision", "False", baseX + 180, topY + 400);

var assetConfig = EnsurePanel(gh, "protocol_asset_config_json", DefaultAssetConfigJson(), baseX + 180, topY + 620);
var behavior = EnsurePanel(gh, "protocol_behavior_template", "drag500_rotate45_limited", baseX + 180, topY + 650);
var moveStep = EnsurePanel(gh, "protocol_move_step", "500", baseX + 180, topY + 680);
var rotationStep = EnsurePanel(gh, "protocol_rotation_step", "45", baseX + 180, topY + 710);

var qid = EnsurePanel(gh, "protocol_qid", "Q_FROM_RUNNER", baseX + 620, topY + 660);
var taskId = EnsurePanel(gh, "protocol_task_id", "scene_from_runner", baseX + 620, topY + 690);
var displayImage = EnsurePanel(gh, "protocol_display_image_src", "", baseX + 620, topY + 720);
var sceneStateCapture = EnsureStringParam(gh, "scene_state_json", baseX + 1180, topY + 510);
var pointOccupancyCapture = EnsureStringParam(gh, "point_occupancy_json", baseX + 1640, topY + 180);
var analysisIdentityCapture = EnsureStringParam(gh, "analysis_identity_json", baseX + 1640, topY + 215);
var regionResultsCapture = EnsureStringParam(gh, "region_results_json", baseX + 1640, topY + 250);
var varFeatureResultsCapture = EnsureStringParam(gh, "var_feature_results_json", baseX + 1640, topY + 285);

// ===== 5. 接线 =====
WireManyToList(new[] { p01, p02, p03, p04, p05 }, sampler, "points");
SetInputMapping(sampler, "points", GH_DataMapping.Flatten);
Wire(trainShift, "", sampler, "train_shift_slider");
Wire(p01AngleIndex, "", angleDecoder, "p01_angle_index_slider");
Wire(p02AngleIndex, "", angleDecoder, "p02_angle_index_slider");
Wire(p03AngleIndex, "", angleDecoder, "p03_angle_index_slider");
Wire(p04AngleIndex, "", angleDecoder, "p04_angle_index_slider");
Wire(p05AngleIndex, "", angleDecoder, "p05_angle_index_slider");
Wire(angleDecoder, "p01_angle_deg", sampler, "p01_angle_deg");
Wire(angleDecoder, "p02_angle_deg", sampler, "p02_angle_deg");
Wire(angleDecoder, "p03_angle_deg", sampler, "p03_angle_deg");
Wire(angleDecoder, "p04_angle_deg", sampler, "p04_angle_deg");
Wire(angleDecoder, "p05_angle_deg", sampler, "p05_angle_deg");
Wire(seed, "", sampler, "random_seed_slider");
Wire(maxModelAttempts, "", sampler, "max_attempts_per_model");
Wire(maxSceneAttempts, "", sampler, "max_attempts_per_scene");
Wire(modelFolder, "", sampler, "model_folder");
Wire(stateCsv, "", sampler, "state_csv_path");
ClearInput(sampler, "external_context");
Wire(collisionEnabled, "", sampler, "collision_enabled");
Wire(collisionMode, "", sampler, "collision_mode");
Wire(randomEachRun, "", sampler, "randomize_each_run");
Wire(useRecorded, "", sampler, "use_recorded_state");
Wire(recordedState, "", sampler, "recorded_scene_state_json");
Wire(refreshCache, "", sampler, "refresh_cache");
Wire(blockPreview, "", sampler, "block_preview_enabled");
Wire(clearPreview, "", sampler, "clear_block_preview");
Wire(blockLayer, "", sampler, "block_preview_layer_name");
Wire(ghPreview, "", sampler, "preview_geometry_enabled");
Wire(run, "", sampler, "run");

Wire(roomBoundary, "", room, "boundary");
Wire(roomCoarseCells, "", room, "coarseCells");
Wire(roomId, "", room, "room_id");
Wire(bgKey, "", room, "background_asset_key");
Wire(bgSrc, "", room, "background_asset_src");
Wire(gridSize, "", room, "grid_size");
Wire(includeCollision, "", room, "include_collision");

Wire(sampler, "scene_state_json", furniture, "scene_state_json");
WireManyToList(new[] { p01, p02, p03, p04, p05 }, furniture, "points");
SetInputMapping(furniture, "points", GH_DataMapping.Flatten);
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
Wire(sampler, "scene_state_json", trial, "scene_state_json");
Wire(displayImage, "", trial, "display_image_src");
WireToParam(sampler, "scene_state_json", sceneStateCapture);
Wire(sampler, "block_context_json", proxyExtractor, "block_context_json");
Wire(proxyGroup, "", proxyExtractor, "proxy_group");
Wire(sampler, "block_context_json", pointProxySelector, "block_context_json");
Wire(proxySelectorPoint, "", pointProxySelector, "point_index");
Wire(proxySelectorPart, "", pointProxySelector, "part");
Wire(proxySelectorName, "", pointProxySelector, "proxy_name");
Wire(sampler, "block_context_json", scenePointProxyTree, "block_context_json");
Wire(scenePointProxyTreeName, "", scenePointProxyTree, "proxy_name");
Wire(scenePointProxyTree, "all_proxy_tree", proxyTreeToFixtureRects, "proxy_tree");
Wire(sampler, "scene_state_json", analysisCapture, "scene_state_json");
Wire(sampler, "block_context_json", analysisCapture, "block_context_json");
WireToParam(analysisCapture, "point_occupancy_json", pointOccupancyCapture);
WireToParam(analysisCapture, "analysis_identity_json", analysisIdentityCapture);
WireToParam(analysisCapture, "region_results_json", regionResultsCapture);
WireToParam(analysisCapture, "var_feature_results_json", varFeatureResultsCapture);

var groupedRegionGenerator = gh.Objects
    .OfType<IGH_Component>()
    .FirstOrDefault(c => c.NickName == "Grouped Region Generator" || c.Name == "Grouped Region Generator");
if (groupedRegionGenerator != null)
{
    Wire(regionGroupId, "", groupedRegionGenerator, "GroupId");
    Wire(regionFocusId, "", groupedRegionGenerator, "FocusId");
    Wire(regionContextId, "", groupedRegionGenerator, "ContextId");
    Wire(proxyTreeToFixtureRects, "fixture_rects", groupedRegionGenerator, "FixtureRects");
    SetInputAccess(groupedRegionGenerator, "FixtureRects", GH_ParamAccess.tree);
    SetInputMapping(groupedRegionGenerator, "FixtureRects", GH_DataMapping.None);
    Wire(regionCellSize, "", groupedRegionGenerator, "CellSize");
    Wire(regionPadding, "", groupedRegionGenerator, "Padding");
    Wire(regionRadiusCells, "", groupedRegionGenerator, "RadiusCells");
    Wire(regionMinArea, "", groupedRegionGenerator, "MinRegionArea");
    Wire(regionWeight, "", groupedRegionGenerator, "Weight");
    Wire(regionFrameMode, "", groupedRegionGenerator, "FrameMode");
    WireIfOutputExists(groupedRegionGenerator, "RegionLabels", analysisCapture, "region_labels");
    WireIfOutputExists(groupedRegionGenerator, "RegionMetrics", analysisCapture, "region_metrics");
    WireIfOutputExists(groupedRegionGenerator, "RegionGeometryTrace", analysisCapture, "region_geometry_trace");
    WireIfOutputExists(groupedRegionGenerator, "RegionWeights", analysisCapture, "region_weights");
    Console.WriteLine("Grouped Region Generator wired from ProxyTreeToFixtureRects.fixture_rects.");
}
else
{
    Console.WriteLine("WARN: Grouped Region Generator not found; skipped region wiring.");
}

// 如果画布上已有 StimuliGenerator Runner，顺手把 Vars 收敛到真实组合维度：
// 1 个 train shift + 5 个点位角度 = 5 * 3^5 = 1215。
var sgRunner = gh.Objects
    .OfType<IGH_Component>()
    .FirstOrDefault(c => c.NickName == "SG_Runner_Fixed5_Capture" || c.Name == "SG Runner");
if (sgRunner != null)
{
    WireManyToList(new IGH_DocumentObject[] { trainShift, p01AngleIndex, p02AngleIndex, p03AngleIndex, p04AngleIndex, p05AngleIndex }, sgRunner, "Vars");
    EnsureInputHasSource(sgRunner, "Record Data", sceneStateCapture);
    EnsureInputHasSource(sgRunner, "Record Data", pointOccupancyCapture);
    EnsureInputHasSource(sgRunner, "Record Data", analysisIdentityCapture);
    EnsureInputHasSource(sgRunner, "Record Data", regionResultsCapture);
    EnsureInputHasSource(sgRunner, "Record Data", varFeatureResultsCapture);
    Console.WriteLine("StimuliGenerator Vars rewired: train_shift + P01/P02/P03/P04/P05 angle sliders.");
}
else
{
    Console.WriteLine("WARN: StimuliGenerator runner not found; skipped Vars rewiring.");
}

// ===== 6. 求解和保存 =====
gh.NewSolution(false);
if (!string.IsNullOrWhiteSpace(gh.FilePath))
{
    var io = new GH_DocumentIO(gh);
    Console.WriteLine("saved=" + io.SaveQuiet(gh.FilePath) + " path=" + gh.FilePath);
}

PrintStatus(sampler);
PrintStatus(angleDecoder);
PrintStatus(room);
PrintStatus(furniture);
PrintStatus(trial);
PrintStatus(proxyExtractor);
PrintStatus(pointProxySelector);
PrintStatus(scenePointProxyTree);
PrintStatus(proxyTreeToFixtureRects);
PrintStatus(analysisCapture);
if (groupedRegionGenerator != null)
    PrintStatus(groupedRegionGenerator);

IGH_DocumentObject RequireObject(GH_Document doc, string nickname)
{
    var obj = doc.Objects.FirstOrDefault(o => o.NickName == nickname || o.Name == nickname);
    if (obj == null)
        throw new InvalidOperationException("Missing interface node: " + nickname);
    return obj;
}

float MaxPivotX(params IGH_DocumentObject[] objects)
{
    return objects.Where(o => o != null && o.Attributes != null).Select(o => o.Attributes.Pivot.X).DefaultIfEmpty(0f).Max();
}

IGH_Component EnsureScriptComponent(GH_Document doc, Guid componentGuid, string nickname, string sourcePath, float x, float y, ParamSpec[] inputs, ParamSpec[] outputs)
{
    var existing = doc.Objects.OfType<IGH_Component>().FirstOrDefault(c => c.NickName == nickname);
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
}

void ForceScriptParams(IGH_Component comp, ParamSpec[] inputs, ParamSpec[] outputs)
{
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

GH_NumberSlider EnsureSlider(GH_Document doc, string nickname, decimal min, decimal value, decimal max, float x, float y)
{
    // 如果之前误建成 Panel，先删除，避免同名节点误接。
    foreach (var obj in doc.Objects.Where(o => o.NickName == nickname && !(o is GH_NumberSlider)).ToList())
        doc.RemoveObject(obj, false);

    var slider = doc.Objects.OfType<GH_NumberSlider>().FirstOrDefault(s => s.NickName == nickname);
    if (slider == null)
    {
        slider = new GH_NumberSlider();
        slider.CreateAttributes();
        slider.Attributes.Pivot = new System.Drawing.PointF(x, y);
        doc.AddObject(slider, false);
    }

    slider.NickName = nickname;
    slider.Slider.Minimum = min;
    slider.Slider.Maximum = max;
    slider.Slider.DecimalPlaces = 0;
    slider.Slider.Type = GH_SliderAccuracy.Integer;
    slider.Slider.Value = Math.Min(max, Math.Max(min, value));
    slider.ExpireSolution(false);
    return slider;
}

Param_String EnsureStringParam(GH_Document doc, string nickname, float x, float y)
{
    foreach (var obj in doc.Objects.Where(o => o.NickName == nickname && !(o is Param_String)).ToList())
        doc.RemoveObject(obj, false);

    var param = doc.Objects.OfType<Param_String>().FirstOrDefault(p => p.NickName == nickname);
    if (param == null)
    {
        param = new Param_String();
        param.CreateAttributes();
        param.Attributes.Pivot = new System.Drawing.PointF(x, y);
        doc.AddObject(param, false);
    }

    param.Name = nickname;
    param.NickName = nickname;
    param.Description = "SceneSampler.scene_state_json capture for StimuliGenerator replay.";
    param.ExpireSolution(false);
    return param;
}

void RemoveObjectsByNick(GH_Document doc, params string[] nicknames)
{
    var names = new HashSet<string>(nicknames);
    foreach (var obj in doc.Objects.Where(o => names.Contains(o.NickName)).ToList())
        doc.RemoveObject(obj, false);
}

void ClearInput(IGH_Component targetComp, string targetName)
{
    var dst = FindInput(targetComp, targetName);
    if (dst != null)
        dst.RemoveAllSources();
}

void WireManyToList(IEnumerable<IGH_DocumentObject> sourceObjects, IGH_Component targetComp, string targetName)
{
    var dst = FindInput(targetComp, targetName);
    if (dst == null)
    {
        Console.WriteLine("WARN: input not found: " + targetComp.NickName + "." + targetName);
        return;
    }
    dst.RemoveAllSources();
    foreach (var sourceObj in sourceObjects)
    {
        var src = FindOutput(sourceObj, "");
        if (src != null)
            dst.AddSource(src);
    }
    dst.ExpireSolution(false);
}

void SetInputMapping(IGH_Component comp, string inputName, GH_DataMapping mapping)
{
    var input = FindInput(comp, inputName);
    if (input == null)
        return;
    input.DataMapping = mapping;
    input.ExpireSolution(false);
}

void SetInputAccess(IGH_Component comp, string inputName, GH_ParamAccess access)
{
    var input = FindInput(comp, inputName);
    if (input == null)
        return;
    input.Access = access;
    input.ExpireSolution(false);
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

void WireIfOutputExists(IGH_DocumentObject sourceObj, string sourceName, IGH_Component targetComp, string targetName)
{
    if (FindOutput(sourceObj, sourceName) == null)
    {
        Console.WriteLine("WARN: optional output not found: " + sourceObj.NickName + "." + sourceName);
        return;
    }

    Wire(sourceObj, sourceName, targetComp, targetName);
}

void WireToParam(IGH_DocumentObject sourceObj, string sourceName, IGH_Param targetParam)
{
    var src = FindOutput(sourceObj, sourceName);
    if (src == null)
    {
        Console.WriteLine("WARN: output not found: " + sourceObj.NickName + "." + sourceName);
        return;
    }

    targetParam.RemoveAllSources();
    targetParam.AddSource(src);
    targetParam.ExpireSolution(false);
}

void EnsureInputHasSource(IGH_Component targetComp, string targetName, IGH_DocumentObject sourceObj)
{
    var dst = FindInput(targetComp, targetName);
    var src = FindOutput(sourceObj, "");
    if (dst == null || src == null)
        return;

    if (!dst.Sources.Contains(src))
    {
        dst.AddSource(src);
        dst.ExpireSolution(false);
    }
}

IGH_Param FindInput(IGH_Component comp, string name)
{
    return comp.Params.Input.FirstOrDefault(p => p.Name == name || p.NickName == name);
}

IGH_Param FindOutput(IGH_DocumentObject obj, string name)
{
    var comp = obj as IGH_Component;
    if (comp != null)
    {
        if (string.IsNullOrWhiteSpace(name) && comp.Params.Output.Count == 1)
            return comp.Params.Output[0];
        return comp.Params.Output.FirstOrDefault(p => p.Name == name || p.NickName == name);
    }

    var param = obj as IGH_Param;
    if (param != null)
        return param;

    return null;
}

void PrintStatus(IGH_Component comp)
{
    var active = comp as IGH_ActiveObject;
    var errors = active == null ? new List<string>() : active.RuntimeMessages(GH_RuntimeMessageLevel.Error).ToList();
    var warnings = active == null ? new List<string>() : active.RuntimeMessages(GH_RuntimeMessageLevel.Warning).ToList();
    Console.WriteLine(comp.NickName + ": errors=" + errors.Count + " warnings=" + warnings.Count);
    foreach (var e in errors)
        Console.WriteLine("ERROR " + comp.NickName + ": " + e);
    foreach (var w in warnings)
        Console.WriteLine("WARN " + comp.NickName + ": " + w);
}

string DefaultAssetConfigJson()
{
    return @"{""schema"":""parameter_model_assets.v1"",""models"":{
""m01"":{""group_asset"":""m01_group"",""variable_asset"":""m01_variable"",""group_src"":""assets/objects/m01_group.svg"",""variable_src"":""assets/objects/m01_variable.svg"",""anchor"":""center""},
""m02"":{""group_asset"":""m02_group"",""variable_asset"":""m02_variable"",""group_src"":""assets/objects/m02_group.svg"",""variable_src"":""assets/objects/m02_variable.svg"",""anchor"":""center""},
""m03"":{""group_asset"":""m03_group"",""variable_asset"":""m03_variable"",""group_src"":""assets/objects/m03_group.svg"",""variable_src"":""assets/objects/m03_variable.svg"",""anchor"":""center""},
""m04"":{""group_asset"":""m04_group"",""variable_asset"":""m04_variable"",""group_src"":""assets/objects/m04_group.svg"",""variable_src"":""assets/objects/m04_variable.svg"",""anchor"":""center""},
""m05"":{""group_asset"":""m05_group"",""variable_asset"":""m05_variable"",""group_src"":""assets/objects/m05_group.svg"",""variable_src"":""assets/objects/m05_variable.svg"",""anchor"":""center""}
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
