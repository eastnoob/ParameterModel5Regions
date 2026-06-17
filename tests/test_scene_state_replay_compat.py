import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class SceneStateReplayCompatTests(unittest.TestCase):
    def test_scene_sampler_replay_uses_current_model_count(self):
        source = (ROOT / "room" / "scene_sampler.cs").read_text(encoding="utf-8")

        self.assertNotIn("return results.Count == 4;", source)
        self.assertIn("return results.Count == specs.Count;", source)

    def test_deploy_script_records_scene_state_json_for_stimuli_generator(self):
        source = (ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs").read_text(encoding="utf-8")

        self.assertIn('"scene_state_json"', source)
        self.assertIn("SceneSampler.scene_state_json", source)
        self.assertIn("sceneStateCapture", source)


if __name__ == "__main__":
    unittest.main()
