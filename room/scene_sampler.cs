// Grasshopper Script Instance
// First-version parameterized scene sampler for ParameterModel5Regions.
#region Usings
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
#endregion

public class Script_Instance : GH_ScriptInstance
{
    private const string DefaultModelFolder = @"D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group";
    private const string DefaultStateCsvPath = @"D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group\variable_state_collision_layouttask_style.csv";
    private const string VariableLayerName = "VARIABLE";
    private const double MoveUnit = 500.0;
    private const double RotationStepDegrees = 45.0;
    private const double DefaultTolerance = 0.01;
    private const string DefaultBlockPreviewLayerName = "GROUP";
    private const string BlockPrefix = "IPE";
    private const string GroupBlockSuffix = "::GROUP";
    private const string VariableBlockSuffix = "::VARIABLE";

    private string _cachedModelFolder = "";
    private string _cachedStateCsvPath = "";
    private Dictionary<string, List<InternalState>> _cachedStatesByFile = null;
    private List<ModelSpec> _cachedSpecs = null;
    private Dictionary<string, ModelGeometry> _cachedModels = null;

    private void RunScript(
		List<Point3d> points,
		int train_shift_slider,
		double p01_angle_deg,
		double p02_angle_deg,
		double p03_angle_deg,
		double p04_angle_deg,
		double p05_angle_deg,
		int random_seed_slider,
		int max_attempts_per_model,
		int max_attempts_per_scene,
		string model_folder,
		string state_csv_path,
		List<GeometryBase> external_context,
		bool collision_enabled,
		string collision_mode,
		bool randomize_each_run,
		bool use_recorded_state,
		string recorded_scene_state_json,
		bool refresh_cache,
		bool block_preview_enabled,
		bool clear_block_preview,
		string block_preview_layer_name,
		bool preview_geometry_enabled,
		bool run,
		ref object preview_geometry,
		ref object preview_color,
		ref object model_ids,
		ref object passed,
		ref object notes,
		ref object scene_state_json,
		ref object block_context_json)
    {
        DataTree<GeometryBase> geometryTree = new DataTree<GeometryBase>();
        DataTree<Color> colorTree = new DataTree<Color>();
        DataTree<string> idTree = new DataTree<string>();
        List<string> logs = new List<string>();

        preview_geometry = geometryTree;
        preview_color = colorTree;
        model_ids = idTree;
        passed = false;
        notes = "";
        scene_state_json = "";
        block_context_json = "";

        if (!run)
        {
            notes = "run=false; sampler idle.";
            return;
        }

        try
        {
            if (points == null || points.Count < 5)
            {
                notes = "Need exactly 5 placement points; received " + (points == null ? 0 : points.Count).ToString(CultureInfo.InvariantCulture) + ".";
                return;
            }

            int maxModelAttempts = max_attempts_per_model > 0 ? max_attempts_per_model : 50;
            int maxSceneAttempts = max_attempts_per_scene > 0 ? max_attempts_per_scene : 100;
            string resolvedModelFolder = ResolvePathOrDefault(model_folder, DefaultModelFolder);
            string resolvedStateCsvPath = ResolvePathOrDefault(state_csv_path, DefaultStateCsvPath);
            bool refreshCache = ToBool(refresh_cache);
            bool blockPreviewEnabled = ToBool(block_preview_enabled);
            bool clearBlockPreview = ToBool(clear_block_preview);
            bool previewGeometryEnabled = ToBool(preview_geometry_enabled);
            bool collisionEnabled = ToBoolDefault(collision_enabled, true);
            string resolvedCollisionMode = NormalizeCollisionMode(ToText(collision_mode));
            string resolvedBlockPreviewLayer = DefaultBlockPreviewLayerName;
            int trainShift = ClampIndexSlider(ToInt(train_shift_slider), 0, 4);
            double[] resolvedAngles = new double[]
            {
                ToDouble(p01_angle_deg),
                ToDouble(p02_angle_deg),
                ToDouble(p03_angle_deg),
                ToDouble(p04_angle_deg),
                ToDouble(p05_angle_deg)
            };
            List<GeometryBase> context = external_context ?? new List<GeometryBase>();
            Dictionary<string, List<InternalState>> statesByFile;
            List<ModelSpec> specs;
            Dictionary<string, ModelGeometry> models;
            GetSceneSourceData(
                resolvedModelFolder,
                resolvedStateCsvPath,
                refreshCache,
                logs,
                out statesByFile,
                out specs,
                out models);

            DecodedScene scene;
            List<PlacementResult> results;
            bool ok;
            string resolveNotes;
            int attemptsTotal = 0;
            int effectiveSeed = random_seed_slider;

            if (use_recorded_state)
            {
                ok = TryBuildReplay(recorded_scene_state_json, points, specs, statesByFile, models, out scene, out results, out resolveNotes);
                attemptsTotal = results == null ? 0 : results.Sum(r => r.Attempts);
            }
            else
            {
                if (randomize_each_run)
                    effectiveSeed = CreateRunSeed(random_seed_slider);

                scene = DecodeScene(
                    points,
                    specs,
                    resolvedAngles,
                    trainShift);

                results = BuildInitialResults(scene, statesByFile, models, effectiveSeed);
                ok = ResolveSceneByResampling(
                    results,
                    statesByFile,
                    models,
                    context,
                    collisionEnabled,
                    resolvedCollisionMode,
                    effectiveSeed,
                    maxModelAttempts,
                    maxSceneAttempts,
                    out attemptsTotal,
                    out resolveNotes);
            }

            if (results != null)
            {
                if (previewGeometryEnabled)
                    FillPreviewTrees(results, geometryTree, colorTree, idTree);
                else
                    logs.Add("GH geometry preview disabled; using block preview / JSON outputs.");
            }

            if (clearBlockPreview && RhinoDocument != null)
            {
                int cleared = ClearOwnedPreviewInstances(RhinoDocument);
                logs.Add("block preview manually cleared: " + cleared.ToString(CultureInfo.InvariantCulture));
            }

            if (blockPreviewEnabled)
            {
                if (RhinoDocument == null)
                {
                    logs.Add("block preview skipped: RhinoDocument is null.");
                }
                else if (results != null)
                {
                    RebuildBlockPreview(RhinoDocument, results, models, resolvedBlockPreviewLayer, logs);
                }
            }

            string stateJson = BuildSceneStateJson(
                scene,
                models,
                results ?? new List<PlacementResult>(),
                random_seed_slider,
                effectiveSeed,
                randomize_each_run,
                attemptsTotal,
                ok,
                resolveNotes,
                collisionEnabled,
                resolvedCollisionMode,
                resolvedAngles,
                context.Count > 0);

            passed = ok;
            notes = string.Join("\n", logs.Concat(new string[] { resolveNotes }).Where(s => !string.IsNullOrWhiteSpace(s)));
            scene_state_json = stateJson;
            block_context_json = BuildBlockContextJson(results ?? new List<PlacementResult>(), models);
        }
        catch (Exception ex)
        {
            passed = false;
            notes = "ERROR: " + ex.Message + "\n" + ex.StackTrace;
            scene_state_json = "";
            block_context_json = "";
        }
    }

    private class ModelSpec
    {
        public string ModelId;
        public string FileName;
        public string FilePath;
    }

    private class PlacementSpec
    {
        public int Slot;
        public string PointId;
        public int PointIndex;
        public Point3d Point;
        public string ModelId;
        public string FileName;
        public double AngleDeg;
    }

