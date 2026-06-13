# Relation Analysis Refactor 中文报告

## 本轮目标

本轮工作只做只读审计与第一阶段边界化文档整理，目标是把
`IsPictureEnough/versions/v4` 中已有的 relation-analysis GH C# 脚本，整理成
`ParameterModel5Regions` 下游可插件化、可服务化的边界说明。

本轮不修改算法、不修改 GH 文件、不修改 sampler。

## 已创建文档

- `README.md`
- `source-inventory.md`
- `component-contracts.md`
- `service-contracts.md`
- `extraction-seams.md`
- `new-agent-handoff.md`
- `report-zh.md`

## 核心组件输入输出简表

| 组件 | 类型 | 输入 | 输出 | 关键路径/合同 |
| --- | --- | --- | --- | --- |
| `FurnitureProxySimplifier_v4` | proxy generator | 家具源几何 `DataTree<GeometryBase>`、proxy mode、inflate/tolerance、keep parts | proxy geometry tree、preview、proxy metrics、warnings | 保持输入家具 branch path |
| `FurnitureFocusGraphGatedCanvasRegionGenerator_v4` | relation generator | focus/context proxy trees、voxel/area/tolerance/count/face flags、region start | relation geometry、weights、labels、boundary preview、metrics、warnings | 原始输出 `{regionIndex; component}`；focus/context 主要在 metrics |
| `FurnitureFocusGraphVoxelRegionGenerator_v4` | relation generator | focus/context proxy trees、voxel size、min area、frontier radius、tolerance、region start | relation geometry、weights、labels、graph preview、metrics、warnings | 原始输出 `{regionIndexStart; component}`；`focusIndex/contextIndex` 在 metrics |
| `RelationRegionPackageAdapter_v4` | adapter | raw relation geometry/weights/labels/metrics、tolerance | packaged relation geometry/weights/labels/metrics、preview、warnings | 归一化为 `{group; focus; context; region}` |
| `RelationRegionVisibilityEvaluator_v4` | evaluator | packaged relation regions、weights、labels、metrics、occluders、camera、sampling/ray params | visibility metric names、metrics、labels、debug point trees、warnings | 沿用 relation package path |
| `FurnitureRelationCuePipelineEvaluator_v4` | pipeline combiner | relation visibility metrics/labels、relation labels/metrics、silhouette metrics/labels | cue metric names、cue metrics、cue labels、warnings | 沿用 relation path；短路径时从 label/metric 回读 focus/context |

## 推荐第一阶段实现方式

第一阶段不要移动 relation geometry 算法主体。建议先把边界合同和 helper 层稳定下来：

- `ScenePackage`：sampler 输出的 JSON 场景状态。
- `ProxyPackage`：由下游分析层生成或读取的代理几何包。
- `RelationPackage`：统一承载 relation geometry、weights、labels、metrics。
- `MetricPackage`：统一承载 visibility/cue/debug metrics。

第一批可抽取内容建议先做文档确认，再进入代码：

- `RelationPath`
- `RelationMetricRecord`
- `RelationLabelRecord`
- `ScenePlacementRecord`
- label/metric/path/JSON helper

GH C# 组件中的以下内容暂时保留为 adapter：

- `RunScript` 签名
- `DataTree<T>` 构造
- `GH_Path` 发射
- preview/debug 输出

## 需要主控/用户决定的问题

- 是否正式规定 `{group; focus; context; region}` 为 downstream relation package 的唯一稳定路径。
- `ScenePackage` 第一阶段是否只传 JSON，还是同步输出 proxy geometry package。
- hidden analysis geometry 是否第一阶段需要持久化到 `__SCENE_SAMPLER_ANALYSIS__`，还是只保留 GH 输出/debug preview。
- 下一阶段是继续保持 GH downstream component chain，还是开始准备 GHA/service DTO 命名。
- 是否需要给 `room/room.3dm` 和 `room/room.3dmbak` 加入忽略规则，避免后续误加。

## 约束确认

- 没有修改 GH 文件。
- 没有修改 `gha/5points.gh`。
- 没有修改 `room/scene_sampler.cs`。
- 没有重写 relation-analysis 算法。
- 没有引入 BIM/IFC 作为计算核心。
- 没有 bake 可见分析几何。
- 没有添加 `room/room.3dm` 或 `room/room.3dmbak`。

## 下一步建议

建议主控先确认 `component-contracts.md` 与 `service-contracts.md` 中的路径合同。确认后，再开第二阶段小步实现：

1. 只新增合同/helper 类型，不移动算法。
2. 用当前 GH 输出作为 golden contract 做路径和 metric key 对照测试。
3. 最后再决定是否把 generator/evaluator 主体迁移到 GHA、CLI worker、Rhino.Compute worker 或本地 HTTP service。
