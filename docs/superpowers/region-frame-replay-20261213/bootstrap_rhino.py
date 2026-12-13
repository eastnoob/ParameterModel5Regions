"""Open the frozen repaired GH in the dedicated Rhino and stop at ready.

Execute through RhinoMCP run_python after setting REPLAY_NEW_TASK_NAME and
REPLAY_ADAPTER_DLL. This script never presses Run and refuses existing outputs.
The paths, PID and hashes intentionally pin this particular audited fixture.
"""
import hashlib
import json
import os
from pathlib import Path

import System
import Grasshopper
from System import Array, Object, UInt32
from System.Reflection import Assembly
from Grasshopper.Kernel import GH_Component, GH_Document, GH_DocumentIO

ROOT = Path(r'C:/Users/tianf/source/repos/StimuliGenerator/artifacts/run41-region-frame-rerun-20261212')
SOURCE = Path(r'D:/PROJECTS/web/LayoutTask/LayoutTask_Player/analysis/run41-replay-cue-repair-20261121/02-replay-validation-20261121/inputs/source-copy.sqlite')
ARCHIVE = Path(__file__).resolve().parents[3] / 'room/Run41-native-frame-repaired-20261213.gh'
ARCHIVE_SHA256 = '253270184317031e38a121b8a94d540b672fda6a432b160aa83964f47822126b'
ANALYZER = Path(r'C:/Users/tianf/AppData/Roaming/Grasshopper/Libraries/AnalyzerForFurnitureLayout/AnalyzerForFurnitureLayout.gha')
ANALYZER_SHA256 = 'd3085fc0796c05509dd43d6248956080f800b86d63f6e745259b649aa93f223b'
ANALYZER_MVID = '4163ed6f-4314-416f-ad14-10bc946da767'


def sha256(path):
    digest = hashlib.sha256()
    with open(path, 'rb') as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            digest.update(block)
    return digest.hexdigest()


name = REPLAY_NEW_TASK_NAME
assert isinstance(name, str) and name and name == name.strip()
assert name not in ('.', '..') and not any(char in name for char in '<>:"/\\|?*')
assert not any(ord(char) < 32 for char in name)
assert not (ROOT / 'outputs' / name).exists()
assert not (ROOT / 'snapshots' / name).exists()
assert System.Diagnostics.Process.GetCurrentProcess().Id == 29812
assert str(__rhino_doc__.Path).replace('\\', '/') == str(ROOT / 'working/Run41-room-pilot.3dm').replace('\\', '/')
assert str(__rhino_doc__.ModelUnitSystem) == 'Millimeters'
assert abs(__rhino_doc__.ModelAbsoluteTolerance - .001) < 1e-12
assert SOURCE.is_file() and Path(REPLAY_ADAPTER_DLL).is_file()
assert sha256(ARCHIVE) == ARCHIVE_SHA256
assert sha256(ANALYZER) == ANALYZER_SHA256

prior_solutions = GH_Document.EnableSolutions
doc = None
try:
    GH_Document.EnableSolutions = False
    io = GH_DocumentIO()
    assert io.Open(str(ARCHIVE))
    doc = io.Document
    assert not doc.Enabled
    writers = [node for node in doc.Objects if isinstance(node, GH_Component)
               and node.GetType().Name in ('StimuliGeneratorRunnerComponent',
                                          'StimuliGeneratorBatchReplayComponent', 'DataOutputComponent')]
    assert len(writers) == 5 and all(node.Locked for node in writers)
    runner = next(node for node in writers if str(node.NickName) == 'Run41 region hull rerun')
    region = next(node for node in doc.Objects
                  if str(node.NickName) == 'XSlotPerSlot::P01::Region' and not node.Locked)
    assert str(region.GetType().Module.ModuleVersionId) == ANALYZER_MVID
    doc.FilePath = str(ROOT / 'working' / (name + '-ready.gh'))
    assert not os.path.exists(doc.FilePath)
    Grasshopper.Instances.DocumentServer.AddDocument(doc)
    Grasshopper.Instances.ActiveCanvas.Document = doc
    runner.Locked = False
    host = Assembly.LoadFile(str(REPLAY_ADAPTER_DLL)).GetType('Run41FrameReplayV4.RerunHost', True)
    report = json.loads(str(host.GetMethod('Upgrade').Invoke(None,
        Array[Object]([UInt32(__rhino_doc__.RuntimeSerialNumber), doc, name]))))
    assert report['outputs'][4]['values'] == ['ready']
    assert report['outputs'][1]['values'] == ['23']
    assert report['examined'] == 0 and not report['errors']
    assert all(node.Locked for node in writers if node != runner)
    for node in doc.Objects:
        if str(node.NickName).startswith('XSlotPerSlot::P') and str(node.NickName).endswith('::VarFeature') and not node.Locked:
            assert [str(value) for value in node.GetType().GetProperty('ExpectedUnannotatedCueModels').GetValue(node)] == ['M05']
    assert [str(value) for value in runner.Params.Input[7].VolatileData.AllData(True)] == [str(ROOT).replace('\\', '/') + '/outputs']
except Exception:
    # Leave the failed new document disabled with every writer locked.
    if doc is not None:
        doc.Enabled = False
        for node in doc.Objects:
            if isinstance(node, GH_Component) and node.GetType().Name in ('StimuliGeneratorRunnerComponent', 'StimuliGeneratorBatchReplayComponent', 'DataOutputComponent'):
                node.Locked = True
    GH_Document.EnableSolutions = prior_solutions
    raise

print(json.dumps(dict(task_name=name, task_started=False, archive_sha256=ARCHIVE_SHA256,
                     status='ready', report=report)))
