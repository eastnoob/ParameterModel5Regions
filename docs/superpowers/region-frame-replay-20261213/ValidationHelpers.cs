using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using StimuliGenerator.Core.Runner;
using StimuliGenerator.Core.Storage;
using StimuliGenerator.Core.Supplemental;
namespace Run41FrameReplayV4;
public sealed partial class AuditResults
{
        /// <summary>Records the Analyzer inputs during the same valid solve that will issue a receipt.</summary>
        private string CaptureLiveInputs(FixedReplayIdentity identity, string original, string context)
        {
            using var scene = JsonDocument.Parse(original);
            using var blocks = JsonDocument.Parse(context);
            var slots = scene.RootElement.GetProperty("placements").EnumerateArray().Select(placement =>
            {
                string point = placement.GetProperty("point_id").GetString();
                string model = placement.GetProperty("model_id").GetString();
                int slot = placement.GetProperty("slot").GetInt32();
                var nodes = _slots[point];
                foreach (var node in nodes)
                    if (node.Locked || node.Phase != GH_SolutionPhase.Computed || node.RunCount <= 0)
                        throw new InvalidDataException("Native calculator did not execute: " + node.NickName);

                // The native cue tree is shared across slots; Analyzer takes the point branch for its target.
                var allCues = CaptureGeometry(nodes[0].Params.Input.Single(p => p.Name == "AsymmetricCueGeometry"));
                int pointIndex = placement.GetProperty("point_index").GetInt32();
                var cue = allCues.Where(g => g.Path.Length == 4 && g.Path[0] == pointIndex ||
                    g.Path.Length == 5 && g.Path[1] == pointIndex).ToArray();
                var names = new[] { $"{model}::GROUP", $"{model}::VARIABLE" };
                var instances = names.Select(name => ContextInstances(context).Single(obj => obj.Name == $"IPE::PREVIEW::S{slot:00}::{name}")).ToArray();
                // The resolver consumes the serialized matrix. It was checked against the live instance
                // above; keep both world variants because even a rounding-only change can alter a CRC.
                var serialized = blocks.RootElement.EnumerateArray().Single(entry =>
                    entry.GetProperty("point_id").GetString() == point && entry.GetProperty("part").GetString() == "VARIABLE");
                var serializedMatrix = Transform.Identity;
                int index = 0;
                foreach (var value in serialized.GetProperty("final_transform").EnumerateArray())
                {
                    serializedMatrix[index / 4, index % 4] = value.GetDouble();
                    index++;
                }
                var children = new List<BlockLeaf>();
                WalkDefinition(instances[1].InstanceDefinition, instances[1].InstanceXform, serializedMatrix,
                    new List<BlockStep>(), new HashSet<int>(), children);
                int expectedCueCount = model switch { "M01" => 4, "M03" or "M04" => 2, "M05" => 0, _ => -1 };
                if (expectedCueCount != children.Count || cue.Length != children.Count ||
                    !cue.Select(g => g.Geometry.Crc).OrderBy(crc => crc).SequenceEqual(children.Select(g => g.ResolverWorld.Crc).OrderBy(crc => crc)))
                    throw new InvalidDataException($"Cue source and Analyzer input differ on {point}/{model}: " +
                        JsonSerializer.Serialize(new { cue, source = children.Select(g => new { g.Id, g.ResolverWorld, g.InstanceWorld }) }));

                RequireBodyProxyOracle(context, point, nodes);
                var emitted = CaptureGeometry(nodes[1].Params.Output.Single(p => p.Name == "RelationGeometry"));
                var consumed = CaptureGeometry(nodes[2].Params.Input.Single(p => p.Name == "RelationGeometry"));
                if (!emitted.Select(g => g.Geometry.Crc).OrderBy(crc => crc).SequenceEqual(consumed.Select(g => g.Geometry.Crc).OrderBy(crc => crc)))
                    throw new InvalidDataException("Region generator output differs from visibility input on " + point);
                return new
                {
                    point, model, slot, cue, children, emitted, consumed,
                    instances = instances.Select(instance => new
                    {
                        instance.Name, instance.Id, definition = instance.InstanceDefinition.Name, matrix = Matrix(instance.InstanceXform)
                    }).ToArray(),
                    nodes = nodes.Select(node => new
                    {
                        node.InstanceGuid, node.NickName, node.RunCount,
                        inputs = node.Params.Input.Select(param => new
                        {
                            param.Name, param.VolatileDataCount,
                            sources = param.Sources.Select(source => source.InstanceGuid).ToArray(),
                            geometry = CaptureGeometry(param)
                        }).ToArray()
                    }).ToArray()
                };
            }).ToArray();
            return JsonSerializer.Serialize(new
            {
                schema = "run41.live-inputs.v1", identity, units = _room.ModelUnitSystem.ToString(),
                absoluteTolerance = _room.ModelAbsoluteTolerance, angleToleranceRadians = _room.ModelAngleToleranceRadians, slots
            });
        }

