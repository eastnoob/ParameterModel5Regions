import csv
import os
import re

import Rhino
from Rhino import FileIO
from Rhino.DocObjects import ObjectMaterialSource
from Rhino.Geometry import Point3d
from Rhino.Geometry import Transform


MODEL_FOLDER = r"D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\funitures\group_instance_replaced"
STATE_CSV_PATH = r"D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group\variable_state_collision_layouttask_style.csv"
GROUP_LAYER_NAME = "GROUP"
VARIABLE_LAYER_NAME = "VARIABLE"
BLOCK_PREFIX = "IPE"
GROUP_SUFFIX = "::GROUP"
VARIABLE_SUFFIX = "::VARIABLE"
PREVIEW_LAYER_NAME = "__SCENE_SAMPLER_BLOCK_PREVIEW__"
REBUILD_EXISTING_BLOCKS = True


def safe_name(value):
    value = (value or "unnamed").strip()
    value = re.sub(r'[<>:"/\\|?*\x00-\x1f]', "_", value)
    return value


def classify_block_layer(layer_name):
    name = (layer_name or "").strip().lower()
    if name == GROUP_LAYER_NAME.lower():
        return "group"
    if name == VARIABLE_LAYER_NAME.lower():
        return "variable"
    return None


def proxy_group_from_layer(layer_name):
    # 预处理只给分析用 proxy 打标签；GEOMETRY 仍然作为普通可见模型保留。
    normalized = (layer_name or "").strip().upper().replace("-", "_")
    if normalized in ("BODY_PROXY", "PROXY"):
        return "BODY_PROXY"
    if normalized in ("BBOX", "CONVEX", "ASYMMETRY"):
        return normalized
    return None


def read_passed_file_names(csv_path):
    names = set()
    with open(csv_path, "r", encoding="utf-8-sig", newline="") as f:
        for row in csv.DictReader(f):
            if row.get("passed", "").lower() == "true":
                names.add(row.get("file_name", ""))
    return names


def build_model_specs():
    if not os.path.isdir(MODEL_FOLDER):
        raise RuntimeError("Model folder not found: {}".format(MODEL_FOLDER))
    if not os.path.isfile(STATE_CSV_PATH):
        raise RuntimeError("State CSV not found: {}".format(STATE_CSV_PATH))

    passed = read_passed_file_names(STATE_CSV_PATH)
    existing = {
        os.path.basename(path).lower(): path
        for path in os.listdir(MODEL_FOLDER)
        if path.lower().endswith(".3dm")
        for path in [os.path.join(MODEL_FOLDER, path)]
    }
    matched_names = sorted(
        [name for name in passed if name.lower() in existing],
        key=lambda s: s.lower(),
    )
    if len(matched_names) != 5:
        raise RuntimeError(
            "Expected exactly 5 matched models, found {}: {}".format(
                len(matched_names), ", ".join(matched_names)
            )
        )

    specs = []
    for i, file_name in enumerate(matched_names):
        specs.append(
            {
                "model_id": "M{:02d}".format(i + 1),
                "file_name": file_name,
                "file_path": existing[file_name.lower()],
            }
        )
    return specs


def block_base_name(spec):
    return "{}::{}".format(
        BLOCK_PREFIX,
        spec["model_id"],
    )


def unique_material_name(doc, base_name):
    base_name = safe_name(base_name or "SceneSampler_Material")
    candidate = base_name
    suffix = 1
    while doc.Materials.Find(candidate, True) >= 0:
        suffix += 1
        candidate = "{}_{}".format(base_name, suffix)
    return candidate


def existing_material_index(doc, name):
    return doc.Materials.Find(name, True)


def import_materials(doc, file3dm):
    material_map = {}
    for source in file3dm.AllMaterials:
        if source is None:
            continue
        target_name = "SceneSampler_" + safe_name(source.Name)
        existing = existing_material_index(doc, target_name)
        if existing >= 0:
            material_map[source.Index] = existing
            continue
        target = Rhino.DocObjects.Material(source)
        target.Name = target_name
        target_index = doc.Materials.Add(target)
        if target_index >= 0:
            material_map[source.Index] = target_index
    return material_map


