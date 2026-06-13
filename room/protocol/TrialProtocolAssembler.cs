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
        qid                LayoutTask question id；空值时用 Q_FROM_RUNNER
        task_id            LayoutTask task id；空值时用 scene_from_runner
        world_json         RoomProtocolFormatter.world_json
        background_json    RoomProtocolFormatter.background_json
        collision_json     RoomProtocolFormatter.collision_json，可为空
        objects_json       FurnitureProtocolFormatter.objects_json
        scene_state_json   原始 sampler 状态，作为 metadata 字符串保留
        display_image_src  direct reconstruction 可为空；preview flow 时再接入

      输出建议：
        trial_protocol_json 单个 layouttask.batch.v1 trial object
        protocol_status     ok/error
        protocol_notes      合并前诊断信息
    */
    #endregion

    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        WriteIndented = false
    };

    private void RunScript(
        string qid,
        string task_id,
        string world_json,
        string background_json,
        string collision_json,
        string objects_json,
        string scene_state_json,
        string display_image_src,
        ref object trial_protocol_json,
        ref object protocol_status,
        ref object protocol_notes)
    {
        trial_protocol_json = "";
        protocol_status = "error";
        protocol_notes = "";

        try
        {
            JsonObject world = ParseRequiredObject(world_json, "world_json");
            JsonObject background = ParseRequiredObject(background_json, "background_json");
            JsonArray objects = ParseRequiredArray(objects_json, "objects_json");

            string resolvedTaskId = SafeId(task_id, "scene_from_runner");
            string resolvedQid = string.IsNullOrWhiteSpace(qid) ? "Q_FROM_RUNNER" : qid.Trim();

            // ===== 1. Trial 主体 =====
            // metadata 目前只能放 scalar，所以 scene_state_json 作为字符串保存。
            JsonObject trial = new JsonObject
            {
                ["qid"] = resolvedQid,
                ["task_id"] = resolvedTaskId,
                ["world"] = world,
                ["background"] = background,
                ["objects"] = objects,
                ["flow"] = new JsonObject
                {
                    ["mode"] = "direct_reconstruction"
                },
                ["metadata"] = new JsonObject
                {
                    ["source"] = "rhino_gh",
                    ["scene_state_json"] = string.IsNullOrWhiteSpace(scene_state_json) ? "" : scene_state_json
                }
            };

            JsonObject collision = ParseOptionalObject(collision_json);
            if (collision != null)
                trial["collision"] = collision;

            if (!string.IsNullOrWhiteSpace(display_image_src))
            {
                trial["display_image"] = new JsonObject
                {
                    ["enabled"] = true,
                    ["src"] = display_image_src.Trim().Replace("\\", "/"),
                    ["alt"] = "Reference image"
                };
            }

            trial_protocol_json = trial.ToJsonString(JsonOptions);
            protocol_status = "ok";
            protocol_notes = "";
        }
        catch (Exception ex)
        {
            protocol_status = "error";
            protocol_notes = ex.Message;
        }
    }

    private JsonObject ParseRequiredObject(string json, string name)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException(name + " is required.");

        JsonObject obj = JsonNode.Parse(json) as JsonObject;
        if (obj == null)
            throw new InvalidOperationException(name + " must be a JSON object.");
        return obj;
    }

    private JsonArray ParseRequiredArray(string json, string name)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException(name + " is required.");

        JsonArray arr = JsonNode.Parse(json) as JsonArray;
        if (arr == null)
            throw new InvalidOperationException(name + " must be a JSON array.");
        return arr;
    }

    private JsonObject ParseOptionalObject(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        return JsonNode.Parse(json) as JsonObject;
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
}
