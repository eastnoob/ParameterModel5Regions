using StimuliGenerator.Core.Supplemental;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Run41FrameReplayV4;

/// <summary>Project-specific read and pose checks for the original opaque Run41 sampler state.</summary>
public sealed class Run41ReplayValidation : IFixedReplayValidator
{
    private const double PoseTolerance = 0.001;
    private static readonly string[] Actions = { "dx_steps", "dy_steps", "rotation_steps" };
    private static readonly string[] PoseNames = { "group_pose", "variable_initial_pose", "variable_correct_pose" };
    private static readonly string[] PoseFields = { "x", "y", "rotation_deg" };
    private static readonly IReadOnlyDictionary<string, string> ModelFiles = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M01"] = "armchairAndTeatable.3dm",
        ["M03"] = "dining tablle.3dm",
        ["M04"] = "shortBookcase.3dm",
        ["M05"] = "sofaAndTeatable.3dm"
    };

    private readonly string _runId;
    private readonly Dictionary<string, FixedReplayIdentity> _expected;

    /// <summary>Freezes the approved source identities; instance identity (nonce) is checked independently.</summary>
    public Run41ReplayValidation(string sourceRunId, IEnumerable<FixedReplayIdentity> expected)
    {
        _runId = sourceRunId;
        _expected = expected.ToDictionary(x => x.CombinationId, StringComparer.Ordinal);
    }

    /// <summary>Checks identity and parser-safe state before the framework can open the state-valid gate.</summary>
    public FixedReplayCheck ValidateInput(FixedReplayRequest request)
    {
        try
        {
            if (request.Identity.SourceRunId != _runId || !_expected.TryGetValue(request.Identity.CombinationId, out var expected) ||
                !expected.Matches(request.Identity, includeNonce: false))
                throw new InvalidDataException("Run41 request does not match a frozen source row and payload.");
            if (!request.Parameters.TryGetValue("candidate_index", out var candidate) ||
                !int.TryParse(candidate, NumberStyles.None, CultureInfo.InvariantCulture, out var candidateIndex))
                throw new InvalidDataException("Run41 source candidate_index is required for ordinary context restoration.");
            var saved = Read(request.Payload, checkNarrowConsumer: true);
            if (candidateIndex != saved.CandidateIndex)
                throw new InvalidDataException("Run41 candidate context does not match the saved scene.");
            return new FixedReplayCheck(true);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return new FixedReplayCheck(false, ex.Message);
        }
    }

    /// <summary>Checks the replayed sampler values without comparing legacy placement acceptance flags or metadata.</summary>
    public static void RequireMatchingSamplerState(string savedText, string actualText)
    {
        var saved = Read(savedText, checkNarrowConsumer: true);
        var actual = Read(actualText, checkNarrowConsumer: false);
        foreach (var expected in saved.Placements)
        {
            if (!actual.Placements.TryGetValue(expected.Key, out var fresh) || expected.Value.Model != fresh.Model ||
                expected.Value.File != fresh.File || expected.Value.Point != fresh.Point || expected.Value.Angle != fresh.Angle ||
                !expected.Value.Action.SequenceEqual(fresh.Action))
                throw new InvalidDataException("Replay identity, placement angle or action changed at slot " + expected.Key);
            for (int pose = 0; pose < PoseNames.Length; pose++)
                for (int axis = 0; axis < PoseFields.Length; axis++)
                    if (Math.Abs(expected.Value.Poses[pose][axis] - fresh.Poses[pose][axis]) > PoseTolerance + 1e-12)
                        throw new InvalidDataException("Replay changed " + PoseNames[pose] + "." + PoseFields[axis] + " at slot " + expected.Key);
        }
    }

    /// <summary>Parses the exact JSON without formatting it and rejects duplicate keys at all depths.</summary>
    private static Scene Read(string text, bool checkNarrowConsumer)
    {
        using var json = JsonDocument.Parse(text);
        JsonElement root = json.RootElement;
        RequireUniqueKeys(root);
        if (root.GetProperty("schema").GetString() != "parameter_model_scene.v1")
            throw new InvalidDataException("Unsupported Run41 scene_state_json schema.");
        var candidate = Int(root.GetProperty("scene").GetProperty("candidate_index"), "candidate_index");
        var placements = root.GetProperty("placements");
        if (placements.GetArrayLength() != ModelFiles.Count)
            throw new InvalidDataException("Run41 requires four placements.");
        var bySlot = new Dictionary<int, Placement>();
        var models = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in placements.EnumerateArray())
        {
            int slot = Int(item.GetProperty("slot"), "slot");
            int pointIndex = Int(item.GetProperty("point_index"), "point_index");
            string point = item.GetProperty("point_id").GetString();
            string model = item.GetProperty("model_id").GetString();
            string file = item.GetProperty("file_name").GetString();
            if (slot < 1 || slot > 6 || pointIndex != slot || point != "P0" + slot || model == null ||
                !ModelFiles.TryGetValue(model, out var expectedFile) || file != expectedFile || !models.Add(model) || bySlot.ContainsKey(slot))
                throw new InvalidDataException("Invalid Run41 placement identity, file or point mapping.");
            var state = item.GetProperty("variable_state");
            if (state.GetProperty("object").GetString() != "variable_group")
                throw new InvalidDataException("Run41 actions must refer to the variable group.");
            var action = Actions.Select(name => Int(state.GetProperty(name), name)).ToArray();
            var final = item.GetProperty("final_state_json").GetProperty("variable_group");
            if (!Actions.Select(name => Int(final.GetProperty(name), name)).SequenceEqual(action))
                throw new InvalidDataException("Run41 action copy disagrees with variable_state at slot " + slot);
            var angle = Finite(item.GetProperty("angle_deg"));
            if (item.TryGetProperty("angle_slider", out var legacyAngle) &&
                Math.Abs(angle) < 1e-9 && Int(legacyAngle, "angle_slider") > 1)
                throw new InvalidDataException("Run41 saved angle would be replaced by the legacy angle slider.");
            if (checkNarrowConsumer)
            {
                foreach (var key in new[] { "slot", "point_index", "file_name", "model_id", "angle_deg", "variable_state_label" })
                    RequireLegacyToken(item.GetRawText(), key, item.GetProperty(key));
                foreach (var key in Actions)
                    RequireLegacyToken(item.GetRawText(), key, state.GetProperty(key));
            }
            var poses = PoseNames.Select(name => PoseFields.Select(axis => Finite(item.GetProperty(name).GetProperty(axis))).ToArray()).ToArray();
            if (Math.Abs(poses[0][2] - angle) > PoseTolerance || Math.Abs(poses[1][2] - angle) > PoseTolerance ||
                Math.Abs(poses[2][2] - (angle + 45.0 * action[2])) > PoseTolerance)
                throw new InvalidDataException("Run41 pose angle does not match the saved placement/rotation convention.");
            bySlot.Add(slot, new Placement(model, file, point, angle, action, poses));
        }
        return new Scene(candidate, bySlot);
    }

    /// <summary>Checks that the first match in the old narrow string reader really is the intended value.</summary>
    private static void RequireLegacyToken(string item, string field, JsonElement value)
    {
        string key = "\"" + field + "\":";
        int position = item.IndexOf(key, StringComparison.Ordinal);
        string token = value.GetRawText();
        string rest = position < 0 ? "" : item.Substring(position + key.Length).TrimStart();
        if (!rest.StartsWith(token, StringComparison.Ordinal) ||
            !rest.Substring(token.Length).TrimStart().StartsWith(",") && !rest.Substring(token.Length).TrimStart().StartsWith("}"))
            throw new InvalidDataException("The original sampler cannot unambiguously read " + field);
        if (value.ValueKind == JsonValueKind.Number && !Regex.IsMatch(token, @"\A-?[0-9]+(?:\.[0-9]+)?\z"))
            throw new InvalidDataException("The original sampler cannot read the number format for " + field);
        if (value.ValueKind == JsonValueKind.String && token.Contains('\\'))
            throw new InvalidDataException("The original sampler cannot preserve the escape in " + field);
    }

    /// <summary>Disallows repeated properties so structured and legacy readers cannot disagree.</summary>
    private static void RequireUniqueKeys(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in node.EnumerateObject())
            {
                if (!keys.Add(property.Name))
                    throw new InvalidDataException("Repeated Run41 JSON key: " + property.Name);
                RequireUniqueKeys(property.Value);
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
            foreach (var item in node.EnumerateArray()) RequireUniqueKeys(item);
    }

    /// <summary>Accepts only JSON integer tokens, never strings, decimals or exponents.</summary>
    private static int Int(JsonElement value, string field) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int result) &&
            Regex.IsMatch(value.GetRawText(), @"\A-?[0-9]+\z")
            ? result : throw new InvalidDataException("Expected JSON integer: " + field);

    /// <summary>Requires finite JSON number coordinates and angles.</summary>
    private static double Finite(JsonElement value) => value.ValueKind == JsonValueKind.Number &&
        value.TryGetDouble(out double result) && double.IsFinite(result) ? result : throw new InvalidDataException("Expected finite JSON coordinate.");

    private sealed record Placement(string Model, string File, string Point, double Angle, int[] Action, double[][] Poses);
    private sealed record Scene(int CandidateIndex, IReadOnlyDictionary<int, Placement> Placements);
}
