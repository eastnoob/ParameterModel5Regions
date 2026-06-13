import ast
from pathlib import Path


SCRIPT_PATH = Path(__file__).resolve().parents[1] / "scripts" / "prepare_model_blocks.py"


def load_layer_classifier():
    tree = ast.parse(SCRIPT_PATH.read_text(encoding="utf-8"), filename=str(SCRIPT_PATH))
    selected = []
    for node in tree.body:
        if isinstance(node, ast.Assign):
            names = {target.id for target in node.targets if isinstance(target, ast.Name)}
            if names & {"GROUP_LAYER_NAME", "VARIABLE_LAYER_NAME"}:
                selected.append(node)
        elif isinstance(node, ast.FunctionDef) and node.name == "classify_block_layer":
            selected.append(node)

    namespace = {}
    exec(compile(ast.Module(body=selected, type_ignores=[]), str(SCRIPT_PATH), "exec"), namespace)
    return namespace["classify_block_layer"]


def test_only_group_and_variable_layers_are_imported():
    classify = load_layer_classifier()

    assert classify("GROUP") == "group"
    assert classify("VARIABLE") == "variable"
    assert classify("Layer 01") is None
    assert classify("Annotations") is None


if __name__ == "__main__":
    test_only_group_and_variable_layers_are_imported()
