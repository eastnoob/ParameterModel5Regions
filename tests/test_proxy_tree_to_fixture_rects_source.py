import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
ADAPTER = ROOT / "room" / "proxy_tree_to_fixture_rects.py"
DEPLOY = ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs"


class ProxyTreeToFixtureRectsSourceTests(unittest.TestCase):
    def test_adapter_declares_expected_interface_and_record_format(self):
        source = ADAPTER.read_text(encoding="utf-8")

        self.assertIn("proxy_tree", source)
        self.assertIn("fixture_rects", source)
        self.assertIn("notes", source)
        self.assertIn("# Adapter contract:", source)
        self.assertIn("owner=<id>;minX=<x0>;minY=<y0>;maxX=<x1>;maxY=<y1>", source)

    def test_adapter_uses_world_bbox_and_point_owner(self):
        source = ADAPTER.read_text(encoding="utf-8")

        self.assertIn("geom.GetBoundingBox(True)", source)
        self.assertIn("output_path_from_path(path)", source)
        self.assertIn("owner_from_path(path, item_index)", source)
        self.assertIn("return 1 if int(path[1]) == 0 else 2", source)
        self.assertIn('"owner={};minX={};minY={};maxX={};maxY={}"', source)
        self.assertIn("bbox.Min.X", source)
        self.assertIn("bbox.Max.Y", source)

    def test_deploy_wires_adapter_to_grouped_region_generator(self):
        source = DEPLOY.read_text(encoding="utf-8")

        self.assertIn('"ProxyTreeToFixtureRects"', source)
        self.assertIn(r'@"room\proxy_tree_to_fixture_rects.py"', source)
        self.assertIn('Wire(scenePointProxyTree, "all_proxy_tree", proxyTreeToFixtureRects, "proxy_tree");', source)
        self.assertIn('Wire(proxyTreeToFixtureRects, "fixture_rects", groupedRegionGenerator, "FixtureRects");', source)
        self.assertIn('SetInputMapping(groupedRegionGenerator, "FixtureRects", GH_DataMapping.None);', source)
        self.assertIn('"region_focus_id"', source)
        self.assertIn('"region_context_id"', source)


if __name__ == "__main__":
    unittest.main()
