import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class BlockProxyExtractorSourceTests(unittest.TestCase):
    def test_scene_sampler_exposes_block_context_json_output(self):
        source = (ROOT / "room" / "scene_sampler.cs").read_text(encoding="utf-8")

        self.assertIn("ref object block_context_json", source)
        self.assertIn('block_context_json = "";', source)
        self.assertIn("BuildBlockContextJson(", source)
        self.assertIn('"block_definition_name"', source)
        self.assertIn('"final_transform"', source)

    def test_deploy_script_wires_proxy_extractor_and_keeps_point_angle_sliders(self):
        source = (ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs").read_text(encoding="utf-8")

        self.assertIn('ParamSpec.Output("block_context_json"', source)
        self.assertIn('"BlockProxyExtractor"', source)
        self.assertIn('"proxy_group_BODY_PROXY"', source)
        self.assertIn('Wire(sampler, "block_context_json"', source)
        self.assertIn('"sampler_p01_angle_index_slider"', source)
        self.assertIn('"sampler_p05_angle_index_slider"', source)
        self.assertIn("StimuliGenerator Vars rewired", source)

    def test_extracts_proxy_geometry_from_block_context(self):
        source = (ROOT / "room" / "block_proxy_extractor.py").read_text(encoding="utf-8")

        self.assertIn("json.loads(block_context_json", source)
        self.assertIn('context.get("block_definition_name"', source)
        self.assertIn('context.get("final_transform"', source)
        self.assertIn('role_proxy = attrs.GetUserString("Role") == "Proxy"', source)
        self.assertIn('attrs.GetUserString("ProxyGroup")', source)
        self.assertIn("definition_group(idef.Name)", source)
        self.assertIn("inside_proxy", source)
        self.assertIn("InstanceReferenceGeometry", source)
        self.assertIn("Transform.Multiply(xform, geom.Xform)", source)
        self.assertIn('proxy_group else "BODY_PROXY"', source)
        self.assertIn("proxy_geometry.Add(geom, path)", source)
        self.assertIn('proxy_notes = "\\n".join(notes)', source)
        self.assertNotIn("BLOCK_PARAM_ID", source)


if __name__ == "__main__":
    unittest.main()
