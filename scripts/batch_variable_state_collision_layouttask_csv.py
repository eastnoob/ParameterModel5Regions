# -*- coding: utf-8 -*-
"""
Batch collision test for VARIABLE-layer groups in 3dm files.

This copy writes a LayoutTask-facing CSV: each row is one candidate final state,
with explicit x/y/rotation step columns and a final_state_json column matching
LayoutTask's relative final_state object.

Run inside Rhino 8:
  Rhino command: RunPythonScript
  Select this file.

Or run from this Codex/Rhino bridge if Rhino is already connected:
  mcp__rhino.run_python(
      script="exec(compile(open(r'D:\\PROJECTS\\RhinoGH\\ParameterModel5Regions\\scripts\\batch_variable_state_collision.py').read(), r'D:\\PROJECTS\\RhinoGH\\ParameterModel5Regions\\scripts\\batch_variable_state_collision.py', 'exec'))"
  )

The script does not modify source .3dm files. It reads each file into memory,
copies VARIABLE-layer geometry, transforms the copies, tests collisions against
non-VARIABLE geometry, then writes CSV and JSON results.
"""

from __future__ import print_function

import csv
import json
import math
import os
import traceback

import Rhino
from Rhino.FileIO import File3dm
from Rhino.Geometry import (
    BoundingBox,
    Brep,
    Curve,
    Extrusion,
    Mesh,
    Point3d,
    RTree,
    Surface,
    Transform,
    Vector3d,
)
from Rhino.Geometry.Intersect import Intersection


# ----------------------------
# User configuration
# ----------------------------

TARGET_FOLDER = r"D:\PROJECTS\RhinoGH\ParameterModel5Regions\fufurniture_group"
OUTPUT_CSV = os.path.join(TARGET_FOLDER, "variable_state_collision_layouttask_style.csv")
OUTPUT_JSON = os.path.join(TARGET_FOLDER, "variable_state_collision_layouttask_style.json")

VARIABLE_LAYER_NAME = "VARIABLE"

MAX_STEPS = 4
MOVE_UNIT = 500.0
ROTATION_STEP_DEGREES = 45.0

# Movement is exhaustive in -X/+X and -Y/+Y, including simultaneous x/y offsets.
ALLOW_XY_COMBINED_MOVE = True

# Rhino model tolerance is read per file when available; this is the fallback.
DEFAULT_TOLERANCE = 0.01

# Collision checks use bbox overlap first, then exact-ish geometry tests.
# If very large files are slow, raise this a bit, e.g. 0.1 or 1.0.
BBOX_INFLATE = 0.0


class GeometryRecord(object):
    def __init__(self, geometry, name, bbox=None, brep=None, mesh=None):
        self.geometry = geometry
        self.name = name
        self.bbox = bbox if bbox is not None else geometry.GetBoundingBox(True)
        self.brep = brep
        self.mesh = mesh


class EnvironmentIndex(object):
    def __init__(self, records):
        self.records = records
        self.rtree = RTree()
        for i, record in enumerate(records):
            if record.bbox.IsValid:
                self.rtree.Insert(record.bbox, i)

    def search(self, bbox):
        ids = []

        def callback(sender, args):
            ids.append(args.Id)

        self.rtree.Search(bbox, callback)
        return [self.records[i] for i in ids]


# ----------------------------
# State generation and parsing
# ----------------------------

def generate_states(max_steps):
    """Return unique compact final-state strings with total_used_steps <= max_steps."""
    states = []
    seen = set()

    max_move_steps = min(2, max_steps)
    max_rotation_steps = min(2, max_steps)

    for x_steps in range(-max_move_steps, max_move_steps + 1):
        for y_steps in range(-max_move_steps, max_move_steps + 1):
            if not ALLOW_XY_COMBINED_MOVE and x_steps and y_steps:
                continue

            move_cost = abs(x_steps) + abs(y_steps)

            # No rotation.
            if move_cost <= max_steps:
                add_state(states, seen, x_steps, y_steps, 0)

            # Left/right rotations. Positive means Rhino CCW around +Z.
            for direction in (-1, 1):
                for r_steps_abs in range(1, max_rotation_steps + 1):
                    if move_cost + r_steps_abs <= max_steps:
                        add_state(states, seen, x_steps, y_steps, direction * r_steps_abs)

    return states


def add_state(states, seen, x_steps, y_steps, rotation_steps):
    state = format_state(x_steps, y_steps, rotation_steps)
    if state not in seen:
        seen.add(state)
        states.append(state)


