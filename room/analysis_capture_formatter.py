import json


# Capture contract:
# This GH Python component is intentionally a thin adapter for StimuliGenerator.
# It emits single-string JSON outputs so SG can save stable CSV/SQLite columns.
# Geometry/list/tree details stay inside GH and are not written directly.


POINT_IDS = ["P{:02d}".format(i) for i in range(1, 6)]


def safe_json_loads(text, fallback):
    try:
        if text is None or str(text).strip() == "":
            return fallback
        return json.loads(str(text))
    except Exception:
        return fallback


def norm_part(text):
    return str(text or "").strip().upper().replace("-", "_")


def point_id_from_index(index):
    try:
        value = int(index)
    except Exception:
        value = 0
    return "P{:02d}".format(value) if 1 <= value <= 5 else ""


def first_text(value):
    if value is None:
        return ""
    if hasattr(value, "Value"):
        return str(value.Value or "").strip()
    return str(value).strip()


def tree_branches(tree):
    """Return [(path_text, [items])] for GH DataTree/list/scalar inputs."""
    if tree is None:
        return []

    if hasattr(tree, "BranchCount") and hasattr(tree, "Path"):
        rows = []
        for index in range(tree.BranchCount):
            path = tree.Path(index)
            try:
                branch = list(tree.Branch(path))
            except Exception:
                branch = list(tree.Branch(index))
            rows.append((str(path), branch))
        return rows

    if isinstance(tree, (list, tuple)):
        return [("{0}", list(tree))]

    text = first_text(tree)
    return [("{0}", [text])] if text else []


def parse_metric_items(items):
    metrics = {}
    raw = []
    for item in items or []:
        text = first_text(item)
        if not text:
            continue
        raw.append(text)
        for segment in text.split(";"):
            segment = segment.strip()
            if not segment or "=" not in segment:
                continue
            key, value = segment.split("=", 1)
            key = key.strip()
            value = value.strip()
            if not key:
                continue
            try:
                metrics[key] = float(value)
            except Exception:
                metrics[key] = value
    return metrics, raw


def path_first_index(path_text):
    text = str(path_text or "").strip().strip("{}")
    if not text:
        return 0
    try:
        return int(text.split(";")[0])
    except Exception:
        return 0


def build_context_index(contexts):
    by_point = {point: {} for point in POINT_IDS}
    warnings = []

    for context in contexts or []:
        if not isinstance(context, dict):
            continue
        point_id = context.get("point_id") or point_id_from_index(context.get("point_index"))
        part = norm_part(context.get("part"))
        if point_id not in by_point or part not in ("GROUP", "VARIABLE"):
            continue
        if part in by_point[point_id]:
            warnings.append("{} has duplicate {} context; last one wins".format(point_id, part))
        by_point[point_id][part] = context

    return by_point, warnings


def build_point_occupancy(by_point):
    points = {}
    warnings = []

    for point_index, point_id in enumerate(POINT_IDS, start=1):
        roles = by_point.get(point_id, {})
        group = roles.get("GROUP")
        variable = roles.get("VARIABLE")
        if group is None and variable is None:
            points[point_id] = None
            continue

        source = variable or group or {}
        if group is None or variable is None:
            warnings.append("{} has incomplete GROUP/VARIABLE pair".format(point_id))

        points[point_id] = {
            "point_index": point_index,
            "model_id": source.get("model_id", ""),
            "file_name": source.get("file_name", ""),
            "group_block": "" if group is None else group.get("block_definition_name", ""),
            "variable_block": "" if variable is None else variable.get("block_definition_name", ""),
            "variable_state_label": "" if variable is None else variable.get("variable_state_label", ""),
        }

    return {
        "schema": "parameter_model_point_occupancy.v1",
        "points": points,
        "warnings": warnings,
    }


def build_identity(by_point):
    objects = []
    for point_index, point_id in enumerate(POINT_IDS, start=1):
        roles = by_point.get(point_id, {})
        for role in ("GROUP", "VARIABLE"):
            context = roles.get(role)
            if context is None:
                continue
            model_id = context.get("model_id", "")
            objects.append({
                "id": "{}::{}::{}".format(point_id, model_id, role),
                "point_id": point_id,
                "point_index": point_index,
                "model_id": model_id,
                "file_name": context.get("file_name", ""),
                "role": role,
                "block_definition_name": context.get("block_definition_name", ""),
            })

    return {
        "schema": "parameter_model_analysis_identity.v1",
        "objects": objects,
    }


