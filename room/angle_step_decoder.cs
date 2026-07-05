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
        用 slider 控制“角度档位”，但下游 SceneSampler 仍然只接收角度值。

      输入：
        pNN_angle_index_slider   P01-P05 各自的角度索引，0..2

      输出：
        pNN_angle_deg            传给 SceneSampler 的最终角度值
        angle_decoder_notes      简短诊断，方便检查当前档位
    */
    #endregion

    private void RunScript(
        int p01_angle_index_slider,
        int p02_angle_index_slider,
        int p03_angle_index_slider,
        int p04_angle_index_slider,
        int p05_angle_index_slider,
        ref object p01_angle_deg,
        ref object p02_angle_deg,
        ref object p03_angle_deg,
        ref object p04_angle_deg,
        ref object p05_angle_deg,
        ref object angle_decoder_notes)
    {
        double unit = 45.0;
        int maxIndex = 2;

        p01_angle_deg = Decode(p01_angle_index_slider, maxIndex, unit);
        p02_angle_deg = Decode(p02_angle_index_slider, maxIndex, unit);
        p03_angle_deg = Decode(p03_angle_index_slider, maxIndex, unit);
        p04_angle_deg = Decode(p04_angle_index_slider, maxIndex, unit);
        p05_angle_deg = Decode(p05_angle_index_slider, maxIndex, unit);
        angle_decoder_notes = "angle_index=0..2, unit_deg=45, max_deg=90";
    }

    private double Decode(int rawIndex, int maxIndex, double unit)
    {
        int index = Math.Max(0, Math.Min(maxIndex, rawIndex));
        return index * unit;
    }
}