def format_state(x_steps, y_steps, rotation_steps):
    parts = []
    if x_steps:
        parts.append(format_signed_step("x", x_steps))
    if y_steps:
        parts.append(format_signed_step("y", y_steps))
    if rotation_steps > 0:
        parts.append("L+{0}".format(rotation_steps))
    elif rotation_steps < 0:
        parts.append("R+{0}".format(abs(rotation_steps)))
    return ",".join(parts) if parts else "origin"


def format_signed_step(axis, steps):
    if steps > 0:
        return "{0}+{1}".format(axis, steps)
    return "{0}{1}".format(axis, steps)


def parse_state(state):
    x_steps = 0
    y_steps = 0
    rotation_steps = 0

    if state == "origin":
        return x_steps, y_steps, rotation_steps

    for token in state.split(","):
        token = token.strip()
        if token.startswith("x+") or token.startswith("x-"):
            x_steps = int(token[1:])
        elif token.startswith("y+") or token.startswith("y-"):
            y_steps = int(token[1:])
        elif token.startswith("L+"):
            rotation_steps = int(token[2:])
        elif token.startswith("R+"):
            rotation_steps = -int(token[2:])
        else:
            raise ValueError("Unsupported state token: {0}".format(token))

    return x_steps, y_steps, rotation_steps


def state_to_relative_final_state(state):
    x_steps, y_steps, rotation_steps = parse_state(state)
    layouttask_rotation_steps = -rotation_steps
    return {
        "variable_group": {
            "dx_steps": x_steps,
            "dy_steps": y_steps,
            "rotation_steps": layouttask_rotation_steps,
        }
    }


def state_to_step_record(state):
    x_steps, y_steps, rotation_steps = parse_state(state)
    layouttask_rotation_steps = -rotation_steps
    return {
        "object": "variable_group",
        "x_steps": x_steps,
        "y_steps": y_steps,
        "rotation_steps": layouttask_rotation_steps,
    }


def state_to_transform(state, center):
    """Rotate around the original group bbox center first, then translate in world XY."""
    x_steps, y_steps, rotation_steps = parse_state(state)
    angle = math.radians(rotation_steps * ROTATION_STEP_DEGREES)
    rotation = Transform.Rotation(angle, Vector3d.ZAxis, center)
    translation = Transform.Translation(x_steps * MOVE_UNIT, y_steps * MOVE_UNIT, 0.0)

    # RhinoCommon composes transforms right-to-left for point multiplication.
    # translation * rotation means: rotate about original center, then move.
    return translation * rotation


# ----------------------------
# File and geometry helpers
# ----------------------------

def find_layer(file3dm, layer_name):
    wanted = layer_name.lower()
    for layer in file3dm.AllLayers:
        if layer.Name.lower() == wanted or layer.FullPath.lower() == wanted:
            return layer
    return None


def get_objects_by_layer(file3dm, variable_layer):
    variable = []
    environment = []

    for obj in file3dm.Objects:
        if obj is None or obj.Geometry is None:
            continue
        if obj.Attributes.LayerIndex == variable_layer.Index:
            variable.append(obj)
        else:
            environment.append(obj)

    return variable, environment


def duplicate_geometry(geometry):
    dup = geometry.Duplicate()
    if dup is None:
        return None
    return dup


def transformed_variable_geometries(variable_objects, xform):
    out = []
    for obj in variable_objects:
        geom = duplicate_geometry(obj.Geometry)
        if geom is None:
            continue
        geom.Transform(xform)
        out.append(geom)
    return out


def group_bbox_center(variable_objects):
    bbox = BoundingBox.Empty
    for obj in variable_objects:
        geom_bbox = obj.Geometry.GetBoundingBox(True)
        bbox.Union(geom_bbox)
    if not bbox.IsValid:
        return Point3d.Origin
    return bbox.Center


def get_model_tolerance(file3dm):
    try:
        tol = float(file3dm.Settings.ModelAbsoluteTolerance)
        if tol > 0:
            return tol
    except Exception:
        pass
    return DEFAULT_TOLERANCE


