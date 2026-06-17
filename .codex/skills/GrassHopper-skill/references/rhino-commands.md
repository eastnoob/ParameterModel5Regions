# Rhino 指令参考 —— 面向 GH 用户的功能分类版

> 来源：Rhino 8 官方中文指令速查文档（174页）
> 本文件将原字母顺序重新整理为**按任务类型分类**，便于在 GH 设计中快速查找对应指令。
> 每条指令标注是否有 GH 对应运算器，以及两者的关键差异。

---

## 使用说明

| 标记 | 含义 |
|------|------|
| ✅ 有GH对应 | GH 中有直接对应的运算器 |
| ⚠️ GH部分对应 | GH 能实现类似效果但逻辑不同 |
| ❌ 无GH对应 | 该功能只在 Rhino 原生环境中有 |
| 🔄 互补关系 | Rhino与GH联合使用效果最佳 |

---

## 一、曲线创建

| Rhino 指令 | 中文说明 | GH 对应 | 备注 |
|------------|----------|---------|------|
| `Line` | 两点画直线 | ✅ Line | GH版需输入两个点参数 |
| `Polyline` | 折线（多段直线） | ✅ Polyline | GH版按点列表生成 |
| `Arc` | 圆弧（中心点+角度） | ✅ Arc | GH版有Arc 3Pt等变体 |
| `Circle` | 圆（中心+半径） | ✅ Circle | GH：Circle CNR（中心+法向+半径） |
| `Ellipse` | 椭圆 | ✅ Ellipse | |
| `Helix` | 螺旋线（弹簧线） | ✅ Helix | GH版在Curve→Primitive下 |
| `Spiral` | 平面螺旋线 | ✅ Spiral | |
| `Interpolate` | 过控制点插值曲线 | ✅ Interpolate | GH中最常用的自由曲线生成方式 |
| `Curve` | NURBS曲线（自由绘制） | ⚠️ | GH无法交互绘制，只能通过控制点参数化构建 |
| `InterpCrvOnSrf` | 在曲面上绘制插值曲线 | ❌ | 只能在Rhino中手动绘制 |

---

## 二、曲线编辑

| Rhino 指令 | 中文说明 | GH 对应 | 备注 |
|------------|----------|---------|------|
| `Trim` | 修剪曲线（用其他曲线切除） | ⚠️ Split/Trim Region | GH中的Trim逻辑与Rhino不同，需指定切割物 |
| `Split` | 分割曲线 | ✅ Shatter | GH用参数t值分割，Rhino用交点 |
| `Join` | 合并曲线为一条 | ✅ Join Curves | |
| `Extend` / `ExtendCrv` | 延伸曲线 | ✅ Extend Curve | |
| `Offset` | 偏移曲线 | ✅ Offset Curve | GH版有更多参数控制 |
| `OffsetCrvOnSrf` | 在曲面上偏移曲线 | ✅ Offset on Srf | |
| `Fillet` / `FilletCrv` | 倒圆角（在两曲线间做圆弧过渡） | ✅ Fillet | |
| `Chamfer` | 倒角（直线倒角） | ✅ Chamfer | |
| `BlendCrv` | 混接两条曲线（G1/G2连续） | ✅ Blend Curve | |
| `ArcBlend` | 两曲线间圆弧混接 | ⚠️ | GH中用Blend Curve替代 |
| `Explode` | 炸开复合曲线为多段 | ✅ Explode | |
| `Rebuild` | 重建曲线（控制点数、阶数） | ✅ Rebuild Curve | |
| `Simplify` | 简化曲线 | ✅ Simplify Curve | |
| `Project` | 将曲线投影到曲面/平面上 | ✅ Project | |
| `Pull` | 将曲线拉回到最近曲面 | ⚠️ Pull Curve | |
| `DeleteSubCrv` | 删除曲线的某一段 | ❌ | Rhino专用 |
| `MatchCrv` | 曲线端点连续性匹配 | ⚠️ | GH中通过BlendCrv实现 |
| `InsertControlPoint` | 插入控制点 | ❌ | 交互式操作，无GH等价 |

