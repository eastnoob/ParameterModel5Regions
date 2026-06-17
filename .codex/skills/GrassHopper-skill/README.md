# Grasshopper-skill

> 辅助 **Rhino + Grasshopper 建筑参数化设计学习**的 AI 知识库。
> 覆盖 GH 运算器详解、Rhino 指令速查、中英文互查、图标识别、Python 脚本五大方向。

---

## 这个 Skill 能干什么

你在学 Rhino 和 GH 的时候，最常遇到这几类问题：

| 痛点 | 解法 |
|------|------|
| 看到 GH 图标不知道叫什么英文名 | 查 `gh-zh-en-lookup.md` 的"图标特征"列 |
| 知道中文功能，找不到 Rhino 英文指令 | 查 `rhino-zh-en-lookup.md`，中文 → 英文 → 在哪个工具栏 |
| 悬停 Rhino 图标只看到中文，不知道英文 | 同上，反向查"英文指令"列 |
| 运算器不会用，不懂参数是什么意思 | 查 `gh-components-detail.md`，有大白话解释 |
| 想用 Rhino 某个操作，在 GH 里参数化实现 | 查 `rhino-zh-en-lookup.md` 的"GH 对应"列 |
| GH 和 Rhino 做同一件事逻辑不一样 | 查 `rhino-commands.md` 的逻辑对比说明 |
| 想在 GH 里写 Python 脚本 | 查 `python-in-gh.md` |

---

## 怎么用

### 方法一：AI 编程助手快速安装（Claude Code / Cursor / Trae / Kiro 等）

在对话里说：

```
安装 skill：https://github.com/Xarles-Lovell/Grasshopper-skill
```

工具会自动克隆 `Grasshopper-skill/` 文件夹到你的工作区，安装后直接问 GH / Rhino 问题即可。

### 方法二：直接发 GitHub 链接（最懒，适合支持联网的 AI）

如果你用的 AI 支持联网/读链接（比如 Kimi、ChatGPT 联网模式、豆包等），**不用下载任何文件**，直接在对话里发这段话：

```
请你访问这个链接 https://github.com/Xarles-Lovell/Grasshopper-skill/blob/main/SKILL.md
阅读里面的内容，按照要求扮演 GH 参数化设计老师来回答我的问题。
再访问 https://github.com/Xarles-Lovell/Grasshopper-skill/tree/main/references
读取里面的索引文件作为你的知识库。
```

然后直接问问题就行。

> 💡 如果 AI 说"无法访问链接"，说明它不支持联网，换下面的方法三。

### 方法三：下载文件发给 AI（通用，任何 AI 都能用）

1. 下载 `Grasshopper-skill/` 文件夹
2. 在你习惯用的 AI 里开一个新对话，把 `SKILL.md` + `references/` 里的索引文件发给它（不确定发哪个就全发，AI 会自己判断查哪本）
3. 开始问问题

> 💡 如果 AI 说"内容太长"，就只发 `SKILL.md` + 你当前要查的那 1-2 个 references 文件。

---

## 文件结构

```
Grasshopper-skill/
│
├── README.md                      ← 你正在看的这个
├── SKILL.md                       ← AI 的主知识文件（核心概念 + 路由逻辑）
│
└── references/                    ← 详细参考资料
    ├── gh-zh-en-lookup.md         ← GH：中文功能 ↔ 英文名 ↔ 图标 ↔ 菜单位置
    ├── gh-components-detail.md    ← GH：运算器详解（参数说明 + 书中注释）
    ├── rhino-zh-en-lookup.md      ← Rhino：中文 ↔ 英文指令 ↔ 图标 ↔ 工具栏位置
    ├── rhino-commands.md          ← Rhino：功能说明 + 与 GH 的逻辑对比
    └── python-in-gh.md            ← Python in GH 补充
```

---

## 资料来源

| 资料 | 对应文件 |
|------|----------|
| 《GrassHopper 参数化设计教程》 | `SKILL.md` 主体 |
| 《100个GH运算器详解合集》（477页） | `gh-components-detail.md` + `gh-zh-en-lookup.md` |
| Rhino 8 官方中文指令速查文档（174页） | `rhino-zh-en-lookup.md` + `rhino-commands.md` |
| 通用 GH Python 知识（补充） | `python-in-gh.md` |

---

## 覆盖范围

**已覆盖**

- GH 界面、数据流、数据类型（Item / List / Data Tree）
- Params / Math / Sets / Vector / Curve / Surface / Mesh / Intersect / Transform / Display 全组运算器
- Rhino 全量指令：曲线、曲面、实体、变换、分析、出图，含中英文对照 + 图标特征 + GH 对应关系

**未覆盖**

- Kangaroo（物理模拟）、Ladybug / Honeybee（环境分析）、Galapagos（遗传算法）
- Rhino.Inside / Speckle（与 Revit 联动）
- C# Script 运算器

---

## 版本记录

| 版本 | 内容 |
|------|------|
| v1.0 | 基于《GH参数化设计教程》提炼主 SKILL 文件 |
| v1.1 | 补充《100个GH运算器详解合集》（477页）→ `gh-components-detail.md` |
| v1.2 | 补充 Rhino 官方指令速查（174页）→ `rhino-commands.md` |
| v1.3 | 新增中英文互查表 → `rhino-zh-en-lookup.md` + `gh-zh-en-lookup.md` |
| v1.3 | 整理全部文件，撰写 README |