def bbox_might_collide(a_bbox, b_bbox, tolerance):
    bb_a = BoundingBox(a_bbox.Min, a_bbox.Max)
    bb_b = BoundingBox(b_bbox.Min, b_bbox.Max)
    if not bb_a.IsValid or not bb_b.IsValid:
        return True
    inflate = max(BBOX_INFLATE, tolerance)
    bb_a.Inflate(inflate)
    bb_b.Inflate(inflate)
    return (
        bb_a.Min.X <= bb_b.Max.X and bb_a.Max.X >= bb_b.Min.X and
        bb_a.Min.Y <= bb_b.Max.Y and bb_a.Max.Y >= bb_b.Min.Y and
        bb_a.Min.Z <= bb_b.Max.Z and bb_a.Max.Z >= bb_b.Min.Z
    )


def to_brep(geom):
    if isinstance(geom, Brep):
        return geom
    if isinstance(geom, Extrusion):
        return geom.ToBrep()
    if isinstance(geom, Surface):
        return geom.ToBrep()
    return None


def to_mesh(geom):
    if isinstance(geom, Mesh):
        return geom

    brep = to_brep(geom)
    if brep is None:
        return None

    meshes = Mesh.CreateFromBrep(brep, Rhino.Geometry.MeshingParameters.Default)
    if not meshes:
        return None

    joined = Mesh()
    for mesh in meshes:
        joined.Append(mesh)
    joined.Normals.ComputeNormals()
    joined.Compact()
    return joined


def sequence_count(value):
    if value is None:
        return 0
    if hasattr(value, "Count"):
        return value.Count
    try:
        return len(value)
    except Exception:
        return 0


def curve_collides_with_geometry(curve, other, tolerance):
    other_brep = to_brep(other)
    if other_brep is not None:
        events = Intersection.CurveBrep(curve, other_brep, tolerance)
        return sequence_count(events) > 0

    other_curve = other if isinstance(other, Curve) else None
    if other_curve is not None:
        events = Intersection.CurveCurve(curve, other_curve, tolerance, tolerance)
        return sequence_count(events) > 0

    return False


def brep_collides_with_brep(a, b, tolerance):
    # Surface/surface intersections catch crossing. Point-in-solid catches full containment.
    result = Intersection.BrepBrep(a, b, tolerance)
    rc = False
    curves = []
    points = []

    if isinstance(result, tuple):
        if len(result) == 3:
            rc, curves, points = result
        elif len(result) == 2:
            curves, points = result
            rc = True
    else:
        rc = bool(result)

    if rc and ((curves is not None and len(curves) > 0) or (points is not None and len(points) > 0)):
        return True

    if a.IsSolid and b.IsSolid:
        a_center = a.GetBoundingBox(True).Center
        b_center = b.GetBoundingBox(True).Center
        try:
            if b.IsPointInside(a_center, tolerance, True):
                return True
            if a.IsPointInside(b_center, tolerance, True):
                return True
        except Exception:
            pass

    return False


def mesh_collides_with_mesh(a, b):
    # MeshMeshFast returns polylines for intersecting meshes. It will not catch all
    # containment cases, so bbox + optional Brep path is still preferred for Breps.
    try:
        polylines = Intersection.MeshMeshFast(a, b)
        return polylines is not None and len(polylines) > 0
    except Exception:
        return False


def geometries_collide(a_record, b_record, tolerance):
    if not bbox_might_collide(a_record.bbox, b_record.bbox, tolerance):
        return False, "bbox_clear"

    a = a_record.geometry
    b = b_record.geometry

    if isinstance(a, Curve):
        return curve_collides_with_geometry(a, b, tolerance), "curve"
    if isinstance(b, Curve):
        return curve_collides_with_geometry(b, a, tolerance), "curve"

    brep_a = a_record.brep if a_record.brep is not None else to_brep(a)
    brep_b = b_record.brep if b_record.brep is not None else to_brep(b)
    if brep_a is not None and brep_b is not None:
        return brep_collides_with_brep(brep_a, brep_b, tolerance), "brep"

    mesh_a = a_record.mesh if a_record.mesh is not None else to_mesh(a)
    mesh_b = b_record.mesh if b_record.mesh is not None else to_mesh(b)
    if mesh_a is not None and mesh_b is not None:
        return mesh_collides_with_mesh(mesh_a, mesh_b), "mesh"

    # Conservative fallback: bbox overlap means possible collision.
    return True, "bbox_only_unsupported:{0}/{1}".format(a.ObjectType, b.ObjectType)


def make_environment_records(environment_objects):
    records = []
    for obj in environment_objects:
        geom = obj.Geometry
        if geom is None:
            continue
        name = obj.Attributes.Name or obj.Id.ToString()
        brep = to_brep(geom)
        records.append(GeometryRecord(geom, name, brep=brep))
    return records


