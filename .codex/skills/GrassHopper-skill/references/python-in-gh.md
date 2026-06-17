# Python in Grasshopper 补充参考

> ⚠️ 原书对 Python in GH 只有基础介绍。本文件是基于 GH Python 通用知识的补充，
> 适合你在 GH 中想实现"用代码完成复杂逻辑"时参考。

---

## 一、为什么要在 GH 里用 Python？

GH 的可视化连线很直观，但有些事情"用连线实现太复杂"：
- 需要 `for` 循环嵌套多层
- 需要条件判断 + 数据筛选组合
- 需要操作字符串、读写文件
- 需要调用第三方库（如 numpy）

这时候用 **Python Script 运算器** 写几行代码，比拖100个运算器快得多。

---

## 二、Python Script 运算器基础

### 放置方法
- 画布搜索：`Python` → 选 `Python 2 Script`（GH 默认用 Python 2，也有 Python 3 版本）
- 路径：Maths → Script → Python Script

### 基本结构

```python
# 双击运算器进入编辑界面
# 输入端默认叫 x, y（可在运算器上右键重命名）

# 输出变量叫 a（默认）
# 想输出什么就赋值给 a

a = x + y  # 把 x 和 y 相加，结果从 a 输出
```

### 自定义输入/输出端
- 右键运算器 → `Zoom UI` → 点击 `+` 增加输入/输出端
- 输入端名字就是代码里的变量名

---

## 三、GH Python 中的几何操作

GH Python 使用 RhinoCommon 库（Rhino 的底层 API）。

```python
import rhinoscriptsyntax as rs  # 常用方式1：高层接口，简单
import Rhino.Geometry as rg     # 常用方式2：底层接口，功能全

# 创建一个点
pt = rg.Point3d(1, 2, 3)

# 创建一条线
line = rg.Line(rg.Point3d(0,0,0), rg.Point3d(10,0,0))

# 创建向量
vec = rg.Vector3d(0, 0, 1)  # Z 轴向量

# 移动点
moved_pt = pt + vec * 5  # 沿 Z 轴移动 5 单位

a = moved_pt  # 输出
```

---

## 四、常用代码模板

### 4.1 批量处理列表

```python
# 假设输入 pts 是一组点
# 把每个点的 Z 值乘以 factor

result = []
for pt in pts:
    new_pt = rg.Point3d(pt.X, pt.Y, pt.Z * factor)
    result.append(new_pt)

a = result  # 输出列表
```

### 4.2 按条件筛选

```python
# 筛选出 Z 值大于 threshold 的点
result = [pt for pt in pts if pt.Z > threshold]
a = result
```

### 4.3 生成规律性几何（替代 Series + Construct Point）

```python
# 生成 n×n 的点网格
import Rhino.Geometry as rg

n = int(count)  # 输入端 count
pts = []
for i in range(n):
    for j in range(n):
        pts.append(rg.Point3d(i * spacing, j * spacing, 0))

a = pts
```

### 4.4 读取外部数据（CSV）

```python
import csv

path = filepath  # 输入端：文件路径字符串
result = []

with open(path, 'r') as f:
    reader = csv.reader(f)
    for row in reader:
        result.append(float(row[0]))  # 读取第一列

a = result
```

---

## 五、常见报错处理

| 报错 | 原因 | 解决 |
|------|------|------|
| `AttributeError` | 变量类型不对 | 用 `print(type(x))` 检查输入类型 |
| `IndexError` | 列表越界 | 检查列表长度，加 `if len(lst) > 0` 判断 |
| `TypeError: 'NoneType'` | 输入端没有连数据 | 加 `if x is not None:` 判断 |
| GH 里 `print` 不显示 | GH 的 print 输出在 Rhino 命令行 | 打开 Rhino 命令行查看，或改用 Panel 输出 |

---

## 六、调试技巧

```python
# 方法1：把中间结果赋给输出端查看
a = some_intermediate_value  # 临时改成看中间变量

# 方法2：转为字符串后用 Panel 看
a = str(type(x)) + " : " + str(x)

# 方法3：Rhino 命令行 print（在 Rhino 界面看输出）
print("当前值:", x)
```

---

## 七、Python 3 vs Python 2（GH 版本差异）

| 区别 | Python 2 (老版GH) | Python 3 (新版GH) |
|------|-------------------|-------------------|
| print | `print "hello"` | `print("hello")` |
| 整数除法 | `3/2 = 1` | `3/2 = 1.5` |
| range | 返回列表 | 返回迭代器 |

> 新版 Rhino 8 + GH2 默认支持 Python 3，建议使用 Python 3 版本运算器。

---

## 八、进阶方向：GHPython + numpy

Rhino 8 / GH2 环境下可以安装第三方库：

```python
# 在 Python 3 Script 运算器里
import numpy as np

data = np.array(values)
normalized = (data - data.min()) / (data.max() - data.min())
a = normalized.tolist()
```

---

*此文件为 Python in GH 补充知识，原书仅作基础介绍。*
