import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SELECTOR = ROOT / "room" / "point_proxy_selector.py"
DEPLOY = ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs"


class PointProxySelectorSourceTests(unittest.TestCase):
    def test_selector_script_declares_expected_inputs_and_outputs(self):
        source = SELECTOR.read_text(encoding="utf-8")

        self.assertIn("block_context_json", source)
        self.assertIn("point_index", source)
        self.assertIn("part", source)
        self.assertIn("proxy_name", source)
        self.assertIn("selected_instance_context_json", source)
        self.assertIn("proxy_geometry", source)
        self.assertIn("proxy_metadata_json", source)
        self.assertIn("selector_notes", source)

    def test_selector_filters_by_numeric_point_and_part(self):
        source = SELECTOR.read_text(encoding="utf-8")

        self.assertIn("wanted_point = to_int(point_index, 1)", source)
        self.assertIn('int(context.get("point_index", 0)) != wanted_point', source)
        self.assertIn('wanted_part = norm(part or "BOTH")', source)
        self.assertIn('wanted_part not in ("", "BOTH")', source)
        self.assertIn('norm(context.get("part", "")) != wanted_part', source)

    def test_selector_supports_empty_proxy_name_as_all_proxies(self):
        source = SELECTOR.read_text(encoding="utf-8")

        self.assertIn("wanted_proxy = str(proxy_name or '').strip()", source)
        self.assertIn("if wanted and", source)
        self.assertIn("if not wanted:", source)

    def test_selector_outputs_point_part_tree_paths_and_metadata(self):
        source = SELECTOR.read_text(encoding="utf-8")

        self.assertIn('part_index(context.get("part", ""))', source)
        self.assertIn("GH_Path(wanted_point, branch_part)", source)
        self.assertIn('"point_index"', source)
        self.assertIn('"point_id"', source)
        self.assertIn('"model_id"', source)
        self.assertIn('"file_name"', source)
        self.assertIn('"part"', source)
        self.assertIn('"proxy_name"', source)
        self.assertIn('"nested_block_path"', source)
        self.assertIn('"world_bbox"', source)

    def test_selector_recurses_nested_block_instances(self):
        source = SELECTOR.read_text(encoding="utf-8")

        self.assertIn("InstanceReferenceGeometry", source)
        self.assertIn("Transform.Multiply(xform, geom.Xform)", source)
        self.assertIn("path + [child.Name]", source)
        self.assertIn('attrs.GetUserString("Role") == "Proxy"', source)
        self.assertIn('attrs.GetUserString("ProxyGroup")', source)

    def test_deploy_script_places_and_wires_point_proxy_selector(self):
        source = DEPLOY.read_text(encoding="utf-8")

        self.assertIn('"PointProxySelector"', source)
        self.assertIn(r'@"room\point_proxy_selector.py"', source)
        self.assertIn('ParamSpec.Input("point_index"', source)
        self.assertIn('ParamSpec.Input("part"', source)
        self.assertIn('ParamSpec.Input("proxy_name"', source)
        self.assertIn('ParamSpec.Output("selected_instance_context_json"', source)
        self.assertIn('ParamSpec.Output("proxy_metadata_json"', source)
        self.assertIn('"proxy_selector_point_index"', source)
        self.assertIn('"proxy_selector_part"', source)
        self.assertIn('"proxy_selector_name"', source)
        self.assertIn('Wire(sampler, "block_context_json", pointProxySelector, "block_context_json");', source)


if __name__ == "__main__":
    unittest.main()
