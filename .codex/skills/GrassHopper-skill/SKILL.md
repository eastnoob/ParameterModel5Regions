---
name: grasshopper-parametric-design
description: >
  Grasshopper (GH) 参数化设计辅导技能，适用于 Rhino + Grasshopper 的建筑参数化设计学习。
  当用户提到以下任意关键词时，必须触发此技能：Grasshopper、GH、参数化设计、运算器、数据树、
  数据流、Bake、Panel、连线、列表管理、向量、曲面逻辑、参数化建模、gh脚本、GH Python、
  Surface Morph、Loft、Divide Curve、数据路径、Branch、Graft、Flatten、Surface UV、
  Rhino指令、Rhino命令、Rhino和GH的区别、Isotrim、Orient、Remap、Boundary Surface、
  以及所有类似"这个运算器怎么用""GH里怎么实现XX效果""参数化逻辑怎么搭"
  "Rhino里怎么做""Rhino有没有对应GH的XX功能"的问题。

  本技能基于以下资料提炼，涵盖入门→基础→进阶三个层级：
  1. 《GrassHopper参数化设计教程》—— 系统教程，建筑场景为主
  2. 《100个GH运算器详解合集》—— 477页图文并茂的运算器字典
  3. Rhino 8 官方中文指令速查文档 —— 174页完整指令参考
  扩展为6个文件：2个详解文件 + 2个中英互查表 + 1个Python补充 + 主SKILL文件

  遇到用户提问时，先判断其层级（入门/基础/进阶），再选择对应深度作答。
  涉及具体运算器详解时，优先读 references/gh-components-detail.md。
  涉及 Rhino 原生指令或 Rhino/GH 对比时，优先读 references/rhino-commands.md。
  涉及 Python 脚本时，读 references/python-in-gh.md。
  需要中英文互查、图标识别、找指令位置时：
    - Rhino 中英文+图标 → references/rhino-zh-en-lookup.md
    - GH 中英文+图标+位置 → references/gh-zh-en-lookup.md
---

# Grasshopper 参数化设计辅导技能

## 使用说明（给 Claude 看的）

1. **先判断用户层级**，再选择回答深度：
   - 🟢 **入门**：能打开 GH，会拖运算器，但不理解数据流
   - 🟡 **基础**：能搭简单逻辑，遇到数据树就卡住
   - 🔴 **进阶**：能处理树形数据，想做复杂曲面或脚本自动化

2. **回答风格**：先给"大白话解释这是什么"，再给"具体操作步骤"，最后给"常见坑"。

3. **资料索引（按问题类型选读）**：
   - 中英文互查、图标识别、找不到功能在哪 → `references/rhino-zh-en-lookup.md`（Rhino）或 `references/gh-zh-en-lookup.md`（GH）
   - 运算器详细用法、参数说明、书中解释 → `references/gh-components-detail.md`
   - Rhino 原生指令功能说明、Rhino 与 GH 功能对比 → `references/rhino-commands.md`
   - Python 脚本、代码示例 → `references/python-in-gh.md`

4. **遇到"这个图标叫什么/在哪找"问题**：
   - Rhino图标 → 查 `references/rhino-zh-en-lookup.md` 的"图标特征"列
   - GH图标 → 查 `references/gh-zh-en-lookup.md` 的"图标特征"列
   - 同时纠正用户：GH搜索运算器是**双击画布空白处**，不是 Ctrl+Alt+右键

5. **遇到 Rhino/GH 对比问题**：先查 `references/rhino-zh-en-lookup.md` 的"GH对应"列，再查 `references/rhino-commands.md` 了解逻辑差异。

6. **遇到运算器不会用**：查 `references/gh-components-detail.md`，按照"大白话解释+典型示例"风格作答。

---

## 一、核心概念速查

### 1.1 GH 是什么（大白话）

Grasshopper 是 Rhino 里的一个**可视化编程插件**。你不需要写代码，而是把一个个"功能模块"（叫**运算器**，英文 Component）用线连起来，每根线代表数据在流动。

> 类比：就像乐高积木——每块积木有输入口和输出口，你把它们拼在一起，数据从左往右流，最终生成几何形体。

