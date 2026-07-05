import json

import Rhino
from Grasshopper import DataTree
from Grasshopper.Kernel.Data import GH_Path


doc = Rhino.RhinoDoc.ActiveDoc


def norm(text):
    return (text or "").strip().upper().replace("-", "_")


def to_int(value, default):
    try:
        return int(float(value))
    except Exception:
        return default


def part_index(part_name):
    return 0 if norm(part_name) == "GROUP" else 1


def definition_group(name):
    return (name or "").split("::")[-1]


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


def bbox_record(geom):
    bbox = geom.GetBoundingBox(True)
    if not bbox.IsValid:
        return None
    return {
        "min": [bbox.Min.X, bbox.Min.Y, bbox.Min.Z],
        "max": [bbox.Max.X, bbox.Max.Y, bbox.Max.Z],
    }


def include_proxy(attrs, idef_name, wanted):
    if not wanted:
        return True

    group = attrs.GetUserString("ProxyGroup") or ""
    name = attrs.Name or ""
    return (
        norm(group) == norm(wanted)
        or norm(name) == norm(wanted)
        or norm(definition_group(idef_name)) == norm(wanted)
    )


def collect(idef, xform, wanted, rows, stack, path, inside_proxy=False):
    if idef is None or idef.Id in stack:
        return

    stack.add(idef.Id)
    current_group = definition_group(idef.Name)
    if wanted and norm(current_group) == norm(wanted):
        inside_proxy = True

    for obj in idef.GetObjects() or []:
        geom = obj.Geometry
        attrs = obj.Attributes

        if isinstance(geom, Rhino.Geometry.InstanceReferenceGeometry):
            child = doc.InstanceDefinitions.FindId(geom.ParentIdefId) if doc else None
            if child is not None:
                collect(
                    child,
                    Rhino.Geometry.Transform.Multiply(xform, geom.Xform),
                    wanted,
                    rows,
                    stack,
                    path + [child.Name],
                    inside_proxy,
                )
            continue

        role_proxy = attrs.GetUserString("Role") == "Proxy"
        if not inside_proxy and not role_proxy:
            continue
        if role_proxy and not include_proxy(attrs, idef.Name, wanted):
            continue

        dup = geom.Duplicate()
        dup.Transform(xform)
        proxy_group = attrs.GetUserString("ProxyGroup") or current_group
        proxy_label = attrs.Name or proxy_group or current_group
        rows.append({
            "geometry": dup,
            "proxy_name": proxy_label,
            "nested_block_path": list(path),
            "world_bbox": bbox_record(dup),
        })

    stack.remove(idef.Id)


proxy_geometry = DataTree[object]()
metadata = []
notes = []

wanted_point = to_int(point_index, 1)
wanted_part = norm(part or "BOTH")
wanted_proxy = str(proxy_name or '').strip()

try:
    contexts = json.loads(block_context_json or "[]")
    selected = []
    for context in contexts:
        if int(context.get("point_index", 0)) != wanted_point:
            continue
        if wanted_part not in ("", "BOTH") and norm(context.get("part", "")) != wanted_part:
            continue
        selected.append(context)

    selected_instance_context_json = json.dumps(selected, ensure_ascii=False)

    if not selected:
        notes.append("P{:02d} empty or no matching part".format(wanted_point))

    for context in selected:
        name = context.get("block_definition_name", "")
        idef = find_definition(name)
        if idef is None:
            notes.append("missing definition: {}".format(name))
            continue

        rows = []
        collect(
            idef,
            transform_from_values(context.get("final_transform")),
            wanted_proxy,
            rows,
            set(),
            [name],
        )

        branch_part = part_index(context.get("part", ""))
        path = GH_Path(wanted_point, branch_part)
        for row in rows:
            proxy_geometry.Add(row["geometry"], path)
            metadata.append({
                "point_index": context.get("point_index"),
                "point_id": context.get("point_id"),
                "model_id": context.get("model_id"),
                "file_name": context.get("file_name"),
                "part": context.get("part"),
                "block_definition_name": name,
                "proxy_name": row["proxy_name"],
                "nested_block_path": row["nested_block_path"],
                "world_bbox": row["world_bbox"],
            })

        notes.append("{} {} {} -> {}".format(
            context.get("point_id", ""),
            context.get("part", ""),
            name,
            len(rows),
        ))

    proxy_metadata_json = json.dumps(metadata, ensure_ascii=False)
except Exception as exc:
    selected_instance_context_json = "[]"
    proxy_metadata_json = "[]"
    notes.append("ERROR: {}".format(exc))

selector_notes = "\n".join(notes)
