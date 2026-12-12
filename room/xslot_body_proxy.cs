// Grasshopper Script Instance
#region Usings
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.Json;
using Grasshopper;
using Grasshopper.Kernel.Data;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
#endregion

public class Script_Instance : GH_ScriptInstance
{
    const string Mode = "GroupProxyGeometry";

    private void RunScript(object x, ref object GroupProxyGeometry)
    {
        var tree = new DataTree<object>();
        for (int slot = 1; slot <= 6; slot++) tree.EnsurePath(new GH_Path(slot));

        GroupProxyGeometry = tree; // No partial output if preflight fails.
        var text = x == null ? "" : x.ToString();
        if (string.IsNullOrWhiteSpace(text))
        {
            GroupProxyGeometry = tree;
            return;
        }

        JsonDocument parsed;
        try { parsed = JsonDocument.Parse(text); }
        catch
        {
            GroupProxyGeometry = tree;
            return;
        }

        // Geometry uses each part's own world pose. Region axes come from GROUP only.
        var frames = ReadSharedGroupFrames(parsed.RootElement);
        var rhinoDoc = RhinoDoc.ActiveDoc;
        if (rhinoDoc == null)
        {
            GroupProxyGeometry = tree;
            return;
        }

        foreach (var entry in parsed.RootElement.EnumerateArray())
        {
            string pointId = ReadString(entry, "point_id");
            string part = ReadString(entry, "part").ToUpperInvariant();
            string defName = ReadString(entry, "block_definition_name");
            int slot = ReadInt(entry, "point_index");
            if (slot < 1 || slot > 6) slot = ParseSlot(pointId);
            if (slot < 1 || slot > 6 || string.IsNullOrWhiteSpace(defName)) continue;

            bool wantsVariable = Mode == "VariableProxyGeometry" || Mode == "VariableIds";
            bool wantsGroup = Mode == "GroupProxyGeometry" || Mode == "GroupIds";
            bool wantsScene = Mode == "SceneContextGeometry" || Mode == "SceneContextIds";
            if (wantsVariable && part != "VARIABLE") continue;
            if (wantsGroup && part != "GROUP") continue;
            if (!wantsScene && !wantsVariable && !wantsGroup) continue;

            var def = rhinoDoc.InstanceDefinitions.Find(defName);
            if (def == null) continue;

            string sharedFrame = frames[FrameKey(entry)];
            bool idMode = Mode.EndsWith("Ids", StringComparison.OrdinalIgnoreCase);
            if (part == "GROUP" && (wantsGroup || wantsScene))
            {
                int furniture = 0;
                foreach (var unit in CollectTopLevelFurniture(rhinoDoc, def, ReadTransform(entry)))
                {
                    var path = new GH_Path(slot, furniture);
                    for (int i = 0; i < unit.Count; i++)
                    {
                        unit[i].UserDictionary.Set("AFL_SLOT_LOCAL_TO_WORLD", sharedFrame);
                        object value = idMode
                            ? (object)FormatId(pointId, defName, part, furniture, i)
                            : unit[i];
                        tree.Add(value, path);
                    }
                    furniture++;
                }
            }
            else if (part == "VARIABLE" && (wantsVariable || wantsScene))
            {
                var geoms = new List<GeometryBase>();
                CollectBodyProxy(rhinoDoc, def, ReadTransform(entry), false, geoms, new HashSet<int>());
                var path = new GH_Path(slot, 0);
                for (int i = 0; i < geoms.Count; i++)
                {
                    geoms[i].UserDictionary.Set("AFL_SLOT_LOCAL_TO_WORLD", sharedFrame);
                    object value = idMode
                        ? (object)FormatId(pointId, defName, part, 0, i)
                        : geoms[i];
                    tree.Add(value, path);
                }
            }
        }

        GroupProxyGeometry = tree;
    }