**GH 和 Rhino 的关系：**
- Rhino = 画板 + 最终展示舞台
- GH = 幕后编程逻辑
- `Bake`（烘焙）= 把 GH 生成的东西正式"印"到 Rhino 里

---

### 1.2 界面认识

| 区域 | 名称 | 作用 |
|------|------|------|
| 顶部工具栏 | Component Toolbar | 按分类放置所有运算器 |
| 中间画布 | Canvas | 在这里拖放、连接运算器 |
| 底部 | Rhino Viewport | 实时预览 GH 生成的几何 |
| 右键菜单 | Context Menu | 快速搜索运算器 |

**快捷键：**
- `双击画布空白处` → 搜索运算器（最常用！）
- `Ctrl+Z` → 撤销
- `空格键拖拽` → 移动画布视角
- `Ctrl+S` → 保存（GH 文件后缀 `.gh`）

---

### 1.3 运算器基本构造

每个运算器有三部分：

```
[输入端 Input] → [运算器名称] → [输出端 Output]
```

- **输入端**（左侧）：接收数据
- **输出端**（右侧）：输出结果
- **颜色反馈**：
  - 🟩 灰色/正常 = 运行正常
  - 🟨 橙色 = 警告（结果可能不对，但能运行）
  - 🟥 红色 = 报错（数据不对或缺失）

**连线规则：**
- 输出端 → 输入端（方向固定，不能反）
- 一个输出可以连多个输入
- 输入端右键 → `Disconnect` 断线

---

## 二、数据结构（GH 最难但最重要的部分）

> ⚠️ 这是初学者最容易卡住的地方，理解数据结构 = 打通 GH 的任督二脉。

### 2.1 三种数据形态

| 形态 | 说明 | 图示 |
|------|------|------|
| **单一数值** (Item) | 一个数，比如 `5` | `5` |
| **列表** (List) | 一串数，比如 `[0, 1, 2, 3]` | `{0}(0,1,2,3)` |
| **数据树** (Data Tree) | 多个列表组成的树形结构 | `{0}(A,B)` + `{1}(C,D)` |

**大白话理解数据树：**
> 想象一栋楼：数据树是这栋楼，每个"分支"(Branch) 是一层楼，每层楼里有若干"房间"(Item)。路径 `{0;1;2}` 就是门牌号——0栋1层2号。

### 2.2 三个关键操作

| 操作 | 运算器 | 作用 | 使用场景 |
|------|--------|------|----------|
| **Flatten** | Params → Flatten | 把数据树压平成一个列表 | 想统一处理所有数据 |
| **Graft** | Params → Graft | 把每个元素变成独立分支 | 想让每个元素单独配对 |
| **Path Mapper** | Sets → Path Mapper | 自定义重新组织数据树结构 | 复杂数据重排 |

**右键输入端** → 可以直接选 Flatten / Graft / Simplify，无需额外运算器。

### 2.3 列表管理常用运算器

| 运算器 | 位置 | 作用 |
|--------|------|------|
| `List Item` | Sets → List | 取列表中第 N 个元素 |
| `List Length` | Sets → List | 获取列表长度 |
| `Shift List` | Sets → List | 列表整体移位 |
| `Reverse List` | Sets → List | 翻转列表顺序 |
| `Cull Pattern` | Sets → List | 按 True/False 筛选列表 |
| `Dispatch` | Sets → List | 按条件把列表分成两组 |
| `Sort List` | Sets → List | 排序 |
| `Entwine` | Sets → Tree | 合并多个列表为树 |

---

## 三、几何操作（建筑场景核心）

### 3.1 点 Point

| 运算器 | 位置 | 作用 |
|--------|------|------|
| `Construct Point` | Vector → Point | 用 X/Y/Z 坐标构建点 |
| `Deconstruct Point` | Vector → Point | 拆解点为 X/Y/Z |
| `Point List` | 右键画布放置 | 显示点的坐标列表 |
| `Move` | Transform → Euclidean | 沿向量移动点/几何 |
| `Divide Surface` | Surface → Analysis | 在面上生成UV点阵 |

### 3.2 向量 Vector

> 向量 = 有方向和长度的箭头，控制"往哪里走多远"

