# GH Protocol JSON Pipeline

Rhino/GH 侧只负责输出当前参数组合对应的 protocol-native JSON 字符串。`StimuliGenerator` 捕获这些字符串以后，再由离线脚本合并成 LayoutTask batch。

## Output Contract

`StimuliGenerator Record Data` 建议只连接这些单字符串输出：

- `trial_protocol_json`
- `object_assets_json`
- `background_assets_json`
- `protocol_status`
- `protocol_notes`

不要把 list/tree 中间数据直接接进 Record Data，否则会被展开成多列，不利于稳定复用。

## File Roles

- `room/protocol/RoomProtocolFormatter.cs`: 把 `divide.cs` 的房间边界转换成 `world_json`、`background_json`、`collision_json`、`background_assets_json`。
- `room/protocol/FurnitureProtocolFormatter.cs`: 把 `scene_sampler.cs` 的 `scene_state_json` 和五个点位转换成 `objects_json`、`object_assets_json`。
- `room/protocol/TrialProtocolAssembler.cs`: 把房间和家具 fragment 合成单个 `trial_protocol_json`。
- `scripts/assemble_protocol_batch_from_stimuli_csv.py`: 把 StimuliGenerator CSV 的多行 trial JSON 合并成 `batch.json` 和资产库 JSON。
- `scripts/deploy_protocol_formatters_to_gh.cs`: RhinoMCP 恢复后用于把三个 GH8 C# formatter 放入并接入 `gha/5points.gh`。

## Post-Capture Batch Assembly

```powershell
pixi run python D:\PROJECTS\RhinoGH\ParameterModel5Regions\scripts\assemble_protocol_batch_from_stimuli_csv.py --csv <data.csv> --out <layouttask-source> --experiment-id parameter_model_5regions_v1 --title "Parameter Model 5 Regions"
```

然后用 LayoutTask 原有工具验证：

```powershell
cd D:\PROJECTS\web\LayoutTask\LayoutTask_Player
pixi run validate-batch --input <layouttask-source>\batch.json
```

## Known Limitations

- `scene_from_runner` 是 GH 侧占位符，后处理脚本会用 `CombinationId` 或行号替换。
- 当前 metadata 只放 scalar，原始 `scene_state_json` 会作为字符串保存。
- 资产 SVG 本身不由这个协议管线生成，只引用 `assets/objects/...` 和 `assets/backgrounds/...`。
- Y 轴方向按当前 LayoutTask world convention 直接使用 CAD 坐标，正式生成前需要视觉抽查。

## 2026-06-17 Progress

已完成：

- 三个 GH C# protocol formatter source files 已写入 `room/protocol/`。
- CSV 后处理脚本已写入 `scripts/assemble_protocol_batch_from_stimuli_csv.py`。
- Fixture CSV 已写入 `scripts/fixtures/stimuli_protocol_minimal.csv`。
- 使用当前项目 Pixi Python 环境完成脚本编译与组装验证：

```powershell
pixi run python -m py_compile scripts\assemble_protocol_batch_from_stimuli_csv.py
pixi run python scripts\assemble_protocol_batch_from_stimuli_csv.py --csv scripts\fixtures\stimuli_protocol_minimal.csv --out $env:TEMP\pm5regions-protocol-test --experiment-id parameter_model_5regions_v1 --title "Parameter Model 5 Regions"
```

- 使用 `LayoutTask_Player` 原有 validator 验证通过：

```powershell
cd D:\PROJECTS\web\LayoutTask\LayoutTask_Player
pixi run validate-batch --input $env:TEMP\pm5regions-protocol-test\batch.json
```

结果：

```json
{
  "valid": true,
  "experiment_id": "parameter_model_5regions_v1",
  "trial_count": 1
}
```

未完成：

- 尚未把三个 formatter 部署进 `gha\5points.gh`。当前 Rhino MCP router 没有注册 slot；需要在 Rhino 命令行执行 `MCPStart`，然后再用 MCP 放置/接线 GH8 C# Script 组件。

新增部署入口：

```text
scripts\deploy_protocol_formatters_to_gh.cs
```

RhinoMCP 恢复后可用 `run_csharp` 执行该脚本内容。脚本会：

- 找到现有 `divide.cs` 输出 `boundary/coarseCells` 的组件；
- 找到现有 `scene_sampler.cs` 输出 `scene_state_json` 的组件；
- 创建/更新 `RoomProtocolFormatter`、`FurnitureProtocolFormatter`、`TrialProtocolAssembler` 三个 GH8 C# Script 组件；
- 放置静态配置 panels；
- 连接 formatter 之间的协议 JSON 输出；
- 保存当前 GH 文件。

## RhinoMCP Current Session Note

- Codex MCP config already points to the installed RhinoMCP `0.1.5` router:
  `C:\Users\tianf\AppData\Roaming\McNeel\Rhinoceros\packages\8.0\Rhino-MCP-Platform\0.1.5\router\win-x64\rhino-mcp-router.exe`
- Starting Rhino with `D:\PROSW\Rhino 8\System\Rhino.exe /nosplash /runscript="_McpStart _Enter"` launches Rhino, but after the router process backing the current Codex MCP transport is killed, `mcp__rhino` reports `Transport closed` in this same Codex session.
- Expected recovery path: restart Codex so the configured Rhino MCP server is spawned again, then start test Rhino with `_McpStart _Enter` and continue GH deployment.
