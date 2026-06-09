// Grasshopper Script Instance
#region Usings
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;

using Rhino;
using Rhino.Geometry;

using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
#endregion

public class Script_Instance : GH_ScriptInstance
{
    #region Notes
    /*
      输入建议：
        xCount       第一层大网格在 X 方向的格子数量
        yCount       第一层大网格在 Y 方向的格子数量
        cellSizeX    第一层单个大格子的 X 尺寸
        cellSizeY    第一层单个大格子的 Y 尺寸；<=0 时自动等于 cellSizeX
        subCellSize  第二层细分正方形的边长
        origin       网格左下角原点；未连接时通常为 World XY 原点

      输出建议：
        framework    两层框架树：{0}=第一层大网格，{1}=第二层细分网格
        coarseGrid   第一层大格点网络线
        coarseCells  第一层大格子的逐格闭合曲线，路径为 {iy;ix}
        fineGrid     第二层细分格点网络线
        boundary     第一层外边缘矩形
        coarsePoints 第一层格点
        finePoints   第二层格点
        warnings     参数修正和诊断信息
    */
    #endregion

    private void RunScript(
		int xCount,
		int yCount,
		double cellSizeX,
		double cellSizeY,
		double subCellSize,
		Point3d origin,
		ref object framework,
		ref object coarseGrid,
		ref object coarseCells,
		ref object fineGrid,
		ref object boundary,
		ref object coarsePoints,
		ref object finePoints,
		ref object warnings)
    {
        List<string> logs = new List<string>();

        // ===== 1. 参数兜底 =====
        // 保证格子数量至少为 1，避免输出空框架。
        if (xCount < 1)
        {
            logs.Add("[WARN] xCount < 1, clamped to 1.");
            xCount = 1;
        }

        if (yCount < 1)
        {
            logs.Add("[WARN] yCount < 1, clamped to 1.");
            yCount = 1;
        }

        // 第一层大格尺寸必须为正数。
        if (cellSizeX <= RhinoMath.ZeroTolerance)
        {
            logs.Add("[WARN] cellSizeX <= 0, fallback to 1.0.");
            cellSizeX = 1.0;
        }

        // 如果没有给 Y 尺寸，则默认使用 X 尺寸，形成正方形大格。
        if (cellSizeY <= RhinoMath.ZeroTolerance)
        {
            logs.Add("[INFO] cellSizeY <= 0, using cellSizeX.");
            cellSizeY = cellSizeX;
        }

        // 第二层细分尺寸必须为正数。
        if (subCellSize <= RhinoMath.ZeroTolerance)
        {
            logs.Add("[WARN] subCellSize <= 0, fallback to min(cellSizeX, cellSizeY).");
            subCellSize = Math.Min(cellSizeX, cellSizeY);
        }

        // ===== 2. 计算整体矩形尺寸 =====
        // 第一层的外边缘被视为一个完整矩形，第二层会基于这个完整矩形重新细分。
        double width = xCount * cellSizeX;
        double height = yCount * cellSizeY;

        // 第二层要求正方形细分，所以 X/Y 方向分别根据整体宽高计算细分数量。
        int subCountX = Math.Max(1, (int)Math.Ceiling(width / subCellSize));
        int subCountY = Math.Max(1, (int)Math.Ceiling(height / subCellSize));

        // 为了让细分网格严格贴合第一层外边缘，实际细分步长会被均分到完整宽高内。
        // 如果 width 或 height 不能被 subCellSize 整除，实际小格会略小于输入尺寸。
        double actualSubSizeX = width / subCountX;
        double actualSubSizeY = height / subCountY;
        if (Math.Abs(actualSubSizeX - subCellSize) > RhinoMath.SqrtEpsilon ||
            Math.Abs(actualSubSizeY - subCellSize) > RhinoMath.SqrtEpsilon)
        {
            logs.Add("[INFO] subCellSize does not divide the outer rectangle exactly; fine grid is fitted to the boundary.");
        }

        // ===== 3. 生成第一层大格点网络 =====
        // 第一层由 xCount * yCount 个大矩形格组成，线只画完整网格线。
        List<Curve> coarseLines = BuildRectGridLines(origin, xCount, yCount, cellSizeX, cellSizeY);
        DataTree<Curve> coarseCellTree = BuildRectGridCells(origin, xCount, yCount, cellSizeX, cellSizeY);
        List<Point3d> coarsePts = BuildGridPoints(origin, xCount, yCount, cellSizeX, cellSizeY);

        // ===== 4. 生成第二层细分格点网络 =====
        // 第二层不逐个处理第一层格子，而是把第一层外边缘看作整体矩形再统一细分。
        List<Curve> fineLines = BuildRectGridLines(origin, subCountX, subCountY, actualSubSizeX, actualSubSizeY);
        List<Point3d> finePts = BuildGridPoints(origin, subCountX, subCountY, actualSubSizeX, actualSubSizeY);

        // ===== 5. 生成外边缘矩形 =====
        // boundary 用于快速检查两层网格是否共享同一个整体外框。
        Polyline outer = new Polyline();
        outer.Add(origin);
        outer.Add(origin + new Vector3d(width, 0, 0));
        outer.Add(origin + new Vector3d(width, height, 0));
        outer.Add(origin + new Vector3d(0, height, 0));
        outer.Add(origin);
        Curve outerBoundary = outer.ToNurbsCurve();

        // ===== 6. 组织两层框架输出 =====
        // framework 的第 0 分支是第一层大网格，第 1 分支是第二层细分网格。
        DataTree<Curve> frameworkTree = new DataTree<Curve>();
        foreach (Curve c in coarseLines)
            frameworkTree.Add(c, new GH_Path(0));
        foreach (Curve c in fineLines)
            frameworkTree.Add(c, new GH_Path(1));

        // 单独输出两套线，方便 GH 里分别显示、上色或后续处理。
        DataTree<Curve> coarseTree = new DataTree<Curve>();
        foreach (Curve c in coarseLines)
            coarseTree.Add(c, new GH_Path(0));

        DataTree<Curve> fineTree = new DataTree<Curve>();
        foreach (Curve c in fineLines)
            fineTree.Add(c, new GH_Path(0));

        DataTree<Point3d> coarsePointTree = new DataTree<Point3d>();
        foreach (Point3d p in coarsePts)
            coarsePointTree.Add(p, new GH_Path(0));

        DataTree<Point3d> finePointTree = new DataTree<Point3d>();
        foreach (Point3d p in finePts)
            finePointTree.Add(p, new GH_Path(0));

        logs.Add("[INFO] Coarse grid: cells=" + xCount + "x" + yCount + ", size=" + cellSizeX.ToString("F3") + "x" + cellSizeY.ToString("F3") + ".");
        logs.Add("[INFO] Fine grid: cells=" + subCountX + "x" + subCountY + ", fittedSize=" + actualSubSizeX.ToString("F3") + "x" + actualSubSizeY.ToString("F3") + ".");

        framework = frameworkTree;
        coarseGrid = coarseTree;
        coarseCells = coarseCellTree;
        fineGrid = fineTree;
        boundary = outerBoundary;
        coarsePoints = coarsePointTree;
        finePoints = finePointTree;
        warnings = logs;
    }

