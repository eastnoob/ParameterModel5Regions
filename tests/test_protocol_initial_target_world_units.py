import unittest
import sys
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from scripts.assemble_protocol_batch_from_stimuli_csv import assemble, load_rows


class ProtocolInitialTargetWorldUnitsTests(unittest.TestCase):
    def test_furniture_formatter_writes_variable_initial_pose_separate_from_target(self):
        source = (ROOT / "room" / "protocol" / "FurnitureProtocolFormatter.cs").read_text(encoding="utf-8")

        self.assertIn("private JsonObject BuildPose(double x, double y, double rotationDeg)", source)
        self.assertIn('["initial"] = BuildPose(basePoint.X, basePoint.Y, angleDeg)', source)
        self.assertIn('["x"] = basePoint.X', source)
        self.assertIn('["y"] = basePoint.Y', source)
        self.assertIn('["rotation"] = angleDeg', source)
        self.assertIn('["rotation_deg"] = rotationDeg', source)
        self.assertIn('["x"] = variableX', source)
        self.assertIn('["y"] = variableY', source)
        self.assertIn('["rotation_deg"] = variableRotation', source)
        self.assertNotIn('["width"] = defaultWidth', source)
        self.assertNotIn('["height"] = defaultHeight', source)
        self.assertNotIn("default_width", source)
        self.assertNotIn("default_height", source)
        self.assertNotIn(
            '["x"] = variableX,\n'
            '                    ["y"] = variableY,\n'
            '                    ["rotation"] = variableRotation',
            source,
        )
        self.assertNotIn('["scoring"]', source)

    def test_deploy_scripts_do_not_seed_placeholder_object_asset_dimensions(self):
        for relative in (
            "scripts/deploy_active_gh_scene_pipeline.cs",
            "scripts/deploy_protocol_formatters_to_gh.cs",
        ):
            source = (ROOT / relative).read_text(encoding="utf-8")
            self.assertNotIn("default_width", source, relative)
            self.assertNotIn("default_height", source, relative)

    def test_room_formatter_declares_rhino_mm_world_units(self):
        source = (ROOT / "room" / "protocol" / "RoomProtocolFormatter.cs").read_text(encoding="utf-8")

        self.assertIn('["unit"] = "mm"', source)
        self.assertIn('["coordinate_source"] = "rhino"', source)
        self.assertIn('["unit_scale"] = 1.0', source)

    def test_assembler_promotes_matching_trial_world_to_shared_world(self):
        fixture = ROOT / "scripts" / "fixtures" / "stimuli_protocol_minimal.csv"
        rows = load_rows(fixture)

        batch, object_assets, background_assets, behavior_assets = assemble(
            rows,
            "parameter_model_5regions_v1",
            "Parameter Model 5 Regions",
        )

        self.assertEqual(batch["schema"], "layouttask.batch.v1")
        self.assertIn("world", batch["shared"])
        self.assertEqual(batch["shared"]["world"]["viewBox"]["width"], 8000)
        self.assertEqual(batch["shared"]["world"].get("unit"), "mm")
        self.assertEqual(
            batch["shared"]["stage"],
            {"fit": "contain", "max_height_ratio": 0.72, "padding": 16},
        )
        self.assertNotIn("world", batch["trials"][0])
        self.assertEqual(object_assets["schema"], "layouttask.assets.objects.v1")
        self.assertEqual(background_assets["schema"], "layouttask.assets.backgrounds.v1")
        self.assertEqual(behavior_assets["schema"], "layouttask.behaviors.v1")


if __name__ == "__main__":
    unittest.main()
