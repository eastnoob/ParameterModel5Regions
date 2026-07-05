import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
FORMATTER = ROOT / "room" / "analysis_capture_formatter.py"
DEPLOY = ROOT / "scripts" / "deploy_active_gh_scene_pipeline.cs"


class AnalysisCaptureFormatterSourceTests(unittest.TestCase):
    def test_formatter_declares_capture_schemas(self):
        source = FORMATTER.read_text(encoding="utf-8")

        self.assertIn("parameter_model_point_occupancy.v1", source)
        self.assertIn("parameter_model_analysis_identity.v1", source)
        self.assertIn("parameter_model_region_results.v1", source)
        self.assertIn("parameter_model_var_feature_results.v1", source)

    def test_formatter_documents_gh_capture_contract(self):
        source = FORMATTER.read_text(encoding="utf-8")

        self.assertIn("StimuliGenerator", source)
        self.assertIn("single-string JSON", source)
        self.assertIn("# Capture contract:", source)

    def test_deploy_script_wires_analysis_capture_formatter(self):
        source = DEPLOY.read_text(encoding="utf-8")

        self.assertIn('"AnalysisCaptureFormatter"', source)
        self.assertIn(r'@"room\analysis_capture_formatter.py"', source)
        self.assertIn('"point_occupancy_json"', source)
        self.assertIn('"analysis_identity_json"', source)
        self.assertIn('"region_results_json"', source)
        self.assertIn('"var_feature_results_json"', source)


if __name__ == "__main__":
    unittest.main()