    private class DecodedScene
    {
        public string EmptyPointId;
        public int EmptyPointIndex;
        public string MissingModelId;
        public int EmptyPointSlider;
        public int MissingModelSlider;
        public int PermutationSlider;
        public int TrainShiftSlider;
        public List<PlacementSpec> Placements = new List<PlacementSpec>();
    }

    private class InternalState
    {
        public string FileName;
        public string StateLabel;
        public int XSteps;
        public int YSteps;
        public int RotationStepsLayoutTask;
        public string FinalStateJson;
    }

    private class SourceGeometry
    {
        public GeometryBase Geometry;
        public string SourceLayer;
        public bool IsVariable;
        public Color PreviewColor;
        public string VisualSource;
    }

    private class ModelGeometry
    {
        public ModelSpec Spec;
        public List<SourceGeometry> Group = new List<SourceGeometry>();
        public List<SourceGeometry> Variable = new List<SourceGeometry>();

        // Measured once from untransformed local Rhino layer geometry bbox, in model units (mm for this project).
        public double GroupWidth;
        public double GroupHeight;
        public double VariableWidth;
        public double VariableHeight;
    }

    private class PlacementResult
    {
        public PlacementSpec Placement;
        public InternalState State;
        public int Attempts;
        public bool Passed;
        public string Notes;
        public List<GeometryBase> FinalGroup = new List<GeometryBase>();
        public List<Color> FinalGroupColors = new List<Color>();
        public List<GeometryBase> FinalVariable = new List<GeometryBase>();
        public List<Color> FinalVariableColors = new List<Color>();
    }

    private string ResolvePathOrDefault(string value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    private string ToText(object value)
    {
        return value == null ? "" : value.ToString();
    }

    private bool ToBool(object value)
    {
        if (value == null)
            return false;
        if (value is bool)
            return (bool)value;

        bool parsed;
        if (bool.TryParse(value.ToString(), out parsed))
            return parsed;

        int intValue;
        if (int.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue))
            return intValue != 0;

        return false;
    }