def make_variable_records(variable_geometries):
    records = []
    for i, geom in enumerate(variable_geometries):
        brep = to_brep(geom)
        records.append(GeometryRecord(geom, "variable_{0}".format(i), brep=brep))
    return records


def inflated_bbox(bbox, tolerance):
    out = BoundingBox(bbox.Min, bbox.Max)
    out.Inflate(max(BBOX_INFLATE, tolerance))
    return out


def collision_for_state(variable_records, environment_index, tolerance):
    notes = []

    for vrec in variable_records:
        candidate_env = environment_index.search(inflated_bbox(vrec.bbox, tolerance))
        for env_rec in candidate_env:
            collides, method = geometries_collide(vrec, env_rec, tolerance)
            if collides:
                notes.append("collision:{0}:{1}".format(method, env_rec.name))
                return True, "; ".join(notes)

    return False, ""


def process_file(path, states):
    rows = []
    file_name = os.path.basename(path)
    file3dm = File3dm.Read(path)
    if file3dm is None:
        return [{"file_name": file_name, "state": "origin", "passed": False, "notes": "failed to read 3dm"}]

    variable_layer = find_layer(file3dm, VARIABLE_LAYER_NAME)
    if variable_layer is None:
        return [{"file_name": file_name, "state": "origin", "passed": False, "notes": "VARIABLE layer not found"}]

    variable_objects, environment_objects = get_objects_by_layer(file3dm, variable_layer)
    if not variable_objects:
        return [{"file_name": file_name, "state": "origin", "passed": False, "notes": "VARIABLE layer empty"}]

    tolerance = get_model_tolerance(file3dm)
    center = group_bbox_center(variable_objects)
    environment_records = make_environment_records(environment_objects)
    environment_index = EnvironmentIndex(environment_records)

    for state in states:
        try:
            xform = state_to_transform(state, center)
            moved = transformed_variable_geometries(variable_objects, xform)
            variable_records = make_variable_records(moved)
            has_collision, note = collision_for_state(variable_records, environment_index, tolerance)
            rows.append({
                "file_name": file_name,
                "state": state,
                "final_state_mode": "relative",
                "final_state": state_to_relative_final_state(state),
                "passed": not has_collision,
                "notes": note,
            })
        except Exception as exc:
            rows.append({
                "file_name": file_name,
                "state": state,
                "final_state_mode": "relative",
                "final_state": state_to_relative_final_state(state),
                "passed": False,
                "notes": "error:{0}".format(exc),
            })

    return rows


def write_csv(rows, path):
    fieldnames = [
        "file_name",
        "state_label",
        "object",
        "x_steps",
        "y_steps",
        "rotation_steps",
        "final_state_mode",
        "final_state_json",
        "passed",
        "notes",
    ]

    with open(path, "w") as f:
        writer = csv.DictWriter(f, fieldnames=fieldnames, lineterminator="\n")
        writer.writeheader()
        for row in rows:
            step_record = state_to_step_record(row["state"])
            writer.writerow({
                "file_name": row["file_name"],
                "state_label": row["state"],
                "object": step_record["object"],
                "x_steps": step_record["x_steps"],
                "y_steps": step_record["y_steps"],
                "rotation_steps": step_record["rotation_steps"],
                "final_state_mode": row["final_state_mode"],
                "final_state_json": json.dumps(row["final_state"], separators=(",", ":")),
                "passed": row["passed"],
                "notes": row["notes"],
            })


def write_json(rows, path):
    with open(path, "w") as f:
        json.dump(rows, f, indent=2)


def main():
    states = generate_states(MAX_STEPS)
    all_rows = []

    print("Target folder: {0}".format(TARGET_FOLDER))
    print("Generated states: {0}".format(len(states)))

    for name in sorted(os.listdir(TARGET_FOLDER)):
        if not name.lower().endswith(".3dm"):
            continue
        path = os.path.join(TARGET_FOLDER, name)
        print("Processing {0}".format(name))
        all_rows.extend(process_file(path, states))

    write_csv(all_rows, OUTPUT_CSV)
    write_json(all_rows, OUTPUT_JSON)

    passed = sum(1 for row in all_rows if row["passed"])
    failed = len(all_rows) - passed
    print("Done. rows={0}, passed={1}, failed={2}".format(len(all_rows), passed, failed))
    print("CSV: {0}".format(OUTPUT_CSV))
    print("JSON: {0}".format(OUTPUT_JSON))


if __name__ == "__main__":
    try:
        main()
    except Exception:
        print(traceback.format_exc())
