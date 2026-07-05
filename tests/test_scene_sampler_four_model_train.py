import csv
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SCENE_SAMPLER = ROOT / "room" / "scene_sampler.cs"
STATE_CSV = ROOT / "fufurniture_group" / "variable_state_collision_layouttask_style.csv"


class SceneSamplerFourModelTrainTests(unittest.TestCase):
    def test_scene_sampler_declares_four_model_filter_constants(self):
        source = SCENE_SAMPLER.read_text(encoding="utf-8")

        self.assertIn('private const string ExcludedModelFileName = "bedsideTable3.3dm";', source)
        self.assertIn('private const string XOnlyStateModelFileName = "shortBookcase.3dm";', source)
        self.assertIn("ShouldIncludeModelFile(fileName)", source)
        self.assertIn("ShouldIncludeStateRow(fileName, state)", source)

    def test_build_model_specs_excludes_bedside_table_but_keeps_four_models(self):
        source = SCENE_SAMPLER.read_text(encoding="utf-8")

        self.assertIn("allModelFileNames", source)
        self.assertIn("List<string> allModelFileNames = statesByFile.Keys", source)
        self.assertIn(".Where(fileName => ShouldIncludeModelFile(fileName))", source)
        self.assertIn("int originalIndex = allModelFileNames.FindIndex", source)
        self.assertIn('ModelId = "M" + (originalIndex + 1).ToString("00", CultureInfo.InvariantCulture)', source)
        self.assertIn("Expected exactly 4 matched models", source)
        self.assertNotIn("Expected exactly 5 matched models", source)

    def test_short_bookcase_states_are_filtered_to_zero_y_steps(self):
        source = SCENE_SAMPLER.read_text(encoding="utf-8")

        self.assertIn('fileName.Equals(XOnlyStateModelFileName, StringComparison.OrdinalIgnoreCase)', source)
        self.assertIn("return state.YSteps == 0;", source)
        self.assertIn("states skipped by model/action filters", source)

    def test_decode_scene_uses_five_points_and_four_models_with_empty_point(self):
        source = SCENE_SAMPLER.read_text(encoding="utf-8")

        self.assertIn("int pointCount = Math.Min(5, points.Count);", source)
        self.assertIn("int modelCount = specs.Count;", source)
        self.assertIn("scene.EmptyPointIndex = emptyPointZeroIndex + 1;", source)
        self.assertIn("scene.EmptyPointId = PointId(emptyPointZeroIndex);", source)
        self.assertIn("if (pointIndex == emptyPointZeroIndex)", source)
        self.assertIn("int modelIndex = (placedIndex - trainShift + modelCount) % modelCount;", source)
        self.assertIn("continue;", source)

    def test_expected_slider_combination_count_is_405_when_pass_is_random(self):
        train_shift_values = 5
        angle_values_per_placed_model = 3
        placed_models = 4

        self.assertEqual(train_shift_values * (angle_values_per_placed_model ** placed_models), 405)

    def test_current_pass_table_has_expected_short_bookcase_zero_y_state_count(self):
        with STATE_CSV.open(encoding="utf-8-sig", newline="") as handle:
            rows = list(csv.DictReader(handle))

        short_passed_y0 = [
            row
            for row in rows
            if row["file_name"] == "shortBookcase.3dm"
            and row["passed"].strip().lower() == "true"
            and int(float(row["y_steps"])) == 0
        ]

        self.assertEqual(len(short_passed_y0), 25)


if __name__ == "__main__":
    unittest.main()
