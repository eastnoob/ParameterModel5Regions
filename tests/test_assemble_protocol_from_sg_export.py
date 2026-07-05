import csv
import json
import sys
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from scripts.assemble_protocol_batch_from_stimuli_csv import assemble, load_rows, main


def write_sg_csv(path):
    world = {
        "unit": "mm",
        "coordinate_source": "rhino",
        "unit_scale": 1,
        "viewBox": {"x": 0, "y": 0, "width": 35000, "height": 14000},
        "origin": {"x": 0, "y": 0},
        "grid": {"size": 500, "visible": True, "snap": True},
    }
    trial = {
        "qid": "Q_FROM_RUNNER",
        "task_id": "scene_from_runner",
        "world": world,
        "background": {
            "asset": "room_scene_0001_bg",
            "x": 0,
            "y": 0,
            "width": 35000,
            "height": 14000,
        },
        "objects": [
            {
                "id": "scene_from_runner_m01_variable",
                "role": "variable",
                "group_id": "scene_from_runner_m01",
                "asset": "m01_variable",
                "x": 1000,
                "y": 2000,
                "rotation": 0,
                "behavior": {"template": "drag500_rotate45_limited"},
                "target": {
                    "relative": {"dx_steps": 1, "dy_steps": -1, "rotation_steps": 2},
                    "absolute": {"x": 1500, "y": 1500, "rotation_deg": 90},
                },
            }
        ],
        "flow": {"mode": "direct_reconstruction"},
    }
    objects = {
        "schema": "layouttask.assets.objects.v1",
        "objects": {
            "m01_variable": {
                "type": "svg",
                "src": "assets/objects/m01_variable.svg",
                "default_width": 600,
                "default_height": 830,
                "anchor": "center",
            }
        },
    }
    backgrounds = {
        "schema": "layouttask.assets.backgrounds.v1",
        "backgrounds": {
            "room_scene_0001_bg": {
                "type": "svg",
                "src": "assets/backgrounds/room_scene_0001_bg.svg",
                "intrinsic_unit": "cad_unit",
            }
        },
    }

    rows = []
    for combination_id in ("afa7ff5e4ecd", "combo two"):
        rows.append(
            {
                "row_index": len(rows),
                "combination_id": combination_id,
                "metric_trial_protocol_json": json.dumps(trial),
                "metric_object_assets_json": json.dumps(objects),
                "metric_background_assets_json": json.dumps(backgrounds),
                "metric_protocol_status": "ok",
                "metric_protocol_notes": "",
                "metric_stimulus_image_perspective": (
                    f"assets/images/stimulus/{combination_id}_perspective_stimulus_1920x1080.png"
                ),
            }
        )

    with open(path, "w", encoding="utf-8", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        writer.writeheader()
        writer.writerows(rows)


class AssembleProtocolFromSgExportTests(unittest.TestCase):
    def test_assemble_accepts_sg_metric_columns_and_enriches_trials(self):
        with tempfile.TemporaryDirectory() as tmp:
            csv_path = Path(tmp) / "data.csv"
            write_sg_csv(csv_path)

            batch, object_assets, background_assets, behavior_library = assemble(
                load_rows(csv_path),
                "parameter_model_5regions_v1",
                "Parameter Model 5 Regions",
            )

        self.assertEqual([trial["task_id"] for trial in batch["trials"]], ["scene_afa7ff5e4ecd", "scene_combo_two"])
        self.assertEqual([trial["qid"] for trial in batch["trials"]], ["Q_scene_afa7ff5e4ecd", "Q_scene_combo_two"])
        self.assertEqual(
            batch["trials"][0]["display_image"],
            {
                "enabled": True,
                "src": "assets/images/stimulus/afa7ff5e4ecd_perspective_stimulus_1920x1080.png",
                "alt": "Reference image",
            },
        )
        self.assertEqual(batch["trials"][0]["objects"][0]["id"], "scene_afa7ff5e4ecd_m01_variable")
        self.assertIn("m01_variable", object_assets["objects"])
        self.assertIn("room_scene_0001_bg", background_assets["backgrounds"])
        self.assertEqual(behavior_library["schema"], "layouttask.behaviors.v1")
        self.assertEqual(
            batch["trials"][0]["objects"][0]["behavior"]["template"],
            "button500_rotate45_limited",
        )
        self.assertEqual(
            behavior_library["behaviors"]["button500_rotate45_limited"]["movement"],
            {"mode": "button", "step": 500, "max_left": 2, "max_right": 2, "max_up": 2, "max_down": 2},
        )
        self.assertFalse(behavior_library["behaviors"]["button500_rotate45_limited"]["free_drag"]["enabled"])

    def test_main_writes_behavior_library_file(self):
        with tempfile.TemporaryDirectory() as tmp:
            csv_path = Path(tmp) / "data.csv"
            out_dir = Path(tmp) / "out"
            write_sg_csv(csv_path)

            old_argv = sys.argv
            try:
                sys.argv = [
                    "assemble_protocol_batch_from_stimuli_csv.py",
                    "--csv",
                    str(csv_path),
                    "--out",
                    str(out_dir),
                    "--experiment-id",
                    "parameter_model_5regions_v1",
                    "--title",
                    "Parameter Model 5 Regions",
                ]
                main()
            finally:
                sys.argv = old_argv

            self.assertTrue((out_dir / "batch.json").exists())
            self.assertTrue((out_dir / "assets" / "objects.json").exists())
            self.assertTrue((out_dir / "assets" / "backgrounds.json").exists())
            behavior_path = out_dir / "behaviors" / "behaviors.json"
            self.assertTrue(behavior_path.exists())
            behavior_library = json.loads(behavior_path.read_text(encoding="utf-8"))
            self.assertIn("button500_rotate45_limited", behavior_library["behaviors"])

    def test_main_copies_referenced_static_svg_assets(self):
        with tempfile.TemporaryDirectory() as tmp:
            csv_path = Path(tmp) / "data.csv"
            asset_root = Path(tmp) / "source_assets"
            out_dir = Path(tmp) / "out"
            write_sg_csv(csv_path)

            object_svg = asset_root / "assets" / "objects" / "m01_variable.svg"
            background_svg = asset_root / "assets" / "backgrounds" / "room_scene_0001_bg.svg"
            first_image = Path(tmp) / "assets" / "images" / "stimulus" / "afa7ff5e4ecd_perspective_stimulus_1920x1080.png"
            second_image = Path(tmp) / "assets" / "images" / "stimulus" / "combo two_perspective_stimulus_1920x1080.png"
            object_svg.parent.mkdir(parents=True)
            background_svg.parent.mkdir(parents=True)
            first_image.parent.mkdir(parents=True)
            object_svg.write_text("<svg id=\"object\" viewBox=\"0 0 1200 300\" />", encoding="utf-8")
            background_svg.write_text("<svg id=\"background\" />", encoding="utf-8")
            first_image.write_bytes(b"png-one")
            second_image.write_bytes(b"png-two")

            old_argv = sys.argv
            try:
                sys.argv = [
                    "assemble_protocol_batch_from_stimuli_csv.py",
                    "--csv",
                    str(csv_path),
                    "--out",
                    str(out_dir),
                    "--experiment-id",
                    "parameter_model_5regions_v1",
                    "--title",
                    "Parameter Model 5 Regions",
                    "--asset-root",
                    str(asset_root),
                ]
                main()
            finally:
                sys.argv = old_argv

            self.assertEqual(
                (out_dir / "assets" / "objects" / "m01_variable.svg").read_text(encoding="utf-8"),
                "<svg id=\"object\" viewBox=\"0 0 1200 300\" />",
            )
            self.assertEqual(
                (out_dir / "assets" / "backgrounds" / "room_scene_0001_bg.svg").read_text(encoding="utf-8"),
                "<svg id=\"background\" />",
            )
            self.assertEqual(
                (out_dir / "assets" / "images" / "stimulus" / "afa7ff5e4ecd_perspective_stimulus_1920x1080.png").read_bytes(),
                b"png-one",
            )
            self.assertEqual(
                (out_dir / "assets" / "images" / "stimulus" / "combo two_perspective_stimulus_1920x1080.png").read_bytes(),
                b"png-two",
            )

            object_library = json.loads((out_dir / "assets" / "objects.json").read_text(encoding="utf-8"))
            batch = json.loads((out_dir / "batch.json").read_text(encoding="utf-8"))
            self.assertEqual(object_library["objects"]["m01_variable"]["default_width"], 600)
            self.assertEqual(object_library["objects"]["m01_variable"]["default_height"], 830)
            self.assertNotIn("width", batch["trials"][0]["objects"][0])
            self.assertNotIn("height", batch["trials"][0]["objects"][0])

    def test_main_preserves_rhino_local_bbox_dimensions_by_default(self):
        with tempfile.TemporaryDirectory() as tmp:
            csv_path = Path(tmp) / "data.csv"
            asset_root = Path(tmp) / "source_assets"
            out_dir = Path(tmp) / "out"
            write_sg_csv(csv_path)

            object_svg = asset_root / "assets" / "objects" / "m01_variable.svg"
            background_svg = asset_root / "assets" / "backgrounds" / "room_scene_0001_bg.svg"
            object_svg.parent.mkdir(parents=True)
            background_svg.parent.mkdir(parents=True)
            object_svg.write_text("<svg id=\"object\" viewBox=\"0 0 1200 300\" />", encoding="utf-8")
            background_svg.write_text("<svg id=\"background\" viewBox=\"0 0 35000 14000\" />", encoding="utf-8")

            old_argv = sys.argv
            try:
                sys.argv = [
                    "assemble_protocol_batch_from_stimuli_csv.py",
                    "--csv",
                    str(csv_path),
                    "--out",
                    str(out_dir),
                    "--experiment-id",
                    "parameter_model_5regions_v1",
                    "--title",
                    "Parameter Model 5 Regions",
                    "--asset-root",
                    str(asset_root),
                ]
                main()
            finally:
                sys.argv = old_argv

            object_library = json.loads((out_dir / "assets" / "objects.json").read_text(encoding="utf-8"))
            batch = json.loads((out_dir / "batch.json").read_text(encoding="utf-8"))

            self.assertEqual(object_library["objects"]["m01_variable"]["default_width"], 600)
            self.assertEqual(object_library["objects"]["m01_variable"]["default_height"], 830)
            self.assertEqual(batch["trials"][0]["background"]["width"], 35000)
            self.assertEqual(batch["trials"][0]["background"]["height"], 14000)

    def test_main_trust_svg_viewbox_strips_svg_dimensions_and_background_placement(self):
        with tempfile.TemporaryDirectory() as tmp:
            csv_path = Path(tmp) / "data.csv"
            asset_root = Path(tmp) / "source_assets"
            out_dir = Path(tmp) / "out"
            write_sg_csv(csv_path)

            object_svg = asset_root / "assets" / "objects" / "m01_variable.svg"
            background_svg = asset_root / "assets" / "backgrounds" / "room_scene_0001_bg.svg"
            object_svg.parent.mkdir(parents=True)
            background_svg.parent.mkdir(parents=True)
            object_svg.write_text("<svg id=\"object\" viewBox=\"0 0 1200 300\" />", encoding="utf-8")
            background_svg.write_text("<svg id=\"background\" viewBox=\"0 0 35000 14000\" />", encoding="utf-8")

            old_argv = sys.argv
            try:
                sys.argv = [
                    "assemble_protocol_batch_from_stimuli_csv.py",
                    "--csv",
                    str(csv_path),
                    "--out",
                    str(out_dir),
                    "--experiment-id",
                    "parameter_model_5regions_v1",
                    "--title",
                    "Parameter Model 5 Regions",
                    "--asset-root",
                    str(asset_root),
                    "--trust-svg-viewbox",
                ]
                main()
            finally:
                sys.argv = old_argv

            object_library = json.loads((out_dir / "assets" / "objects.json").read_text(encoding="utf-8"))
            batch = json.loads((out_dir / "batch.json").read_text(encoding="utf-8"))
            asset = object_library["objects"]["m01_variable"]
            background = batch["trials"][0]["background"]

            self.assertNotIn("default_width", asset)
            self.assertNotIn("default_height", asset)
            for key in ("x", "y", "width", "height"):
                self.assertNotIn(key, background)

    def test_assembler_preserves_relative_target_and_does_not_synthesize_absolute(self):
        with tempfile.TemporaryDirectory() as tmp:
            csv_path = Path(tmp) / "data.csv"
            write_sg_csv(csv_path)
            rows = load_rows(csv_path)

            trial = json.loads(rows[0]["metric_trial_protocol_json"])
            trial["objects"][0]["target"].pop("absolute")
            rows[0]["metric_trial_protocol_json"] = json.dumps(trial)

            batch, _object_assets, _background_assets, _behavior_library = assemble(
                rows,
                "parameter_model_5regions_v1",
                "Parameter Model 5 Regions",
            )

            target = batch["trials"][0]["objects"][0]["target"]
            self.assertEqual(target["relative"], {"dx_steps": 1, "dy_steps": -1, "rotation_steps": 2})
            self.assertNotIn("absolute", target)

    def test_assembler_can_attach_asset_outline_collider_sidecars(self):
        with tempfile.TemporaryDirectory() as tmp:
            csv_path = Path(tmp) / "data.csv"
            write_sg_csv(csv_path)

            batch, _object_assets, _background_assets, _behavior_library = assemble(
                load_rows(csv_path),
                "parameter_model_5regions_v1",
                "Parameter Model 5 Regions",
                attach_collider_svg=True,
            )

            self.assertEqual(
                batch["trials"][0]["objects"][0]["collision"],
                {
                    "enabled": True,
                    "shape": "asset_outline",
                    "source": {"type": "svg", "src": "assets/collision/objects/m01_variable_COLLISION.svg"},
                },
            )

    def test_main_copies_attached_collider_sidecars(self):
        with tempfile.TemporaryDirectory() as tmp:
            csv_path = Path(tmp) / "data.csv"
            asset_root = Path(tmp) / "source_assets"
            out_dir = Path(tmp) / "out"
            write_sg_csv(csv_path)

            object_svg = asset_root / "assets" / "objects" / "m01_variable.svg"
            background_svg = asset_root / "assets" / "backgrounds" / "room_scene_0001_bg.svg"
            collider_svg = asset_root / "assets" / "collision" / "objects" / "m01_variable_COLLISION.svg"
            object_svg.parent.mkdir(parents=True)
            background_svg.parent.mkdir(parents=True)
            collider_svg.parent.mkdir(parents=True)
            object_svg.write_text("<svg viewBox=\"0 0 1 1\" />", encoding="utf-8")
            background_svg.write_text("<svg viewBox=\"0 0 1 1\" />", encoding="utf-8")
            collider_svg.write_text("<svg><rect data-collision=\"block\" x=\"0\" y=\"0\" width=\"1\" height=\"1\" /></svg>", encoding="utf-8")

            old_argv = sys.argv
            try:
                sys.argv = [
                    "assemble_protocol_batch_from_stimuli_csv.py",
                    "--csv",
                    str(csv_path),
                    "--out",
                    str(out_dir),
                    "--experiment-id",
                    "parameter_model_5regions_v1",
                    "--asset-root",
                    str(asset_root),
                    "--attach-collider-svg",
                ]
                main()
            finally:
                sys.argv = old_argv

            self.assertTrue((out_dir / "assets" / "collision" / "objects" / "m01_variable_COLLISION.svg").exists())


if __name__ == "__main__":
    unittest.main()
