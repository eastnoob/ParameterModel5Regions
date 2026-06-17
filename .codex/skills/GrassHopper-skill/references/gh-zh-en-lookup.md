# GH 运算器中英文互查表

> 使用场景：
> - 看教程看到图标不认识 → 查图标特征 → 找英文名
> - 知道中文功能 → 查英文名 + 在哪个标签页/组里找
> - 知道英文名 → 查中文意思 + Rhino对应指令
>
> ⚡ **GH搜索运算器**：**双击画布空白处** → 输入英文名（支持模糊搜索）

---

## 快速使用说明

- **图标找名字**：看"图标特征"列描述，对照你看到的图标
- **中文找英文**：Ctrl+F 搜中文功能描述
- **在GH里找位置**：看"GH标签 > 组"列
- **Rhino有没有**：看"Rhino对应"列

---

## 一、Params 标签 — 参数容器

### Geometry 组（几何容器）
*图标特征：均为灰色胶囊形状，内有对应几何图形的简化图案*

| 中文功能 | 英文名 | 图标特征 | GH位置 | Rhino对应 |
|----------|--------|----------|--------|-----------|
| 点容器（接收/存储点） | **Point** | 灰色胶囊+X（叉形点符号） | Params > Geometry | ❌ |
| 曲线容器 | **Curve** | 灰色胶囊+波浪曲线 | Params > Geometry | 任意曲线 |
| 圆容器 | **Circle** | 灰色胶囊+圆形 | Params > Geometry | Circle |
| 直线段容器 | **Line** | 灰色胶囊+斜线 | Params > Geometry | Line |
| 曲面容器（未修剪面） | **Surface** | 灰色胶囊+波浪面 | Params > Geometry | 曲面（注意≠Brep） |
| Brep容器（所有面/实体） | **Brep** | 灰色胶囊+多面体 | Params > Geometry | 所有多重曲面 |
| 网格容器 | **Mesh** | 灰色胶囊+三角网格 | Params > Geometry | 网格物件 |
| Box容器 | **Box** | 灰色胶囊+方块 | Params > Geometry | Box |
| 通用几何容器 | **Geometry** | 灰色胶囊+几何总符号（最大集合） | Params > Geometry | ❌ |
| 向量容器 | **Vector** | 灰色胶囊+箭头 | Params > Geometry | ❌ |

### Primitive 组（基本数据类型）
*图标特征：均为小型灰白色容器图标*

| 中文功能 | 英文名 | 图标特征 | 典型用法 |
|----------|--------|----------|----------|
| 布尔值 | **Bool** | 小黑点，0和1 | True/False开关 |
| 浮点数 | **Number** | 带小数点数字图案 | 任意数值 |
| 整数 | **Integer** | 整数符号 | 层数、数量等整数 |
| 文字 | **Text** | 大写A字母 | 字符串 |
| 颜色 | **Colour** | 彩色色块 | 颜色值 |
| 区间 | **Domain** | 两端点+横线 | 数值范围 |
| 二维区间 | **Domain²** | 方形区域 | 曲面UV范围 |
| 矩阵 | **Matrix** | 矩阵表格符号 | 数学矩阵 |
| 文件路径 | **File Path** | 文件夹图标 | 读取外部文件 |
| 物件ID | **Guid** | ID编码样式 | 物件唯一标识 |

### Input 组（输入控制）
*这是最常见的交互运算器*

| 中文功能 | 英文名 | 图标特征 | GH位置 | 使用技巧 |
|----------|--------|----------|--------|----------|
| **数值滑竿** ⭐ | **Number Slider** | 绿色/蓝色滑动条，最常见 | Params > Input 或双击画布输入数字 | 双击弹出设置框；双击画布输入"5"自动生成含5的滑竿 |
| 开关（True/False） | **Boolean Toggle** | 小方块，显示True或False | Params > Input | 双击切换状态 |
| **数据面板/查看器** ⭐ | **Panel** | 白色/灰色矩形框，内有文字 | Params > Input 或双击画布 | 接任意运算器输出端查看数据；双击可输入文字 |
| 下拉选项 | **Value List** | 下拉菜单样式 | Params > Input | 右键设置选项 |
| 颜色选择器 | **Colour Swatch** | 彩色方块 | Params > Input | |
| 渐变色条 | **Gradient** | 彩色渐变条 | Params > Input | 结合Remap输出热力图颜色 |
| 曲线图编辑器 | **Graph Mapper** | 坐标系+可编辑曲线 | Params > Input | 自定义映射曲线 |