def purge_unused_duplicate_scene_sampler_materials(doc, logs):
    deleted = 0
    seen = set()
    for i in range(doc.Materials.Count - 1, -1, -1):
        material = doc.Materials[i]
        if material is None or material.IsDeleted:
            continue
        name = material.Name or ""
        if not name.startswith("SceneSampler_"):
            continue
        base = re.sub(r"_\d+$", "", name)
        if base in seen:
            if doc.Materials.Delete(material):
                deleted += 1
            continue
        seen.add(base)
    if deleted:
        logs.append("unused duplicate SceneSampler materials deleted: {}".format(deleted))


def remap_material(attributes, material_map):
    old_index = attributes.MaterialIndex
    if old_index >= 0 and old_index in material_map:
        attributes.MaterialIndex = material_map[old_index]
        attributes.MaterialSource = ObjectMaterialSource.MaterialFromObject


def build_file_lookup(file3dm):
    objects_by_id = {}
    layer_names = {}
    definitions_by_id = {}

    for layer in file3dm.AllLayers:
        layer_names[layer.Index] = layer.Name
    for obj in file3dm.Objects:
        if obj is not None and obj.Attributes is not None:
            objects_by_id[str(obj.Attributes.ObjectId)] = obj
    for idef in file3dm.AllInstanceDefinitions:
        definitions_by_id[str(idef.Id)] = idef

    return objects_by_id, layer_names, definitions_by_id


def duplicate_source_object(obj, xform, material_map, layer_names, proxy_group):
    geometry = obj.Geometry.Duplicate()
    if geometry is None:
        return None
    geometry.Transform(xform)

    attributes = obj.Attributes.Duplicate()
    remap_material(attributes, material_map)
    attributes.LayerIndex = -1

    if proxy_group:
        attributes.SetUserString("Role", "Proxy")
        attributes.SetUserString("ProxyGroup", proxy_group)
        # proxy 要参与分析，但不要污染 Rhino 视图里的家具外观。
        if hasattr(attributes, "Visible"):
            attributes.Visible = False
    else:
        source_layer = layer_names.get(obj.Attributes.LayerIndex, "")
        attributes.SetUserString("SourceLayer", source_layer)

    return geometry, attributes


def expand_source_object(obj, xform, material_map, layer_names, definitions_by_id, objects_by_id, stack):
    if obj is None or obj.Geometry is None or obj.Attributes is None:
        return []

    geometry = obj.Geometry
    if isinstance(geometry, Rhino.Geometry.InstanceReferenceGeometry):
        definition = definitions_by_id.get(str(geometry.ParentIdefId))
        if definition is None or str(definition.Id) in stack:
            return []

        stack.add(str(definition.Id))
        nested_xform = Transform.Multiply(xform, geometry.Xform)
        expanded = []
        for object_id in definition.GetObjectIds():
            child = objects_by_id.get(str(object_id))
            expanded.extend(
                expand_source_object(
                    child,
                    nested_xform,
                    material_map,
                    layer_names,
                    definitions_by_id,
                    objects_by_id,
                    stack,
                )
            )
        stack.remove(str(definition.Id))
        return expanded

    proxy_group = proxy_group_from_layer(layer_names.get(obj.Attributes.LayerIndex, ""))
    duplicated = duplicate_source_object(obj, xform, material_map, layer_names, proxy_group)
    return [duplicated] if duplicated is not None else []


def ensure_block_definition(doc, name, source_objects, logs):
    existing = doc.InstanceDefinitions.Find(name, True)
    if existing is not None:
        logs.append("block exists: {} index={}".format(name, existing.Index))
        return existing.Index

    if not source_objects:
        raise RuntimeError("Cannot create empty block definition: {}".format(name))

    geometries = [item[0] for item in source_objects]
    attributes = [item[1] for item in source_objects]
    index = doc.InstanceDefinitions.Add(
        name,
        "Scene sampler block definition generated from source .3dm",
        Point3d.Origin,
        geometries,
        attributes,
    )
    if index < 0:
        raise RuntimeError("Failed to add block definition: {}".format(name))

    logs.append("block created: {} index={} objects={}".format(name, index, len(source_objects)))
    return index


def delete_existing_block_definition(doc, name, logs):
    existing = doc.InstanceDefinitions.Find(name, True)
    if existing is None:
        return

    # These are generated SceneSampler definitions. Delete references first so
    # rerunning this preprocessing script reflects source layer filtering.
    try:
        deleted = doc.InstanceDefinitions.Delete(existing.Index, True, True)
    except TypeError:
        deleted = doc.InstanceDefinitions.Delete(existing.Index, True)

    logs.append("block deleted for rebuild: {} deleted={}".format(name, deleted))


