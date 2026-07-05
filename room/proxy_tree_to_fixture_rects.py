from Grasshopper import DataTree
from Grasshopper.Kernel.Data import GH_Path


# Adapter contract:
# Grouped Region Generator expects text records, not Rhino geometry.
# Record format is: owner=<id>;minX=<x0>;minY=<y0>;maxX=<x1>;maxY=<y1>
# The input proxy tree can keep any branch layout; the output preserves branches.


def owner_from_path(path, fallback):
    if path is None or path.Length == 0:
        return fallback
    # The first path element is the scene point index in ScenePointProxyTree.
    return int(path[0])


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
        out_path = GH_Path(*[path[i] for i in range(path.Length)])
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
