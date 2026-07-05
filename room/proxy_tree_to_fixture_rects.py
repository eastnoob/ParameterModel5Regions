from Grasshopper import DataTree
from Grasshopper.Kernel.Data import GH_Path


# Adapter contract:
# Grouped Region Generator expects text records, not Rhino geometry.
# Record format is: owner=<id>;minX=<x0>;minY=<y0>;maxX=<x1>;maxY=<y1>
# ScenePointProxyTree emits {point;0}=GROUP and {point;1}=VARIABLE.
# This adapter collapses both roles to {point}; each point becomes one local
# pair for Grouped Region Generator. Local owners are fixed: GROUP=1, VARIABLE=2.


def output_path_from_path(path):
    if path is None or path.Length == 0:
        return GH_Path(0)
    return GH_Path(int(path[0]))


def owner_from_path(path, fallback):
    if path is None or path.Length < 2:
        return fallback
    # {point;0}=GROUP, {point;1}=VARIABLE; local region pair wants 1/2 owners.
    return 1 if int(path[1]) == 0 else 2


def record_from_geometry(geom, owner):
    if geom is None:
        return None

    bbox = geom.GetBoundingBox(True)
    if not bbox.IsValid:
        return None

    return "owner={};minX={};minY={};maxX={};maxY={}".format(
        owner,
        bbox.Min.X,
        bbox.Min.Y,
        bbox.Max.X,
        bbox.Max.Y,
    )


fixture_rects = DataTree[object]()
fixture_rect_notes = []
item_index = 0

try:
    tree = proxy_tree
    for branch_index in range(tree.BranchCount):
        path = tree.Path(branch_index)
        out_path = output_path_from_path(path)
        fixture_rects.EnsurePath(out_path)
        owner = owner_from_path(path, item_index)

        for geom in tree.Branch(path):
            record = record_from_geometry(geom, owner)
            if record:
                fixture_rects.Add(record, out_path)
            else:
                fixture_rect_notes.append("Skipped invalid proxy at item {}".format(item_index))
            item_index += 1

    fixture_rect_notes.append("fixture_rects={}".format(fixture_rects.DataCount))
except Exception as exc:
    fixture_rect_notes.append("ERROR: {}".format(exc))

notes = "\n".join(fixture_rect_notes)