---

## 三、曲面创建

| Rhino 指令 | 中文说明 | GH 对应 | 备注 |
|------------|----------|---------|------|
| `Loft` | 放样（多截面曲线生成曲面） | ✅ Loft | 最常用！GH版控制更灵活 |
| `Sweep1` | 单轨扫掠 | ✅ Sweep1 | |
| `Sweep2` | 双轨扫掠 | ✅ Sweep2 | |
| `Revolve` | 旋转成面（轴+曲线） | ✅ Revolution | |
| `Rail Revolve` | 沿轨道旋转成面 | ✅ Rail Revolution | |
| `EdgeSrf` | 2/3/4条边缘生成曲面 | ✅ Edge Surface | |
| `NetworkSrf` | 网格曲线生成曲面 | ✅ Network Surface | |
| `PlanarSrf` | 封闭平面曲线生成平面 | ✅ Boundary Surface | |
| `Heightfield` | 图片灰度图生成高度曲面 | ⚠️ Image Sampler | GH用Image Sampler驱动Z值，更灵活 |
| `Patch` | 嵌面（不规则边界填面） | ❌ | 复杂，GH中近似用NetworkSrf替代 |
| `Cap` | 封闭曲面开口（加平面盖） | ✅ Cap Holes | |
| `Fin` | 沿曲面边缘生成垂直翼片 | ⚠️ | GH中通过Evaluate Surface + Extrude实现 |

---

## 四、曲面编辑

| Rhino 指令 | 中文说明 | GH 对应 | 备注 |
|------------|----------|---------|------|
| `Trim` / `TrimSrf` | 修剪曲面 | ⚠️ Trim with Region | GH中用Brep Trim操作 |
| `Split` | 分割曲面 | ✅ Split Brep | |
| `Untrim` | 取消修剪 | ⚠️ Untrim | |
| `OffsetSrf` | 偏移曲面 | ✅ Offset Surface | |
| `FilletSrf` | 两曲面间倒圆角 | ⚠️ | GH中较难直接实现 |
| `FilletEdge` | 边缘倒圆角 | ⚠️ | 在GH的Brep操作中有限 |
| `BlendSrf` | 两曲面间混接 | ✅ Blend Surface | |
| `MatchSrf` | 曲面连续性匹配 | ⚠️ | GH中通过BlendSrf近似 |
| `ExtractSrf` | 从多重曲面提取单一面 | ✅ Deconstruct Brep | GH用Deconstruct Brep提取F输出 |
| `MergeAllFaces` | 合并共面的面 | ⚠️ Merge Faces | |
| `ShrinkTrimmedSrf` | 收缩修剪曲面的控制点框 | ❌ | |
| `Rebuild` | 重建曲面 | ✅ Rebuild Surface | |
| `ExtractIsoCurve` | 提取等参线 | ✅ Isotrim + Curve | |
| `DupEdge` / `DupBorder` | 提取曲面边缘为曲线 | ✅ Brep Edges | |
| `ExtractUVCurves` | 提取UV曲线 | ⚠️ | |
| `SplitFace` | 分割多重曲面的某一面 | ⚠️ | |
| `InsertEdge` | 在曲面上插入结构线 | ❌ | 交互式操作 |
| `UnjoinEdge` | 断开边缘连接 | ⚠️ | |

---

## 五、实体操作