### Util 组

| 中文功能 | 英文名 | 图标特征 | 关键用法 |
|----------|--------|----------|----------|
| **自动读取Rhino场景几何** ⭐ | **Geometry Pipeline** | 管道+几何体图标 | 设置图层名/类型，实时同步Rhino物件 |
| 烘焙到Rhino | **Context Bake** | 烘焙箱/烤箱图标 | 指定图层烘焙 |

---

## 二、Maths 标签 — 数学运算

### Domain 组（区间）

| 中文功能 | 英文名 | 图标特征 | GH位置 | Rhino对应 |
|----------|--------|----------|--------|-----------|
| 创建区间 | **Construct Domain** | 两数+横线→区间 | Maths > Domain | ❌ |
| 拆解区间 | **Deconstruct Domain** | 区间→两端数字 | Maths > Domain | ❌ |
| 获取数列的范围 | **Bounds** | 数列→最大最小范围 | Maths > Domain | ❌ |
| 连续堆叠区间 | **Consecutive Domains** | 数列→连续区间 | Maths > Domain | ❌ |
| 区间等分 | **Divide Domain** | 区间+等分符号 | Maths > Domain | ❌ |
| **数值重映射** ⭐ | **Remap Numbers** | R/N/S三端口+映射符号，橙黄色 | Maths > Domain | ❌ |
| 检测数值在哪个区间 | **Find Domain** | 查找符号 | Maths > Domain | ❌ |
| 判断数值是否在区间内 | **Includes** | 包含判断符号 | Maths > Domain | ❌ |

### Operators 组（运算符）

| 中文功能 | 英文名 | 图标 | 说明 |
|----------|--------|------|------|
| 加法 | **Addition** | A+B | |
| 减法 | **Subtraction** | A-B | |
| 乘法 | **Multiplication** | A×B | |
| 除法 | **Division** | A÷B | |
| 幂次 | **Power** | Aⁿ | |
| 取余 | **Modulus** | A%B | |
| 绝对值 | **Absolute** | \|A\| | |
| 取最大值 | **Maximum** | 上三角+MAX | |
| 取最小值 | **Minimum** | 下三角+MIN | |
| 等于 | **Equality** | = | 返回True/False |
| 大于 | **Larger Than** | > | 返回True/False |
| 小于 | **Smaller Than** | < | 返回True/False |
| 逻辑与 | **Gate And** | AND逻辑符 | |
| 逻辑或 | **Gate Or** | OR逻辑符 | |
| 逻辑非 | **Gate Not** | NOT逻辑符 | |
| 自定义数学表达式 | **Expression** | f(x) 样式，蓝框 | 输入如`x*sin(y)` |

### Util 组（数学工具）

| 中文功能 | 英文名 | 图标特征 | Rhino对应 |
|----------|--------|----------|-----------|
| **等差数列** ⭐ | **Series** | S/N/C三端口，序列感 | ❌ |
| **均匀分布数列** | **Range** | 区间→均匀点 | ❌ |
| 随机数 | **Random** | R/N/S三端口，随机感 | ❌ |
| 随机减少数量 | **Random Reduce** | 随机筛除感 | ❌ |
| π值 | **Pi** | π符号 | ❌ |
| 四舍五入 | **Round** | 数字+舍入符号 | ❌ |
| 取整（向下） | **Floor** | 数字+下箭头 | ❌ |
| 取整（向上） | **Ceiling** | 数字+上箭头 | ❌ |

---

## 三、Sets 标签 — 数据管理

### List 组（列表操作）⭐ 最常用

