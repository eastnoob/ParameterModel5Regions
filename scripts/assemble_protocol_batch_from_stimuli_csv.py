"""
Assemble LayoutTask protocol output captured by StimuliGenerator.

Example:
    pixi run python scripts\\assemble_protocol_batch_from_stimuli_csv.py --csv C:\\runs\\data.csv --out C:\\runs\\layouttask-source --experiment-id parameter_model_5regions_v1 --title "Parameter Model 5 Regions"
"""

import argparse
import csv
import json
import re
import shutil
from pathlib import Path


PLACEHOLDER_TASK_ID = "scene_from_runner"
TASK_ID_SAFE = re.compile(r"[^A-Za-z0-9_-]+")
SVG_VIEWBOX = re.compile(r"\bviewBox\s*=\s*['\"]([^'\"]+)['\"]", re.IGNORECASE)


def parse_args():
    parser = argparse.ArgumentParser()
    parser.add_argument("--csv", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--experiment-id", required=True)
    parser.add_argument("--title", default="")
    parser.add_argument(
        "--asset-root",
        default=str(Path(__file__).resolve().parents[1]),
        help="Root directory containing referenced assets/ paths. Defaults to the project root.",
    )
    return parser.parse_args()


def load_rows(csv_path):
    with open(csv_path, "r", encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def parse_json_cell(row, name, required=True):
    value = get_cell(row, name)
    if not value:
        if required:
            raise ValueError(f"Missing required column value: {name}")
        return None
    return json.loads(value)


def get_cell(row, name, default=""):
    for key in (name, "metric_" + name):
        value = (row.get(key) or "").strip()
        if value:
            return value
    return default


def safe_task_id(value, fallback):
    raw = str(value or "").strip() or fallback
    cleaned = TASK_ID_SAFE.sub("_", raw).strip("_")
    return cleaned or fallback


def row_task_id(row, row_index):
    for key in ("CombinationId", "combination_id", "RowIndex", "row_index"):
        value = (row.get(key) or "").strip()
        if value:
            return "scene_" + safe_task_id(value, f"{row_index:06d}")
    return f"scene_{row_index:06d}"


def replace_scene_placeholder(value, task_id):
    if isinstance(value, str):
        return value.replace(PLACEHOLDER_TASK_ID, task_id)
    if isinstance(value, list):
        return [replace_scene_placeholder(item, task_id) for item in value]
    if isinstance(value, dict):
        return {key: replace_scene_placeholder(item, task_id) for key, item in value.items()}
    return value


def with_default_world_units(world):
    if not isinstance(world, dict):
        return world
    result = dict(world)
    result.setdefault("unit", "mm")
    result.setdefault("coordinate_source", "rhino")
    result.setdefault("unit_scale", 1)
    return result


def extract_shared_world(trials):
    trials_with_world = [trial for trial in trials if isinstance(trial.get("world"), dict)]
    if not trials_with_world:
        return None

    normalized = [with_default_world_units(trial["world"]) for trial in trials_with_world]
    first = normalized[0]
    if all(world == first for world in normalized):
        for trial in trials:
            trial.pop("world", None)
        return first

    for trial, world in zip(trials_with_world, normalized):
        trial["world"] = world
    return None


def merge_dict(target, source, label):
    for key, value in source.items():
        if key in target:
            if target[key] != value:
                raise ValueError(f"Conflicting {label} asset definition for key: {key}")
            continue
        target[key] = value


def display_image_from_row(row):
    for key in ("stimulus_image_perspective", "display_image_src", "IMG"):
        value = get_cell(row, key)
        if value:
            return value.replace("\\", "/")
    return ""


def apply_display_image(trial, image_src):
    if not image_src:
        return

    existing = trial.get("display_image") if isinstance(trial.get("display_image"), dict) else {}
    trial["display_image"] = {
        "enabled": True,
        "src": image_src,
        "alt": existing.get("alt") or "Reference image",
    }
    if "record_metrics" in existing:
        trial["display_image"]["record_metrics"] = existing["record_metrics"]


def default_behavior_library():
    return {
        "schema": "layouttask.behaviors.v1",
        "behaviors": {
            "drag500_rotate45_limited": {
                "movement": {
                    "mode": "drag",
                    "step": 500,
                    "max_left": 2,
                    "max_right": 2,
                    "max_up": 2,
                    "max_down": 2,
                },
                "rotation": {
                    "step": 45,
                    "max_cw": 2,
                    "max_ccw": 2,
                },
                "free_drag": {
                    "enabled": True,
                    "snap": True,
                },
            }
        },
    }


def assemble(rows, experiment_id, title):
    trials = []
    object_assets = {}
    background_assets = {}

    for index, row in enumerate(rows, start=1):
        protocol_status = (get_cell(row, "protocol_status") or "ok").strip().lower()
        if protocol_status and protocol_status != "ok":
            raise ValueError(f"Row {index} has protocol_status={protocol_status!r}: {get_cell(row, 'protocol_notes')}")

        task_id = row_task_id(row, index)
        trial = parse_json_cell(row, "trial_protocol_json")
        trial = replace_scene_placeholder(trial, task_id)
        if trial.get("task_id") in ("", PLACEHOLDER_TASK_ID, None):
            trial["task_id"] = task_id

        # qid 默认跟随 task_id，方便后续从数据行回查。
        if trial.get("qid") in ("", "Q_FROM_RUNNER", None):
            trial["qid"] = "Q_" + task_id
        apply_display_image(trial, display_image_from_row(row))

        object_library = parse_json_cell(row, "object_assets_json")
        background_library = parse_json_cell(row, "background_assets_json")
        merge_dict(object_assets, object_library.get("objects", {}), "object")
        merge_dict(background_assets, background_library.get("backgrounds", {}), "background")
        trials.append(trial)

    shared_world = extract_shared_world(trials)
    shared = {
        "asset_library": "assets/objects.json",
        "background_library": "assets/backgrounds.json",
        "behavior_library": "behaviors/behaviors.json",
        "flow": {"mode": "direct_reconstruction"},
        "stage": {"fit": "contain", "max_height_ratio": 0.72, "padding": 16},
    }
    if shared_world is not None:
        shared["world"] = shared_world

    return {
        "schema": "layouttask.batch.v1",
        "experiment_id": experiment_id,
        "title": title,
        "shared": shared,
        "trials": trials,
    }, {
        "schema": "layouttask.assets.objects.v1",
        "objects": object_assets,
    }, {
        "schema": "layouttask.assets.backgrounds.v1",
        "backgrounds": background_assets,
    }, default_behavior_library()


def write_json(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
        f.write("\n")


def collect_asset_paths(object_library, background_library):
    paths = []
    for library_key in ("objects",):
        for item in object_library.get(library_key, {}).values():
            src = item.get("src") if isinstance(item, dict) else None
            if src:
                paths.append(src)
    for library_key in ("backgrounds",):
        for item in background_library.get(library_key, {}).values():
            src = item.get("src") if isinstance(item, dict) else None
            if src:
                paths.append(src)
    return sorted(set(paths))


def collect_display_image_paths(batch):
    paths = []
    for trial in batch.get("trials", []):
        display_image = trial.get("display_image") if isinstance(trial, dict) else None
        src = display_image.get("src") if isinstance(display_image, dict) else None
        if src:
            paths.append(src)
    return sorted(set(paths))


def copy_relative_paths(source_root, out_dir, relative_paths):
    root = Path(source_root)
    copied = 0
    missing = []

    for relative in relative_paths:
        clean_relative = relative.replace("\\", "/").lstrip("/")
        if "://" in clean_relative or clean_relative.startswith("data:"):
            continue

        src = root / Path(clean_relative)
        dst = out_dir / Path(clean_relative)
        if not src.exists():
            missing.append(clean_relative)
            continue

        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, dst)
        copied += 1

    return copied, missing


def copy_static_assets(asset_root, out_dir, object_library, background_library):
    return copy_relative_paths(
        asset_root,
        out_dir,
        collect_asset_paths(object_library, background_library),
    )


def copy_display_images(csv_path, out_dir, batch):
    return copy_relative_paths(
        Path(csv_path).resolve().parent,
        out_dir,
        collect_display_image_paths(batch),
    )


def parse_svg_viewbox_size(path):
    try:
        sample = path.read_text(encoding="utf-8", errors="ignore")[:4096]
    except OSError:
        return None

    match = SVG_VIEWBOX.search(sample)
    if not match:
        return None

    parts = re.split(r"[,\s]+", match.group(1).strip())
    if len(parts) != 4:
        return None

    try:
        width = float(parts[2])
        height = float(parts[3])
    except ValueError:
        return None

    if width <= 0 or height <= 0:
        return None
    return width, height


def as_json_number(value):
    return int(value) if float(value).is_integer() else value


def apply_svg_viewbox_object_dimensions(asset_root, batch, object_library):
    dimensions_by_asset = {}
    root = Path(asset_root)

    for asset_id, asset in object_library.get("objects", {}).items():
        if not isinstance(asset, dict) or asset.get("type") != "svg":
            continue

        src = asset.get("src")
        if not src:
            continue

        size = parse_svg_viewbox_size(root / Path(str(src).replace("\\", "/").lstrip("/")))
        if not size:
            continue

        width, height = size
        width_value = as_json_number(width)
        height_value = as_json_number(height)
        asset["default_width"] = width_value
        asset["default_height"] = height_value
        dimensions_by_asset[asset_id] = (width_value, height_value)

    for trial in batch.get("trials", []):
        for obj in trial.get("objects", []):
            size = dimensions_by_asset.get(obj.get("asset"))
            if not size:
                continue
            # Object instances should inherit dimensions from the asset library.
            # This keeps the pose JSON focused on x/y/rotation and avoids stale 500x500 captures.
            obj.pop("width", None)
            obj.pop("height", None)

    return len(dimensions_by_asset)


def main():
    args = parse_args()
    rows = load_rows(args.csv)
    if not rows:
        raise ValueError("CSV has no data rows.")

    batch, object_library, background_library, behavior_library = assemble(rows, args.experiment_id, args.title)
    out_dir = Path(args.out)
    resized_objects = apply_svg_viewbox_object_dimensions(args.asset_root, batch, object_library)
    write_json(out_dir / "batch.json", batch)
    write_json(out_dir / "assets" / "objects.json", object_library)
    write_json(out_dir / "assets" / "backgrounds.json", background_library)
    write_json(out_dir / "behaviors" / "behaviors.json", behavior_library)
    copied_assets, missing_assets = copy_static_assets(args.asset_root, out_dir, object_library, background_library)
    copied_images, missing_images = copy_display_images(args.csv, out_dir, batch)

    print("batch.json written")
    print("assets/objects.json written")
    print("assets/backgrounds.json written")
    print("behaviors/behaviors.json written")
    print(f"object svg dimensions applied: {resized_objects}")
    print(f"static assets copied: {copied_assets}")
    print(f"display images copied: {copied_images}")
    if missing_assets:
        print("missing static assets:")
        for path in missing_assets:
            print(f"  {path}")
    if missing_images:
        print("missing display images:")
        for path in missing_images:
            print(f"  {path}")


if __name__ == "__main__":
    main()
