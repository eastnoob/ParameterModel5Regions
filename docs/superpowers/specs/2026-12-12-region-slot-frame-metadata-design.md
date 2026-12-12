# Region 槽位坐标框架 metadata 设计

## 意图

修复 M04 P01/P04 Region 生成方向与家具 GROUP 局部轴不一致的问题。冻结快照显示这两个 GROUP 均旋转 45°；Region Batch 输入日志却记录缺少 `AFL_SLOT_LOCAL_TO_WORLD`，随后按世界坐标回退。Region 仍在正确世界位置，因此当前证据指向 frame metadata 丢失，而不是整体平移错误。

## 设计

代理几何保持在现有世界坐标。生成端从同一点、同一家具的 `GROUP.final_transform` 取得共享 slot frame，并把同一 `AFL_SLOT_LOCAL_TO_WORLD` 矩阵写到 GROUP 与 VARIABLE 的每个代理几何 `UserDictionary`。Region Batch 现有读取路径会先把两类几何逆变换到该局部框架，再按既有科学规则构造 Region 并变回世界坐标。

若 GROUP frame 缺失、矩阵无效，或同一 slot/furniture 出现互相冲突的 GROUP frame，代理树生成明确报错并不输出部分几何。VARIABLE 自己的 `final_transform` 仍只用于将其局部几何放到正确世界位置；它不用于替代共享 GROUP frame。

## 考虑过的做法

1. **在几何生成端附加共享 frame metadata（采用）**：贴合现有 Analyzer 输入合同，保留世界几何和局部 Region 科学定义，改动边界在坐标语义产生的位置。
2. **在 Region Batch 中从世界 AABB 推断方向**：世界 AABB 不包含旋转框架信息，不能唯一恢复 45° slot frame，拒绝。
3. **在 Analyzer 中改变缺失 metadata 的 Identity 兼容行为**：会影响明确采用 world-coordinate 输入的旧调用，且没有上游方向信息可供恢复，拒绝。

## 范围与保护

- 修改 `room/scene_point_proxy_tree.py` 与其测试；不改变 region 候选规则、阈值、PCA/S/J 定义或显示几何。
- 对 Run41 GH 只处理新建任务副本中的内嵌代理生产脚本；冻结 GH、3dm、旧结果与原始数据保持原位。
- 使用现有 Analyzer 读取 metadata 的实现进行运行验证；不需要为此修改 Analyzer hull 算法或重建统计模型。
- 固定相机比较 P01/P04 两例；通过后仅在新 task/run/output 路径重跑指定 23 场，保留先前的 23 场结果。

## 验收

- 45° 最小例中 GROUP 与 VARIABLE 输出的 metadata 都逐值等于 GROUP 矩阵，且 VARIABLE 世界几何仍使用自己的变量变换。
- 缺失、非 16 项、非有限值及冲突 GROUP frame 均报错，不静默回退 Identity、不产生部分输出。
- GH 运行后，从两个代理树重新读取 `UserDictionary` 得到相同矩阵；Region Batch 不再报告缺 frame。
- 两个冻结反例的 Region 与家具位置一致、方向随 GROUP 局部轴；相机、场景、遮挡输入、容差和 Analyzer 版本保持不变。
- 新 Run23 输出与旧路径分离，独立读回逐场核验；原结果哈希不变。