| 中文功能 | 英文名 | 图标特征 | Rhino对应 |
|----------|--------|----------|-----------|
| 取第N个元素 | **List Item** | L/i/W三端口+小箭头 | ❌ |
| 获取元素序号 | **Item Index** | 序号查找符号 | ❌ |
| 获取列表长度 | **List Length** | L→数字，简洁 | ❌ |
| 插入元素 | **Insert Items** | 列表+插入箭头 | ❌ |
| 翻转列表 | **Reverse List** | 两端箭头对调 | ❌ |
| 排序 | **Sort List** | 升序排列符号 | ❌ |
| 移位（错位） | **Shift List** | 列表+位移箭头 | ❌ |
| 按范围取子列表 | **Sub List** | 列表+截取框 | ❌ |
| 一分为二（按位置） | **Split List** | 列表+垂直分割线 | ❌ |
| 按N分组 | **Partition List** | 列表+分组括号 | ❌ |
| **按T/F分成两组** ⭐ | **Dispatch** | D/P→A/B，双输出 | ❌ |
| **按T/F删除元素** ⭐ | **Cull Pattern** | 列表+T/F模式+红叉 | ❌ |
| 删除指定位置元素 | **Cull Index** | 列表+序号+红叉 | ❌ |
| 每N个删一个 | **Cull Nth** | 列表+间隔删除 | ❌ |
| 交织合并 | **Weave** | 两列表交织 | ❌ |
| 笛卡尔积（全排列） | **Cross Reference** | 两列表交叉网格 | ❌ |
| 以短列表为准 | **Shortest List** | 两列表+短截 | ❌ |
| 以长列表为准 | **Longest List** | 两列表+延长 | ❌ |
| 替换元素 | **Replace Items** | 列表+替换箭头 | ❌ |
| 合并数据 | **Combine Data** | 多输入→一输出 | ❌ |

### Tree 组（数据树）⭐ GH核心难点

| 中文功能 | 英文名 | 图标特征 | 关键理解 |
|----------|--------|----------|----------|
| 查看树结构信息 | **Tree Statistics** | 树形图+统计符号 | 先用这个看清数据结构 |
| **压平为列表** ⭐ | **Flatten Tree** | 树→横排列表 | 等价于右键输入端→Flatten |
| **每元素独立分支** ⭐ | **Graft Tree** | 列表→树分支 | 等价于右键输入端→Graft |
| 简化路径 | **Simplify Tree** | 树+简化符号 | 去掉多余前缀层级 |
| 自定义路径映射 | **Path Mapper** | 路径+映射箭头，高级 | 最灵活的树操作 |
| 收回嵌套展开 | **Unflatten Tree** | 列表→嵌套树 | |
| 清除无效数据 | **Clean Tree** | 树+清除符号 | 有null报错时先用 |
| 合并多个为树 | **Entwine** | 多输入→树形输出 | |

### Sequence 组（序列）

| 中文功能 | 英文名 | 图标 |
|----------|--------|------|
| 等差数列 | **Series** | S/N/C端口 |
| 斐波那契数列 | **Fibonacci** | 数字螺旋感 |
| 字母序列 | **Char Sequence** | ABC字母 |
| 重复数据 | **Repeat Data** | 数据+循环箭头 |
| 堆叠数据 | **Stack Data** | 数据+堆叠符号 |

---

## 四、Vector 标签 — 向量与坐标

### Plane 组（参考平面）⭐

| 中文功能 | 英文名 | 图标特征 | Rhino对应 |
|----------|--------|----------|-----------|
| **XY 平面**（Z轴朝上） | **XY Plane** | XY坐标轴平面，蓝绿色轴 | World XY |
| XZ 平面 | **XZ Plane** | XZ坐标轴平面 | World XZ |
| YZ 平面 | **YZ Plane** | YZ坐标轴平面 | World YZ |
| **构建平面（点+向量）** ⭐ | **Construct Plane** | 原点+X/Y轴→平面符号 | ❌ |
| 拆解平面 | **Deconstruct Plane** | 平面→O/X/Y/Z分量 | ❌ |
| 获取平面原点 | **Plane Origin** | 平面→点（O端） | ❌ |
| 三点建平面 | **Plane 3Pt** | 三点+平面 | ❌ |
| 点+法向建平面 | **Plane Normal** | 点+箭头→平面 | ❌ |
| 平面沿法线偏移 | **Plane Offset** | 平面+偏移距离 | ❌ |
| 直线+直线建平面 | **Line + Line** | 两线+平面 | ❌ |
| 拟合点云平面 | **Plane Fit** | 点云+拟合平面 | ❌ |

### Point 组（点）

| 中文功能 | 英文名 | 图标特征 | Rhino对应 |
|----------|--------|----------|-----------|
| **构建点（X/Y/Z）** ⭐ | **Construct Point** | XYZ→点，三个输入端 | Point 命令 |
| 拆解点为坐标 | **Deconstruct** | 点→X/Y/Z三个输出 | ❌ |
| 两点距离 | **Distance** | 两点+双箭头 | Distance |
| 数列转点 | **Numbers to Points** | 数列→点阵，N端控制分组 | ❌ |
| 点转数列 | **Points to Numbers** | 点→坐标数列 | ❌ |
| 最近点查找 | **Closest Point** | 点+查找符号 | ❌ |
| 点列表排序 | **Sort Points** | 点列表+排序 | ❌ |