        /// <summary>Expands native VARIABLE definitions from the actual instance matrix without modifying source geometry.</summary>
        private void WalkDefinition(InstanceDefinition definition, Transform instanceWorld, Transform resolverWorld,
            List<BlockStep> chain, HashSet<int> stack, List<BlockLeaf> leaves)
        {
            if (!stack.Add(definition.Index)) throw new InvalidDataException("Cyclic block definition " + definition.Name);
            foreach (var obj in definition.GetObjects())
            {
                if (obj is InstanceObject instance)
                {
                    var child = instance.InstanceDefinition;
                    chain.Add(new BlockStep(instance.Id, child.Name, Matrix(instance.InstanceXform)));
                    WalkDefinition(child, instanceWorld * instance.InstanceXform, resolverWorld * instance.InstanceXform, chain, stack, leaves);
                    chain.RemoveAt(chain.Count - 1);
                    continue;
                }
                string layer = _room.Layers[obj.Attributes.LayerIndex]?.FullPath;
                if (layer == null || !layer.EndsWith("PROXY::ASYMMETRY", StringComparison.OrdinalIgnoreCase)) continue;
                using var native = obj.Geometry.Duplicate();
                using var resolver = obj.Geometry.Duplicate();
                if (!native.Transform(instanceWorld) || !resolver.Transform(resolverWorld))
                    throw new InvalidDataException("Could not transform cue source " + obj.Id);
                leaves.Add(new BlockLeaf(obj.Id, layer, chain.ToArray(), Matrix(instanceWorld), Matrix(resolverWorld),
                    Describe(obj.Geometry), Describe(native), Describe(resolver)));
            }
            stack.Remove(definition.Index);
        }

        /// <summary>Fingerprints geometry at each actual connected GH branch and item.</summary>
        private static GeometryItem[] CaptureGeometry(IGH_Param parameter)
        {
            var tree = parameter.VolatileData;
            var result = new List<GeometryItem>();
            foreach (var path in tree.Paths)
            {
                var branch = tree.get_Branch(path);
                for (int index = 0; index < branch.Count; index++)
                    if (branch[index] is IGH_GeometricGoo goo && goo.ScriptVariable() is GeometryBase geometry)
                        result.Add(new GeometryItem(path.Indices, index, Describe(geometry)));
            }
            return result.ToArray();
        }

        /// <summary>Keeps the full CRC and physical bounding points in model coordinates.</summary>
        private static GeometryStamp Describe(GeometryBase geometry)
        {
            var bounds = geometry.GetBoundingBox(true);
            if (!bounds.IsValid) throw new InvalidDataException("Invalid geometry bounds on " + geometry.GetType().Name);
            using var physical = geometry.Duplicate();
            physical.UserDictionary.Remove("AFL_SLOT_LOCAL_TO_WORLD");
            return new GeometryStamp(geometry.GetType().Name, physical.DataCRC(0),
                new[] { bounds.Min.X, bounds.Min.Y, bounds.Min.Z }, new[] { bounds.Max.X, bounds.Max.Y, bounds.Max.Z });
        }

        /// <summary>Preserves every affine matrix entry for independent comparison.</summary>
        private static double[] Matrix(Transform transform) => Enumerable.Range(0, 16).Select(i => transform[i / 4, i % 4]).ToArray();

        private sealed record GeometryStamp(string Type, uint Crc, double[] Min, double[] Max);
        private sealed record GeometryItem(int[] Path, int Index, GeometryStamp Geometry);
        private sealed record BlockStep(Guid InstanceId, string Definition, double[] LocalMatrix);
        private sealed record BlockLeaf(Guid Id, string Layer, BlockStep[] Chain, double[] InstanceWorldMatrix,
            double[] ResolverWorldMatrix, GeometryStamp Local, GeometryStamp InstanceWorld, GeometryStamp ResolverWorld);