    static List<List<GeometryBase>> CollectTopLevelFurniture(RhinoDoc doc, InstanceDefinition def, Transform root)
    {
        var units = new List<List<GeometryBase>>();
        foreach (var obj in def.GetObjects() ?? Array.Empty<RhinoObject>())
        {
            var reference = obj.Geometry as InstanceReferenceGeometry;
            if (reference != null)
            {
                var child = doc.InstanceDefinitions.FindId(reference.ParentIdefId);
                var geoms = new List<GeometryBase>();
                CollectBodyProxy(doc, child, Transform.Multiply(root, reference.Xform), false, geoms, new HashSet<int>());
                if (geoms.Count > 0) units.Add(geoms);
                continue;
            }

            var direct = obj.Geometry == null ? null : obj.Geometry.Duplicate();
            if (direct == null) continue;
            string layer = doc.Layers[obj.Attributes.LayerIndex]?.FullPath ?? "";
            string name = obj.Attributes.Name ?? "";
            bool isProxy = obj.Attributes.GetUserString("Role") == "Proxy" ||
                layer.IndexOf("PROXY::BODY_PROXY", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.Equals("BODY_PROXY", StringComparison.OrdinalIgnoreCase);
            if (!isProxy) continue;
            direct.Transform(root);
            units.Add(new List<GeometryBase> { direct });
        }
        return units;
    }

    static void CollectBodyProxy(RhinoDoc doc, InstanceDefinition def, Transform xform, bool insideBody, List<GeometryBase> geoms, HashSet<int> seen)
    {
        if (def == null || !seen.Add(def.Index)) return;
        foreach (var obj in def.GetObjects() ?? Array.Empty<RhinoObject>())
        {
            string layer = doc.Layers[obj.Attributes.LayerIndex]?.FullPath ?? "";
            string name = obj.Attributes.Name ?? "";
            var reference = obj.Geometry as InstanceReferenceGeometry;
            if (reference != null)
            {
                var child = doc.InstanceDefinitions.FindId(reference.ParentIdefId);
                bool isBody = insideBody ||
                    name.Equals("BODY_PROXY", StringComparison.OrdinalIgnoreCase) ||
                    layer.EndsWith("PROXY::BODY_PROXY", StringComparison.OrdinalIgnoreCase) ||
                    (child?.Name ?? "").StartsWith("BODY_PROXY", StringComparison.OrdinalIgnoreCase);
                CollectBodyProxy(doc, child, Transform.Multiply(xform, reference.Xform), isBody, geoms, new HashSet<int>(seen));
                continue;
            }

            if (!insideBody && layer.IndexOf("PROXY::BODY_PROXY", StringComparison.OrdinalIgnoreCase) < 0 &&
                obj.Attributes.GetUserString("Role") != "Proxy")
                continue;

            var duplicate = obj.Geometry == null ? null : obj.Geometry.Duplicate();
            if (duplicate == null) continue;
            duplicate.Transform(xform);
            geoms.Add(duplicate);
        }
    }

    static string FormatId(string pointId, string definition, string part, int furniture, int item)
    {
        return pointId + "::" + definition + "::" + part + "::furniture=" +
            furniture.ToString() + "::BODY_PROXY::" + item.ToString();
    }

    static string ReadString(JsonElement obj, string key)
    {
        return obj.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.ToString()
            : "";
    }

    static int ReadInt(JsonElement obj, string key)
    {
        return obj.TryGetProperty(key, out var value) && value.TryGetInt32(out int result)
            ? result
            : 0;
    }

    static int ParseSlot(string pointId)
    {
        if (!string.IsNullOrWhiteSpace(pointId) && pointId.Length >= 3 &&
            int.TryParse(pointId.Substring(1), out int result))
            return result;
        return 0;
    }

    static string FrameKey(JsonElement entry)
    {
        int slot = ReadInt(entry, "point_index");
        if (slot < 1 || slot > 6) slot = ParseSlot(ReadString(entry, "point_id"));
        string model = ReadString(entry, "model_id").Trim().ToUpperInvariant();
        if (slot < 1 || slot > 6 || model.Length == 0)
            throw new InvalidOperationException("Proxy context requires a valid slot and model_id.");
        return slot.ToString(CultureInfo.InvariantCulture) + "|" + model;
    }

    static string SerializeFrame(Transform frame)
    {
        return string.Join(",", Enumerable.Range(0, 16).Select(i =>
            frame[i / 4, i % 4].ToString("R", CultureInfo.InvariantCulture)));
    }

    static Dictionary<string, string> ReadSharedGroupFrames(JsonElement entries)
    {
        var frames = new Dictionary<string, string>(StringComparer.Ordinal);
        var slotFrames = new Dictionary<int, string>();
        foreach (var entry in entries.EnumerateArray())
        {
            if (ReadString(entry, "part").ToUpperInvariant() != "GROUP") continue;
            string key = FrameKey(entry), frame = SerializeFrame(ReadTransform(entry));
            int slot = int.Parse(key.Split('|')[0], CultureInfo.InvariantCulture);
            if ((frames.TryGetValue(key, out var prior) && prior != frame) ||
                (slotFrames.TryGetValue(slot, out var slotPrior) && slotPrior != frame))
                throw new InvalidOperationException("Conflicting GROUP frame for " + key);
            frames[key] = frame;
            slotFrames[slot] = frame;
        }
        foreach (var entry in entries.EnumerateArray())
        {
            string part = ReadString(entry, "part").ToUpperInvariant();
            if (part != "GROUP" && part != "VARIABLE") continue;
            string key = FrameKey(entry);
            if (!frames.ContainsKey(key))
                throw new InvalidOperationException("Missing GROUP frame for " + key);
            ReadTransform(entry); // Validate own pose before any geometry is emitted.
        }
        return frames;
    }

    static Transform ReadTransform(JsonElement entry)
    {
        if (!entry.TryGetProperty("final_transform", out var array) || array.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("Missing final_transform.");
        var values = array.EnumerateArray().Select(value => value.GetDouble()).ToArray();
        if (values.Length != 16 || values.Any(v => !double.IsFinite(v)))
            throw new InvalidOperationException("final_transform requires 16 finite values.");
        var transform = Transform.Identity;
        for (int i = 0; i < 16; i++) transform[i / 4, i % 4] = values[i];
        if (!transform.IsValid || !transform.IsAffine || !transform.TryGetInverse(out var inverse) || !inverse.IsValid)
            throw new InvalidOperationException("final_transform must be valid, affine and invertible.");
        return transform;
    }
}
