# Region 槽位坐标框架 metadata 实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 让世界坐标中的 GROUP/VARIABLE 代理都携带来自 GROUP 的共享局部到世界矩阵，使 Region Batch 在家具局部坐标里继续执行原有生成规则。

**Architecture:** 在 `scene_point_proxy_tree.py` 预先验证并解析每个 `(point_index, model_id)` 的 GROUP frame，再把共享 frame 写入两个代理输出的几何 UserDictionary。只在冻结 Run41 GH 的新副本里同步内嵌脚本，并用隔离 Rhino 的正常 GH solver 运行验证。

**Tech Stack:** Python 3、Pixi、Rhino 8、Grasshopper、RhinoCommon、现有 Analyzer `.gha`、jj。

**Spec:** [2026-12-12-region-slot-frame-metadata-design.md](../specs/2026-12-12-region-slot-frame-metadata-design.md)

## Global Constraints

- 使用 `D:\PROJECTS\RhinoGH\ParameterModel5Regions` 的 Pixi 环境运行 Python。
- 所有源码更改在隔离 jj worktree；旧备份书签 `backup/pre-region-frame-metadata-20261212` 与 `origin` 保持可用。
- 不改原 GH/3dm、冻结 `.gha`、Run41 旧数据库、既有 Run23 结果或正式统计数据。
- Region 候选规则、阈值、可见几何与 B/G/S/R/J 科学定义不变。
- 不调用组件 `ComputeData()`；只在独立测试 Rhino 中使用正常 Grasshopper 求解。
- 新重跑必须使用新的 replay task、输出目录和审计文件。

## Review Focus

- `{point_index, model_id}` 是否唯一确定一个共享 GROUP frame，且重复 frame 冲突能被拒绝。
- Python 3 Script/Grasshopper 几何 goo 的复制是否保留 `UserDictionary`。
- VARIABLE 自身 pose 与共享 slot frame 是否被正确区分。
- 冻结 Run41 内嵌 C# 脚本是否为这两例的真实代理生产源。
- 固定相机与展示几何是否来自同次科学求解且未被 QA 脚本变换。

## Tasks

### Task 1: 增加共享 frame 失败回归

- [ ] 修改 `tests/test_scene_point_proxy_tree_source.py`：加入 45° GROUP + 独立 VARIABLE pose 的 frame 映射断言；覆盖缺失、无效及冲突 frame；断言生产脚本把共享 frame 写入 `UserDictionary`。
- [ ] 执行 `pixi run python tests\test_scene_point_proxy_tree_source.py -v`；确认新增行为断言在实现前失败。

### Task 2: 在代理树生成端写入共享 metadata

- [ ] 修改 `room/scene_point_proxy_tree.py`：新增严格 16 项有限数值矩阵解析；按 `(point_index, normalized_model_id)` 预建 GROUP frame；所有相关 GROUP/VARIABLE context 先校验，再开始输出树。
- [ ] 在每个世界坐标代理几何上写 `AFL_SLOT_LOCAL_TO_WORLD`，值使用不丢精度的 invariant 17 位往返格式；GROUP/VARIABLE 采用同一 GROUP 矩阵。
- [ ] 执行该专项测试及全量 Python 单元测试；将与基线相同的旧失败逐名记录。

### Task 3: 更新隔离候选 GH 并验证两例

- [ ] 从 `Run41-region-hull-23-completed-wiring.gh` 创建全新候选副本，提取并修补真实内嵌 `XSlot::Strict::GroupProxyGeometry`、`VariableProxyGeometry` 生产代码，不保存或修改原件。
- [ ] 在新 Rhino 进程/候选文档中正常求解 P01/P04；记录 GROUP/VARIABLE geometry metadata、进入 Region Batch 的矩阵、Analyzer MVID、Region CRC 和 bbox。
- [ ] 以同一固定相机捕获并并排查看原图与修复图；确认 Region 随 45° GROUP 框架转向，家具/Region 世界位置和其他显示对象不漂移，原始处理参数保持一致。

### Task 4: 鲁棒性验证与新 Run23

- [ ] 覆盖 0°、45°、90°、负角度以及大世界平移；验证共同 frame 保真、点树重排与不同 VARIABLE pose 下 frame 仍稳定。
- [ ] 在新的 replay task 和输出目录重跑冻结清单 23 场；独立读取 23 场、92 家具结果，核验载荷、状态、输入几何、frame metadata、Region 输出和图片。
- [ ] 确认此前 Run23 数据目录与受保护的 GH/3dm/历史结果哈希未变。

### Task 5: 提交、推送并准备交付

- [ ] 用 jj 提交已验证修改并推送独立 bookmark `region-slot-frame-metadata-20261212` 到 `origin`。
- [ ] 记录部署候选路径、版本和哈希、验证边界、图片链接与残余未决项。

## Verification Commands

- 专项：`pixi run python tests\test_scene_point_proxy_tree_source.py -v`
- 全量：`pixi run python -m unittest discover -s tests -v`
- 语法：`pixi run python -m py_compile room\scene_point_proxy_tree.py tests\test_scene_point_proxy_tree_source.py`
- 仓库状态：`jj status`；远端书签：`jj bookmark list --all` 与 `git ls-remote --heads origin region-slot-frame-metadata-20261212`。
