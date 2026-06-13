"""
Assemble LayoutTask protocol output captured by StimuliGenerator.

Example:
    pixi run python scripts\\assemble_protocol_batch_from_stimuli_csv.py --csv C:\\runs\\data.csv --out C:\\runs\\layouttask-source --experiment-id parameter_model_5regions_v1 --title "Parameter Model 5 Regions"
"""

import argparse
import csv
import json
import re
from pathlib import Path


PLACEHOLDER_TASK_ID = "scene_from_runner"
TASK_ID_SAFE = re.compile(r"[^A-Za-z0-9_-]+")


def parse_args():
    parser = argparse.ArgumentParser()
    parser.add_argument("--csv", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--experiment-id", required=True)
    parser.add_argument("--title", default="")
    return parser.parse_args()


def load_rows(csv_path):
    with open(csv_path, "r", encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def parse_json_cell(row, name, required=True):
    value = (row.get(name) or "").strip()
    if not value:
        if required:
            raise ValueError(f"Missing required column value: {name}")
        return None
    return json.loads(value)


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


def merge_dict(target, source, label):
    for key, value in source.items():
        if key in target:
            if target[key] != value:
                raise ValueError(f"Conflicting {label} asset definition for key: {key}")
            continue
        target[key] = value


def assemble(rows, experiment_id, title):
    trials = []
    object_assets = {}
    background_assets = {}

    for index, row in enumerate(rows, start=1):
        protocol_status = (row.get("protocol_status") or "ok").strip().lower()
        if protocol_status and protocol_status != "ok":
            raise ValueError(f"Row {index} has protocol_status={protocol_status!r}: {row.get('protocol_notes', '')}")

        task_id = row_task_id(row, index)
        trial = parse_json_cell(row, "trial_protocol_json")
        trial = replace_scene_placeholder(trial, task_id)
        if trial.get("task_id") in ("", PLACEHOLDER_TASK_ID, None):
            trial["task_id"] = task_id

        # qid 默认跟随 task_id，方便后续从数据行回查。
        if trial.get("qid") in ("", "Q_FROM_RUNNER", None):
            trial["qid"] = "Q_" + task_id

        object_library = parse_json_cell(row, "object_assets_json")
        background_library = parse_json_cell(row, "background_assets_json")
        merge_dict(object_assets, object_library.get("objects", {}), "object")
        merge_dict(background_assets, background_library.get("backgrounds", {}), "background")
        trials.append(trial)

    return {
        "schema": "layouttask.batch.v1",
        "experiment_id": experiment_id,
        "title": title,
        "shared": {
            "asset_library": "assets/objects.json",
            "background_library": "assets/backgrounds.json",
            "behavior_library": "behaviors/behaviors.json",
            "flow": {"mode": "direct_reconstruction"},
        },
        "trials": trials,
    }, {
        "schema": "layouttask.assets.objects.v1",
        "objects": object_assets,
    }, {
        "schema": "layouttask.assets.backgrounds.v1",
        "backgrounds": background_assets,
    }


def write_json(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
        f.write("\n")


def main():
    args = parse_args()
    rows = load_rows(args.csv)
    if not rows:
        raise ValueError("CSV has no data rows.")

    batch, object_library, background_library = assemble(rows, args.experiment_id, args.title)
    out_dir = Path(args.out)
    write_json(out_dir / "batch.json", batch)
    write_json(out_dir / "assets" / "objects.json", object_library)
    write_json(out_dir / "assets" / "backgrounds.json", background_library)

    print("batch.json written")
    print("assets/objects.json written")
    print("assets/backgrounds.json written")


if __name__ == "__main__":
    main()
