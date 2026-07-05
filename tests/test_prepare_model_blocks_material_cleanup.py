import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class PrepareModelBlocksMaterialCleanupTests(unittest.TestCase):
    def test_duplicate_scene_sampler_material_suffix_regex_matches_digits(self):
        source = (ROOT / "scripts" / "prepare_model_blocks.py").read_text(encoding="utf-8")

        self.assertIn('re.sub(r"_\\d+$", "", name)', source)
        self.assertNotIn('re.sub(r"_\\\\d+$", "", name)', source)


if __name__ == "__main__":
    unittest.main()
