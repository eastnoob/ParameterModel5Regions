using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using Rhino;
using InstanceDefinition=Rhino.DocObjects.InstanceDefinition;
using Rhino.Geometry;
using StimuliGenerator;
using StimuliGenerator.Core.Runner;
using StimuliGenerator.Core.Storage;
using StimuliGenerator.Core.Supplemental;
namespace Run41FrameReplayV4;

/// <summary>Task-local wiring and audit adapter. SG Runner alone controls row execution and persistence.</summary>
public static class RerunHost
{
    public const string Root="C:/Users/tianf/source/repos/StimuliGenerator/artifacts/run41-region-frame-rerun-20261212";
    public const string Source="D:/PROJECTS/web/LayoutTask/LayoutTask_Player/analysis/run41-replay-cue-repair-20261121/02-replay-validation-20261121/inputs/source-copy.sqlite";
    public const string SourceRun="parameter_room260813_p06_2592_v1";
    static GH_Document Doc;
    static StimuliGeneratorRunnerComponent Runner;
    static StimuliGeneratorReplayBindingComponent Bind;
    static Param_Integer Rows;
    static AuditResults Audit;
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    public static string TaskName=>((Param_String)Bind.Params.Input[6]).PersistentData.AllData(true).Single().ToString();
    static void Add(IGH_DocumentObject obj,float x,float y){obj.CreateAttributes();obj.Attributes.Pivot=new PointF(x,y);Doc.AddObject(obj,false);}
    static void Wire(GH_Component target,int index,IGH_Param source){target.Params.Input[index].RemoveAllSources();target.Params.Input[index].AddSource(source);}
    static void Text(GH_Component target,int index,string value){var p=(Param_String)target.Params.Input[index];p.RemoveAllSources();p.PersistentData.Clear();p.PersistentData.Append(new GH_String(value));p.ExpireSolution(false);}

