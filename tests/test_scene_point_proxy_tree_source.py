import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
TREE = ROOT / "room" / "scene_point_proxy_tree.py"
DEPLOY = ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs"


class ScenePointProxyTreeSourceTests(unittest.TestCase):
    def test_tree_script_declares_interface_and_comments(self):
        source = TREE.read_text(encoding="utf-8")

        self.assertIn("block_context_json", source)
        self.assertIn("proxy_name", source)
        self.assertIn("group_proxy_tree", source)
        self.assertIn("variable_proxy_tree", source)
        self.assertIn("all_proxy_tree", source)
        self.assertIn("proxy_metadata_json", source)
        self.assertIn("notes", source)
        self.assertIn("# Tree contract:", source)
        self.assertIn("# Proxy matching:", source)

    def test_tree_script_loops_over_five_points_and_creates_empty_branches(self):
        source = TREE.read_text(encoding="utf-8")

        self.assertIn("for point in range(1, 6):", source)
        self.assertIn("ensure_branch(group_proxy_tree, GH_Path(point))", source)
        self.assertIn("ensure_branch(variable_proxy_tree, GH_Path(point))", source)
        self.assertIn("ensure_branch(all_proxy_tree, GH_Path(point, 0))", source)
        self.assertIn("ensure_branch(all_proxy_tree, GH_Path(point, 1))", source)

    def test_tree_script_splits_group_and_variable_outputs(self):
        source = TREE.read_text(encoding="utf-8")

        self.assertIn('if part == "GROUP":', source)
        self.assertIn("group_proxy_tree.Add(row[\"geometry\"], GH_Path(point))", source)
        self.assertIn('elif part == "VARIABLE":', source)
        self.assertIn("variable_proxy_tree.Add(row[\"geometry\"], GH_Path(point))", source)
        self.assertIn("all_proxy_tree.Add(row[\"geometry\"], GH_Path(point, branch_part))", source)

    def test_tree_script_supports_proxy_name_filter_and_metadata(self):
        source = TREE.read_text(encoding="utf-8")

        self.assertIn("wanted_proxy = str(proxy_name or '').strip()", source)
        self.assertIn("if not wanted:", source)
        self.assertIn('"point_index"', source)
        self.assertIn('"point_id"', source)
        self.assertIn('"model_id"', source)
        self.assertIn('"part"', source)
        self.assertIn('"proxy_name"', source)
        self.assertIn('"nested_block_path"', source)
        self.assertIn('"world_bbox"', source)

    def test_tree_script_recurses_nested_block_instances(self):
        source = TREE.read_text(encoding="utf-8")

        self.assertIn("InstanceReferenceGeometry", source)
        self.assertIn("Transform.Multiply(xform, geom.Xform)", source)
        self.assertIn("path + [child.Name]", source)
        self.assertIn('attrs.GetUserString("Role") == "Proxy"', source)
        self.assertIn('attrs.GetUserString("ProxyGroup")', source)

    def test_deploy_script_places_and_wires_scene_point_proxy_tree(self):
        source = DEPLOY.read_text(encoding="utf-8")

        self.assertIn('"ScenePointProxyTree"', source)
        self.assertIn(r'@"room\scene_point_proxy_tree.py"', source)
        self.assertIn('ParamSpec.Input("block_context_json"', source)
        self.assertIn('ParamSpec.Input("proxy_name"', source)
        self.assertIn('ParamSpec.Output("group_proxy_tree"', source)
        self.assertIn('ParamSpec.Output("variable_proxy_tree"', source)
        self.assertIn('ParamSpec.Output("all_proxy_tree"', source)
        self.assertIn('"scene_point_proxy_tree_name"', source)
        self.assertIn('Wire(sampler, "block_context_json", scenePointProxyTree, "block_context_json");', source)


if __name__ == "__main__":
    unittest.main()
