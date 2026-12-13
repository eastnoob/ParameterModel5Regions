# Run41 修复归档的重开入口

这是本轮固定23场的任务适配器源码，v4；它调用已安装 StimuliGenerator Runner，不取代 Region 或指标算法。四个 C#／project 文件逐字节来自已编译并验证的 `artifacts/run41-region-frame-rerun-20261212/replay-host-v4-20261213/`。不包含插件 DLL、原始数据库、3dm 或重跑数据。

`room/Run41-native-frame-repaired-20261213.gh` 是禁用且五个 writer 全锁的接线归档，不是自包含程序。直接打开后不要解锁历史 writer 或按 Run。必须恢复 `AuditResults` placeholder 和六个 `ExpectedUnannotatedCueModels=['M05']`，指定新任务名并验证真实输出路径。v4 `Upgrade` 在改线／求解前拒绝已有 outputs／snapshots 任务目录；不能用它向完成任务追加结果。

## 本机重开

以下步骤仅适用于已核验的专用 Rhino PID29812、冻结 `Run41-room-pilot.3dm` 和当前安装依赖。使用别的主机或进程需先重新核验并生成新的审计配置；不要删除 PID 检查以连接用户 Rhino。

1. 逐项核对 `RerunAuditHost.Root/Source/SourceRun`。冻结源数据库 SHA256 必须为 `6202adb455543576aff0ff300fc995959a7ee6c9ef2c74a3be676ec3c35b5b92`，以及冻结的 `REPLAY_INPUT_AUDIT.json` 23场清单。源只读。原始数据库和冻结3dm留在原路径。
2. 在本目录执行 `dotnet build FrameReplay.csproj -c Release`，生成任务适配器。项目引用本机已安装 StimuliGenerator，不部署／覆盖任何 GHA。实际 Analyzer SHA256／MVID 见上级验证说明。
3. 通过 RhinoMCP `run_python` 执行下面片段；`replay_name` 必须是全新的名字。脚本校验 PID、文档、单位、容差、归档及 Analyzer，保持四个历史 writer 锁定，只让新 Runner 到 ready；不开始采集。

```python
from pathlib import Path
script = Path(r'C:/Users/tianf/.codex/worktrees/region-slot-frame-20261212/ParameterModel5Regions/docs/superpowers/region-frame-replay-20261213/bootstrap_rhino.py')
scope = dict(globals())
scope.update(__file__=str(script), REPLAY_NEW_TASK_NAME='replay_name',
             REPLAY_ADAPTER_DLL=str(script.parent / 'bin/Release/net8.0-windows/Run41FrameReplayV420261213.dll'))
exec(compile(script.read_text(encoding='utf-8'), str(script), 'exec'), scope)
```

4. ready 输出应为 Total Count=23、Current Index=-1、Written Count=0，无 error。此时停下检查新名称和输出路径。用户已授权的采集可通过该专用 Runner 正常按钮生命周期启动；不调用组件 `ComputeData`。不要使用旧23场名字。完成后独立读回 per-slot pack、源状态、动作、姿态、相机、几何 CRC、SQLite／CSV，再检查保护文件哈希。

`Upgrade` 恢复的是归档里已选好的23行，不选择源库 All（2592行），也不重新随机生成场景。`Prepare`／`Select`／`Run` 是留存的任务辅助方法，不是 bootstrap 自动调用步骤。bootstrap 不保存新 GH；失败则锁住新文档全部 writer 并禁用新文档，保留其他文档。

## 已执行证据与限制

- `evidence/reopened-release-v4-20261213.json`：从禁用归档正常重开，23场 ready，examined=0，未启动任务，六个 M05 配置及新路径正确。
- `evidence/reopened-release-v4-name-guard-20261213.json`：已有任务名、路径穿越和空名全部拒绝；报告、文档对象、输出目录不变，未求解／启动。
- `evidence/tracked-bootstrap-ready-20261213.json`：本目录 C# 源重新构建 0 warnings／0 errors，并直接执行本目录 bootstrap，23场 ready，未创建输出或快照目录。
- 最终数据来自 `run41-region-frame-23-aligned-20261213`，23/23完成、92家具；无需为验证重开再次运行它。
- 当前修复的旋转／极大坐标限制，以及6个既存 Python 测试失败，见上级 `region-frame-verification-20261213.md`。不能将 ready 或片数一致当作全面几何正确的证明。