    // 根据格子数量和格子尺寸生成矩形网格线。
    private List<Curve> BuildRectGridLines(Point3d origin, int xCells, int yCells, double stepX, double stepY)
    {
        List<Curve> lines = new List<Curve>();
        double width = xCells * stepX;
        double height = yCells * stepY;

        // 竖向网格线：X 方向有 xCells + 1 条边界/分割线。
        for (int ix = 0; ix <= xCells; ix++)
        {
            double x = ix * stepX;
            Point3d a = origin + new Vector3d(x, 0, 0);
            Point3d b = origin + new Vector3d(x, height, 0);
            lines.Add(new LineCurve(a, b));
        }

        // 横向网格线：Y 方向有 yCells + 1 条边界/分割线。
        for (int iy = 0; iy <= yCells; iy++)
        {
            double y = iy * stepY;
            Point3d a = origin + new Vector3d(0, y, 0);
            Point3d b = origin + new Vector3d(width, y, 0);
            lines.Add(new LineCurve(a, b));
        }

        return lines;
    }

    // 根据格子数量和格子尺寸生成逐格闭合矩形曲线。
    private DataTree<Curve> BuildRectGridCells(Point3d origin, int xCells, int yCells, double stepX, double stepY)
    {
        DataTree<Curve> cells = new DataTree<Curve>();

        // 每个分支只放一个格子，路径 {iy;ix} 对应第 iy 行、第 ix 列。
        for (int iy = 0; iy < yCells; iy++)
        {
            for (int ix = 0; ix < xCells; ix++)
            {
                double x0 = ix * stepX;
                double y0 = iy * stepY;
                double x1 = (ix + 1) * stepX;
                double y1 = (iy + 1) * stepY;

                Polyline cell = new Polyline();
                cell.Add(origin + new Vector3d(x0, y0, 0));
                cell.Add(origin + new Vector3d(x1, y0, 0));
                cell.Add(origin + new Vector3d(x1, y1, 0));
                cell.Add(origin + new Vector3d(x0, y1, 0));
                cell.Add(origin + new Vector3d(x0, y0, 0));

                cells.Add(cell.ToNurbsCurve(), new GH_Path(iy, ix));
            }
        }

        return cells;
    }

    // 根据格子数量和格子尺寸生成所有格点。
    private List<Point3d> BuildGridPoints(Point3d origin, int xCells, int yCells, double stepX, double stepY)
    {
        List<Point3d> points = new List<Point3d>();

        // 格点数量比格子数量多 1，因为包含外边缘上的点。
        for (int iy = 0; iy <= yCells; iy++)
        {
            for (int ix = 0; ix <= xCells; ix++)
            {
                points.Add(origin + new Vector3d(ix * stepX, iy * stepY, 0));
            }
        }

        return points;
    }
}
