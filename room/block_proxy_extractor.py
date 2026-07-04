import json

import Rhino
from Grasshopper import DataTree
from Grasshopper.Kernel.Data import GH_Path


doc = Rhino.RhinoDoc.ActiveDoc


def norm(text):
    return (text or "").strip().upper().replace("-", "_")


def transform_from_values(values):
    xform = Rhino.Geometry.Transform.Identity
    if not values or len(values) != 16:
        return xform

    values = [float(value) for value in values]
    xform.M00, xform.M01, xform.M02, xform.M03 = values[0], values[1], values[2], values[3]
    xform.M10, xform.M11, xform.M12, xform.M13 = values[4], values[5], values[6], values[7]
    xform.M20, xform.M21, xform.M22, xform.M23 = values[8], values[9], values[10], values[11]
    xform.M30, xform.M31, xform.M32, xform.M33 = values[12], values[13], values[14], values[15]
    return xform


def find_definition(name):
    if doc is None or not name:
        return None
    return doc.InstanceDefinitions.Find(name, True)


def definition_group(name):
    return (name or "").split("::")[-1]


def collect(idef, xform, wanted, rows, stack, inside_proxy=False):
    if idef is None or idef.Id in stack:
        return

    stack.add(idef.Id)
    inside_proxy = inside_proxy or (wanted and norm(definition_group(idef.Name)) == norm(wanted))
    for obj in idef.GetObjects() or []:
        geom = obj.Geometry
        attrs = obj.Attributes

        if isinstance(geom, Rhino.Geometry.InstanceReferenceGeometry):
            child = doc.InstanceDefinitions.FindId(geom.ParentIdefId) if doc else None
            collect(child, Rhino.Geometry.Transform.Multiply(xform, geom.Xform), wanted, rows, stack, inside_proxy)
            continue

        role_proxy = attrs.GetUserString("Role") == "Proxy"
        group = attrs.GetUserString("ProxyGroup") or ""
        if not inside_proxy and not role_proxy:
            continue
        if role_proxy and wanted and norm(group) != norm(wanted):
            continue

        dup = geom.Duplicate()
        dup.Transform(xform)
        rows.append((dup, group))
    stack.remove(idef.Id)


proxy_geometry = DataTree[object]()
notes = []
wanted_group = str(proxy_group).strip() if proxy_group else "BODY_PROXY"

try:
    contexts = json.loads(block_context_json or "[]")
    for index, context in enumerate(contexts):
        name = context.get("block_definition_name", "")
        idef = find_definition(name)
        if idef is None:
            notes.append("missing definition: {}".format(name))
            continue

        rows = []
        collect(idef, transform_from_values(context.get("final_transform")), wanted_group, rows, set())
        path = GH_Path(index)
        for geom, _group in rows:
            proxy_geometry.Add(geom, path)

        notes.append("{} {} {} -> {}".format(
            context.get("model_id", ""),
            context.get("part", ""),
            name,
            len(rows),
        ))
except Exception as exc:
    notes.append("ERROR: {}".format(exc))

proxy_notes = "\n".join(notes)