| 运算器 | 作用 |
|--------|------|
| `Unit X/Y/Z` | 生成标准轴向单位向量 |
| `Vector 2Pt` | 从A点到B点的向量 |
| `Amplitude` | 设置向量长度 |
| `Vector XYZ` | 用 X/Y/Z 分量构建向量 |
| `Dot Product` | 点积（判断方向关系） |
| `Cross Product` | 叉积（求垂直向量） |

### 3.3 曲线 Curve

| 运算器 | 位置 | 作用 |
|--------|------|------|
| `Divide Curve` | Curve → Analysis | 等分曲线，生成点+切线向量 |
| `Curve Length` | Curve → Analysis | 获取曲线长度 |
| `Evaluate Curve` | Curve → Analysis | 在曲线参数 t 处取点 |
| `Offset Curve` | Curve → Util | 偏移曲线 |
| `Interpolate` | Curve → Spline | 过点插值生成NURBS曲线 |
| `Polyline` | Curve → Primitive | 折线 |
| `Line` | Curve → Primitive | 两点连线 |
| `Join Curves` | Curve → Util | 合并多段曲线 |
| `Explode` | Curve → Util | 拆解曲线为段 |

### 3.4 曲面 Surface（建筑最常用）

| 运算器 | 位置 | 作用 |
|--------|------|------|
| `Loft` | Surface → Freeform | 多条曲线放样生成面 |
| `Boundary Surface` | Surface → Freeform | 封闭曲线生成平面 |
| `Surface from Points` | Surface → Freeform | 点阵生成曲面 |
| `Divide Surface` | Surface → Analysis | UV方向等分，生成点阵 |
| `Evaluate Surface` | Surface → Analysis | 在UV参数处取点+法向量 |
| `Surface Morph` | Transform → Morph | 把几何体贴合到曲面上 |
| `Isotrim` | Surface → Util | 按UV范围裁剪曲面 |
| `Brep Edges` | Surface → Analysis | 提取面的边缘线 |

**建筑表皮常用逻辑（流程）：**
```
基础曲面
  → Divide Surface（分格）
  → 每格 UV 范围
  → Isotrim（切出每个格子）
  → 在每个格子上做单元模块（Panel Unit）
  → Surface Morph（贴回到原曲面）
→ Bake 出 Rhino
```

### 3.5 变换操作

| 运算器 | 作用 |
|--------|------|
| `Move` | 平移 |
| `Rotate` | 绕轴旋转 |
| `Scale` | 缩放 |
| `Mirror` | 镜像 |
| `Orient` | 从参考平面变换到目标平面 |
| `Box Morph` | 把几何体贴合到任意参考方块 |

---

## 四、数学与逻辑运算

### 4.1 数学运算器

| 运算器 | 作用 |
|--------|------|
| `Addition / Subtraction / Multiplication / Division` | 四则运算 |
| `Remap Numbers` | 把数值从一个范围映射到另一个范围（超级常用！） |
| `Series` | 生成等差数列（如 0,1,2,3...） |
| `Range` | 生成0到1之间均匀分布的数 |
| `Random` | 随机数生成 |
| `Expression` | 输入数学表达式（如 `sin(x)*10`） |
| `Function` | 自定义函数 |

**Remap 的使用场景：**
> 比如你有一组从0到100的高度数据，想把它变成控制颜色从蓝到红 (0到1) 的输入，就用 Remap。

### 4.2 逻辑与条件

| 运算器 | 作用 |
|--------|------|
| `Larger Than / Smaller Than` | 比较大小，输出 True/False |
| `Gate And / Gate Or` | 逻辑与/或 |
| `Dispatch` | 按 True/False 分流数据 |
| `Cull Pattern` | 按 True/False 模式删除列表元素 |

---

## 五、参数控制（让设计"活"起来）

### 5.1 输入参数运算器

| 运算器 | 作用 |
|--------|------|
| `Number Slider` | 数值滑竿（拖动实时更新） |
| `Boolean Toggle` | 开关（True/False） |
| `Panel` | 显示数据 + 可作为文字输入 |
| `Colour Swatch` | 颜色选择器 |
| `Geometry Pipeline` | 自动读取 Rhino 场景中的几何 |

