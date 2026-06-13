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
      目的：
        给 P01-P05 做一个轻量、准确的可视编号，不使用 Grasshopper Point List。

      输入：
        points   按 P01, P02, P03, P04, P05 顺序接入的 5 个点
        enabled  是否输出编号
        z_offset 编号在 Z 方向上抬高一点，避免和地面/模型重叠

      输出：
        labels   TextDot 几何，文本为 1..5
        notes    简短状态
    */
    #endregion

    private void RunScript(
        List<Point3d> points,
        bool enabled,
        double z_offset,
        ref object labels,
        ref object notes)
    {
        List<TextDot> dots = new List<TextDot>();
        labels = dots;
        notes = "";

        if (!enabled)
        {
            notes = "point labels disabled.";
            return;
        }

        if (points == null || points.Count == 0)
        {
            notes = "no points.";
            return;
        }

        double dz = Math.Abs(z_offset) > RhinoMath.ZeroTolerance ? z_offset : 500.0;
        int count = Math.Min(points.Count, 5);

        // 只标 P01-P05，输出文本用 1..5，方便画面上快速读点位编号。
        for (int i = 0; i < count; i++)
        {
            Point3d location = points[i] + new Vector3d(0, 0, dz);
            dots.Add(new TextDot((i + 1).ToString(), location));
        }

        notes = "labels=" + dots.Count.ToString();
    }
}
