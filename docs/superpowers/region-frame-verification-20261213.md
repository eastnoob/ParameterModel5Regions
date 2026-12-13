# Region 局部坐标修复与验证

2026-12-13。生成项目 `ParameterModel5Regions`，jj 隔离工作区。修复针对冻结 Run41 六 slot 的 `XSlot::Strict` 提取器；没有修改当前五点 Python Graph 支线。

## 修改与部署

实际路径为 `XSlot::Strict::GroupProxyGeometry / VariableProxyGeometry → TreeSplit → XSlotPerSlot::P01..P06::Region`。旧提取器给出世界坐标 BODY_PROXY，却没有传递消费者已经支持的 `AFL_SLOT_LOCAL_TO_WORLD`。缺失时 Region 在世界坐标构造轴向范围。

`room/xslot_body_proxy.cs:20` 保留世界几何和家具分支，`:92/:108` 为两树写入同一 GROUP frame。`:214` 以 slot/model 索引，`:232` 预检共享 frame，`:265` 拒绝不完整、非有限、非仿射或不可逆矩阵。VARIABLE 使用自身姿态提取几何、使用 GROUP frame 定义 Region 坐标。没有改变 region 科学阈值、构造规则、相机或已部署 Analyzer。

`scripts/export_xslot_body_proxy.py` 在新目录导出 GROUP/VARIABLE 两份 GH 源及可选测试 wrapper。GH8 更新源码后须恢复原输出 `A` 的 tree access；不得改变现有端口 ID/接线。

已部署到任务专用 GH 副本；`room/Run41-native-frame-repaired-20261213.gh` 是相同修复的冻结接线归档，SHA256 `253270184317031e38a121b8a94d540b672fda6a432b160aa83964f47822126b`。保存时文档禁用、5 个 writer 全锁；独立重开核验。此归档仍依赖冻结 Rhino 嵌入 block、相同 Analyzer/StimuliGenerator 和任务 AuditResults bootstrap，不是双击即可重跑的自包含文件。重开恢复程序源见本目录 `region-frame-replay-20261213/`。

## 回滚

- 生成项目远端 `origin` 的 `backup/pre-region-frame-workspace-20261213`：`6b9d37546fdee56a6801a1d7e721fd1628d0c6cb`。
- 从远端独立 clone、关闭 autocrlf 重新 checkout 后，154 个 tracked 文件逐字节一致。忽略的模型资产保留原位，不属于这份云备份。
- Analyzer 现部署源码单独保存在其远端 `backup/pre-region-frame-consumer-20261213`，commit `2b89e2ae294e76c9adea20a6e626a110d884d52f`。
- 当前修复为独立 jj change；默认生成工作区仍在备份基线。需要回到源码基线时，在独立工作区 `jj new backup/pre-region-frame-workspace-20261213`；不应把未经核验的旧工作区内容覆盖进默认目录。
- GH 回滚使用保留的旧 canonical `Run41-region-hull-23-completed-wiring.gh`，SHA256 `3916ba0b8cbef893fbd168df4672c50dc0b521ecf581aee2524a46b401019733`。本轮未覆盖它或正式 GHA。

## 原生验证

RhinoMCP 专用实例 PID29812，经普通 `GH_Document.NewSolution` / 已安装 Runner 按钮生命周期求解；不调用组件 `ComputeData`。真实旧提取器新测试 RED 0/10，修复 GREEN 10/10，独立从 tracked 源导出重编译后再次 GREEN 10/10。两次 wrapper build 均 0 warnings / 0 errors；没有重编译 Analyzer GHA。

实际加载 Analyzer MVID `4163ed6f-4314-416f-ad14-10bc946da767`，GHA SHA256 `d3085fc0796c05509dd43d6248956080f800b86d63f6e745259b649aa93f223b`。

最终数据任务是 `run41-region-frame-23-aligned-20261213`，独立目录不覆盖旧数据：23/23 completed，92 条家具指标，276 个动作整数、828 个姿态标量核验，姿态差为 0；CSV/SQLite 一致。每条使用同次求解 per-slot native pack（旧聚合器漏 P06，不能当完整来源）。源状态、block context、相机、Analyzer、全部非 Region 指标和显示 GEOMETRY 均与旧23场精确一致；29/92 条 Region 片数改变。

两例 M04：`33d8a9a45ab3/P01` 13→6片，`4813c5ed001f/P04` 12→3片。S/J/PCA 等改变来自相同版本/相机下的新 Region 输入；没有重跑统计模型或替换正式36人数据。