def build_region_results(by_point, labels_tree, metrics_tree, trace_tree, weights_tree):
    label_branches = tree_branches(labels_tree)
    metric_branches = dict(tree_branches(metrics_tree))
    trace_branches = dict(tree_branches(trace_tree))
    weight_branches = dict(tree_branches(weights_tree))
    groups = []

    for path_text, labels in label_branches:
        point_index = path_first_index(path_text)
        point_id = point_id_from_index(point_index)
        if not point_id or point_id not in by_point:
            point_id = "P00"
        roles = by_point.get(point_id, {})
        source = roles.get("VARIABLE") or roles.get("GROUP") or {}
        model_id = source.get("model_id", "")
        regions = []
        metric_items = metric_branches.get(path_text, [])
        trace_items = trace_branches.get(path_text, [])
        weight_items = weight_branches.get(path_text, [])

        for index, label in enumerate(labels):
            metric_text = first_text(metric_items[index]) if index < len(metric_items) else ""
            trace_text = first_text(trace_items[index]) if index < len(trace_items) else ""
            weight_text = first_text(weight_items[index]) if index < len(weight_items) else ""
            try:
                weight = float(weight_text) if weight_text else 1.0
            except Exception:
                weight = 1.0
            regions.append({
                "label": first_text(label),
                "metric": metric_text,
                "geometry_trace": trace_text,
                "weight": weight,
            })

        if regions:
            groups.append({
                "point_id": point_id,
                "model_id": model_id,
                "focus_id": "{}::{}::VARIABLE".format(point_id, model_id),
                "context_id": "{}::{}::GROUP".format(point_id, model_id),
                "regions": regions,
                "warnings": [],
            })

    return {
        "schema": "parameter_model_region_results.v1",
        "groups": groups,
    }


def build_feature_results(labels_tree, metrics_tree, warnings_tree):
    metric_by_path = dict(tree_branches(metrics_tree))
    warnings_by_path = dict(tree_branches(warnings_tree))
    targets = []

    for path_text, labels in tree_branches(labels_tree):
        metrics, raw_metrics = parse_metric_items(metric_by_path.get(path_text, []))
        label_texts = [first_text(item) for item in labels if first_text(item)]
        warnings = [first_text(item) for item in warnings_by_path.get(path_text, []) if first_text(item)]
        target_id = ""
        for text in label_texts + raw_metrics:
            parsed, _raw = parse_metric_items([text])
            if parsed.get("targetId"):
                target_id = str(parsed["targetId"])
                break
        targets.append({
            "target_id": target_id,
            "point_id": target_id.split("::")[0] if "::" in target_id else "",
            "model_id": target_id.split("::")[1] if target_id.count("::") >= 2 else "",
            "metrics": metrics,
            "labels": label_texts,
            "warnings": warnings,
        })

    return {
        "schema": "parameter_model_var_feature_results.v1",
        "targets": targets,
    }


notes = []

try:
    block_contexts = safe_json_loads(block_context_json, [])
    if not isinstance(block_contexts, list):
        block_contexts = []
        notes.append("block_context_json was not a list")

    by_point, context_warnings = build_context_index(block_contexts)
    notes.extend(context_warnings)

    point_occupancy_json = json.dumps(build_point_occupancy(by_point), ensure_ascii=False)
    analysis_identity_json = json.dumps(build_identity(by_point), ensure_ascii=False)
    region_results_json = json.dumps(
        build_region_results(by_point, region_labels, region_metrics, region_geometry_trace, region_weights),
        ensure_ascii=False,
    )
    var_feature_results_json = json.dumps(
        build_feature_results(feature_labels, feature_metrics, feature_warnings),
        ensure_ascii=False,
    )
except Exception as exc:
    notes.append("ERROR: {}".format(exc))
    point_occupancy_json = json.dumps({
        "schema": "parameter_model_point_occupancy.v1",
        "points": {point_id: None for point_id in POINT_IDS},
        "warnings": list(notes),
    }, ensure_ascii=False)
    analysis_identity_json = json.dumps({
        "schema": "parameter_model_analysis_identity.v1",
        "objects": [],
        "warnings": list(notes),
    }, ensure_ascii=False)
    region_results_json = json.dumps({
        "schema": "parameter_model_region_results.v1",
        "groups": [],
        "warnings": list(notes),
    }, ensure_ascii=False)
    var_feature_results_json = json.dumps({
        "schema": "parameter_model_var_feature_results.v1",
        "targets": [],
        "warnings": list(notes),
    }, ensure_ascii=False)

capture_notes = "\n".join(notes)