### Vector 组（向量）

| 中文功能 | 英文名 | 图标特征 | 常用场景 |
|----------|--------|----------|----------|
| X轴单位向量 | **Unit X** | 细箭头+X | 水平移动方向 |
| Y轴单位向量 | **Unit Y** | 细箭头+Y | |
| **Z轴单位向量** ⭐ | **Unit Z** | 细箭头+Z | 垂直方向（最常用） |
| XYZ分量构建向量 | **Vector XYZ** | XYZ→箭头 | |
| 两点间向量 | **Vector 2Pt** | 两点+箭头 | |
| **设置向量长度** | **Amplitude** | 向量+长度数值 | 控制移动距离 |
| 标准化向量（长度=1） | **Unitize** | 向量+单位化 | |
| 反转向量方向 | **Reverse Vector** | 箭头反向 | |
| 向量长度 | **Vector Length** | 向量→数字 | |
| 点积 | **Dot Product** | A·B | 方向角度判断 |
| 叉积（求垂直向量） | **Cross Product** | A×B | 构建法向量 |
| 两向量夹角 | **Angle** | 两箭头+角度弧 | |

---

## 五、Curve 标签 — 曲线

### Analysis 组（分析）

| 中文功能 | 英文名 | 图标特征 | Rhino对应 |
|----------|--------|----------|-----------|
| 取曲线上的点和切线 | **Evaluate Curve** | 曲线+t参数+箭头 | ❌ |
| 曲线框架（点+坐标系） | **Curve Frame** | 曲线+坐标系 | ❌ |
| **垂直框架（稳定版）** ⭐ | **Perp Frame** | 曲线+垂直平面 | ❌ |
| 水平框架（Z朝上） | **Horizontal Frame** | 曲线+水平平面 | ❌ |
| 获取曲线端点 | **End Points** | 曲线+两端点 | ❌ |
| 获取控制点 | **Control Points** | 曲线+方块控制点 | 显示控制点(F10) |
| 曲线总长度 | **Length** | 曲线+数字 | Length |
| 在弧长处取点 | **Evaluate Length** | 曲线+距离→点 | ❌ |
| 判断曲线是否闭合 | **Closed** | 曲线→T/F | ❌ |
| 两曲线最近点 | **Curve Proximity** | 两曲线+距离 | ❌ |
| 判断点是否在封闭曲线内 | **Point In Curve** | 点+曲线→T/F | ❌ |

### Division 组（分割）⭐ 最常用

| 中文功能 | 英文名 | 图标特征 | 输出端 | Rhino对应 |
|----------|--------|----------|--------|-----------|
| **等分曲线（最常用）** ⭐⭐ | **Divide Curve** | 曲线+等分点，C/N/K三端口 | P（点）T（切线）t（参数） | DivideByNumber |
| 按弧长等分 | **Divide Length** | 曲线+长度标注 | 同上 | DivideByLength |
| **等高线切割** ⭐ | **Contour** | 横纹等高线图案 | C（等高线）t（参数） | Contour |
| 在t参数处切断 | **Shatter** | 曲线+切断点 | 多段曲线 | Split |

### Primitive 组（基础曲线创建）

| 中文功能 | 英文名 | 图标特征 | Rhino对应 |
|----------|--------|----------|-----------|
| 两点直线 | **Line** | 斜线+两端点 | Line |
| 方向+长度直线 | **Line SDL** | 起点+方向+长度 | Line（带选项） |
| 折线 | **Polyline** | 折线图案 | Polyline |
| 圆（平面+半径） | **Circle** | 圆形 | Circle |
| 圆（中心+法向+半径） | **Circle CNR** | 圆+法向箭头 | Circle |
| 圆弧 | **Arc** | 圆弧段 | Arc |
| 三点圆弧 | **Arc 3Pt** | 三点+弧 | Arc（三点选项） |
| 矩形 | **Rectangle** | 矩形 | Rectangle |
| 正多边形 | **Polygon** | 多边形，默认六边形 | Polygon |

### Spline 组（样条曲线）