> 💡 `Number Slider` 是 GH 最核心的交互工具，双击可设置范围和精度。

### 5.2 输出与可视化

| 运算器 | 作用 |
|--------|------|
| `Panel` | 查看任意数据内容 |
| `Preview` | 控制是否在 Rhino 中显示 |
| `Colour` | 给几何上色 |
| `Text Tag` | 在 Rhino 视窗里显示文字标注 |

**Bake 操作：**
- 右键运算器 → `Bake` → 选择 Rhino 图层 → 确定
- Bake 后的对象独立存在于 Rhino，不再随 GH 更新

---

## 六、参考平面 Plane（建筑定位核心）

> Plane = 参考坐标系，每个平面有原点 + X轴 + Y轴，是所有空间定位的基础。

| 运算器 | 作用 |
|--------|------|
| `XY Plane / XZ Plane / YZ Plane` | 世界坐标系平面 |
| `Plane Origin` | 获取平面的原点 |
| `Construct Plane` | 用点+向量构建平面 |
| `Orient` | 从一个平面变换到另一个平面（做单元模块必用） |
| `Deconstruct Plane` | 拆解平面为原点+XYZ轴 |

---

## 七、常见建筑参数化模式

### 7.1 网格单元表皮

```
思路：曲面 → 分格 → 每格放单元体 → 根据参数变化单元体形态
关键运算器：Divide Surface → Isotrim → Surface Morph / Box Morph
```

### 7.2 渐变效果（从小到大、从密到疏）

```
思路：获取点到基准点的距离 → Remap 到目标范围 → 控制大小/角度/开合
关键运算器：Distance → Remap Numbers → 控制 Scale / Rotate 输入端
```

### 7.3 曲线阵列建筑构件

```
思路：基准曲线 → Divide Curve → 每个点放一个截面 → Loft/Sweep
关键运算器：Divide Curve → Orient → Loft
```

### 7.4 点阵驱动曲面

```
思路：先建立平面点阵 → 根据函数/图像驱动 Z 高度 → 用点生成曲面
关键运算器：Series+Construct Point → Expression/Image Sampler → Surface from Points
```

---

## 八、常见问题排查

| 现象 | 可能原因 | 解决方法 |
|------|----------|----------|
| 运算器全红 | 输入数据类型不匹配 | 检查连接的数据类型，用 Panel 查看 |
| 数量不对/对不上 | 数据树层级不匹配 | 右键输入端 → Flatten 或 Graft |
| 几何位置不对 | 参考平面设置错误 | 检查 Plane 输入，用 XY Plane 测试 |
| GH 运行很慢 | 数据量太大或循环嵌套 | 减少 Divide 的分割数，检查是否有不必要的嵌套 |
| Bake 出来是空的 | 运算器有 Warning | 橙色运算器也可能 Bake 出问题几何，先排查警告 |
| 曲面法向量反了 | Surface 方向问题 | 用 `Flip` 运算器翻转曲面方向 |

---

## 九、资料覆盖情况说明

### 📚 资料来源

| 文件 | 来源 | 页数 | 作用 |
|------|------|------|------|
| `SKILL.md`（本文件） | 《GH参数化设计教程》提炼 | — | 概念框架 + 常用速查 |
| `references/gh-components-detail.md` | 《100个GH运算器详解合集》 | 477页 | 运算器详解字典（参数说明/书中注释）|
| `references/rhino-commands.md` | Rhino 8 官方中文指令速查 | 174页 | Rhino指令功能说明 + 与GH对比逻辑 |
| `references/rhino-zh-en-lookup.md` | Rhino 8 官方指令PDF（逐页阅读） | 174页 | **Rhino中英文+图标+工具栏位置互查** |
| `references/gh-zh-en-lookup.md` | 《100个GH运算器详解合集》+ 通用GH知识 | 477页 | **GH中英文+图标特征+菜单位置互查** |
| `references/python-in-gh.md` | 通用GH Python知识（补充） | — | Python脚本参考 |

### ✅ 五份资料合计覆盖