| Rhino 指令 | 中文说明 | GH 对应 | 备注 |
|------------|----------|---------|------|
| `Box` | 创建长方体 | ✅ Box | |
| `Cylinder` | 创建圆柱体 | ✅ Cylinder | |
| `Sphere` | 创建球体 | ✅ Sphere | |
| `Cone` | 创建圆锥体 | ✅ Cone | |
| `Torus` | 创建圆环体 | ✅ Torus | |
| `BooleanUnion` | 布尔合并 | ✅ Solid Union | |
| `BooleanDifference` | 布尔差集 | ✅ Solid Difference | |
| `BooleanIntersection` | 布尔交集 | ✅ Solid Intersection | |
| `BooleanSplit` | 布尔分割（保留所有部分） | ✅ Solid Split | |
| `Cap` | 封盖开口变成实体 | ✅ Cap Holes | |
| `Shell` | 抽壳（空心化） | ❌ | GH无直接对应 |
| `Contour` | 生成等高线截面 | ✅ Contour | 建筑剖面分析常用 |
| `Section` | 生成单一截面线 | ✅ Brep | Section + Intersect |

---

## 六、变换操作

| Rhino 指令 | 中文说明 | GH 对应 | 备注 |
|------------|----------|---------|------|
| `Move` | 平移 | ✅ Move | |
| `Copy` | 复制并移动 | ✅ Move（保留原件） | GH中Move不删除原物 |
| `Rotate` | 旋转（2D/3D） | ✅ Rotate / Rotate3D | |
| `Scale` | 统一缩放 | ✅ Scale | |
| `Scale1D` / `Scale2D` | 单轴/双轴缩放 | ✅ Scale NU | |
| `Mirror` | 镜像 | ✅ Mirror | |
| `ArrayLinear` | 线性阵列 | ✅ Linear Array | |
| `ArrayPolar` | 环形阵列 | ✅ Polar Array | |
| `ArrayCrv` | 沿曲线阵列 | ✅ Curve Array | |
| `ArraySrf` | 沿曲面阵列 | ⚠️ Surface Morph | GH的Surface Morph更灵活 |
| `Orient` | 定位（从参考位置变换到目标） | ✅ Orient | GH的Orient是核心变换工具 |
| `Orient3Pt` | 三点定位 | ⚠️ | GH用Plane变换替代 |
| `OrientOnCrv` | 沿曲线法线定位 | ✅ Orient + Divide Curve | 建筑构件沿路径排列必用 |
| `OrientOnSrf` | 沿曲面法线定位 | ✅ Orient + Evaluate Surface | 表皮模块排列必用 |
| `FlowAlongCrv` | 沿曲线流动变形 | ✅ Flow Along Curve | 建筑装饰构件变形常用 |
| `Twist` | 扭转变形 | ✅ Twist | |
| `Bend` | 弯曲变形 | ✅ Bend | |
| `Shear` | 剪切变形 | ✅ Shear | |
| `Taper` | 锥形变形 | ⚠️ | |
| `Maelstrom` | 旋涡变形 | ⚠️ | |
| `ProjectToCPlane` | 投影到工作平面 | ⚠️ Project | |

---

## 七、分析工具

| Rhino 指令 | 中文说明 | GH 对应 | 备注 |
|------------|----------|---------|------|
| `EMap` | 环境反射贴图分析曲面质量 | ❌ | 只在Rhino视窗可视 |
| `CurvatureGraph` | 曲率梳分析 | ❌ | 可视化工具，GH中用Curvature运算器 |
| `DraftAngleAnalysis` | 拔模角分析 | ❌ | 工业设计常用 |
| `ZebraAnalysis` | 斑马纹分析（检查面的连续性） | ❌ | 质量检查 |
| `ShowEdges` | 显示曲面的裸露边/非流形边 | ❌ | 建模质量检查必用 |
| `SelNakedEdgePt` | 选取网格未熔接点 | ❌ | |
| `Angle` | 测量两物体间角度 | ✅ Angle | |
| `Distance` | 测量两点距离 | ✅ Distance | |
| `Area` | 计算面积 | ✅ Area | |
| `Volume` | 计算体积 | ✅ Volume | |
| `BoundingBox` | 计算包围盒 | ✅ Bounding Box | |
| `Dimensions` | 尺寸标注 | ❌ | 出图用，不在GH中 |

---

## 八、出图 / 记录