| 中文功能 | 英文名 | 图标特征 | 关键区别 | Rhino对应 |
|----------|--------|----------|----------|-----------|
| **插值曲线（经过每点）** ⭐ | **Interpolate** | 波浪曲线+实心点 | 线过每个点 | InterpCrv |
| 控制点曲线（被吸引） | **NURBS Curve** | 波浪曲线+空心控制点 | 线不过点，更光滑 | Curve |

### Util 组（工具）

| 中文功能 | 英文名 | Rhino对应 |
|----------|--------|-----------|
| 合并曲线 | **Join Curves** | Join |
| 炸开曲线 | **Explode** | Explode |
| 偏移曲线 | **Offset Curve** | Offset |
| 曲面上偏移 | **Offset on Srf** | OffsetCrvOnSrf |
| 倒圆角 | **Fillet** | Fillet |
| 延伸曲线 | **Extend Curve** | Extend |
| 翻转曲线方向 | **Flip Curve** | ❌（重要：Loft前用） |
| 对齐接缝 | **Seam** | CrvSeam |
| 重建曲线 | **Rebuild Curve** | Rebuild |
| 投影 | **Project** | Project |
| 简化曲线 | **Simplify Curve** | ❌ |

---

## 六、Surface 标签 — 曲面

### Analysis 组

| 中文功能 | 英文名 | 图标特征 | 输出端 | Rhino对应 |
|----------|--------|----------|--------|-----------|
| **等分曲面（表皮核心）** ⭐⭐ | **Divide Surface** | 面+UV网格点阵，橙色 | P（点）N（法向）U/V（参数） | ❌ |
| 在UV处取点 | **Evaluate Surface** | 面+UV→点 | P（点）N（法向）F（框架） | ❌ |
| 曲面UV长度 | **Dimensions** | 面+UV双箭头 | U/V数值 | ❌ |
| 面积 | **Area** | 面+面积符号，金色 | A（面积）C（重心） | Area |
| 体积 | **Volume** | 体+体积符号，金色方块 | V（体积）C（体心） | Volume |
| 拆解Brep | **Deconstruct Brep** | Brep→F/E/V | F（面）E（边）V（点） | ExtractSrf |
| 提取边缘线 | **Brep Edges** | 面+边缘高亮 | E/NE/IE | DupEdge |
| 提取线框 | **Brep Wireframe** | 面+线框 | | ❌ |
| 最近点 | **Brep Closest Point** | Brep+距离 | | ❌ |
| 判断点在Brep内 | **Point In Brep** | Brep+点→T/F | | ❌ |
| 是否平面 | **Is Planar** | 面→T/F | | ❌ |
| Box角点 | **Box Corners** | Box+8点 | 8个顶点 | ❌ |

### Freeform 组（曲面创建）⭐

| 中文功能 | 英文名 | 图标特征 | Rhino对应 |
|----------|--------|----------|-----------|
| **放样** ⭐⭐ | **Loft** | 多横线+曲面，橙色 | Loft |
| **封闭曲线建平面（含洞）** ⭐ | **Boundary Surfaces** | 封闭曲线+平面 | PlanarSrf |
| 点阵建面 | **Surface from Points** | 点阵+面 | ❌ |
| 单轨扫掠 | **Sweep1** | 一轨道+截面+面 | Sweep1 |
| 双轨扫掠 | **Sweep2** | 两轨道+截面+面 | Sweep2 |
| 旋转成面 | **Revolution** | 轮廓线+旋转 | Revolve |
| **挤出（线或面）** ⭐ | **Extrude** | 曲线/面+挤出箭头 | ExtrudeCrv |
| 向点挤出（锥形） | **Extrude Point** | 曲线+收拢箭头 | ExtrudeCrvToPoint |
| 边缘建面 | **Edge Surface** | 边缘线+面 | EdgeSrf |
| 网格曲线建面 | **Network Surface** | 交叉曲线+面 | NetworkSrf |
| 混接曲面 | **Blend Surface** | 两面+混接 | BlendSrf |

### Util 组（工具）