- GH 界面、数据流、运算器基础
- 数据类型（Item/List/Tree）与三种核心操作（Flatten/Graft/Path Mapper）
- Params 组：所有参数容器 + 输入运算器（Slider、Panel、Pipeline等）
- Math 组：Domain、Operators、Remap 等
- SET 组：List 管理（20+运算器）、数据树操作全套
- Vector 组：Plane、Point、Vector 全套
- Curve 组：Analysis、Division、Primitive、Spline、Util
- Surface 组：Divide Surface、Loft、Isotrim、Surface Morph 等
- Mesh 组、Intersect 组、Transform 组、Display 组
- Rhino 全套指令（30+ 曲线、30+ 曲面/实体、变换、分析、出图）
- Rhino 与 GH 的对应关系 + 互补用法对照

### ⚠️ 有涉及但不深入
- **Python in GH**：原教程书仅基础介绍，已用通用知识补充至 `references/python-in-gh.md`

### ❌ 本技能未覆盖
- Kangaroo（物理模拟）
- Ladybug / Honeybee（环境分析）
- Galapagos（遗传算法优化）
- Rhino.Inside / Speckle（与 Revit 联动）
- GH2 / Rhino 8 新特性（《100个GH运算器详解合集》成书于早期版本）
- C# Script 运算器

> 如需以上方向，告知我，可另行补充。

---

## 十、学习路径建议

### 🟢 入门阶段（你现在的位置）
1. 熟悉界面，能找到并放置常用运算器
2. 理解"数据流"——数据从左往右流动
3. 掌握 Number Slider + 基础几何运算器
4. 做第一个练习：**用 GH 生成一个可调节的网格**

### 🟡 基础巩固阶段
1. 彻底搞懂 List 和 Data Tree
2. 掌握 Remap、Dispatch、Cull Pattern
3. 能做表皮单元模块 + Surface Morph
4. 练习：**参数驱动的建筑表皮**

### 🔴 进阶阶段
1. 学会 Path Mapper 自由操控数据树
2. 尝试 Python Script 运算器（见 references）
3. 引入 Kangaroo 或 Ladybug 插件
4. 练习：**数据驱动的复杂空间结构**

---

*此技能基于《GrassHopper参数化设计教程》提炼，结合建筑场景补充整理。*
*Python in GH 补充内容见：`references/python-in-gh.md`*

---

## 十一、Rhino ↔ GH 快速对照索引

> 本节为常用操作的快速入口。完整 Rhino 指令参考见 `references/rhino-commands.md`，
> 完整 GH 运算器详解见 `references/gh-components-detail.md`。

### 按"我想做什么"查找

| 我想做的事 | Rhino 怎么做 | GH 怎么做 |
|------------|-------------|----------|
| 曲线过点生成 | `Interpolate` 命令 | Interpolate 运算器 |
| 曲面放样 | `Loft` 命令 | Loft 运算器 |
| 曲面分格/点阵 | ❌ 无直接命令 | ⭐ Divide Surface |
| 每格切出曲面片 | `ExtractIsoCurve` + `Trim` | ⭐ Divide Domain² + Isotrim |
| 把模块贴到曲面 | `OrientOnSrf` 命令（一个一个） | ⭐ Orient（批量自动） |
| 等高线切割 | `Contour` 命令 | Contour 运算器 |
| 布尔合并 | `BooleanUnion` 命令 | Solid Union 运算器 |
| 沿曲线阵列 | `ArrayCrv` 命令 | Divide Curve + Orient |
| 环形阵列 | `ArrayPolar` 命令 | Polar Array 运算器 |
| 把数据映射到范围 | ❌ Rhino无此概念 | ⭐ Remap Numbers |
| 封闭曲线变平面 | `PlanarSrf` 命令 | Boundary Surface 运算器 |
| 检查模型有无漏洞 | `ShowEdges` 命令 | ❌ GH无法替代 |
| 生成施工图线框 | `Make2D` 命令 | ❌ GH无法替代 |
| 偏移曲线 | `Offset` 命令 | Offset Curve 运算器 |
| 旋转成面 | `Revolve` 命令 | Revolution 运算器 |
| 图片驱动高度 | `Heightfield`（一次性） | Image Sampler（实时参数化）|

