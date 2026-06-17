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
        boundary              room/divide.cs 输出的房间外轮廓
        coarseCells            预留给后续把格子写进 collision/block 区域；当前只用 boundary
        room_id                房间 ID，用于 metadata 和默认背景 key
        background_asset_key   LayoutTask background asset key
        background_asset_src   相对 Player base root 的背景资源路径
        grid_size              LayoutTask world.grid.size，<=0 时回退到 500
        include_collision      是否输出 contain collision polygon

      输出建议：
        world_json             trial.world fragment
        background_json        trial.background fragment
        collision_json         trial.collision fragment；关闭时为空字符串
        background_assets_json layouttask.assets.backgrounds.v1 fragment
        room_protocol_status   ok/error
        room_protocol_notes    诊断信息，单字符串，方便 StimuliGenerator 捕获
    */
    #endregion

    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        WriteIndented = false
    };

    private void RunScript(
        Curve boundary,
        object coarseCells,
        string room_id,
        string background_asset_key,
        string background_asset_src,
        double grid_size,
        bool include_collision,
        ref object world_json,
        ref object background_json,
        ref object collision_json,
        ref object background_assets_json,
        ref object room_protocol_status,
        ref object room_protocol_notes)
    {
        List<string> notes = new List<string>();

        world_json = "";
        background_json = "";
        collision_json = "";
        background_assets_json = "";
        room_protocol_status = "error";
        room_protocol_notes = "";

        try
        {
            if (boundary == null)
                throw new InvalidOperationException("boundary is required.");

            BoundingBox bbox = boundary.GetBoundingBox(true);
            if (!bbox.IsValid)
                throw new InvalidOperationException("boundary bbox is invalid.");

            double width = bbox.Max.X - bbox.Min.X;
            double height = bbox.Max.Y - bbox.Min.Y;
            if (width <= RhinoMath.ZeroTolerance || height <= RhinoMath.ZeroTolerance)
                throw new InvalidOperationException("boundary bbox has non-positive width or height.");

            string roomId = SafeId(room_id, "room_001");
            string bgKey = SafeId(background_asset_key, roomId + "_bg");
            string bgSrc = NormalizeAssetPath(background_asset_src, "assets/backgrounds/" + bgKey + ".svg");
            double resolvedGrid = grid_size > RhinoMath.ZeroTolerance ? grid_size : 500.0;

            // ===== 1. World / background =====
            // LayoutTask 直接使用 CAD world unit，所以这里不做坐标缩放。
            JsonObject world = new JsonObject
            {
                ["unit"] = "mm",
                ["coordinate_source"] = "rhino",
                ["unit_scale"] = 1.0,
                ["viewBox"] = new JsonObject
                {
                    ["x"] = bbox.Min.X,
                    ["y"] = bbox.Min.Y,
                    ["width"] = width,
                    ["height"] = height
                },
                ["origin"] = new JsonObject
                {
                    ["x"] = bbox.Min.X,
                    ["y"] = bbox.Min.Y
                },
                ["grid"] = new JsonObject
                {
                    ["size"] = resolvedGrid,
                    ["visible"] = true,
                    ["snap"] = true,
                    ["origin"] = new JsonObject
                    {
                        ["x"] = bbox.Min.X,
                        ["y"] = bbox.Min.Y
                    }
                }
            };

            JsonObject background = new JsonObject
            {
                ["asset"] = bgKey,
                ["x"] = bbox.Min.X,
                ["y"] = bbox.Min.Y,
                ["width"] = width,
                ["height"] = height
            };

            // ===== 2. Collision =====
            // 当前只输出 contain 区域；block 区域可在后续由 coarseCells 或外部分析层扩展。
            JsonObject collision = null;
            if (include_collision)
            {
                collision = BuildContainCollision(boundary, notes);
                if (collision == null)
                    notes.Add("[WARN] collision requested, but boundary could not be converted to a closed polyline.");
            }

            // ===== 3. Background asset library =====
            JsonObject backgroundLibrary = new JsonObject
            {
                ["schema"] = "layouttask.assets.backgrounds.v1",
                ["backgrounds"] = new JsonObject
                {
                    [bgKey] = new JsonObject
                    {
                        ["type"] = "svg",
                        ["src"] = bgSrc,
                        ["intrinsic_unit"] = "cad_unit"
                    }
                }
            };

            world_json = world.ToJsonString(JsonOptions);
            background_json = background.ToJsonString(JsonOptions);
            collision_json = collision == null ? "" : collision.ToJsonString(JsonOptions);
            background_assets_json = backgroundLibrary.ToJsonString(JsonOptions);
            room_protocol_status = "ok";
            room_protocol_notes = string.Join("\n", notes);
        }
        catch (Exception ex)
        {
            room_protocol_status = "error";
            room_protocol_notes = ex.Message;
        }
    }

    private JsonObject BuildContainCollision(Curve boundary, List<string> notes)
    {
        Polyline polyline;
        if (!boundary.TryGetPolyline(out polyline) || polyline.Count < 4)
            return null;

        if (!polyline.IsClosed)
            notes.Add("[WARN] boundary polyline is not closed; using sampled points as-is.");

        JsonArray points = new JsonArray();
        int count = polyline.Count;
        if (count > 1 && polyline[0].DistanceTo(polyline[count - 1]) <= RhinoMath.SqrtEpsilon)
            count -= 1;

        for (int i = 0; i < count; i++)
        {
            points.Add(new JsonObject
            {
                ["x"] = polyline[i].X,
                ["y"] = polyline[i].Y
            });
        }

        if (points.Count < 3)
            return null;

        return new JsonObject
        {
            ["enabled"] = true,
            ["mode"] = "discrete",
            ["areas"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "room_contain",
                    ["type"] = "contain",
                    ["shape"] = "polygon",
                    ["points"] = points
                }
            }
        };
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

    private string NormalizeAssetPath(string value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;
        return value.Trim().Replace("\\", "/");
    }
}
