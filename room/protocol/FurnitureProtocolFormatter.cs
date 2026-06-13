// Grasshopper Script Instance
#region Usings
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

using Rhino;
using Rhino.Geometry;

using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
#endregion

public class Script_Instance : GH_ScriptInstance
{
    #region Notes
    /*
      输入建议：
        scene_state_json            room/scene_sampler.cs 输出的 parameter_model_scene.v1
        points                      与 scene_sampler.cs 相同的五个摆放点
        asset_config_json           模型到 LayoutTask asset key/src/尺寸的映射
        variable_behavior_template  VARIABLE 对象使用的行为模板名
        move_step                   状态一步移动距离；默认 500
        rotation_step               状态一步旋转角度；默认 45

      asset_config_json 形态：
        {
          "schema": "parameter_model_assets.v1",
          "models": {
            "M01": {
              "group_asset": "m01_group",
              "variable_asset": "m01_variable",
              "group_src": "assets/objects/m01_group.svg",
              "variable_src": "assets/objects/m01_variable.svg",
              "default_width": 1200,
              "default_height": 800,
              "anchor": "center"
            }
          }
        }

      输出建议：
        objects_json                trial.objects array fragment
        object_assets_json          layouttask.assets.objects.v1 fragment
        furniture_protocol_status   ok/error
        furniture_protocol_notes    诊断信息
    */
    #endregion

    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        WriteIndented = false
    };

    private void RunScript(
        string scene_state_json,
        List<Point3d> points,
        string asset_config_json,
        string variable_behavior_template,
        double move_step,
        double rotation_step,
        ref object objects_json,
        ref object object_assets_json,
        ref object furniture_protocol_status,
        ref object furniture_protocol_notes)
    {
        List<string> notes = new List<string>();

        objects_json = "";
        object_assets_json = "";
        furniture_protocol_status = "error";
        furniture_protocol_notes = "";

        try
        {
            if (string.IsNullOrWhiteSpace(scene_state_json))
                throw new InvalidOperationException("scene_state_json is required.");
            if (points == null || points.Count == 0)
                throw new InvalidOperationException("points input is required.");

            JsonNode sceneRoot = JsonNode.Parse(scene_state_json);
            JsonArray placements = sceneRoot == null ? null : sceneRoot["placements"] as JsonArray;
            if (placements == null)
                throw new InvalidOperationException("scene_state_json.placements is required.");

            JsonObject assetRoot = ParseAssetConfig(asset_config_json, notes);
            JsonObject models = assetRoot["models"] as JsonObject;
            if (models == null)
                throw new InvalidOperationException("asset_config_json.models is required.");

            double resolvedMoveStep = move_step > RhinoMath.ZeroTolerance ? move_step : 500.0;
            double resolvedRotationStep = Math.Abs(rotation_step) > RhinoMath.ZeroTolerance ? rotation_step : 45.0;
            string behaviorTemplate = SafeId(variable_behavior_template, "drag500_rotate45_limited");

            JsonArray objects = new JsonArray();
            JsonObject objectAssets = new JsonObject();

            // ===== 1. Asset library =====
            // 每个 3dm 拆成 GROUP / VARIABLE 两个 asset。trial 里再用 group_id 关联。
            foreach (KeyValuePair<string, JsonNode> pair in models)
            {
                JsonObject model = pair.Value as JsonObject;
                if (model == null)
                    continue;

                string modelId = SafeId(pair.Key, "model");
                string groupAsset = GetString(model, "group_asset", modelId + "_group");
                string variableAsset = GetString(model, "variable_asset", modelId + "_variable");
                double defaultWidth = GetDouble(model, "default_width", 500.0);
                double defaultHeight = GetDouble(model, "default_height", 500.0);
                string anchor = NormalizeAnchor(GetString(model, "anchor", "center"));

                objectAssets[groupAsset] = new JsonObject
                {
                    ["type"] = "svg",
                    ["src"] = NormalizeAssetPath(GetString(model, "group_src", "assets/objects/" + groupAsset + ".svg")),
                    ["default_width"] = defaultWidth,
                    ["default_height"] = defaultHeight,
                    ["anchor"] = anchor
                };

                objectAssets[variableAsset] = new JsonObject
                {
                    ["type"] = "svg",
                    ["src"] = NormalizeAssetPath(GetString(model, "variable_src", "assets/objects/" + variableAsset + ".svg")),
                    ["default_width"] = defaultWidth,
                    ["default_height"] = defaultHeight,
                    ["anchor"] = anchor
                };
            }

            // ===== 2. Trial objects =====
            // scene_sampler.cs 的 point_index 是 1-based；这里显式减 1。
            foreach (JsonNode node in placements)
            {
                JsonObject placement = node as JsonObject;
                if (placement == null)
                    continue;

                string modelId = SafeId(GetString(placement, "model_id", ""), "model");
                JsonObject model = ResolveModel(models, modelId, placement, notes);
                string groupAsset = GetString(model, "group_asset", modelId + "_group");
                string variableAsset = GetString(model, "variable_asset", modelId + "_variable");
                string anchor = NormalizeAnchor(GetString(model, "anchor", "center"));
                double defaultWidth = GetDouble(model, "default_width", 500.0);
                double defaultHeight = GetDouble(model, "default_height", 500.0);

                int pointIndex = GetInt(placement, "point_index", 1);
                int zeroIndex = pointIndex - 1;
                if (zeroIndex < 0 || zeroIndex >= points.Count)
                {
                    notes.Add("[WARN] point_index out of range for " + modelId + ": " + pointIndex.ToString() + ".");
                    continue;
                }

                Point3d basePoint = points[zeroIndex];
                double angleDeg = GetDouble(placement, "angle_deg", 0.0);
                JsonObject variableState = placement["variable_state"] as JsonObject;
                int dxSteps = variableState == null ? 0 : GetInt(variableState, "dx_steps", 0);
                int dySteps = variableState == null ? 0 : GetInt(variableState, "dy_steps", 0);
                int rotationSteps = variableState == null ? 0 : GetInt(variableState, "rotation_steps", 0);
                string stateLabel = GetString(placement, "variable_state_label", "origin");
                if (string.IsNullOrWhiteSpace(stateLabel))
                    stateLabel = "origin";

                string groupId = "scene_from_runner_" + modelId;
                string groupObjectId = groupId + "_group";
                string variableObjectId = groupId + "_variable";
                double variableX = basePoint.X + dxSteps * resolvedMoveStep;
                double variableY = basePoint.Y + dySteps * resolvedMoveStep;
                double variableRotation = angleDeg + rotationSteps * resolvedRotationStep;

                objects.Add(new JsonObject
                {
                    ["id"] = groupObjectId,
                    ["role"] = "fixed",
                    ["group_id"] = groupId,
                    ["asset"] = groupAsset,
                    ["x"] = basePoint.X,
                    ["y"] = basePoint.Y,
                    ["rotation"] = angleDeg,
                    ["width"] = defaultWidth,
                    ["height"] = defaultHeight,
                    ["anchor"] = anchor,
                    ["behavior"] = new JsonObject
                    {
                        ["config"] = new JsonObject
                        {
                            ["movement"] = new JsonObject { ["mode"] = "none" },
                            ["free_drag"] = new JsonObject { ["enabled"] = false }
                        }
                    },
                    ["collision"] = new JsonObject
                    {
                        ["enabled"] = true,
                        ["shape"] = "box",
                        ["padding"] = 0
                    }
                });

                objects.Add(new JsonObject
                {
                    ["id"] = variableObjectId,
                    ["role"] = "variable",
                    ["group_id"] = groupId,
                    ["asset"] = variableAsset,
                    ["x"] = variableX,
                    ["y"] = variableY,
                    ["rotation"] = variableRotation,
                    ["width"] = defaultWidth,
                    ["height"] = defaultHeight,
                    ["anchor"] = anchor,
                    ["behavior"] = new JsonObject
                    {
                        ["template"] = behaviorTemplate
                    },
                    ["initial_state_label"] = stateLabel,
                    ["target"] = new JsonObject
                    {
                        ["relative"] = new JsonObject
                        {
                            ["dx_steps"] = dxSteps,
                            ["dy_steps"] = dySteps,
                            ["rotation_steps"] = rotationSteps
                        },
                        ["absolute"] = new JsonObject
                        {
                            ["x"] = variableX,
                            ["y"] = variableY,
                            ["rotation_deg"] = variableRotation
                        }
                    },
                    ["collision"] = new JsonObject
                    {
                        ["enabled"] = true,
                        ["shape"] = "box",
                        ["padding"] = 0
                    }
                });
            }

            JsonObject library = new JsonObject
            {
                ["schema"] = "layouttask.assets.objects.v1",
                ["objects"] = objectAssets
            };

            objects_json = objects.ToJsonString(JsonOptions);
            object_assets_json = library.ToJsonString(JsonOptions);
            furniture_protocol_status = "ok";
            furniture_protocol_notes = string.Join("\n", notes);
        }
        catch (Exception ex)
        {
            furniture_protocol_status = "error";
            furniture_protocol_notes = ex.Message;
        }
    }

    private JsonObject ParseAssetConfig(string json, List<string> notes)
    {
        if (!string.IsNullOrWhiteSpace(json))
        {
            JsonObject parsed = JsonNode.Parse(json) as JsonObject;
            if (parsed != null)
                return parsed;
        }

        notes.Add("[INFO] asset_config_json is empty; using generic M01-M05 SVG asset map.");
        JsonObject models = new JsonObject();
        for (int i = 1; i <= 5; i++)
        {
            string id = "m" + i.ToString("00");
            models[id] = new JsonObject
            {
                ["group_asset"] = id + "_group",
                ["variable_asset"] = id + "_variable",
                ["group_src"] = "assets/objects/" + id + "_group.svg",
                ["variable_src"] = "assets/objects/" + id + "_variable.svg",
                ["default_width"] = 500.0,
                ["default_height"] = 500.0,
                ["anchor"] = "center"
            };
        }

        return new JsonObject
        {
            ["schema"] = "parameter_model_assets.v1",
            ["models"] = models
        };
    }

    private JsonObject ResolveModel(JsonObject models, string modelId, JsonObject placement, List<string> notes)
    {
        JsonObject model = models[modelId] as JsonObject;
        if (model != null)
            return model;

        string fromFile = SafeId(System.IO.Path.GetFileNameWithoutExtension(GetString(placement, "file_name", "")), "");
        if (!string.IsNullOrWhiteSpace(fromFile))
        {
            foreach (KeyValuePair<string, JsonNode> pair in models)
            {
                if (SafeId(pair.Key, "") == fromFile || SafeId(pair.Key, "") == modelId)
                    return pair.Value as JsonObject;
            }
        }

        notes.Add("[WARN] asset config missing model " + modelId + "; using generated fallback asset keys.");
        return new JsonObject
        {
            ["group_asset"] = modelId + "_group",
            ["variable_asset"] = modelId + "_variable",
            ["group_src"] = "assets/objects/" + modelId + "_group.svg",
            ["variable_src"] = "assets/objects/" + modelId + "_variable.svg",
            ["default_width"] = 500.0,
            ["default_height"] = 500.0,
            ["anchor"] = "center"
        };
    }

    private string GetString(JsonObject obj, string key, string fallback)
    {
        JsonNode node;
        if (obj != null && obj.TryGetPropertyValue(key, out node) && node != null)
            return node.ToString();
        return fallback;
    }

    private int GetInt(JsonObject obj, string key, int fallback)
    {
        JsonNode node;
        if (obj != null && obj.TryGetPropertyValue(key, out node) && node != null)
        {
            int value;
            if (int.TryParse(node.ToString(), out value))
                return value;
        }
        return fallback;
    }

    private double GetDouble(JsonObject obj, string key, double fallback)
    {
        JsonNode node;
        if (obj != null && obj.TryGetPropertyValue(key, out node) && node != null)
        {
            double value;
            if (double.TryParse(node.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value))
                return value;
        }
        return fallback;
    }

    private string SafeId(string value, string fallback)
    {
        string raw = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        List<char> chars = new List<char>();
        foreach (char ch in raw)
        {
            if (char.IsLetterOrDigit(ch) || ch == '_' || ch == '-')
                chars.Add(char.ToLowerInvariant(ch));
            else if (char.IsWhiteSpace(ch) || ch == '.')
                chars.Add('_');
        }

        string result = new string(chars.ToArray()).Trim('_');
        return string.IsNullOrWhiteSpace(result) ? fallback : result;
    }

    private string NormalizeAnchor(string value)
    {
        return value == "top_left" ? "top_left" : "center";
    }

    private string NormalizeAssetPath(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "" : value.Trim().Replace("\\", "/");
    }
}
