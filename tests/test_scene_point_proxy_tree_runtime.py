import json
import math
import sys
import types
import unittest
from pathlib import Path
from unittest.mock import patch


ROOT = Path(__file__).resolve().parents[1]
TREE_SCRIPT = ROOT / "room" / "scene_point_proxy_tree.py"
FRAME_KEY = "AFL_SLOT_LOCAL_TO_WORLD"


class _IdentityDescriptor:
    def __get__(self, instance, owner):
        return owner()


class _Transform:
    Identity = _IdentityDescriptor()

    def __init__(self, values=None):
        values = values or (
            1, 0, 0, 0,
            0, 1, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, 1,
        )
        for row in range(4):
            for column in range(4):
                setattr(self, "M{}{}".format(row, column), values[row * 4 + column])

    @property
    def IsValid(self):
        return all(math.isfinite(getattr(self, "M{}{}".format(r, c))) for r in range(4) for c in range(4))

    @property
    def IsAffine(self):
        return [self.M30, self.M31, self.M32, self.M33] == [0, 0, 0, 1]

    def TryGetInverse(self):
        # Rhino computes the real inverse in integration tests; this stub models success/failure.
        determinant = (self.M00 * (self.M11 * self.M22 - self.M12 * self.M21)
                       - self.M01 * (self.M10 * self.M22 - self.M12 * self.M20)
                       + self.M02 * (self.M10 * self.M21 - self.M11 * self.M20))
        return determinant != 0, _Transform.Identity

    @staticmethod
    def Multiply(left, right):
        a = [[getattr(left, "M{}{}".format(r, c)) for c in range(4)] for r in range(4)]
        b = [[getattr(right, "M{}{}".format(r, c)) for c in range(4)] for r in range(4)]
        values = [sum(a[r][k] * b[k][c] for k in range(4)) for r in range(4) for c in range(4)]
        return _Transform(values)

    def as_values(self):
        return [getattr(self, "M{}{}".format(r, c)) for r in range(4) for c in range(4)]


class _GHPath(tuple):
    def __new__(cls, *indices):
        return tuple.__new__(cls, indices)


class _DataTree:
    def __init__(self):
        self.branches = {}

    @classmethod
    def __class_getitem__(cls, _item):
        return cls

    def EnsurePath(self, path):
        self.branches.setdefault(path, [])

    def Add(self, value, path):
        self.branches.setdefault(path, []).append(value)


class _UserDictionary(dict):
    def Set(self, key, value):
        self[key] = value

    def GetString(self, key):
        return self[key]


class _Geometry:
    def __init__(self, corners, applied_transform=None):
        self.corners = list(corners)
        self.applied_transform = applied_transform or _Transform.Identity
        self.UserDictionary = _UserDictionary()

    def Duplicate(self):
        duplicate = _Geometry(self.corners, self.applied_transform)
        duplicate.UserDictionary.update(self.UserDictionary)
        return duplicate

    def Transform(self, transform):
        self.applied_transform = _Transform.Multiply(transform, self.applied_transform)
        self.corners = [_apply(self.applied_transform, point) for point in self.corners]
        self.applied_transform = _Transform.Identity
        return True

    def GetBoundingBox(self, _accurate):
        xs, ys, zs = zip(*self.corners)
        return types.SimpleNamespace(
            IsValid=True,
            Min=types.SimpleNamespace(X=min(xs), Y=min(ys), Z=min(zs)),
            Max=types.SimpleNamespace(X=max(xs), Y=max(ys), Z=max(zs)),
        )


def _apply(transform, point):
    values = transform.as_values()
    x, y, z = point
    return (
        values[0] * x + values[1] * y + values[2] * z + values[3],
        values[4] * x + values[5] * y + values[6] * z + values[7],
        values[8] * x + values[9] * y + values[10] * z + values[11],
    )


class _Attributes:
    Name = "BODY_PROXY"

    def GetUserString(self, key):
        return "Proxy" if key == "Role" else "BODY_PROXY"


class _Definition:
    def __init__(self, name, geometry):
        self.Name = name
        self.Id = name
        self.geometry = geometry

    def GetObjects(self):
        return [types.SimpleNamespace(Geometry=self.geometry, Attributes=_Attributes())]


class _DefinitionTable:
    def __init__(self, definitions):
        self.definitions = definitions

    def Find(self, name, _ignore_case):
        return self.definitions.get(name)