    private bool ToBoolDefault(object value, bool fallback)
    {
        if (value == null)
            return fallback;

        string text = value.ToString();
        if (string.IsNullOrWhiteSpace(text))
            return fallback;
        if (value is bool)
            return (bool)value;

        bool parsed;
        if (bool.TryParse(text, out parsed))
            return parsed;

        int intValue;
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue))
            return intValue != 0;

        return fallback;
    }

    private string NormalizeCollisionMode(string value)
    {
        string mode = string.IsNullOrWhiteSpace(value) ? "bbox_fast" : value.Trim().ToLowerInvariant();
        if (mode == "bbox" || mode == "fast")
            return "bbox_fast";
        if (mode == "exact")
            return "exact";
        return "bbox_fast";
    }

    private double ToDouble(object value)
    {
        if (value == null)
            return 0.0;
        if (value is double)
            return (double)value;
        if (value is float)
            return (float)value;
        if (value is int)
            return (int)value;
        if (value is long)
            return (long)value;

        double parsed;
        if (double.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            return parsed;

        return 0.0;
    }

    private int ToInt(object value)
    {
        return (int)Math.Round(ToDouble(value));
    }

    private int CreateRunSeed(int baseSeed)
    {
        unchecked
        {
            int seed = baseSeed;
            seed = seed * 397 ^ System.Environment.TickCount;
            seed = seed * 397 ^ DateTime.UtcNow.Ticks.GetHashCode();
            seed = seed * 397 ^ Guid.NewGuid().GetHashCode();
            return seed;
        }
    }

    private bool CacheIsValid(string modelFolder, string stateCsvPath)
    {
        return _cachedStatesByFile != null &&
               _cachedSpecs != null &&
               _cachedModels != null &&
               string.Equals(_cachedModelFolder, modelFolder, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(_cachedStateCsvPath, stateCsvPath, StringComparison.OrdinalIgnoreCase);
    }

    private void GetSceneSourceData(
        string modelFolder,
        string stateCsvPath,
        bool refreshCache,
        List<string> logs,
        out Dictionary<string, List<InternalState>> statesByFile,
        out List<ModelSpec> specs,
        out Dictionary<string, ModelGeometry> models)
    {
        if (!refreshCache && CacheIsValid(modelFolder, stateCsvPath))
        {
            statesByFile = _cachedStatesByFile;
            specs = _cachedSpecs;
            models = _cachedModels;
            logs.Add("cache=reused");
            return;
        }

        statesByFile = LoadPassedStatesByFile(stateCsvPath);
        specs = BuildModelSpecs(modelFolder, statesByFile, logs);
        models = LoadEmbeddedModels(specs, logs);

        _cachedModelFolder = modelFolder;
        _cachedStateCsvPath = stateCsvPath;
        _cachedStatesByFile = statesByFile;
        _cachedSpecs = specs;
        _cachedModels = models;
        logs.Add("cache=refreshed");
    }

    private List<ModelSpec> BuildModelSpecs(string modelFolder, Dictionary<string, List<InternalState>> statesByFile, List<string> logs)
    {
        if (statesByFile == null || statesByFile.Count == 0)
            throw new InvalidOperationException("No passed state rows found in state CSV.");

        string[] orderedFileNames = new string[]
        {
            "armchairAndTeatable.3dm",
            "bedsideTable3.3dm",
            "dining tablle.3dm",
            "shortBookcase.3dm",
            "sofaAndTeatable.3dm"
        };

        List<string> missingStates = orderedFileNames
            .Where(fileName => !statesByFile.ContainsKey(fileName) || statesByFile[fileName].Count == 0)
            .ToList();
        if (missingStates.Count > 0)
            throw new InvalidOperationException("Missing passed state rows for embedded models: " + string.Join(", ", missingStates));

        List<ModelSpec> specs = new List<ModelSpec>();
        for (int i = 0; i < orderedFileNames.Length; i++)
        {
            string fileName = orderedFileNames[i];
            specs.Add(new ModelSpec
            {
                ModelId = "M" + (i + 1).ToString("00", CultureInfo.InvariantCulture),
                FileName = fileName,
                FilePath = ""
            });
        }

        logs.Add("embedded models: " + string.Join(", ", specs.Select(s => s.ModelId + "=" + s.FileName)));
        logs.Add("model_folder ignored in embedded-block mode; Rhino document block definitions are the source of geometry.");
        return specs;
    }

    private int ClampIndexSlider(int value, int min, int max)
    {
        return Math.Min(max, Math.Max(min, value));
    }

    private List<int[]> BuildPermutations4()
    {
        List<int[]> result = new List<int[]>();
        int[] values = new int[] { 0, 1, 2, 3 };
        Permute(values, 0, result);
        return result;
    }

    private void Permute(int[] values, int index, List<int[]> result)
    {
        if (index == values.Length)
        {
            result.Add((int[])values.Clone());
            return;
        }

        for (int i = index; i < values.Length; i++)
        {
            int tmp = values[index];
            values[index] = values[i];
            values[i] = tmp;
            Permute(values, index + 1, result);
            tmp = values[index];
            values[index] = values[i];
            values[i] = tmp;
        }
    }

    private DecodedScene DecodeScene(List<Point3d> points, List<ModelSpec> specs, double[] anglesDeg, int trainShift)
    {
        DecodedScene scene = new DecodedScene
        {
            EmptyPointId = "",
            EmptyPointIndex = 0,
            MissingModelId = "",
            EmptyPointSlider = 0,
            MissingModelSlider = 0,
            PermutationSlider = 0,
            TrainShiftSlider = trainShift
        };

        int count = Math.Min(5, Math.Min(points.Count, specs.Count));
        for (int pointIndex = 0; pointIndex < count; pointIndex++)
        {
            // 开火车逻辑：五个模型都在，只允许模型序列沿五个点循环平移。
            int modelIndex = (pointIndex - trainShift + count) % count;
            ModelSpec model = specs[modelIndex];
            scene.Placements.Add(new PlacementSpec
            {
                Slot = pointIndex + 1,
                PointId = PointId(pointIndex),
                PointIndex = pointIndex + 1,
                Point = points[pointIndex],
                ModelId = model.ModelId,
                FileName = model.FileName,
                AngleDeg = pointIndex < anglesDeg.Length ? anglesDeg[pointIndex] : 0.0
            });
        }

        return scene;
    }

    private string PointId(int zeroBasedIndex)
    {
        return "P" + (zeroBasedIndex + 1).ToString("00", CultureInfo.InvariantCulture);
    }

    private List<string> ParseCsvLine(string line)
    {
        List<string> fields = new List<string>();
        StringBuilder sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                fields.Add(sb.ToString());
                sb.Length = 0;
            }
            else
            {
                sb.Append(c);
            }
        }

        fields.Add(sb.ToString());
        return fields;
    }

    private Dictionary<string, List<InternalState>> LoadPassedStatesByFile(string csvPath)
    {
        if (!File.Exists(csvPath))
            throw new FileNotFoundException("State CSV not found", csvPath);

        string[] lines = File.ReadAllLines(csvPath);
        if (lines.Length < 2)
            throw new InvalidOperationException("State CSV is empty: " + csvPath);

        List<string> headers = ParseCsvLine(lines[0]);
        Dictionary<string, int> col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headers.Count; i++)
            col[headers[i]] = i;

        string[] required = new string[] { "file_name", "state_label", "x_steps", "y_steps", "rotation_steps", "final_state_json", "passed" };
        foreach (string key in required)
            if (!col.ContainsKey(key))
                throw new InvalidOperationException("State CSV missing column: " + key);

        Dictionary<string, List<InternalState>> byFile = new Dictionary<string, List<InternalState>>(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
                continue;

            List<string> fields = ParseCsvLine(lines[i]);
            string passValue = Field(fields, col["passed"]);
            if (!passValue.Equals("true", StringComparison.OrdinalIgnoreCase))
                continue;

            InternalState state = new InternalState
            {
                FileName = Field(fields, col["file_name"]),
                StateLabel = Field(fields, col["state_label"]),
                XSteps = ParseInt(Field(fields, col["x_steps"])),
                YSteps = ParseInt(Field(fields, col["y_steps"])),
                RotationStepsLayoutTask = ParseInt(Field(fields, col["rotation_steps"])),
                FinalStateJson = Field(fields, col["final_state_json"])
            };

            if (!byFile.ContainsKey(state.FileName))
                byFile[state.FileName] = new List<InternalState>();
            byFile[state.FileName].Add(state);
        }

        return byFile;
    }

    private string Field(List<string> fields, int index)
    {
        return index >= 0 && index < fields.Count ? fields[index] : "";
    }

    private int ParseInt(string value)
    {
        int result;
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
            return 0;
        return result;
    }

    private Dictionary<string, ModelGeometry> LoadEmbeddedModels(List<ModelSpec> specs, List<string> logs)
    {
        if (RhinoDocument == null)
            throw new InvalidOperationException("RhinoDocument is null; embedded block mode requires an open Rhino document.");

        Dictionary<string, ModelGeometry> models = new Dictionary<string, ModelGeometry>();
        foreach (ModelSpec spec in specs)
        {
            string groupName = BlockPrefix + "::" + spec.ModelId + GroupBlockSuffix;
            string variableName = BlockPrefix + "::" + spec.ModelId + VariableBlockSuffix;
            InstanceDefinition groupDef = RhinoDocument.InstanceDefinitions.Find(groupName, true);
            InstanceDefinition variableDef = RhinoDocument.InstanceDefinitions.Find(variableName, true);
            if (groupDef == null || groupDef.IsDeleted)
                throw new InvalidOperationException("Embedded block definition missing: " + groupName);
            if (variableDef == null || variableDef.IsDeleted)
                throw new InvalidOperationException("Embedded block definition missing: " + variableName);

            ModelGeometry model = new ModelGeometry { Spec = spec };
            model.Group.Add(MakeSourceFromDefinition(groupDef, false, Color.LightSteelBlue));
            model.Variable.Add(MakeSourceFromDefinition(variableDef, true, Color.LightCoral));

            Size2d groupSize = ComputeLocalLayerDimensions(model.Group);
            Size2d variableSize = ComputeLocalLayerDimensions(model.Variable);
            model.GroupWidth = groupSize.Width;
            model.GroupHeight = groupSize.Height;
            model.VariableWidth = variableSize.Width;
            model.VariableHeight = variableSize.Height;

            logs.Add(spec.ModelId + " embedded blocks group=" + groupName +
                     " variable=" + variableName +
                     " local_bbox_mm group=" + FormatSize(groupSize) +
                     " variable=" + FormatSize(variableSize));
            models[spec.ModelId] = model;
        }
        return models;
    }

    private SourceGeometry MakeSourceFromDefinition(InstanceDefinition definition, bool isVariable, Color previewColor)
    {
        BoundingBox bbox = BoundingBox.Empty;
        foreach (RhinoObject obj in definition.GetObjects())
        {
            if (obj != null && obj.Geometry != null)
                bbox.Union(obj.Geometry.GetBoundingBox(true));
        }
        GeometryBase geometry = bbox.IsValid ? (GeometryBase)new Box(bbox).ToBrep() : new Rhino.Geometry.Point(Point3d.Origin);
        return new SourceGeometry
        {
            Geometry = geometry,
            SourceLayer = isVariable ? VariableLayerName : "GROUP",
            IsVariable = isVariable,
            PreviewColor = previewColor,
            VisualSource = "embedded_block_bbox"
        };
    }

    private Color ResolvePreviewColor(File3dm file, File3dmObject obj, Dictionary<int, Layer> layersByIndex, out string visualSource)
    {
        visualSource = "default";
        Color fallback = Color.LightGray;

        if (obj == null || obj.Attributes == null)
            return fallback;

        if (obj.Attributes.ColorSource == ObjectColorSource.ColorFromObject)
        {
            visualSource = "object_color";
            return obj.Attributes.ObjectColor;
        }

        if (obj.Attributes.MaterialSource == ObjectMaterialSource.MaterialFromObject)
        {
            int materialIndex = obj.Attributes.MaterialIndex;
            if (materialIndex >= 0)
            {
                Material material = FindMaterialByIndex(file, materialIndex);
                if (material != null)
                {
                    visualSource = "object_material";
                    return material.DiffuseColor;
                }
            }
        }

        Layer layer;
        if (layersByIndex.TryGetValue(obj.Attributes.LayerIndex, out layer) && layer != null)
        {
            visualSource = "layer_color";
            return layer.Color;
        }

        return fallback;
    }

    private Material FindMaterialByIndex(File3dm file, int materialIndex)
    {
        foreach (Material material in file.AllMaterials)
        {
            if (material != null && material.Index == materialIndex)
                return material;
        }
        return null;
    }

    private Point3d GetVariableGroupCenter(ModelGeometry model)
    {
        BoundingBox bbox = BoundingBox.Empty;
        foreach (SourceGeometry source in model.Variable)
            bbox.Union(source.Geometry.GetBoundingBox(true));
        return bbox.IsValid ? bbox.Center : Point3d.Origin;
    }

    private Size2d ComputeLocalLayerDimensions(List<SourceGeometry> sources)
    {
        // IMPORTANT: this uses source geometry before point placement, model rotation,
        // train shift, or VARIABLE action transforms. Do not replace with world bbox.
        BoundingBox bbox = BoundingBox.Empty;
        foreach (SourceGeometry source in sources)
        {
            if (source == null || source.Geometry == null)
                continue;
            bbox.Union(source.Geometry.GetBoundingBox(true));
        }

        if (!bbox.IsValid)
            return new Size2d(0, 0);
        return new Size2d(Math.Max(0, bbox.Max.X - bbox.Min.X), Math.Max(0, bbox.Max.Y - bbox.Min.Y));
    }

    private string FormatSize(Size2d size)
    {
        return size.Width.ToString("0.###", CultureInfo.InvariantCulture) +
               "x" +
               size.Height.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private struct Size2d
    {
        public double Width;
        public double Height;

        public Size2d(double width, double height)
        {
            Width = width;
            Height = height;
        }
    }

    private Transform BuildPlacementTransform(Point3d targetPoint, double angleDeg)
    {
        Transform rotation = Transform.Rotation(RhinoMath.ToRadians(angleDeg), Vector3d.ZAxis, Point3d.Origin);
        Transform translation = Transform.Translation(targetPoint - Point3d.Origin);
        return translation * rotation;
    }

    private Transform BuildInternalVariableTransform(ModelGeometry model, InternalState state)
    {
        if (model == null || state == null)
            return Transform.Identity;

        int rhinoRotationSteps = -state.RotationStepsLayoutTask;
        Point3d center = GetVariableGroupCenter(model);
        Transform rotation = Transform.Rotation(RhinoMath.ToRadians(rhinoRotationSteps * RotationStepDegrees), Vector3d.ZAxis, center);
        Transform translation = Transform.Translation(state.XSteps * MoveUnit, state.YSteps * MoveUnit, 0.0);
        return translation * rotation;
    }

    private int EnsureLayer(RhinoDoc doc, string layerName)
    {
        int index = doc.Layers.FindByFullPath(layerName, -1);
        if (index >= 0)
            return index;

        Layer layer = new Layer();
        layer.Name = layerName;
        index = doc.Layers.Add(layer);
        if (index < 0)
            throw new InvalidOperationException("Failed to create preview layer: " + layerName);

        return index;
    }

    private int ClearOwnedPreviewInstances(RhinoDoc doc)
    {
        List<Guid> ids = doc.Objects
            .Where(o => o != null && o.Attributes != null && o.ObjectType == ObjectType.InstanceReference)
            .Where(o => (o.Attributes.Name ?? "").StartsWith(BlockPrefix + "::PREVIEW::", StringComparison.Ordinal))
            .Select(o => o.Id)
            .ToList();

        int deleted = 0;
        foreach (Guid id in ids)
        {
            if (doc.Objects.Delete(id, true))
                deleted++;
        }
        return deleted;
    }

    private string BlockBaseName(ModelSpec spec)
    {
        string name = Path.GetFileNameWithoutExtension(spec.FileName);
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        name = name.Replace(':', '_');
        return BlockPrefix + "::" + spec.ModelId + "::" + name;
    }

    private int FindInstanceDefinition(RhinoDoc doc, string name)
    {
        InstanceDefinition definition = doc.InstanceDefinitions.Find(name, true);
        return definition == null ? -1 : definition.Index;
    }

    private Guid AddBlockInstance(RhinoDoc doc, string blockName, Transform transform, int layerIndex, string objectName)
    {
        int definitionIndex = FindInstanceDefinition(doc, blockName);
        if (definitionIndex < 0)
            throw new InvalidOperationException("Block definition not found: " + blockName);

        ObjectAttributes attributes = new ObjectAttributes();
        attributes.LayerIndex = layerIndex;
        attributes.Name = objectName;
        attributes.MaterialSource = ObjectMaterialSource.MaterialFromParent;

        Guid id = doc.Objects.AddInstanceObject(definitionIndex, transform, attributes);
        if (id == Guid.Empty)
            throw new InvalidOperationException("Failed to add block instance: " + blockName);

        return id;
    }

    private string PreviewObjectName(PlacementResult result, string kind)
    {
        return BlockPrefix + "::PREVIEW::S" +
               result.Placement.Slot.ToString("00", CultureInfo.InvariantCulture) +
               "::" + result.Placement.ModelId + "::" + kind;
    }

    private InstanceObject FindPreviewInstance(RhinoDoc doc, string layerName, string objectName)
    {
        foreach (RhinoObject obj in doc.Objects)
        {
            if (obj == null || obj.Attributes == null)
                continue;
            if (obj.ObjectType != ObjectType.InstanceReference)
                continue;
            if (!string.Equals(obj.Attributes.Name, objectName, StringComparison.Ordinal))
                continue;

            int layerIndex = obj.Attributes.LayerIndex;
            if (layerIndex < 0 || layerIndex >= doc.Layers.Count)
                continue;
            if (!string.Equals(doc.Layers[layerIndex].FullPath, layerName, StringComparison.Ordinal))
                continue;

            return obj as InstanceObject;
        }
        return null;
    }

    private Transform InverseOrIdentity(Transform transform)
    {
        Transform inverse;
        if (transform.TryGetInverse(out inverse))
            return inverse;
        return Transform.Identity;
    }

    private bool UpsertPreviewInstance(RhinoDoc doc, int layerIndex, string objectName, int definitionIndex, Transform transform, HashSet<Guid> keepIds)
    {
        string layerName = doc.Layers[layerIndex].FullPath;
        InstanceObject existing = FindPreviewInstance(doc, layerName, objectName);
        if (existing != null && existing.InstanceDefinition != null && existing.InstanceDefinition.Index == definitionIndex)
        {
            Transform delta = transform * InverseOrIdentity(existing.InstanceXform);
            doc.Objects.Transform(existing.Id, delta, true);
            keepIds.Add(existing.Id);
            return false;
        }

        if (existing != null)
            doc.Objects.Delete(existing.Id, true);

        ObjectAttributes attributes = new ObjectAttributes();
        attributes.LayerIndex = layerIndex;
        attributes.Name = objectName;
        attributes.MaterialSource = ObjectMaterialSource.MaterialFromParent;

        Guid id = doc.Objects.AddInstanceObject(definitionIndex, transform, attributes);
        if (id == Guid.Empty)
            throw new InvalidOperationException("Failed to add preview block instance: " + objectName);

        keepIds.Add(id);
        return true;
    }

    private int RebuildBlockPreview(RhinoDoc doc, List<PlacementResult> results, Dictionary<string, ModelGeometry> models, string layerName, List<string> logs)
    {
        int groupLayerIndex = EnsureLayer(doc, "GROUP");
        int variableLayerIndex = EnsureLayer(doc, VariableLayerName);
        int updated = 0;
        int inserted = 0;
        int deleted = 0;
        HashSet<Guid> keepIds = new HashSet<Guid>();

        foreach (PlacementResult result in results)
        {
            string groupBlockName = BlockPrefix + "::" + result.Placement.ModelId + GroupBlockSuffix;
            string variableBlockName = BlockPrefix + "::" + result.Placement.ModelId + VariableBlockSuffix;
            int groupDefinitionIndex = FindInstanceDefinition(doc, groupBlockName);
            if (groupDefinitionIndex < 0)
                throw new InvalidOperationException("Embedded block definition not found: " + groupBlockName);
            int variableDefinitionIndex = FindInstanceDefinition(doc, variableBlockName);
            if (variableDefinitionIndex < 0)
                throw new InvalidOperationException("Embedded block definition not found: " + variableBlockName);

            Transform placementTransform = BuildPlacementTransform(result.Placement.Point, result.Placement.AngleDeg);
            ModelGeometry model;
            if (!models.TryGetValue(result.Placement.ModelId, out model))
                throw new InvalidOperationException("Model geometry not found for block preview: " + result.Placement.ModelId);

            Transform internalTransform = BuildInternalVariableTransform(model, result.State);
            Transform variableTransform = placementTransform * internalTransform;

            string groupName = PreviewObjectName(result, "GROUP");
            if (UpsertPreviewInstance(doc, groupLayerIndex, groupName, groupDefinitionIndex, placementTransform, keepIds))
                inserted++;
            else
                updated++;

            string variableName = PreviewObjectName(result, "VARIABLE");
            if (UpsertPreviewInstance(doc, variableLayerIndex, variableName, variableDefinitionIndex, variableTransform, keepIds))
                inserted++;
            else
                updated++;
        }

        foreach (RhinoObject obj in doc.Objects.ToList())
        {
            if (obj == null || obj.Attributes == null)
                continue;
            if (obj.ObjectType != ObjectType.InstanceReference)
                continue;
            if (!(obj.Attributes.Name ?? "").StartsWith(BlockPrefix + "::PREVIEW::", StringComparison.Ordinal))
                continue;
            if (keepIds.Contains(obj.Id))
                continue;

            if (doc.Objects.Delete(obj.Id, true))
                deleted++;
        }

        doc.Views.Redraw();
        logs.Add("embedded block preview updated=" + updated.ToString(CultureInfo.InvariantCulture) +
                 " inserted=" + inserted.ToString(CultureInfo.InvariantCulture) +
                 " deleted=" + deleted.ToString(CultureInfo.InvariantCulture) +
                 " layers=GROUP,VARIABLE");
        return inserted;
    }

    private GeometryBase DuplicateTransformed(GeometryBase geometry, Transform transform)
    {
        GeometryBase duplicate = geometry.Duplicate();
        if (duplicate == null)
            return null;
        duplicate.Transform(transform);
        return duplicate;
    }

    private InternalState PickState(Dictionary<string, List<InternalState>> statesByFile, string fileName, int seed, string modelId, int attempt)
    {
        if (!statesByFile.ContainsKey(fileName) || statesByFile[fileName].Count == 0)
            throw new InvalidOperationException("No passed states for " + fileName);

        unchecked
        {
            int mixed = seed;
            mixed = mixed * 397 ^ StableHash(modelId);
            mixed = mixed * 397 ^ attempt;
            Random rng = new Random(mixed);
            List<InternalState> states = statesByFile[fileName];
            return states[rng.Next(states.Count)];
        }
    }

    private int StableHash(string value)
    {
        unchecked
        {
            int hash = 23;
            foreach (char c in value ?? "")
                hash = hash * 31 + c;
            return hash;
        }
    }

    private List<PlacementResult> BuildInitialResults(DecodedScene scene, Dictionary<string, List<InternalState>> statesByFile, Dictionary<string, ModelGeometry> models, int seed)
    {
        List<PlacementResult> results = new List<PlacementResult>();
        foreach (PlacementSpec placement in scene.Placements)
        {
            InternalState state = PickState(statesByFile, placement.FileName, seed, placement.ModelId, 1);
            PlacementResult result = BuildPlacementResult(placement, state, models[placement.ModelId], 1);
            results.Add(result);
        }
        return results;
    }

    private PlacementResult BuildPlacementResult(PlacementSpec placement, InternalState state, ModelGeometry model, int attempts)
    {
        Transform placementTransform = BuildPlacementTransform(placement.Point, placement.AngleDeg);
        Transform internalTransform = BuildInternalVariableTransform(model, state);
        Transform variableTransform = placementTransform * internalTransform;

        PlacementResult result = new PlacementResult
        {
            Placement = placement,
            State = state,
            Attempts = attempts,
            Passed = false,
            Notes = ""
        };

        foreach (SourceGeometry source in model.Group)
        {
            GeometryBase final = DuplicateTransformed(source.Geometry, placementTransform);
            if (final != null)
            {
                result.FinalGroup.Add(final);
                result.FinalGroupColors.Add(source.PreviewColor);
            }
        }

        foreach (SourceGeometry source in model.Variable)
        {
            GeometryBase final = DuplicateTransformed(source.Geometry, variableTransform);
            if (final != null)
            {
                result.FinalVariable.Add(final);
                result.FinalVariableColors.Add(source.PreviewColor);
            }
        }

        return result;
    }

    private bool ResolveSceneByResampling(
        List<PlacementResult> results,
        Dictionary<string, List<InternalState>> statesByFile,
        Dictionary<string, ModelGeometry> models,
        List<GeometryBase> externalContext,
        bool collisionEnabled,
        string collisionMode,
        int seed,
        int maxAttemptsPerModel,
        int maxAttemptsPerScene,
        out int attemptsTotal,
        out string notes)
    {
        attemptsTotal = results.Sum(r => r.Attempts);
        if (!collisionEnabled)
        {
            foreach (PlacementResult result in results)
            {
                result.Passed = true;
                result.Notes = "";
            }
            notes = "collision disabled; attempts_total=" + attemptsTotal.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        int sceneAttempts = 0;
        double tolerance = RhinoDoc.ActiveDoc != null ? RhinoDoc.ActiveDoc.ModelAbsoluteTolerance : DefaultTolerance;

        while (sceneAttempts < maxAttemptsPerScene)
        {
            sceneAttempts++;
            bool changed = false;

            for (int i = 0; i < results.Count; i++)
            {
                string collisionNote;
                if (SceneHasCollisionForModel(results[i], results, externalContext, tolerance, collisionMode, out collisionNote))
                {
                    PlacementResult current = results[i];
                    if (current.Attempts >= maxAttemptsPerModel)
                    {
                        current.Passed = false;
                        current.Notes = "max attempts reached; " + collisionNote;
                        attemptsTotal = results.Sum(r => r.Attempts);
                        notes = current.Placement.ModelId + " failed after " + current.Attempts + " attempts: " + collisionNote;
                        return false;
                    }

                    int nextAttempt = current.Attempts + 1;
                    InternalState nextState = PickState(statesByFile, current.Placement.FileName, seed, current.Placement.ModelId, nextAttempt);
                    results[i] = BuildPlacementResult(current.Placement, nextState, models[current.Placement.ModelId], nextAttempt);
                    results[i].Notes = "resampled after: " + collisionNote;
                    changed = true;
                    break;
                }

                results[i].Passed = true;
                results[i].Notes = "";
            }

            if (!changed)
            {
                attemptsTotal = results.Sum(r => r.Attempts);
                notes = "passed; collision_mode=" + collisionMode + "; attempts_total=" + attemptsTotal.ToString(CultureInfo.InvariantCulture);
                return true;
            }
        }

        attemptsTotal = results.Sum(r => r.Attempts);
        notes = "scene max attempts reached: " + maxAttemptsPerScene.ToString(CultureInfo.InvariantCulture);
        return false;
    }

    private bool SceneHasCollisionForModel(PlacementResult target, List<PlacementResult> allResults, List<GeometryBase> externalContext, double tolerance, string collisionMode, out string collisionNote)
    {
        collisionNote = "";
        List<Tuple<GeometryBase, string>> others = new List<Tuple<GeometryBase, string>>();

        foreach (GeometryBase g in target.FinalGroup)
            others.Add(Tuple.Create(g, target.Placement.ModelId + ":GROUP"));

        foreach (PlacementResult result in allResults)
        {
            if (object.ReferenceEquals(result, target))
                continue;
            foreach (GeometryBase g in result.FinalGroup)
                others.Add(Tuple.Create(g, result.Placement.ModelId + ":GROUP"));
            foreach (GeometryBase g in result.FinalVariable)
                others.Add(Tuple.Create(g, result.Placement.ModelId + ":VARIABLE"));
        }

        if (externalContext != null)
        {
            for (int i = 0; i < externalContext.Count; i++)
                if (externalContext[i] != null)
                    others.Add(Tuple.Create(externalContext[i], "EXTERNAL:" + i.ToString(CultureInfo.InvariantCulture)));
        }

        foreach (GeometryBase variable in target.FinalVariable)
        {
            BoundingBox variableBox = variable.GetBoundingBox(true);
            foreach (Tuple<GeometryBase, string> other in others)
            {
                if (other.Item1 == null)
                    continue;
                if (!BBoxIntersects(variableBox, other.Item1.GetBoundingBox(true), tolerance))
                    continue;

                if (collisionMode == "bbox_fast")
                {
                    collisionNote = target.Placement.ModelId + " VARIABLE bbox overlap with " + other.Item2;
                    return true;
                }

                string method;
                if (GeometryCollides(variable, other.Item1, tolerance, out method))
                {
                    collisionNote = target.Placement.ModelId + " VARIABLE collision with " + other.Item2 + " via " + method;
                    return true;
                }
            }
        }

        return false;
    }

    private bool BBoxIntersects(BoundingBox a, BoundingBox b, double tolerance)
    {
        if (!a.IsValid || !b.IsValid)
            return true;

        BoundingBox aa = new BoundingBox(a.Min, a.Max);
        BoundingBox bb = new BoundingBox(b.Min, b.Max);
        aa.Inflate(tolerance);
        bb.Inflate(tolerance);

        return aa.Min.X <= bb.Max.X && aa.Max.X >= bb.Min.X &&
               aa.Min.Y <= bb.Max.Y && aa.Max.Y >= bb.Min.Y &&
               aa.Min.Z <= bb.Max.Z && aa.Max.Z >= bb.Min.Z;
    }

    private Brep ToBrep(GeometryBase geometry)
    {
        Brep brep = geometry as Brep;
        if (brep != null)
            return brep;

        Extrusion extrusion = geometry as Extrusion;
        if (extrusion != null)
            return extrusion.ToBrep();

        Surface surface = geometry as Surface;
        if (surface != null)
            return surface.ToBrep();

        return null;
    }

    private Mesh ToMesh(GeometryBase geometry)
    {
        Mesh mesh = geometry as Mesh;
        if (mesh != null)
            return mesh;

        Brep brep = ToBrep(geometry);
        if (brep == null)
            return null;

        Mesh[] meshes = Mesh.CreateFromBrep(brep, MeshingParameters.Default);
        if (meshes == null || meshes.Length == 0)
            return null;

        Mesh joined = new Mesh();
        foreach (Mesh m in meshes)
            joined.Append(m);
        joined.Normals.ComputeNormals();
        joined.Compact();
        return joined;
    }

    private bool GeometryCollides(GeometryBase a, GeometryBase b, double tolerance, out string method)
    {
        method = "bbox";

        Curve curveA = a as Curve;
        Curve curveB = b as Curve;
        if (curveA != null && curveB != null)
        {
            var events = Intersection.CurveCurve(curveA, curveB, tolerance, tolerance);
            method = "curve";
            return events != null && events.Count > 0;
        }

        Brep brepA = ToBrep(a);
        Brep brepB = ToBrep(b);

        if (curveA != null && brepB != null)
        {
            Curve[] overlap;
            Point3d[] points;
            bool rc = Intersection.CurveBrep(curveA, brepB, tolerance, out overlap, out points);
            method = "curve";
            return rc && ((overlap != null && overlap.Length > 0) || (points != null && points.Length > 0));
        }

        if (curveB != null && brepA != null)
        {
            Curve[] overlap;
            Point3d[] points;
            bool rc = Intersection.CurveBrep(curveB, brepA, tolerance, out overlap, out points);
            method = "curve";
            return rc && ((overlap != null && overlap.Length > 0) || (points != null && points.Length > 0));
        }

        if (brepA != null && brepB != null)
        {
            Curve[] curves;
            Point3d[] points;
            bool rc = Intersection.BrepBrep(brepA, brepB, tolerance, out curves, out points);
            method = "brep";
            if (rc && ((curves != null && curves.Length > 0) || (points != null && points.Length > 0)))
                return true;

            if (brepA.IsSolid && brepB.IsSolid)
            {
                try
                {
                    if (brepB.IsPointInside(brepA.GetBoundingBox(true).Center, tolerance, true))
                        return true;
                    if (brepA.IsPointInside(brepB.GetBoundingBox(true).Center, tolerance, true))
                        return true;
                }
                catch
                {
                }
            }

            return false;
        }

        Mesh meshA = ToMesh(a);
        Mesh meshB = ToMesh(b);
        if (meshA != null && meshB != null)
        {
            method = "mesh";
            try
            {
                Line[] intersections = Intersection.MeshMeshFast(meshA, meshB);
                return intersections != null && intersections.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        method = "bbox_only";
        return true;
    }

    private void FillPreviewTrees(List<PlacementResult> results, DataTree<GeometryBase> geometryTree, DataTree<Color> colorTree, DataTree<string> idTree)
    {
        foreach (PlacementResult result in results)
        {
            GH_Path groupPath = new GH_Path(result.Placement.Slot, 0);
            GH_Path variablePath = new GH_Path(result.Placement.Slot, 1);

            for (int i = 0; i < result.FinalGroup.Count; i++)
            {
                geometryTree.Add(result.FinalGroup[i], groupPath);
                colorTree.Add(i < result.FinalGroupColors.Count ? result.FinalGroupColors[i] : Color.LightGray, groupPath);
                idTree.Add(result.Placement.ModelId + ":GROUP", groupPath);
            }

            for (int i = 0; i < result.FinalVariable.Count; i++)
            {
                geometryTree.Add(result.FinalVariable[i], variablePath);
                colorTree.Add(i < result.FinalVariableColors.Count ? result.FinalVariableColors[i] : Color.LightGray, variablePath);
                idTree.Add(result.Placement.ModelId + ":VARIABLE", variablePath);
            }
        }
    }

    private string BuildSceneStateJson(
        DecodedScene scene,
        Dictionary<string, ModelGeometry> models,
        List<PlacementResult> results,
        int randomSeed,
        int effectiveSeed,
        bool randomizeEachRun,
        int attemptsTotal,
        bool ok,
        string note,
        bool collisionEnabled,
        string collisionMode,
        double[] anglesDeg,
        bool externalContextIncluded)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("{");
        AppendProp(sb, "schema", "parameter_model_scene.v1"); sb.Append(",");
        sb.Append("\"scene\":{");
        AppendProp(sb, "empty_point", scene == null ? "" : scene.EmptyPointId); sb.Append(",");
        AppendProp(sb, "missing_model", scene == null ? "" : scene.MissingModelId); sb.Append(",");
        AppendProp(sb, "seed", randomSeed); sb.Append(",");
        AppendProp(sb, "effective_seed", effectiveSeed); sb.Append(",");
        AppendProp(sb, "randomize_each_run", randomizeEachRun); sb.Append(",");
        AppendProp(sb, "attempts_total", attemptsTotal); sb.Append(",");
        AppendProp(sb, "passed", ok);
        sb.Append("},");

        sb.Append("\"sliders\":{");
        AppendProp(sb, "empty_point_slider", scene == null ? 0 : scene.EmptyPointSlider); sb.Append(",");
        AppendProp(sb, "missing_model_slider", scene == null ? 0 : scene.MissingModelSlider); sb.Append(",");
        AppendProp(sb, "permutation_slider", scene == null ? 0 : scene.PermutationSlider); sb.Append(",");
        AppendProp(sb, "train_shift_slider", scene == null ? 0 : scene.TrainShiftSlider); sb.Append(",");
        sb.Append("\"angles_deg\":[");
        for (int i = 0; i < anglesDeg.Length; i++)
        {
            if (i > 0) sb.Append(",");
            sb.Append(anglesDeg[i].ToString(CultureInfo.InvariantCulture));
        }
        sb.Append("],");
        AppendProp(sb, "random_seed_slider", randomSeed); sb.Append(",");
        AppendProp(sb, "randomize_each_run", randomizeEachRun);
        sb.Append("},");

        AppendString(sb, "asset_dimensions"); sb.Append(":{");
        List<string> modelIds = models == null
            ? new List<string>()
            : models.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        for (int i = 0; i < modelIds.Count; i++)
        {
            if (i > 0) sb.Append(",");
            string modelId = modelIds[i];
            ModelGeometry model = models[modelId];
            AppendString(sb, modelId); sb.Append(":{");
            AppendProp(sb, "group_asset", modelId.ToLowerInvariant() + "_group"); sb.Append(",");
            AppendProp(sb, "variable_asset", modelId.ToLowerInvariant() + "_variable"); sb.Append(",");
            sb.Append("\"group\":{");
            AppendProp(sb, "width", model.GroupWidth); sb.Append(",");
            AppendProp(sb, "height", model.GroupHeight); sb.Append(",");
            AppendProp(sb, "unit", "mm");
            sb.Append("},");
            sb.Append("\"variable\":{");
            AppendProp(sb, "width", model.VariableWidth); sb.Append(",");
            AppendProp(sb, "height", model.VariableHeight); sb.Append(",");
            AppendProp(sb, "unit", "mm");
            sb.Append("}");
            sb.Append("}");
        }
        sb.Append("},");

        AppendString(sb, "placements"); sb.Append(":[");
        for (int i = 0; i < results.Count; i++)
        {
            if (i > 0) sb.Append(",");
            PlacementResult result = results[i];
            sb.Append("{");
            AppendProp(sb, "slot", result.Placement.Slot); sb.Append(",");
            AppendProp(sb, "model_id", result.Placement.ModelId); sb.Append(",");
            AppendProp(sb, "file_name", result.Placement.FileName); sb.Append(",");
            AppendProp(sb, "point_id", result.Placement.PointId); sb.Append(",");
            AppendProp(sb, "point_index", result.Placement.PointIndex); sb.Append(",");
            AppendProp(sb, "angle_deg", result.Placement.AngleDeg); sb.Append(",");
            AppendProp(sb, "variable_state_label", result.State == null ? "" : result.State.StateLabel); sb.Append(",");
            sb.Append("\"variable_state\":{");
            AppendProp(sb, "object", "variable_group"); sb.Append(",");
            AppendProp(sb, "dx_steps", result.State == null ? 0 : result.State.XSteps); sb.Append(",");
            AppendProp(sb, "dy_steps", result.State == null ? 0 : result.State.YSteps); sb.Append(",");
            AppendProp(sb, "rotation_steps", result.State == null ? 0 : result.State.RotationStepsLayoutTask);
            sb.Append("},");
            sb.Append("\"final_state_json\":");
            sb.Append(string.IsNullOrWhiteSpace(result.State == null ? "" : result.State.FinalStateJson) ? "null" : result.State.FinalStateJson);
            sb.Append(",");
            AppendProp(sb, "attempts", result.Attempts); sb.Append(",");
            AppendProp(sb, "passed", result.Passed);
            sb.Append("}");
        }
        sb.Append("],");

        sb.Append("\"collision\":{");
        AppendProp(sb, "checked", collisionEnabled); sb.Append(",");
        AppendProp(sb, "mode", collisionMode); sb.Append(",");
        AppendProp(sb, "external_context_included", externalContextIncluded); sb.Append(",");
        sb.Append("\"notes\":[");
        AppendString(sb, note ?? "");
        sb.Append("]");
        sb.Append("}");
        sb.Append("}");
        return sb.ToString();
    }

    private string BuildBlockContextJson(List<PlacementResult> results, Dictionary<string, ModelGeometry> models)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("[");
        int count = 0;
        foreach (PlacementResult result in results ?? new List<PlacementResult>())
        {
            ModelGeometry model;
            if (result == null || result.Placement == null || models == null || !models.TryGetValue(result.Placement.ModelId, out model))
                continue;

            Transform placementTransform = BuildPlacementTransform(result.Placement.Point, result.Placement.AngleDeg);
            AppendBlockContextEntry(sb, ref count, result, "GROUP", placementTransform);
            AppendBlockContextEntry(sb, ref count, result, "VARIABLE", placementTransform * BuildInternalVariableTransform(model, result.State));
        }
        sb.Append("]");
        return sb.ToString();
    }

    private void AppendBlockContextEntry(StringBuilder sb, ref int count, PlacementResult result, string part, Transform finalTransform)
    {
        if (count > 0) sb.Append(",");
        count++;

        sb.Append("{");
        AppendProp(sb, "model_id", result.Placement.ModelId); sb.Append(",");
        AppendProp(sb, "file_name", result.Placement.FileName); sb.Append(",");
        AppendProp(sb, "point_id", result.Placement.PointId); sb.Append(",");
        AppendProp(sb, "point_index", result.Placement.PointIndex); sb.Append(",");
        AppendProp(sb, "part", part); sb.Append(",");
        AppendProp(sb, "block_definition_name", BlockPrefix + "::" + result.Placement.ModelId + "::" + part); sb.Append(",");
        AppendProp(sb, "variable_state_label", result.State == null ? "" : result.State.StateLabel); sb.Append(",");
        AppendString(sb, "final_transform"); sb.Append(":");
        AppendTransformArray(sb, finalTransform);
        sb.Append("}");
    }

    private void AppendTransformArray(StringBuilder sb, Transform transform)
    {
        double[] values = new double[]
        {
            transform.M00, transform.M01, transform.M02, transform.M03,
            transform.M10, transform.M11, transform.M12, transform.M13,
            transform.M20, transform.M21, transform.M22, transform.M23,
            transform.M30, transform.M31, transform.M32, transform.M33
        };

        sb.Append("[");
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0) sb.Append(",");
            sb.Append(values[i].ToString("0.############", CultureInfo.InvariantCulture));
        }
        sb.Append("]");
    }

    private void AppendProp(StringBuilder sb, string key, string value)
    {
        AppendString(sb, key);
        sb.Append(":");
        AppendString(sb, value ?? "");
    }

    private void AppendProp(StringBuilder sb, string key, int value)
    {
        AppendString(sb, key);
        sb.Append(":");
        sb.Append(value.ToString(CultureInfo.InvariantCulture));
    }

    private void AppendProp(StringBuilder sb, string key, double value)
    {
        AppendString(sb, key);
        sb.Append(":");
        sb.Append(value.ToString("0.###", CultureInfo.InvariantCulture));
    }

    private void AppendProp(StringBuilder sb, string key, bool value)
    {
        AppendString(sb, key);
        sb.Append(":");
        sb.Append(value ? "true" : "false");
    }

    private void AppendString(StringBuilder sb, string value)
    {
        sb.Append("\"");
        foreach (char c in value ?? "")
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default: sb.Append(c); break;
            }
        }
        sb.Append("\"");
    }

    private bool TryBuildReplay(
        string recordedJson,
        List<Point3d> points,
        List<ModelSpec> specs,
        Dictionary<string, List<InternalState>> statesByFile,
        Dictionary<string, ModelGeometry> models,
        out DecodedScene scene,
        out List<PlacementResult> results,
        out string notes)
    {
        // Minimal replay for first version: use the component's own JSON and extract
        // per-placement fields with narrow string matching. This avoids depending on
        // System.Text.Json in the GH C# runtime.
        scene = new DecodedScene();
        results = new List<PlacementResult>();
        notes = "";

        if (string.IsNullOrWhiteSpace(recordedJson))
        {
            notes = "recorded_scene_state_json is empty.";
            return false;
        }

        try
        {
            scene.EmptyPointId = ExtractString(recordedJson, "empty_point");
            scene.MissingModelId = ExtractString(recordedJson, "missing_model");
            scene.EmptyPointIndex = ParsePointIndex(scene.EmptyPointId);

            foreach (string placementJson in ExtractPlacementObjects(recordedJson))
            {
                string modelId = ExtractString(placementJson, "model_id");
                string fileName = ExtractString(placementJson, "file_name");
                int pointIndex = ExtractInt(placementJson, "point_index");
                int slot = ExtractInt(placementJson, "slot");
                int angleSlider = ExtractInt(placementJson, "angle_slider");
                double angleDeg = ExtractDouble(placementJson, "angle_deg");
                if (Math.Abs(angleDeg) < 1e-9 && angleSlider > 0)
                    angleDeg = (ClampIndexSlider(angleSlider, 1, 12) - 1) * 30.0;
                string stateLabel = ExtractString(placementJson, "variable_state_label");
                int dx = ExtractInt(placementJson, "dx_steps");
                int dy = ExtractInt(placementJson, "dy_steps");
                int rot = ExtractInt(placementJson, "rotation_steps");
                int attempts = Math.Max(1, ExtractInt(placementJson, "attempts"));

                PlacementSpec placement = new PlacementSpec
                {
                    Slot = slot,
                    ModelId = modelId,
                    FileName = fileName,
                    PointIndex = pointIndex,
                    PointId = PointId(pointIndex - 1),
                    Point = points[pointIndex - 1],
                    AngleDeg = angleDeg
                };

                InternalState state = new InternalState
                {
                    FileName = fileName,
                    StateLabel = stateLabel,
                    XSteps = dx,
                    YSteps = dy,
                    RotationStepsLayoutTask = rot,
                    FinalStateJson = "{\"variable_group\":{\"dx_steps\":" + dx.ToString(CultureInfo.InvariantCulture) +
                                     ",\"dy_steps\":" + dy.ToString(CultureInfo.InvariantCulture) +
                                     ",\"rotation_steps\":" + rot.ToString(CultureInfo.InvariantCulture) + "}}"
                };

                scene.Placements.Add(placement);
                ModelGeometry model;
                if (!models.TryGetValue(modelId, out model))
                {
                    model = models.Values.FirstOrDefault(m => m.Spec.FileName.Equals(fileName, StringComparison.OrdinalIgnoreCase));
                }
                if (model == null)
                    throw new InvalidOperationException("Replay model not found in current matched model set: " + modelId + " / " + fileName);

                placement.ModelId = model.Spec.ModelId;
                results.Add(BuildPlacementResult(placement, state, model, attempts));
            }

            notes = "replay built from recorded scene_state_json.";
            return results.Count == specs.Count;
        }
        catch (Exception ex)
        {
            notes = "replay parse failed: " + ex.Message;
            return false;
        }
    }

    private int ParsePointIndex(string pointId)
    {
        if (string.IsNullOrWhiteSpace(pointId) || pointId.Length < 2)
            return 0;
        return ParseInt(pointId.Substring(1));
    }

    private string ExtractString(string json, string key)
    {
        string marker = "\"" + key + "\":";
        int i = json.IndexOf(marker, StringComparison.Ordinal);
        if (i < 0) return "";
        i += marker.Length;
        while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
        if (i >= json.Length || json[i] != '"') return "";
        i++;
        StringBuilder sb = new StringBuilder();
        while (i < json.Length)
        {
            char c = json[i++];
            if (c == '\\' && i < json.Length)
            {
                sb.Append(json[i++]);
                continue;
            }
            if (c == '"') break;
            sb.Append(c);
        }
        return sb.ToString();
    }

    private int ExtractInt(string json, string key)
    {
        return (int)Math.Round(ExtractDouble(json, key));
    }

    private double ExtractDouble(string json, string key)
    {
        string marker = "\"" + key + "\":";
        int i = json.IndexOf(marker, StringComparison.Ordinal);
        if (i < 0) return 0;
        i += marker.Length;
        while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
        int start = i;
        while (i < json.Length && ("-+.0123456789".IndexOf(json[i]) >= 0)) i++;
        double value;
        if (double.TryParse(json.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            return value;
        return 0;
    }

    private List<string> ExtractPlacementObjects(string json)
    {
        List<string> objects = new List<string>();
        string marker = "\"placements\":[";
        int start = json.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0) return objects;
        int i = start + marker.Length;
        int depth = 0;
        int objStart = -1;
        bool inString = false;

        for (; i < json.Length; i++)
        {
            char c = json[i];
            if (c == '"' && (i == 0 || json[i - 1] != '\\'))
                inString = !inString;
            if (inString) continue;
            if (c == '{')
            {
                if (depth == 0) objStart = i;
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0 && objStart >= 0)
                {
                    objects.Add(json.Substring(objStart, i - objStart + 1));
                    objStart = -1;
                }
            }
            else if (c == ']' && depth == 0)
            {
                break;
            }
        }
        return objects;
    }
}