        /// <summary>Preserves all native slot-package branches in one receipt for the current scene.</summary>
        private static string PackSlotTrees(IGH_DataAccess data)
        {
            var packs = new List<object>();
            for (int slot = 0; slot < 6; slot++)
            {
                if (!data.GetDataTree(10 + slot, out GH_Structure<GH_String> tree) || tree.IsEmpty)
                    throw new InvalidDataException($"Missing XSlot analysis pack for P{slot + 1:00}.");
                var fragments = new List<object>();
                for (int branchIndex = 0; branchIndex < tree.PathCount; branchIndex++)
                {
                    var path = tree.Paths[branchIndex].Indices;
                    var branch = tree.Branches[branchIndex];
                    for (int item = 0; item < branch.Count; item++)
                    {
                        using var json = JsonDocument.Parse(branch[item]?.Value ?? "");
                        if (json.RootElement.GetProperty("schema").GetString() != "xslot.analysis_pack.v2")
                            throw new InvalidDataException($"Unexpected pack schema at P{slot + 1:00}.");
                        fragments.Add(new { path, item, analysis = json.RootElement.Clone() });
                    }
                }
                if (fragments.Count == 0)
                    throw new InvalidDataException($"Missing XSlot branch values for P{slot + 1:00}.");
                packs.Add(new { point_id = $"P{slot + 1:00}", fragments });
            }
            return JsonSerializer.Serialize(packs);
        }

        /// <summary>Checks current in-memory room instances and verifies the variable pose and rotation against saved actions.</summary>
        private void RequireMatchingInstances(string original, string context)
        {
            using var blocks = JsonDocument.Parse(context);
            using var scene = JsonDocument.Parse(original);
            var entries = blocks.RootElement.EnumerateArray().ToArray();
            var instances = ContextInstances(context);
            if (entries.Length != 8 || instances.Length != 8)
                throw new InvalidDataException("The sampler did not leave four groups and four variable instances in the copied room.");
            foreach (var p in scene.RootElement.GetProperty("placements").EnumerateArray())
            {
                string model = p.GetProperty("model_id").GetString();
                string point = p.GetProperty("point_id").GetString();
                int slot = p.GetProperty("slot").GetInt32();
                Transform Find(string part)
                {
                    string definition = "IPE::" + model + "::" + part;
                    string name = $"IPE::PREVIEW::S{slot:00}::{model}::{part}";
                    var instance = instances.Single(obj => obj.Name == name);
                    var info = entries.Single(item => item.GetProperty("model_id").GetString() == model &&
                        item.GetProperty("point_id").GetString() == point && item.GetProperty("part").GetString() == part);
                    if (instance.InstanceDefinition.Name != definition || info.GetProperty("block_definition_name").GetString() != definition)
                        throw new InvalidDataException("Replay definition mismatch at " + name);
                    var numbers = info.GetProperty("final_transform").EnumerateArray().Select(value => value.GetDouble()).ToArray();
                    var x = instance.InstanceXform;
                    if (!x.IsValid || numbers.Length != 16)
                        throw new InvalidDataException("Invalid recorded instance matrix at " + name);
                    for (int r = 0; r < 4; r++)
                        for (int c = 0; c < 4; c++)
                            Close(x[r,c], numbers[4*r+c], c == 3 && r < 3 ? 1e-6 : 1e-12, name);
                    return x;
                }
                Transform group = Find("GROUP"), variable = Find("VARIABLE");
                if (!group.TryGetInverse(out var inverse)) throw new InvalidDataException("Group matrix cannot be inverted.");
                var angle = p.GetProperty("angle_deg").GetDouble();
                var action = p.GetProperty("variable_state");
                var expectedRot = Transform.Rotation(RhinoMath.ToRadians(angle - 45 * action.GetProperty("rotation_steps").GetInt32()),
                    Vector3d.ZAxis, Point3d.Origin);
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                        Close(variable[r,c], expectedRot[r,c], 1e-12, model + " variable orientation");
                Point3d ParsePose(string key)
                {
                    var pose = p.GetProperty(key);
                    return new Point3d(pose.GetProperty("x").GetDouble(), pose.GetProperty("y").GetDouble(), 0);
                }
                var initial = ParsePose("variable_initial_pose");
                var center = initial;
                center.Transform(inverse);
                var y = ParsePose("variable_correct_pose");
                center.Transform(variable);
                Close(center.X, y.X, 0.001, model + " variable center X");
                Close(center.Y, y.Y, 0.001, model + " variable center Y");
                var movement = new Vector3d(500 * action.GetProperty("dx_steps").GetInt32(),
                    500 * action.GetProperty("dy_steps").GetInt32(), 0);
                movement.Transform(group);
                Close(initial.X + movement.X, y.X, 0.001, model + " saved translation X");
                Close(initial.Y + movement.Y, y.Y, 0.001, model + " saved translation Y");
            }
        }

