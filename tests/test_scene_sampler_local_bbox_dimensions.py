import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class SceneSamplerLocalBBoxDimensionsTests(unittest.TestCase):
    def test_scene_sampler_caches_dimensions_from_local_source_geometry(self):
        source = (ROOT / "room" / "scene_sampler.cs").read_text(encoding="utf-8")

        self.assertIn("public double GroupWidth", source)
        self.assertIn("public double GroupHeight", source)
        self.assertIn("public double GroupCenterX", source)
        self.assertIn("public double GroupCenterY", source)
        self.assertIn("public double VariableWidth", source)
        self.assertIn("public double VariableHeight", source)
        self.assertIn("public double VariableCenterX", source)
        self.assertIn("public double VariableCenterY", source)
        self.assertIn("ComputeLocalLayerMetrics(model.Group)", source)
        self.assertIn("ComputeLocalLayerMetrics(model.Variable)", source)
        self.assertIn("Geometry.GetBoundingBox(true)", source)
        self.assertIn("local Rhino layer geometry bbox", source)

    def test_scene_state_json_exports_asset_dimensions_once_per_model(self):
        source = (ROOT / "room" / "scene_sampler.cs").read_text(encoding="utf-8")

        self.assertIn('"asset_dimensions"', source)
        self.assertIn('"group_asset"', source)
        self.assertIn('"variable_asset"', source)
        self.assertIn('"width"', source)
        self.assertIn('"height"', source)
        self.assertIn('"center_x"', source)
        self.assertIn('"center_y"', source)
        self.assertIn('"unit"', source)
        self.assertIn('"mm"', source)
        self.assertLess(source.index('"asset_dimensions"'), source.index('"placements"'))


if __name__ == "__main__":
    unittest.main()