最初完整23场试验发现 GH 归档未序列化 `ExpectedUnannotatedCueModels=['M05']`，M05 的 full-area 字段误为空值；因此保留首次任务作为排错证据，恢复旧配置后以新任务重跑。最终所有非 Region feature 字段与旧版一致。bootstrap v4 显式恢复此项，并选择专用 replay Runner、锁定四个历史 writer、核验真实生效的新输出路径。

v4 独立从禁用归档重开后，23场 ready、Written Count=0、examined=0，无 error，没有启动新数据任务。已有任务名、路径穿越、空名均在改线／求解前拒绝；报告、文档对象和输出目录不变。证据为 `reopened-release-v4-20261213.json` 和 `reopened-release-v4-name-guard-20261213.json`。归档重开源码及操作说明见 [region-frame-replay-20261213/README.md](region-frame-replay-20261213/README.md)。

提交前从已收录 C# 源再次构建 0 warnings／0 errors，直接执行已收录 bootstrap，23场 ready，未创建结果／快照目录：`tracked-bootstrap-ready-20261213.json`。冻结 GH 两段提取源码与仓库 exporter 导出逐字符一致，tree access保持：`release-source-identity-20261213.json`。最终 native 回归再次10/10：`native-delivery-runtime-green-20261213.json`。全套 Python 重跑47项，仍只有同6个基线失败：`native-delivery-python-suite-20261213.log`。

原生图片以模型 GEOMETRY 显示、真实 Region 输出和 visible HLD 捕获，未手绘修复边界。23场图片来自首次新任务，但与最终 aligned 任务每项显示/Region几何 CRC 完全一致，故直接复用图像。两例对照固定相机和比例。

## 稳健性边界

| 检查 | 结果 |
| --- | --- |
| 输入倒序 | 28片，bbox/面积完全一致 |
| 共同90°旋转后逆变换 | 28片，bbox 0，面积差约7e-16 |
| X平移4096/8192 mm后逆变换 | 28片，最大bbox差0.0004883mm，小于docTol 0.001mm |
| 共同−135°旋转 | 28片，最大bbox差0.0013861mm，未通过严格docTol |
| 百万级坐标平移 | 28片，最大bbox差0.0010298mm，未通过严格docTol |
| 1e9mm共同平移 | 片数相同，但M04实际trim/面积变化18.65%，未通过 |

所以本次证据支持“修复已确认的共享坐标框架遗漏，并通过23场实际范围回放”，不支持“所有尺度/旋转下全面稳健”。不加全局 rounding、不抬高容差、不硬编码8192。大坐标量化与 Rhino trim 的剩余敏感性应单列后续问题。非刚体缩放/剪切不是本轮不变性保证。

全套 Python 47 tests 有6个基线既存失败，无新增失败；不能称全套通过。具体为 `SceneSamplerFourModelTrainTests` 的 `test_build_model_specs_excludes_bedside_table_but_keeps_four_models`、`test_decode_scene_uses_five_points_and_four_models_with_empty_point`、`test_scene_sampler_declares_four_model_filter_constants`、`test_short_bookcase_states_are_filtered_to_zero_y_steps`，及 `SceneSamplerLocalBBoxDimensionsTests` 的 `test_scene_sampler_caches_dimensions_from_local_source_geometry`、`test_scene_state_json_exports_asset_dimensions_once_per_model`。

作者单独复核了源码、frame合同、分支、错误路径、完整native链和磁盘回读；按用户限制未派审查subagent，因此不声称独立双人审查。没有合并默认分支或覆盖生产源文件。历史影响范围仅覆盖本轮核验的23场，不能推断全部历史数据有错。

## 本地证据入口

`C:/Users/tianf/source/repos/StimuliGenerator/artifacts/run41-region-frame-rerun-20261212/`

- `evidence/frame-attribution-23-aligned-20261213.json`：92条前后变化与精确控制项。
- `evidence/readback-23-aligned.json`：独立数据回读。
- `evidence/native-invariance-20261213.json`、`native-practical-invariance-20261213.json`：通过及失败均保留。
- `evidence/local-carrier-and-image-identity-20261213.json`：平面有效性、图片和最终几何CRC；轴对齐曾被否定为通用验收条件，不能把合法凸包斜边判作错误。
- `images/native-frame-pilot-verified-20261213/comparison.png`：两例前后对照。
- `images/native-frame-full-23-20261213/index.html`：23场真实图。
- `data-aligned/furniture-metrics-92.csv`：最终新指标表。
- `evidence/final-protection-and-data-20261213.json`：旧六文件、最终SQLite／CSV／92条指标表、冻结GH及现部署GHA的提交前哈希核验。