def clear_preview_layer_instances(doc, logs):
    layer = doc.Layers.FindName(PREVIEW_LAYER_NAME)
    if layer is None:
        return

    deleted = 0
    for rhino_object in list(doc.Objects.FindByLayer(layer)):
        if doc.Objects.Delete(rhino_object.Id, True):
            deleted += 1
    if deleted:
        logs.append("preview instances deleted: layer={} count={}".format(PREVIEW_LAYER_NAME, deleted))


def build_model_blocks(doc, spec, logs):
    base = block_base_name(spec)
    group_name = base + GROUP_SUFFIX
    variable_name = base + VARIABLE_SUFFIX
    existing_group = doc.InstanceDefinitions.Find(group_name, True)
    existing_variable = doc.InstanceDefinitions.Find(variable_name, True)
    if not REBUILD_EXISTING_BLOCKS and existing_group is not None and existing_variable is not None:
        logs.append(
            "{} blocks already exist: group={} variable={}".format(
                spec["model_id"], existing_group.Index, existing_variable.Index
            )
        )
        return

    file3dm = FileIO.File3dm.Read(spec["file_path"])
    if file3dm is None:
        raise RuntimeError("Failed to read 3dm: {}".format(spec["file_path"]))

    layer_indices = {}
    for layer in file3dm.AllLayers:
        role = classify_block_layer(layer.Name)
        if role is not None:
            layer_indices[role] = layer.Index
    if "group" not in layer_indices:
        raise RuntimeError("GROUP layer not found in {}".format(spec["file_name"]))
    if "variable" not in layer_indices:
        raise RuntimeError("VARIABLE layer not found in {}".format(spec["file_name"]))

    material_map = import_materials(doc, file3dm)
    objects_by_id, layer_names, definitions_by_id = build_file_lookup(file3dm)
    group_objects = []
    variable_objects = []
    skipped_objects = 0

    for obj in file3dm.Objects:
        if obj is None or obj.Geometry is None or obj.Attributes is None:
            continue
        layer_role = None
        if obj.Attributes.LayerIndex == layer_indices["group"]:
            layer_role = "group"
        elif obj.Attributes.LayerIndex == layer_indices["variable"]:
            layer_role = "variable"
        else:
            skipped_objects += 1
            continue

        expanded_objects = expand_source_object(
            obj,
            Transform.Identity,
            material_map,
            layer_names,
            definitions_by_id,
            objects_by_id,
            set(),
        )
        if not expanded_objects:
            continue
        if layer_role == "group":
            group_objects.extend(expanded_objects)
        elif layer_role == "variable":
            variable_objects.extend(expanded_objects)

    if not group_objects:
        raise RuntimeError("GROUP layer has no importable objects in {}".format(spec["file_name"]))
    if not variable_objects:
        raise RuntimeError("VARIABLE layer has no importable objects in {}".format(spec["file_name"]))

    if REBUILD_EXISTING_BLOCKS:
        delete_existing_block_definition(doc, group_name, logs)
        delete_existing_block_definition(doc, variable_name, logs)

    group_index = ensure_block_definition(doc, group_name, group_objects, logs)
    variable_index = ensure_block_definition(doc, variable_name, variable_objects, logs)
    logs.append(
        "{} blocks ready: group={} variable={} groupObjects={} variableObjects={} skippedOtherLayerObjects={}".format(
            spec["model_id"], group_index, variable_index, len(group_objects), len(variable_objects), skipped_objects
        )
    )


def main():
    doc = __rhino_doc__
    logs = []
    specs = build_model_specs()
    logs.append(
        "matched models: "
        + ", ".join("{}={}".format(s["model_id"], s["file_name"]) for s in specs)
    )
    if REBUILD_EXISTING_BLOCKS:
        clear_preview_layer_instances(doc, logs)
        purge_unused_duplicate_scene_sampler_materials(doc, logs)
    for spec in specs:
        build_model_blocks(doc, spec, logs)
    purge_unused_duplicate_scene_sampler_materials(doc, logs)
    doc.Views.Redraw()
    print("\n".join(logs))


main()
