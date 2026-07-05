# -*- coding: utf-8 -*-
"""
Recompute internal VARIABLE pass states from the 2026-07-24 block-base models.

The original pass rules are reused. This wrapper changes only model extraction:
expand GROUP/VARIABLE top-level instances and keep their PROXY::BODY_PROXY
geometry, avoiding duplicate top-level proxy instances.
"""
from __future__ import print_function

import csv
import json
import os
import traceback

from Rhino.FileIO import File3dm
from Rhino.Geometry import BoundingBox, InstanceReferenceGeometry, Transform


SOURCE_SCRIPT = r"D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\batch_variable_state_collision_layouttask_csv.py"
TARGET_FOLDER = r"D:\PROJECTS\RhinoGH\IsPictureEnough\stimuli\funitures\group_instance_semantic_replaced_20260724"
OUTPUT_FOLDER = r"D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group"
OUTPUT_CSV = os.path.join(OUTPUT_FOLDER, "variable_state_collision_layouttask_style_20260724.csv")
OUTPUT_JSON = os.path.join(OUTPUT_FOLDER, "variable_state_collision_layouttask_style_20260724.json")


# Reuse the established state generation and collision implementation.
_ns = {"__name__": "blockbase_pass"}
exec(compile(open(SOURCE_SCRIPT, "r").read(), SOURCE_SCRIPT, "exec"), _ns)


def layer_path(file3dm, layer_index):
    layer = file3dm.AllLayers.FindIndex(layer_index)
    return "" if layer is None else layer.FullPath


def is_role_layer(path, role):
    return path.strip().upper() == role


def is_body_proxy_layer(path):
    return path.strip().upper() in ("BODY_PROXY", "PROXY::BODY_PROXY")


def expand_body_proxy(file3dm, object_ids, role):
    definitions = {idef.Id: idef for idef in file3dm.InstanceDefinitions}
    out = []

    def visit(obj, accumulated):
        geom = obj.Geometry
        local = geom.Xform if isinstance(geom, InstanceReferenceGeometry) else Transform.Identity
        combined = accumulated * local

        if isinstance(geom, InstanceReferenceGeometry):
            idef = definitions.get(geom.ParentIdefId)
            if idef is None:
                return
            for child_id in idef.GetObjectIds():
                child = file3dm.Objects.FindId(child_id)
                if child is not None:
                    visit(child, combined)
            return

        if not is_body_proxy_layer(layer_path(file3dm, obj.Attributes.LayerIndex)):
            return

        duplicate = geom.Duplicate()
        if duplicate is None or not duplicate.Transform(combined):
            return
        duplicate.UserDictionary.Set("pass_role", role)
        out.append(duplicate)

    for object_id in object_ids:
        obj = file3dm.Objects.FindId(object_id)
        if obj is not None:
            visit(obj, Transform.Identity)
    return out


def bbox_center(geometries):
    box = BoundingBox.Empty
    for geom in geometries:
        box.Union(geom.GetBoundingBox(True))
    return box.Center if box.IsValid else _ns["Point3d"].Origin


def records(geometries, prefix):
    GeometryRecord = _ns["GeometryRecord"]
    to_brep = _ns["to_brep"]
    to_mesh = _ns["to_mesh"]
    result = []
    for index, geom in enumerate(geometries):
        result.append(GeometryRecord(
            geom,
            "{0}_{1}".format(prefix, index),
            brep=to_brep(geom),
            mesh=to_mesh(geom),
        ))
    return result


def process_file(path, states):
    file_name = os.path.basename(path)
    file3dm = File3dm.Read(path)
    if file3dm is None:
        return [{"file_name": file_name, "state": "origin", "passed": False,
                 "notes": "failed to read 3dm"}]

    group_ids = []
    variable_ids = []
    for obj in file3dm.Objects:
        role_path = layer_path(file3dm, obj.Attributes.LayerIndex)
        if is_role_layer(role_path, "GROUP"):
            group_ids.append(obj.Id)
        elif is_role_layer(role_path, "VARIABLE"):
            variable_ids.append(obj.Id)

    if not group_ids or not variable_ids:
        return [{"file_name": file_name, "state": "origin", "passed": False,
                 "notes": "GROUP or VARIABLE layer empty"}]

    group_geometries = expand_body_proxy(file3dm, group_ids, "GROUP")
    variable_geometries = expand_body_proxy(file3dm, variable_ids, "VARIABLE")
    if not group_geometries or not variable_geometries:
        return [{"file_name": file_name, "state": "origin", "passed": False,
                 "notes": "GROUP or VARIABLE BODY_PROXY empty"}]

    tolerance = _ns["get_model_tolerance"](file3dm)
    center = bbox_center(variable_geometries)
    environment_index = _ns["EnvironmentIndex"](records(group_geometries, "group"))
    rows = []

    for state in states:
        try:
            xform = _ns["state_to_transform"](state, center)
            moved = []
            for source in variable_geometries:
                duplicate = source.Duplicate()
                duplicate.Transform(xform)
                moved.append(duplicate)

            variable_records = records(moved, "variable")
            has_collision, note = _ns["collision_for_state"](
                variable_records, environment_index, tolerance)
            rows.append({
                "file_name": file_name,
                "state": state,
                "final_state_mode": "relative",
                "final_state": _ns["state_to_relative_final_state"](state),
                "passed": not has_collision,
                "notes": note,
            })
        except Exception as exc:
            rows.append({
                "file_name": file_name,
                "state": state,
                "final_state_mode": "relative",
                "final_state": _ns["state_to_relative_final_state"](state),
                "passed": False,
                "notes": "error:{0}".format(exc),
            })
    return rows


def write_csv(rows, path):
    fieldnames = [
        "file_name", "state_label", "object", "x_steps", "y_steps",
        "rotation_steps", "final_state_mode", "final_state_json",
        "passed", "notes",
    ]
    with open(path, "w") as handle:
        writer = csv.DictWriter(handle, fieldnames=fieldnames, lineterminator="\n")
        writer.writeheader()
        for row in rows:
            step = _ns["state_to_step_record"](row["state"])
            writer.writerow({
                "file_name": row["file_name"],
                "state_label": row["state"],
                "object": step["object"],
                "x_steps": step["x_steps"],
                "y_steps": step["y_steps"],
                "rotation_steps": step["rotation_steps"],
                "final_state_mode": row["final_state_mode"],
                "final_state_json": json.dumps(row["final_state"], separators=(",", ":")),
                "passed": row["passed"],
                "notes": row["notes"],
            })


def main():
    states = _ns["generate_states"](_ns["MAX_STEPS"])
    rows = []
    print("Target folder:", TARGET_FOLDER)
    print("Generated states:", len(states))
    for name in sorted(os.listdir(TARGET_FOLDER)):
        if name.lower().endswith(".3dm"):
            print("Processing:", name)
            rows.extend(process_file(os.path.join(TARGET_FOLDER, name), states))

    write_csv(rows, OUTPUT_CSV)
    with open(OUTPUT_JSON, "w") as handle:
        json.dump(rows, handle, indent=2)

    passed = sum(1 for row in rows if row["passed"])
    print("Done. rows={0}, passed={1}, failed={2}".format(
        len(rows), passed, len(rows) - passed))
    print("CSV:", OUTPUT_CSV)
    print("JSON:", OUTPUT_JSON)


try:
    main()
except Exception:
    print(traceback.format_exc())
