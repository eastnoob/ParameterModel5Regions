"""Native regression of the actual C# source, invoked inside dedicated Rhino.

Production mutations caught: omitted metadata, VARIABLE frame substituted for
GROUP, changed world pose, path regrouping, accepting missing/conflicting frames.
Set FRAME_ASSEMBLY, FRAME_PREFIX, FRAME_REPORT before exec'ing this file. Build
wrappers from room/xslot_body_proxy.cs without changing method bodies.
"""
import copy
import json
import os
import System
from System import Array, Object
from System.Reflection import Assembly

assert System.Diagnostics.Process.GetCurrentProcess().Id == 29812
task_root = r'C:/Users/tianf/source/repos/StimuliGenerator/artifacts/run41-region-frame-rerun-20261212'
old_root = r'C:/Users/tianf/source/repos/StimuliGenerator/artifacts/run41-region-hull-rerun-20261212'
assert not os.path.exists(FRAME_REPORT)
assembly = Assembly.LoadFile(FRAME_ASSEMBLY)
rows = []

def invoke(mode, entries):
    """Invoke the production RunScript wrapper in the real Rhino document."""
    obj = System.Activator.CreateInstance(assembly.GetType(FRAME_PREFIX + mode, True))
    args = Array[Object]([json.dumps(entries), None])
    obj.GetType().GetMethod('RunScript').Invoke(obj, args)
    return args[1]

def check(name, action):
    """Collect every failure so one missing frame cannot mask other cases."""
    try:
        action()
        rows.append(dict(name=name, passed=True))
    except Exception as exc:
        rows.append(dict(name=name, passed=False, error=str(exc)))

def framed(scene, reverse=False):
    """Both producers must carry the GROUP matrix while retaining own geometry."""
    entries = json.load(open(old_root + '/snapshots/run41-region-hull-23/' + scene + '/snapshot.json'))
    entries = json.loads(entries['context'])
    expected = {(e['point_index'], e['model_id'].upper()): e['final_transform']
                for e in entries if e['part'] == 'GROUP'}
    model_for_slot = {e['point_index']: e['model_id'].upper() for e in entries if e['part'] == 'GROUP'}
    if reverse:
        entries.reverse()
    count = 0
    for mode in ('Group', 'Variable'):
        tree = invoke(mode, entries)
        for p in range(tree.BranchCount):
            slot = int(tree.Path(p).Indices[0])
            for geom in tree.Branch(p):
                raw = geom.UserDictionary.GetString('AFL_SLOT_LOCAL_TO_WORLD')
                assert raw, '{} {} missing shared frame'.format(mode, tree.Path(p))
                actual = [float(v) for v in str(raw).split(',')]
                assert actual == expected[(slot, model_for_slot[slot])]
                assert geom.IsValid
                count += 1
    assert count > 0

base = json.loads(json.load(open(old_root + '/snapshots/run41-region-hull-23/33d8a9a45ab3/snapshot.json'))['context'])
for scene in ('33d8a9a45ab3', '4813c5ed001f'):
    check(scene + ':shared-frame', lambda scene=scene: framed(scene))
    check(scene + ':reversed-input', lambda scene=scene: framed(scene, True))

def rejection(kind):
    """Malformed shared frames must reject, never quietly use world axes."""
    entries = copy.deepcopy(base)
    group = next(e for e in entries if e['part'] == 'GROUP')
    if kind == 'missing-group':
        entries.remove(group)
    elif kind == 'conflict':
        duplicate = copy.deepcopy(group)
        duplicate['final_transform'][3] += 1
        entries.append(duplicate)
    elif kind == 'short-matrix':
        group['final_transform'].pop()
    elif kind == 'singular':
        group['final_transform'][0:4] = [0, 0, 0, 0]
    elif kind == 'projective':
        group['final_transform'][12] = .1
    elif kind == 'missing-transform':
        del group['final_transform']
    for mode in ('Group', 'Variable'):
        rejected = False
        try:
            invoke(mode, entries)
        except Exception:
            rejected = True
        assert rejected, '{} accepted {}'.format(mode, kind)

for kind in ('missing-group', 'conflict', 'short-matrix', 'singular', 'projective', 'missing-transform'):
    check(kind, lambda kind=kind: rejection(kind))

report = dict(assembly=FRAME_ASSEMBLY, prefix=FRAME_PREFIX, tests=rows,
              passed=sum(r['passed'] for r in rows), failed=sum(not r['passed'] for r in rows))
with open(FRAME_REPORT, 'w') as stream:
    json.dump(report, stream, indent=2)
print(json.dumps(report))