    /// <summary>Loads only the working copy, disables original writers and installs current generic task wiring.</summary>
    public static string PrepareFromLoaded(uint serial,GH_Document loaded){Doc=loaded;return Prepare(serial);}
    public static string Prepare(uint serial)
    {
        if(System.Diagnostics.Process.GetCurrentProcess().Id!=29812)throw new InvalidDataException("Wrong dedicated process.");
        var room=RhinoDoc.FromRuntimeSerialNumber(serial);
        if(room==null||!room.Path.Replace('\\','/').Equals(Root+"/working/Run41-room-pilot.3dm",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Wrong working model.");
        GH_Document.EnableSolutions=false;
        if(Doc==null)throw new InvalidDataException("Use inspected native document; no implicit archive reopening.");
        var missing=Doc.Objects.OfType<GH_Component>().Where(c=>c.GetType().Name=="GH_PlaceholderComponent").ToArray();
        var permitted=new[]{Guid.Parse("d785423b-a9c9-4ad0-85ba-405c6b002254"),Guid.Parse("b88e2972-fff8-4eb5-bcad-26c0d096aaf9")};
        if(missing.Length!=2||missing.Any(c=>!permitted.Contains(c.ComponentGuid)))throw new InvalidDataException("Unexpected missing native component.");
        // Only historical execution adapters are absent; native scientific components remain intact.
        foreach(var c in missing)Doc.RemoveObject(c,false);
        Doc.FilePath=Root+"/working/Run41-region-hull-rerun.gh";
        foreach(var c in Doc.Objects.OfType<GH_Component>().Where(c=>c.GetType().Assembly.GetName().Name=="StimuliGenerator"))c.Locked=true;
        GH_Component Node(string id)=>Doc.FindObject(Guid.Parse(id),false) as GH_Component??throw new InvalidDataException("Missing node "+id);
        foreach(var id in new[]{"190b0ce7-3753-463f-b231-2aebc62ebbb4","30b0b628-2af1-49b6-98cf-0b3a6369f85c","cc2a0fba-264c-43a6-892e-331bfd10b81c","05cf22ea-832c-44dc-8580-3bd538dc250d"})Node(id).Locked=true;
        var sampler=Node("11ecbfd6-4629-48dd-8187-7aac7b19262e");
        var camera=Node("5b4c0df6-b00b-4b68-a657-64e7a52369e9");
        var features=Node("b76570c3-e12c-4c86-b9b2-d68573d233e2");
        var regions=Node("5ad06850-bb5b-42ee-8126-371e3aef1e7a");
        if(camera.GetType().Module.ModuleVersionId!=Guid.Parse("4163ed6f-4314-416f-ad14-10bc946da767"))throw new InvalidDataException("Unexpected Analyzer.");
        var slots=Enumerable.Range(1,6).ToDictionary(i=>$"P{i:00}",i=>new[]{"VarFeature","Region","RegionVisibility"}.Select(s=>Doc.Objects.OfType<GH_Component>().Single(c=>!c.Locked&&c.NickName==$"XSlotPerSlot::P{i:00}::{s}")).ToArray());
        foreach(var nodes in slots.Values)nodes[0].GetType().GetProperty("ExpectedUnannotatedCueModels").SetValue(nodes[0],new[]{"M05"});
        var packs=Doc.Objects.OfType<GH_Component>().Where(c=>c.NickName.StartsWith("XSlotPerSlot::P")&&c.NickName.EndsWith("::Pack")).OrderBy(c=>c.NickName).ToArray();
        if(packs.Length!=6)throw new InvalidDataException("Expected six native packs.");
        using var inventory=JsonDocument.Parse(File.ReadAllText("D:/PROJECTS/Data Analysis/arePictureEnough/audit/rotation-asymmetric-cue-full-area-20261125/REPLAY_INPUT_AUDIT.json"));
        var ids=inventory.RootElement.GetProperty("scenes").EnumerateArray().Select(s=>s.GetProperty("scene_id").GetString()).ToArray();
        var frozen=new SqliteStimulusRecordReader(Source,true).ReadFixedRows(ids).Select(r=>FixedReplayRequest.Create(r,"Metrics","scene_state_json",Guid.NewGuid())).ToArray();
        foreach(var row in frozen){var expected=inventory.RootElement.GetProperty("scenes").EnumerateArray().Single(s=>s.GetProperty("scene_id").GetString()==row.Identity.CombinationId);if(expected.GetProperty("row_index").GetInt32()!=row.Identity.SourceRowIndex||expected.GetProperty("scene_json_sha256").GetString()!=row.Identity.PayloadSha256)throw new InvalidDataException("Frozen source mismatch.");}
        var payload=new Param_String{NickName="Recorded scene payload"};
        var saved=new GH_BooleanToggle{NickName="Use recorded state",Value=false};
        var gate=new GH_BooleanToggle{NickName="Runner managed row gate",Value=false};
        Audit=new AuditResults(room,frozen,slots);
        Runner=new StimuliGeneratorRunnerComponent{NickName="Run41 region hull rerun"};
        Bind=new StimuliGeneratorReplayBindingComponent();
        Rows=new Param_Integer{NickName="Frozen source Rows"};Rows.PersistentData.Append(new GH_Integer(94));
        var file=new Param_String{NickName="Frozen SQLite File"};file.PersistentData.Append(new GH_String(Source));
        IGH_DocumentObject[] added={payload,saved,gate,Audit,Runner,Bind,Rows,file};
        for(int i=0;i<added.Length;i++)Add(added[i],4900+300*(i/4),-1300+150*(i%4));
        Wire(sampler,17,saved);Wire(sampler,18,payload);Wire(sampler,24,gate);
        Wire(Audit,0,saved);Wire(Audit,1,payload);Wire(Audit,2,gate);Wire(Audit,3,sampler.Params.Output[3]);Wire(Audit,4,sampler.Params.Output[4]);Wire(Audit,5,sampler.Params.Output[5]);Wire(Audit,6,sampler.Params.Output[6]);Wire(Audit,7,camera.Params.Output[0]);Wire(Audit,8,features.Params.Output[1]);Wire(Audit,9,regions.Params.Output[1]);
        for(int i=0;i<6;i++)Wire(Audit,10+i,packs[i].Params.Output[0]);
        Wire(Bind,0,payload);Wire(Bind,1,saved);Wire(Bind,2,gate);Wire(Bind,3,file);Wire(Bind,4,Rows);
        Text(Bind,6,"pilot-row94");Text(Bind,7,SourceRun);
        ((Param_Boolean)Bind.Params.Input[5]).PersistentData.Append(new GH_Boolean(true));
        Bind.Configure(new ReplayStateBinding{Key="scene_state_json",Map="Metrics",ConsumerId=Audit.InstanceGuid,RecordSourceId=Audit.Params.Output[0].InstanceGuid,FeedbackOutput=0,Comparison="Json",Format="json"});
        Wire(Runner,22,Bind.Params.Output[0]);
        var candidate=(GH_NumberSlider)Doc.FindObject(Guid.Parse("27101c2b-0ed0-424a-b302-0d88892481a1"),false);candidate.NickName="candidate_index";Wire(Runner,2,candidate);
        foreach(var output in Audit.Params.Output)Runner.Params.Input[4].AddSource(output);
        Text(Runner,1,"run41-region-frame-rerun-20261212");Text(Runner,7,Root+"/outputs");
        ((Param_Integer)Runner.Params.Input[12]).PersistentData.Clear();((Param_Integer)Runner.Params.Input[12]).PersistentData.Append(new GH_Integer(1920));
        ((Param_Integer)Runner.Params.Input[13]).PersistentData.Clear();((Param_Integer)Runner.Params.Input[13]).PersistentData.Append(new GH_Integer(1080));
        ((Param_Boolean)Runner.Params.Input[20]).PersistentData.Clear();((Param_Boolean)Runner.Params.Input[20]).PersistentData.Append(new GH_Boolean(true));
        Runner.ConfigureReplayBindings(new ReplayGraphBinding{ParameterKeys=new(){{candidate.InstanceGuid,"candidate_index"}}});
        Instances.DocumentServer.AddDocument(Doc);Instances.ActiveCanvas.Document=Doc;
        Doc.Enabled=true;GH_Document.EnableSolutions=true;Doc.NewSolution(false);
        return Report();
    }
    /// <summary>Starts through the installed Runner button handler, preserving its normal solver lifecycle.</summary>
    public static string Run(){typeof(StimuliGeneratorRunnerComponent).GetMethod("HandleRunButtonClick",Private).Invoke(Runner,null);return Report();}
    public static string Report()=>JsonSerializer.Serialize(new{outputs=Runner?.Params.Output.Select((p,i)=>new{i,p.Name,values=p.VolatileData.AllData(true).Select(v=>v?.ToString()).ToArray()}),auditError=Audit?.LastError,examined=Audit?.Examined,errors=Doc?.Objects.OfType<GH_Component>().SelectMany(c=>c.RuntimeMessages(GH_RuntimeMessageLevel.Error).Select(e=>c.NickName+": "+e)).Take(25).ToArray()});
    /// <summary>Changes selection only after the preceding Runner has released its document lease.</summary>
    public static string Select(string name,int[] rows)
    {
        typeof(StimuliGeneratorRunnerComponent).GetMethod("StopGenericReplay",Private).Invoke(Runner,null);
        Rows.PersistentData.Clear();foreach(int row in rows)Rows.PersistentData.Append(new GH_Integer(row));Rows.ExpireSolution(false);
        Text(Bind,6,name);Bind.ExpireSolution(false);Runner.ExpireSolution(false);Doc.NewSolution(false);return Report();
    }
    public static string Pause(){typeof(StimuliGeneratorRunnerComponent).GetMethod("TogglePauseOrResume",Private).Invoke(Runner,null);return Report();}

    /// <summary>Upgrades only this task adapter and presentation wiring; all native scientific nodes and settings are reused.</summary>
    public static string Upgrade(uint serial,GH_Document loaded,string newTaskName)
    {
        // Fail before wiring or solving when a saved task name could reuse prior outputs.
        if(string.IsNullOrWhiteSpace(newTaskName)||newTaskName.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
           newTaskName=="."||newTaskName==".."||Directory.Exists(Path.Combine(Root,"outputs",newTaskName))||
           Directory.Exists(Path.Combine(Root,"snapshots",newTaskName)))
            throw new InvalidDataException("Supply a new unused replay task name.");
        Doc=loaded;GH_Document.EnableSolutions=false;
        var room=RhinoDoc.FromRuntimeSerialNumber(serial);
        if(System.Diagnostics.Process.GetCurrentProcess().Id!=29812||room==null)throw new InvalidDataException("Wrong task host.");
        Runner=Doc.Objects.OfType<StimuliGeneratorRunnerComponent>().Single(c=>!c.Locked && c.NickName=="Run41 region hull rerun");
        Bind=Doc.Objects.OfType<StimuliGeneratorReplayBindingComponent>().Single();
        Rows=(Param_Integer)Bind.Params.Input[4].Sources.Single();
        var old=Doc.Objects.OfType<GH_Component>().Single(c=>c.GetType().Name=="AuditResults" || c.ComponentGuid==Guid.Parse("23db233e-0d07-46c8-9ccb-b050c4d6c593"));
        var sources=old.Params.Input.Select(p=>p.Sources.ToArray()).ToArray();
        using var inventory=JsonDocument.Parse(File.ReadAllText("D:/PROJECTS/Data Analysis/arePictureEnough/audit/rotation-asymmetric-cue-full-area-20261125/REPLAY_INPUT_AUDIT.json"));
        var ids=inventory.RootElement.GetProperty("scenes").EnumerateArray().Select(s=>s.GetProperty("scene_id").GetString()).ToArray();
        var frozen=new SqliteStimulusRecordReader(Source,true).ReadFixedRows(ids).Select(r=>FixedReplayRequest.Create(r,"Metrics","scene_state_json",Guid.NewGuid())).ToArray();
        var slots=Enumerable.Range(1,6).ToDictionary(i=>$"P{i:00}",i=>new[]{"VarFeature","Region","RegionVisibility"}.Select(s=>Doc.Objects.OfType<GH_Component>().Single(c=>!c.Locked&&c.NickName==$"XSlotPerSlot::P{i:00}::{s}")).ToArray());
        // This setting is runtime-only in the frozen Analyzer; restore it after archive reopening.
        foreach(var nodes in slots.Values)
            nodes[0].GetType().GetProperty("ExpectedUnannotatedCueModels").SetValue(nodes[0],new[]{"M05"});
        typeof(StimuliGeneratorRunnerComponent).GetMethod("StopGenericReplay",Private).Invoke(Runner,null);
        Runner.Params.Input[4].RemoveAllSources();Doc.RemoveObject(old,false);
        Audit=new AuditResults(room,frozen,slots);Add(Audit,4900,-850);
        for(int i=0;i<sources.Length;i++)foreach(var source in sources[i])Audit.Params.Input[i].AddSource(source);
        foreach(var output in Audit.Params.Output)Runner.Params.Input[4].AddSource(output);
        Bind.Configure(new ReplayStateBinding{Key="scene_state_json",Map="Metrics",ConsumerId=Audit.InstanceGuid,RecordSourceId=Audit.Params.Output[0].InstanceGuid,FeedbackOutput=0,Comparison="Json",Format="json"});
        var sampler=(GH_Component)Doc.FindObject(Guid.Parse("11ecbfd6-4629-48dd-8187-7aac7b19262e"),false);
        var bake=new GH_BooleanToggle{Value=false,NickName="Display bake disabled for replay"};Add(bake,4900,-650);Wire(sampler,20,bake);
        // The native proxy resolver uses frozen definitions plus block_context_json; baking is a display side effect only.
        // Sampler preview_geometry is a bbox diagnostic. Actual GEOMETRY and native regions are saved below for presentation.
        Runner.Params.Input[5].RemoveAllSources();
        Text(Runner,7,Root+"/outputs");Text(Runner,1,"run41-region-frame-rerun-20261213");Wire(Runner,22,Bind.Params.Output[0]);Text(Runner,11,"Run41 replay");Text(Bind,6,newTaskName);
        Doc.Enabled=true;GH_Document.EnableSolutions=true;Runner.ExpireSolution(false);Doc.NewSolution(false);return Report();
    }
}

/// <summary>Verifies native scene, instances, camera and live geometry, then exposes ordinary record outputs.</summary>
public sealed partial class AuditResults:GH_Component
{
    readonly RhinoDoc _room;
    readonly IReadOnlyDictionary<string,FixedReplayRequest> _source;
    readonly IReadOnlyDictionary<string,GH_Component[]> _slots;
    public string LastError{get;private set;}="";
    public int Examined{get;private set;}
    public AuditResults(RhinoDoc room,IEnumerable<FixedReplayRequest> rows,IReadOnlyDictionary<string,GH_Component[]> slots):base("Run41 scene audit","SceneAudit","Checks actual native outputs; never executes a row.","Audit","Run41"){_room=room;_source=rows.ToDictionary(r=>r.Identity.CombinationId);_slots=slots;}
    public override Guid ComponentGuid=>new("23db233e-0d07-46c8-9ccb-b050c4d6c593");
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddBooleanParameter("Recorded mode","Mode","",GH_ParamAccess.item);p.AddTextParameter("Original JSON","Source","",GH_ParamAccess.item);p.AddBooleanParameter("Row gate","Gate","",GH_ParamAccess.item);p.AddBooleanParameter("Sampler passed","Passed","",GH_ParamAccess.item);
        foreach(var name in new[]{"Sampler notes","Replay scene","Replay blocks"})p.AddTextParameter(name,name,"",GH_ParamAccess.item);
        p.AddGenericParameter("Camera","Cam","",GH_ParamAccess.item);p.AddTextParameter("Features","F","",GH_ParamAccess.item);p.AddTextParameter("Regions","R","",GH_ParamAccess.item);
        for(int i=1;i<=6;i++)p.AddTextParameter("Slot "+i,"P"+i,"",GH_ParamAccess.tree);
        for(int i=0;i<p.ParamCount;i++)p[i].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p){foreach(var name in new[]{"scene_state_json","audit_json","var_feature_results_json","region_results_json","slot_analysis_by_slot_json","replay_scene_state_json","replay_camera","block_context_json","replay_live_inputs_json","replay_sampler_notes"})p.AddTextParameter(name,name,"Verified current-solution output.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess data)
    {
        bool valid=false;if(!data.GetData(2,ref valid)||!valid)return;
        string Get(int i){string s="";if(!data.GetData(i,ref s)||string.IsNullOrWhiteSpace(s))throw new InvalidDataException("Missing native output "+i);return s;}
        try
        {
            Examined++;bool mode=false,passed=false;if(!data.GetData(0,ref mode)||!mode)throw new InvalidDataException("Recorded mode is off.");
            string original=Get(1);using var source=JsonDocument.Parse(original);
            var row=_source.Values.Single(r=>r.Payload==original);
            string notes=Get(4);if(!data.GetData(3,ref passed)||!passed||!notes.Contains("replay built from recorded scene_state_json."))throw new InvalidDataException("Native sampler did not attest recorded branch: "+notes);
            string scene=Get(5),blocks=Get(6),features=Get(8),regions=Get(9);
            Run41ReplayValidation.RequireMatchingSamplerState(original,scene);RequireMatchingInstances(original,blocks);
            object camera=null;if(!data.GetData(7,ref camera))throw new InvalidDataException("Camera missing.");
            string cameraJson=RequireMatchingCamera(camera),packs=PackSlotTrees(data),live=CaptureLiveInputs(row.Identity,original,blocks);
            using var f=JsonDocument.Parse(features);using var r=JsonDocument.Parse(regions);
            string snapshot=SaveSnapshot(row.Identity.CombinationId,original,blocks,cameraJson);
            var evidence=JsonSerializer.Serialize(new{schema="run41.native-scene-audit.v3",sceneId=row.Identity.CombinationId,rowIndex=row.Identity.SourceRowIndex,sourceSha=row.Identity.PayloadSha256,scene,camera=cameraJson,blocks,live,snapshot,instanceEvidenceMode="unbaked context transforms plus live BODY_PROXY CRC oracle",analyzerMvid=_slots.Values.First()[0].GetType().Module.ModuleVersionId,atUtc=DateTime.UtcNow});
            string[] values={original,evidence,features,regions,packs,scene,cameraJson,blocks,live,notes};for(int i=0;i<values.Length;i++)data.SetData(i,values[i]);
            File.AppendAllText(RerunHost.Root+"/evidence/validated-solves.jsonl",evidence+Environment.NewLine);
            LastError="";
        }
        catch(Exception ex){LastError=ex.Message;AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.ToString());}
    }

    /// <summary>Saves presentation leaves and the current native region geometry without changing the live scientific document.</summary>
    string SaveSnapshot(string sceneId,string original,string context,string camera)
    {
        string folder=Path.Combine(RerunHost.Root,"snapshots",RerunHost.TaskName,sceneId);Directory.CreateDirectory(folder);
        string path=Path.Combine(folder,"scene.3dm");if(File.Exists(path))throw new IOException("Snapshot already exists; use a new task name.");
        using var model=new Rhino.FileIO.File3dm();model.Settings.ModelUnitSystem=UnitSystem.Millimeters;model.Settings.ModelAbsoluteTolerance=_room.ModelAbsoluteTolerance;
        var stamps=new List<object>();
        void Add(GeometryBase geometry,string point,string modelId,string part,string role)
        {
            var att=new Rhino.DocObjects.ObjectAttributes{Name=$"{point}::{modelId}::{part}::{role}",ColorSource=Rhino.DocObjects.ObjectColorSource.ColorFromObject,ObjectColor=role=="REGION"?Color.FromArgb(18,171,131):part=="VARIABLE"?Color.FromArgb(226,228,224):Color.FromArgb(241,242,239)};
            foreach(var pair in new[]{("scene_id",sceneId),("point_id",point),("model_id",modelId),("part",part),("role",role)})att.SetUserString(pair.Item1,pair.Item2);
            model.Objects.Add(geometry,att);stamps.Add(new{point,modelId,part,role,crc=geometry.DataCRC(0),type=geometry.GetType().Name});
        }
        void Walk(InstanceDefinition def,Transform xf,string point,string modelId,string part,HashSet<int> stack,bool inside=false)
        {
            if(!stack.Add(def.Index))throw new InvalidDataException("Display definition cycle.");
            inside=inside||def.Name.EndsWith("GEOMETRY",StringComparison.OrdinalIgnoreCase);
            foreach(var obj in def.GetObjects())
                if(obj is Rhino.DocObjects.InstanceObject instance)Walk(instance.InstanceDefinition,xf*instance.InstanceXform,point,modelId,part,stack,inside);
                else if(inside)
                {using var g=obj.Geometry.Duplicate();if(!g.Transform(xf))throw new InvalidDataException("Display transform failed.");Add(g,point,modelId,part,"GEOMETRY");}
            stack.Remove(def.Index);
        }
        using var blocks=JsonDocument.Parse(context);
        foreach(var b in blocks.RootElement.EnumerateArray())
        {
            var xf=Transform.Identity;int i=0;foreach(var n in b.GetProperty("final_transform").EnumerateArray()){xf[i/4,i%4]=n.GetDouble();i++;}
            Walk(_room.InstanceDefinitions.Find(b.GetProperty("block_definition_name").GetString()),xf,b.GetProperty("point_id").GetString(),b.GetProperty("model_id").GetString(),b.GetProperty("part").GetString(),new HashSet<int>());
        }
        using var state=JsonDocument.Parse(original);
        foreach(var placement in state.RootElement.GetProperty("placements").EnumerateArray())
        {
            string point=placement.GetProperty("point_id").GetString(),modelId=placement.GetProperty("model_id").GetString();
            var param=_slots[point][1].Params.Output.Single(p=>p.Name=="RelationGeometry");
            foreach(var goo in param.VolatileData.AllData(true).OfType<IGH_GeometricGoo>())if(goo.ScriptVariable() is GeometryBase g)Add(g,point,modelId,"RELATION","REGION");
        }
        if(!model.Write(path,8))throw new IOException("Could not save snapshot.");
        File.WriteAllText(Path.Combine(folder,"snapshot.json"),JsonSerializer.Serialize(new{sceneId,task=RerunHost.TaskName,sourceState=original,context,camera,geometry=stamps,analyzerMvid=_slots.Values.First()[0].GetType().Module.ModuleVersionId},new JsonSerializerOptions{WriteIndented=true}));
        return path;
    }
}