        /// <summary>Uses the loaded Analyzer's own camera resolver on the viewport attached to the native graph.</summary>
        private string RequireMatchingCamera(object goo)
        {
            var assembly = _slots.Values.First()[0].GetType().Assembly;
            var resolver = assembly.GetType("AnalyzerForFurnitureLayout.RelationAnalysis.Core.Gh.GhCameraFrameResolver", true);
            object[] args = { goo, null, null };
            if (!(bool)resolver.GetMethod("TryResolve").Invoke(null, args))
                throw new InvalidDataException("Live Analyzer did not resolve the p06 camera: " + args[2]);
            object frame = args[1];
            object Get(object obj, string name) => obj.GetType().GetProperty(name).GetValue(obj);
            double[] Triple(string name)
            {
                var value = Get(frame, name);
                return new[] { (double)Get(value, "X"), (double)Get(value, "Y"), (double)Get(value, "Z") };
            }
            double Number(string name) => Convert.ToDouble(Get(frame, name), CultureInfo.InvariantCulture);
            foreach (var (field, expected) in new[] { ("ViewPoint", new double[] { -7000, 1000, 1680 }),
                ("Forward", new double[] { 0, 1, 0 }), ("Right", new double[] { -1, 0, 0 }), ("Up", new double[] { 0, 0, 1 }) })
                for (int i = 0; i < 3; i++) Close(Triple(field)[i], expected[i], 1e-12, "camera " + field);
            foreach (var (field, expected) in new[] { ("NearPlane", 50.0), ("FarPlane", 1680.0), ("FovH", 39.6),
                ("FovV", 22.9), ("ImagePixelsV", 1080.0) })
                Close(Number(field), expected, 1e-12, "camera " + field);
            return JsonSerializer.Serialize(new
            {
                eye = Triple("ViewPoint"), forward = Triple("Forward"), right = Triple("Right"), up = Triple("Up"),
                fovH = Number("FovH"), fovV = Number("FovV"), near = Number("NearPlane"), far = Number("FarPlane"),
                pixelsV = Number("ImagePixelsV"), units = "mm"
            });
        }

        private static void WriteTree(IGH_DataAccess data, int output, IEnumerable<string> values)
        {
            var tree = new GH_Structure<GH_String>();
            tree.AppendRange(values.Select(value => new GH_String(value)), new GH_Path(0));
            data.SetDataTree(output, tree);
        }

