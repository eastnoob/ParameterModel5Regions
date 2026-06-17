import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class TrainShiftSceneSamplerTests(unittest.TestCase):
    def test_scene_sampler_has_train_shift_input_and_mapping(self):
        source = (ROOT / "room" / "scene_sampler.cs").read_text(encoding="utf-8")

        self.assertIn("object train_shift_slider", source)
        self.assertIn("DecodeScene(", source)
        self.assertIn("int trainShift = ClampIndexSlider(ToInt(train_shift_slider), 0, 4);", source)
        self.assertIn("int modelIndex = (pointIndex - trainShift + count) % count;", source)
        self.assertIn('AppendProp(sb, "train_shift_slider"', source)

    def test_angle_decoder_uses_three_point_angle_choices(self):
        source = (ROOT / "room" / "angle_step_decoder.cs").read_text(encoding="utf-8")

        self.assertIn("int maxIndex = 2;", source)
        self.assertIn('angle_decoder_notes = "angle_index=0..2, unit_deg=45, max_deg=90";', source)
        self.assertNotIn("int maxIndex = 4;", source)
        self.assertNotIn("angle_index=0..4", source)

    def test_deploy_script_wires_train_shift_and_six_runner_vars(self):
        source = (ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs").read_text(encoding="utf-8")

        self.assertIn('ParamSpec.Input("train_shift_slider"', source)
        self.assertIn('EnsureSlider(gh, "sampler_train_shift_slider", 0, 0, 4', source)
        self.assertIn('Wire(trainShift, "", sampler, "train_shift_slider");', source)
        self.assertIn('EnsureSlider(gh, "sampler_p01_angle_index_slider", 0, 0, 2', source)
        self.assertIn('"sampler_missing_model_slider"', source)
        self.assertIn('"sampler_empty_point_slider"', source)
        self.assertIn('"sampler_model_to_point_permutation_slider"', source)


if __name__ == "__main__":
    unittest.main()