class ScenePointProxyTreeRuntimeTests(unittest.TestCase):
    def _run_script(self, contexts):
        local_geometry = _Geometry(
            [
                (x, y, z)
                for x in (-100.0, 100.0)
                for y in (-40.0, 40.0)
                for z in (0.0, 1800.0)
            ]
        )
        definitions = {
            "IPE::M04::GROUP": _Definition("IPE::M04::GROUP", local_geometry),
            "IPE::M04::VARIABLE": _Definition("IPE::M04::VARIABLE", local_geometry),
        }
        rhino = types.ModuleType("Rhino")
        rhino.RhinoDoc = types.SimpleNamespace(
            ActiveDoc=types.SimpleNamespace(InstanceDefinitions=_DefinitionTable(definitions))
        )
        rhino.Geometry = types.SimpleNamespace(
            Transform=_Transform,
            InstanceReferenceGeometry=type("InstanceReferenceGeometry", (), {}),
        )
        grasshopper = types.ModuleType("Grasshopper")
        grasshopper.DataTree = _DataTree
        grasshopper_kernel = types.ModuleType("Grasshopper.Kernel")
        grasshopper_kernel_data = types.ModuleType("Grasshopper.Kernel.Data")
        grasshopper_kernel_data.GH_Path = _GHPath
        namespace = {
            "__name__": "scene_point_proxy_tree_test",
            "block_context_json": json.dumps(contexts),
            "proxy_name": "BODY_PROXY",
        }
        modules = {
            "Rhino": rhino,
            "Grasshopper": grasshopper,
            "Grasshopper.Kernel": grasshopper_kernel,
            "Grasshopper.Kernel.Data": grasshopper_kernel_data,
        }
        with patch.dict(sys.modules, modules):
            exec(compile(TREE_SCRIPT.read_text(encoding="utf-8"), str(TREE_SCRIPT), "exec"), namespace)
        return namespace

    @staticmethod
    def _frame(angle_degrees, x, y):
        import math as _math

        angle = _math.radians(angle_degrees)
        cosine, sine = _math.cos(angle), _math.sin(angle)
        return [
            cosine, -sine, 0, x,
            sine, cosine, 0, y,
            0, 0, 1, 0,
            0, 0, 0, 1,
        ]

    def _contexts(self, group_frame, variable_frame):
        return [
            {
                "point_index": 1,
                "point_id": "P01",
                "model_id": "M04",
                "part": "GROUP",
                "block_definition_name": "IPE::M04::GROUP",
                "final_transform": group_frame,
            },
            {
                "point_index": 1,
                "point_id": "P01",
                "model_id": "M04",
                "part": "VARIABLE",
                "block_definition_name": "IPE::M04::VARIABLE",
                "final_transform": variable_frame,
            },
        ]

    def test_group_and_variable_keep_world_poses_but_share_rotated_group_frame(self):
        group = self._frame(45, -6987.821, 17487.821)
        variable = self._frame(-45, -6634.2676, 17841.3744)
        result = self._run_script(self._contexts(group, variable))

        group_geometry = result["group_proxy_tree"].branches[_GHPath(1)][0]
        variable_geometry = result["variable_proxy_tree"].branches[_GHPath(1)][0]
        group_metadata = group_geometry.UserDictionary.GetString(FRAME_KEY)
        variable_metadata = variable_geometry.UserDictionary.GetString(FRAME_KEY)

        self.assertEqual(group_metadata, variable_metadata)
        self.assertEqual([float(value) for value in group_metadata.split(",")], group)
        self.assertNotEqual(group_geometry.GetBoundingBox(True).Min.X, variable_geometry.GetBoundingBox(True).Min.X)
        self.assertTrue(result["notes"].find("ERROR:") < 0, result["notes"])

    def test_noninvertible_and_projective_frames_fail_before_emitting_geometry(self):
        singular = self._frame(0, 0, 0)
        singular[0] = 0
        projective = self._frame(45, 0, 0)
        projective[12] = 0.01
        for invalid in (singular, projective):
            with self.subTest(matrix=invalid):
                result = self._run_script(self._contexts(invalid, self._frame(-45, 10, 20)))
                self.assertIn("ERROR:", result["notes"])
                self.assertEqual(sum(map(len, result["group_proxy_tree"].branches.values())), 0)
                self.assertEqual(sum(map(len, result["variable_proxy_tree"].branches.values())), 0)

    def test_frame_is_invariant_under_context_order_angle_and_large_translation(self):
        for angle in (0, 45, 90, -135):
            with self.subTest(angle=angle):
                group = self._frame(angle, 1e9, -1e9)
                contexts = self._contexts(group, self._frame(angle + 90, 1e9 + 500, -1e9))
                for entries in (contexts, contexts[::-1]):
                    result = self._run_script(entries)
                    self.assertNotIn("ERROR:", result["notes"])
                    for name in ("group_proxy_tree", "variable_proxy_tree"):
                        geom = result[name].branches[_GHPath(1)][0]
                        self.assertEqual([float(x) for x in geom.UserDictionary.GetString(FRAME_KEY).split(",")], group)

    def test_missing_group_frame_fails_before_emitting_geometry(self):
        contexts = self._contexts(self._frame(45, -6987.821, 17487.821), self._frame(45, -6634.2676, 17841.3744))
        contexts = [context for context in contexts if context["part"] != "GROUP"]
        result = self._run_script(contexts)

        self.assertIn("ERROR:", result["notes"])
        self.assertEqual(sum(len(items) for items in result["group_proxy_tree"].branches.values()), 0)
        self.assertEqual(sum(len(items) for items in result["variable_proxy_tree"].branches.values()), 0)

    def test_invalid_group_frame_fails_before_emitting_geometry(self):
        invalid = self._frame(45, -6987.821, 17487.821)
        invalid[7] = float("nan")
        result = self._run_script(self._contexts(invalid, self._frame(45, -6634.2676, 17841.3744)))

        self.assertIn("ERROR:", result["notes"])
        self.assertEqual(sum(len(items) for items in result["group_proxy_tree"].branches.values()), 0)
        self.assertEqual(sum(len(items) for items in result["variable_proxy_tree"].branches.values()), 0)

    def test_conflicting_group_frames_for_one_slot_fail_before_emitting_geometry(self):
        contexts = self._contexts(self._frame(45, -6987.821, 17487.821), self._frame(45, -6634.2676, 17841.3744))
        conflict = dict(contexts[0])
        conflict["final_transform"] = self._frame(0, -6987.821, 17487.821)
        contexts.append(conflict)
        result = self._run_script(contexts)

        self.assertIn("ERROR:", result["notes"])
        self.assertEqual(sum(len(items) for items in result["group_proxy_tree"].branches.values()), 0)
        self.assertEqual(sum(len(items) for items in result["variable_proxy_tree"].branches.values()), 0)


if __name__ == "__main__":
    unittest.main()