| 中文功能 | 英文名 | 图标特征 | Rhino对应 |
|----------|--------|----------|-----------|
| **按UV裁剪曲面片** ⭐⭐ | **Isotrim** | 面+裁剪框 | 配合ExtractIsocurve |
| UV区间等分 | **Divide Domain²** | 方形+等分网格 | ❌ |
| 偏移曲面 | **Offset Surface** | 面+偏移双线 | OffsetSrf |
| 封盖洞口 | **Cap Holes** | 面+盖子 | Cap |
| 翻转法线 | **Flip** | 面+反转箭头 | Flip |
| 重建曲面 | **Rebuild Surface** | 面+重建 | Rebuild |
| **曲面变形贴合** ⭐⭐ | **Surface Morph** | 面+弯曲变形 | FlowAlongSrf |
| 分割曲面 | **Split Brep** | 面+分割线 | Split |

---

## 七、Transform 标签 — 变换

### Affine 组

| 中文功能 | 英文名 | 图标特征 | Rhino对应 |
|----------|--------|----------|-----------|
| 平移 | **Move** | 物体+箭头 | Move |
| 旋转（平面内） | **Rotate** | 旋转弧 | Rotate |
| 三维旋转 | **Rotate 3D** | 3D旋转符号 | Rotate3D |
| 均匀缩放 | **Scale** | 三向缩放箭头 | Scale |
| 非均匀缩放 | **Scale NU** | 不等比缩放符号 | Scale1D/2D |
| 镜像 | **Mirror** | 对称镜像 | Mirror |
| **定位（平面→平面）** ⭐⭐ | **Orient** | 坐标轴+变换箭头，绿色 | Orient |
| 盒子变形 | **Box Mapping** | 源Box→目标Box变形 | FlowAlongSrf |
| 扭转 | **Twist** | 竖向扭曲条 | Twist |
| 弯曲 | **Bend** | 弯曲物体 | Bend |
| 剪切 | **Shear** | 斜切平行线 | Shear |

### Array 组（阵列）

| 中文功能 | 英文名 | 图标特征 | Rhino对应 |
|----------|--------|----------|-----------|
| 线性阵列 | **Linear Array** | 一排等间距物体 | ArrayLinear |
| **矩形阵列** ⭐ | **Rectangular Array** | 4×6方格排列，绿色 | ArrayLinear（2D） |
| 环形阵列 | **Polar Array** | 环形排列 | ArrayPolar |
| 沿曲线阵列 | **Curve Array** | 沿弧线排列 | ArrayCrv |

---

## 八、Intersect 标签 — 交集

| 中文功能 | 英文名 | GH位置 | Rhino对应 |
|----------|--------|--------|-----------|
| 布尔合并 | **Solid Union** | Intersect > Shape | BooleanUnion |
| 布尔差集 | **Solid Difference** | Intersect > Shape | BooleanDifference |
| 布尔交集 | **Solid Intersection** | Intersect > Shape | BooleanIntersection |
| Brep与Brep求交线 | **Brep \| Brep** | Intersect > Shape | Intersect |
| 曲线与Brep求交 | **Curve \| Brep** | Intersect > Shape | Intersect |
| 平面布尔合并 | **Region Union** | Intersect > Region | CurveBoolean |
| 平面布尔差集 | **Region Difference** | Intersect > Region | PlanarDifference |
| 平面布尔交集 | **Region Intersection** | Intersect > Region | PlanarIntersection |

---

## 九、Display 标签 — 显示

| 中文功能 | 英文名 | 图标特征 |
|----------|--------|----------|
| RGB颜色 | **Colour RGB** | 三色条R/G/B |
| HSL颜色 | **Colour HSL** | 色相环 |
| 渐变色 | **Gradient** | 渐变色条 |
| 自定义颜色预览 | **Custom Preview** | 面+彩色预览 |
| 控制是否预览 | **Preview** | 眼睛图标 |

---

## 十、图标快速识别规律

| 规律 | 对应含义 |
|------|----------|
| **灰色胶囊形**（Params系列） | 数据容器，用于接收/存储 |
| **绿色边框运算器** | 运行正常 |
| **橙色边框运算器** | 警告（结果可能有问题） |
| **红色边框运算器** | 报错（数据缺失或类型错误） |
| **灰色半透明面+橙色点** | Surface/Freeform 组运算器 |
| **蓝灰色+坐标轴** | Vector/Plane 组运算器 |
| **红色筛选/删除感图标** | 列表删除/筛选（Cull/Dispatch）|
| **绿色+ 变换感** | Transform 组运算器 |
| **浮动滑条（最常见控件）** | Number Slider |
| **白色矩形框** | Panel（数据面板） |