| Rhino 指令 | 中文说明 | GH 对应 | 备注 |
|------------|----------|---------|------|
| `Make2D` | 生成二维线图（类似正投影） | ❌ | GH无法替代，建筑制图必用 |
| `Print` | 打印 / 输出PDF | ❌ | |
| `Export` | 导出（DXF/DWG/OBJ等） | ❌ | |
| `NamedView` | 命名视图（保存视角） | ❌ | |
| `Hatch` | 填充图案（剖面线） | ❌ | |
| `TextObject` | 创建三维文字 | ⚠️ Text Tag 3D | GH仅能显示标注，不生成三维文字 |

---

## 九、图层 / 管理

| Rhino 指令 | 中文说明 | GH 对应 | 备注 |
|------------|----------|---------|------|
| `Layer` / `Layers` | 打开图层面板 | 🔄 | GH Bake时可指定图层 |
| `ChangeLayer` | 将物体移到指定图层 | ❌ | Bake后在Rhino中操作 |
| `Group` | 编组 | ❌ | |
| `Block` / `BlockEdit` | 创建/编辑图块 | ❌ | |
| `SelName` | 按名称选取物体 | ❌ | |
| `SelNone` | 取消所有选择（Esc） | ❌ | |
| `Lock` / `Unlock` | 锁定/解锁物体 | ❌ | |
| `Hide` / `Show` | 隐藏/显示 | ❌ | |

---

## 十、建筑常用指令组合（Rhino + GH 联动）

### 10.1 表皮设计流程
```
GH中：曲面 → Divide Surface → 单元模块 → Surface Morph
↓
Rhino中：Bake → ChangeLayer分类 → Make2D出图
```

### 10.2 楼层平面剖切
```
GH中：建筑体量（Brep） → Contour（设定层高间距）
  → 得到每层平面轮廓 → Bake
Rhino中：每层轮廓 → PlanarSrf → Hatch填色 → Make2D
```

### 10.3 复杂曲线放样
```
Rhino中：先手工绘制控制截面曲线 → Geometry Pipeline 读入GH
GH中：Loft（调节参数）→ Bake
Rhino中：FilletEdge收边 → ShowEdges检查质量
```

### 10.4 沿曲线排布构件
```
GH中：ArrayCrv的GH版 = Divide Curve + Orient
Rhino中：直接用 ArrayCrv（更简单，但不能参数化）
🔄 建议：复杂间距用GH，均匀排列用Rhino原生更快
```

---

## 十一、Rhino有但GH没有的重要功能

这些操作**只能在 Rhino 中手动完成**，GH 无法替代：

1. **Make2D** — 生成施工图线框，建筑出图核心命令
2. **EMap / ZebraAnalysis** — 曲面质量可视化分析
3. **ShowEdges** — 检查模型是否有漏洞或非流形边（建模质量必查）
4. **HBar（控制杆编辑器）** — 交互式调整NURBS曲线形态
5. **Shell（抽壳）** — GH中无法直接做
6. **交互式绘制曲线** — GH只能参数化生成，不能手绘
7. **图层/块/组管理** — GH Bake后才能在Rhino中整理

---

## 十二、GH有但Rhino原生指令逻辑不同的关键说明

| 功能 | Rhino 的做法 | GH 的做法 | 差异说明 |
|------|-------------|----------|----------|
| 偏移曲面 | `OffsetSrf` 直接偏移 | Offset Surface运算器 | GH可以对整批曲面批量偏移 |
| 等分曲线 | `DivideByNumber` 命令 | Divide Curve运算器 | GH输出点列表，可连接后续操作 |
| 阵列 | `ArrayCrv`/`ArrayPolar` | Array运算器系列 | GH阵列结果是数据，可进一步修改 |
| 布尔运算 | 选物体 → 执行布尔 | Solid Union/Difference | GH可以批量对列表中的所有物体做布尔 |
| 图片驱动高度 | `Heightfield`（一次性） | Image Sampler（实时） | GH可以实时修改参数，Rhino是固定结果 |

---

*数据来源：Rhino 8 官方中文指令速查文档（174页）*