        private static void Close(double actual, double expected, double tolerance, string field)
        {
            if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance)
                throw new InvalidDataException(field + " differs: " + actual.ToString("R", CultureInfo.InvariantCulture) +
                    " versus " + expected.ToString("R", CultureInfo.InvariantCulture));
        }
    private sealed record ContextInstance(string Name, InstanceDefinition InstanceDefinition, Transform InstanceXform, string Id);
    private ContextInstance[] ContextInstances(string context)
    {
        using var blocks=JsonDocument.Parse(context);
        return blocks.RootElement.EnumerateArray().Select(b=>
        {
            var matrix=Transform.Identity;int i=0;foreach(var n in b.GetProperty("final_transform").EnumerateArray()){matrix[i/4,i%4]=n.GetDouble();i++;}
            if(i!=16||!matrix.IsValid)throw new InvalidDataException("Invalid native context matrix.");
            string definition=b.GetProperty("block_definition_name").GetString();
            var idef=_room.InstanceDefinitions.Find(definition)??throw new InvalidDataException("Missing embedded definition "+definition);
            string name=$"IPE::PREVIEW::S{b.GetProperty("point_index").GetInt32():00}::{b.GetProperty("model_id").GetString()}::{b.GetProperty("part").GetString()}";
            return new ContextInstance(name,idef,matrix,"unbaked-context");
        }).ToArray();
    }
    /// <summary>Independently expands frozen proxy leaves and compares exact geometry CRCs with current connected native inputs.</summary>
    private void RequireBodyProxyOracle(string context,string point,GH_Component[] nodes)
    {
        using var blocks=JsonDocument.Parse(context);
        var all=new List<GeometryStamp>();var variable=new List<GeometryStamp>();var group=new List<GeometryStamp>();
        void Walk(InstanceDefinition def,Transform xf,List<GeometryStamp> target,HashSet<int> stack,bool inside=false)
        {
            if(!stack.Add(def.Index))throw new InvalidDataException("Proxy definition cycle.");
            inside=inside||def.Name.EndsWith("BODY_PROXY",StringComparison.OrdinalIgnoreCase);
            foreach(var obj in def.GetObjects())
                if(obj is InstanceObject inst)Walk(inst.InstanceDefinition,xf*inst.InstanceXform,target,stack,inside);
                else if(inside||(_room.Layers[obj.Attributes.LayerIndex]?.FullPath??"").EndsWith("PROXY::BODY_PROXY",StringComparison.OrdinalIgnoreCase))
                {using var geometry=obj.Geometry.Duplicate();if(!geometry.Transform(xf))throw new InvalidDataException("Could not transform BODY_PROXY.");target.Add(Describe(geometry));}
            stack.Remove(def.Index);
        }
        foreach(var entry in blocks.RootElement.EnumerateArray())
        {
            var xf=Transform.Identity;int i=0;foreach(var n in entry.GetProperty("final_transform").EnumerateArray()){xf[i/4,i%4]=n.GetDouble();i++;}
            var expected=new List<GeometryStamp>();Walk(_room.InstanceDefinitions.Find(entry.GetProperty("block_definition_name").GetString()),xf,expected,new HashSet<int>());
            all.AddRange(expected);
            if(entry.GetProperty("point_id").GetString()==point)(entry.GetProperty("part").GetString()=="VARIABLE"?variable:group).AddRange(expected);
        }
        void Require(string field,List<GeometryStamp> expected,IGH_Param actual)
        {
            var observed=CaptureGeometry(actual);
            if(expected.Count==0||!expected.Select(g=>g.Crc).OrderBy(c=>c).SequenceEqual(observed.Select(g=>g.Geometry.Crc).OrderBy(c=>c)))
                throw new InvalidDataException($"Frozen BODY_PROXY differs from live {point}/{field}: expected {expected.Count}, actual {observed.Length}.");
        }
        // Validate the shared GROUP frame independently of physical BODY_PROXY CRC.
        var groupEntry=blocks.RootElement.EnumerateArray().Single(e=>e.GetProperty("point_id").GetString()==point && e.GetProperty("part").GetString()=="GROUP");
        var expectedFrame=groupEntry.GetProperty("final_transform").EnumerateArray().Select(v=>v.GetDouble()).ToArray();
        foreach(string field in new[]{"KeyProxyGeometry","OtherProxyGeometry"})
        {
            var input=nodes[1].Params.Input.Single(p=>p.Name==field);
            foreach(var goo in input.VolatileData.AllData(true).OfType<IGH_GeometricGoo>())
            {
                if(goo.ScriptVariable() is not GeometryBase geometry || !geometry.UserDictionary.ContainsKey("AFL_SLOT_LOCAL_TO_WORLD"))
                    throw new InvalidDataException("Missing shared GROUP frame on "+point+"/"+field);
                var frame=geometry.UserDictionary.GetString("AFL_SLOT_LOCAL_TO_WORLD").Split(',').Select(v=>double.Parse(v,CultureInfo.InvariantCulture)).ToArray();
                if(!frame.SequenceEqual(expectedFrame))throw new InvalidDataException("Wrong shared GROUP frame on "+point+"/"+field);
            }
        }
        Require("KeyProxyGeometry",variable,nodes[1].Params.Input.Single(p=>p.Name=="KeyProxyGeometry"));
        Require("OtherProxyGeometry",group,nodes[1].Params.Input.Single(p=>p.Name=="OtherProxyGeometry"));
        Require("SceneContextGeometry",all,nodes[2].Params.Input.Single(p=>p.Name=="SceneContextGeometry"));
    }

}
