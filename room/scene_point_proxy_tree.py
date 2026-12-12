import json
import math

import Rhino
from Grasshopper import DataTree
from Grasshopper.Kernel.Data import GH_Path


doc = Rhino.RhinoDoc.ActiveDoc
SLOT_FRAME_METADATA_KEY = "AFL_SLOT_LOCAL_TO_WORLD"

# Tree contract:
# group_proxy_tree / variable_proxy_tree use {point}, where point is 1..5.
# all_proxy_tree uses {point;0}=GROUP and {point;1}=VARIABLE.
# Empty scene points still get empty branches so downstream nodes keep P01-P05 alignment.

# Proxy matching:
# Empty proxy_name returns every proxy-tagged geometry and every geometry inside a proxy block.
# Non-empty proxy_name matches ProxyGroup, object name, or nested block definition suffix.


def norm(text):
    return (text or "").strip().upper().replace("-", "_")


def part_index(part_name):
    return 0 if norm(part_name) == "GROUP" else 1


def definition_group(name):
    return (name or "").split("::")[-1]


def transform_from_values(values):
    xform = Rhino.Geometry.Transform.Identity
    if not values or len(values) != 16:
        raise ValueError("final_transform must contain exactly 16 values.")

    values = [float(value) for value in values]
    if not all(math.isfinite(value) for value in values):
        raise ValueError("final_transform contains a non-finite value.")
    xform.M00, xform.M01, xform.M02, xform.M03 = values[0], values[1], values[2], values[3]
    xform.M10, xform.M11, xform.M12, xform.M13 = values[4], values[5], values[6], values[7]
    xform.M20, xform.M21, xform.M22, xform.M23 = values[8], values[9], values[10], values[11]
    xform.M30, xform.M31, xform.M32, xform.M33 = values[12], values[13], values[14], values[15]
    if not xform.IsValid:
        raise ValueError("final_transform is not a valid Rhino transform.")
    if not xform.IsAffine:
        raise ValueError("final_transform must be affine.")
    invertible, inverse = xform.TryGetInverse()
    if not invertible or not inverse.IsValid:
        raise ValueError("final_transform must be invertible.")
    return xform


def context_frame_key(context):
    """Returns the stable point/model key shared by GROUP and VARIABLE proxies."""
    point = int(context.get("point_index", 0))
    model_id = str(context.get("model_id") or "").strip().upper()
    if point < 1 or point > 5 or not model_id:
        raise ValueError("Proxy context needs point_index 1..5 and a non-empty model_id.")
    return (point, model_id)


def shared_group_frames(contexts):
    """Validates one GROUP local-to-world matrix for each occupied point/model pair."""
    frames = {}
    for context in contexts:
        part = norm(context.get("part", ""))
        if part != "GROUP":
            continue

        key = context_frame_key(context)
        values = tuple(float(value) for value in context.get("final_transform") or [])
        if len(values) != 16:
            raise ValueError("GROUP frame for {} must contain exactly 16 values.".format(key))
        if not all(math.isfinite(value) for value in values):
            raise ValueError("GROUP frame for {} contains a non-finite value.".format(key))
        if key in frames and frames[key] != values:
            raise ValueError("Conflicting GROUP frames for {}.".format(key))
        frames[key] = values

    for context in contexts:
        part = norm(context.get("part", ""))
        if part not in ("GROUP", "VARIABLE"):
            continue

        key = context_frame_key(context)
        if key not in frames:
            raise ValueError("Missing GROUP frame for {} {} proxy.".format(key, part))
        # Validate each part's own pose too; it places geometry in world coordinates.
        transform_from_values(context.get("final_transform"))
        # Validate the shared slot frame before any proxy tree branches are populated.
        transform_from_values(frames[key])

    return frames


def format_frame_values(values):
    """Serializes matrix values with enough precision for a binary64 round trip."""
    return ",".join(format(value, ".17g") for value in values)


def find_definition(name):
    if doc is None or not name:
        return None
    return doc.InstanceDefinitions.Find(name, True)


def ensure_branch(tree, path):
    tree.EnsurePath(path)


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


group_proxy_tree = DataTree[object]()
variable_proxy_tree = DataTree[object]()
all_proxy_tree = DataTree[object]()
metadata = []
log = []
wanted_proxy = str(proxy_name or '').strip()

try:
    contexts = json.loads(block_context_json or "[]")
    if not isinstance(contexts, list):
        raise ValueError("block_context_json must contain a list of contexts.")
    if not all(isinstance(context, dict) for context in contexts):
        raise ValueError("Each block context must be a JSON object.")

    # Preflight all shared frames before creating output branches or geometry.
    group_frames = shared_group_frames(contexts)
    by_point = {}
    for context in contexts:
        point = int(context.get("point_index", 0))
        if 1 <= point <= 5:
            by_point.setdefault(point, []).append(context)

    for point in range(1, 6):
        ensure_branch(group_proxy_tree, GH_Path(point))
        ensure_branch(variable_proxy_tree, GH_Path(point))
        ensure_branch(all_proxy_tree, GH_Path(point, 0))
        ensure_branch(all_proxy_tree, GH_Path(point, 1))

        point_contexts = by_point.get(point, [])
        if not point_contexts:
            log.append("P{:02d} empty".format(point))
            continue

        for context in point_contexts:
            part = norm(context.get("part", ""))
            name = context.get("block_definition_name", "")
            idef = find_definition(name)
            if idef is None:
                log.append("missing definition: {}".format(name))
                continue

            rows = []
            key = context_frame_key(context)
            slot_frame_values = group_frames[key]
            slot_frame_metadata = format_frame_values(slot_frame_values)
            collect(
                idef,
                transform_from_values(context.get("final_transform")),
                wanted_proxy,
                rows,
                set(),
                [name],
            )

            branch_part = part_index(part)
            for row in rows:
                # Geometry remains world-space; this metadata lets Region Batch recover the shared slot-local frame.
                row["geometry"].UserDictionary.Set(SLOT_FRAME_METADATA_KEY, slot_frame_metadata)
                if part == "GROUP":
                    group_proxy_tree.Add(row["geometry"], GH_Path(point))
                elif part == "VARIABLE":
                    variable_proxy_tree.Add(row["geometry"], GH_Path(point))
                all_proxy_tree.Add(row["geometry"], GH_Path(point, branch_part))
                metadata.append({
                    "point_index": point,
                    "point_id": context.get("point_id"),
                    "model_id": context.get("model_id"),
                    "file_name": context.get("file_name"),
                    "part": context.get("part"),
                    "block_definition_name": name,
                    "proxy_name": row["proxy_name"],
                    "nested_block_path": row["nested_block_path"],
                    "world_bbox": row["world_bbox"],
                    "slot_local_to_world": slot_frame_metadata,
                })

            log.append("{} {} {} -> {}".format(
                context.get("point_id", ""),
                context.get("part", ""),
                name,
                len(rows),
            ))

    proxy_metadata_json = json.dumps(metadata, ensure_ascii=False)
except Exception as exc:
    proxy_metadata_json = "[]"
    log.append("ERROR: {}".format(exc))

notes = "\n".join(log)
