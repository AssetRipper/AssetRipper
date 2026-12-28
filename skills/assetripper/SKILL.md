---
name: assetripper
description: 使用 AssetRipper.MCP（stdio）对 Unity 游戏文件（PC/Android APK/AssetBundle/SerializedFile 等）执行异步加载、资产检索、YAML/JSON/文本与贴图检视、正反向依赖分析、程序集与脚本映射排查，以及配置调优与全量/主资源导出。在需要分析、解包、排错或提取 Unity 游戏资源时使用。
---

# AssetRipper MCP 工作流指南

本 Skill 配合仓库内置的 `AssetRipper.MCP`（独立 stdio MCP Server）使用，提供面向 Unity 游戏解包与资产分析的标准作业流程（SOP）、上下文防爆炸准则、配置推荐与排错套路。

## 一、核心原则

1. **所有重操作都是纯异步任务**：`load_game`、`export_unity_project`、`export_primary_content` 会立即返回 `jobId`，**必须**调用 `get_job_status` 轮询直到状态变为 `Succeeded`、`Failed` 或 `Cancelled`。
2. **变更任务严格互斥**：同一时刻只能运行 1 个加载或导出任务。若返回互斥错误，先通过 `get_job_status` 确认正在运行的任务，待其完成或用 `cancel_job` 取消后再发起新任务。
3. **先概览、再过滤、后精读（严禁撑爆上下文）**：
   - 任何列表/搜索调用都必须带合理的过滤条件与分页（默认 `limit=50`，最大 `200`）。
   - 读取大型 Prefab/Scene 的 YAML/JSON 时，默认返回前 `32000` 字符；如需完整内容，优先传入 `outputPath` 落盘后再按需分片读取，避免大文本直接塞满上下文。
4. **贴图检视策略**：
   - 批量提取或后续本地处理：使用 `extract_asset` 或 `get_texture_image(inlineImage=false)` 落盘。
   - 需要直接目视审查贴图外观时：使用 `get_texture_image(inlineImage=true)` 返回 MCP 内联图片。
5. **覆盖目录提醒**：`export_unity_project` 与 `export_primary_content` 沿用 AssetRipper 原生无头策略——若目标导出目录非空，会直接清空并重建（仅拦截 `Desktop`/`Documents`/`Downloads` 等系统目录），务必确认输出路径是专用空目录或可安全覆盖的目录。

## 二、紧凑寻址 ID 规则

所有工具均采用统一紧凑字符串 ID，可直接从列表/搜索结果复制传入下游工具：

| 实体 | ID 格式 | 示例 |
| --- | --- | --- |
| Bundle | `/`（根）或 `<idx>/<idx>` | `/`、`0`、`0/2/1` |
| Collection | `<bundlePath>:<idx>` | `/:0`、`0/2:3` |
| Asset | `<collectionId>#<pathId>` | `/:0#123456`、`0/2:3#-98765` |
| ResourceFile | `<bundlePath>@<idx>` | `/@0`、`0/1@2` |
| FailedFile | `<bundlePath>!<idx>` | `/!0`、`0/1!0` |

## 三、标准操作流程（SOP）

### 第 1 步：确认环境与加载前配置
1. 调用 `get_server_info` 确认当前是否已有已加载游戏或运行中任务。
2. 如需调整加载阶段参数（`ScriptContentLevel`、`StreamingAssetsMode`、`DefaultVersion`、`BundledAssetsExportMode`、`EnableStaticMeshSeparation` 等），**务必在 `load_game` 之前**调用 `get_settings` / `update_settings` 完成修改。

### 第 2 步：异步加载游戏并检查健康度
1. 调用 `load_game(paths=[...])` 获取 `jobId`。
2. 轮询 `get_job_status(jobId=...)` 观察 `statusMessage` 与 `recentLogs`，直到 `status == "Succeeded"`。
3. 立刻调用 `get_game_summary` 获取全局画像（Unity 版本、ScriptingBackend、Bundle/Collection/Scene/Asset 数量、失败文件数、Top 资产类型）。
4. 若 `failedFileCount > 0`，调用 `list_failed_files` 与 `get_failed_file_details` 排查失败原因（是否加密、缺少依赖文件、或需要跳过 `StreamingAssets`）。

### 第 3 步：定向探索与资产精查
- **按名称/类型找资源**：调用 `search_assets(nameQuery=..., className=..., offset=0, limit=50)`。
- **按场景/集合浏览**：先 `list_scenes` 或 `list_collections`，再用 `list_collection_assets`。
- **查看单资产详情**：先 `get_asset_info(assetId)` 获取元信息、关键引用与 `capabilities`，再按需调用：
  - 结构化属性：`get_asset_yaml` / `get_asset_json`
  - 文本/Shader/脚本存根：`get_asset_text`
  - 单资产落盘提取（贴图/音频/GLB 模型/字体/视频/文本）：`extract_asset`
  - 贴图直接看图：`get_texture_image(assetId, inlineImage=true)`

### 第 4 步：依赖追踪与脚本/组件排查
- **查某资产引用了什么**：`get_asset_dependencies(assetId)`（传 `onlyMissing=true` 可专门定位断链引用）。
- **查谁引用了某资产**：`get_asset_referencers(assetId)`（首次调用会自动构建并缓存当前会话的反向引用索引）。
- **排查 Missing Script / 脚本挂载**：
  1. `get_assembly_summary` 检查 `ScriptingBackend`（Mono / IL2CPP）及是否成功加载程序集。
  2. `list_monoscripts(onlyMissing=true)` 列出缺失程序集定义的脚本。
  3. `find_monobehaviours_by_script(className=...)` 或 `onlyMissingScript=true` 定位挂载点及所属 `GameObject`/`Scene`。
  4. `list_assembly_types(assemblyName="Assembly-CSharp", typeFilter=...)` 检查具体托管类型定义。

### 第 5 步：按目的调优配置并异步导出
1. 调用 `update_settings` 设置导出参数（Export 类配置实时生效，无需重新 `load_game`）。
2. 选择导出方式：
   - **还原完整 Unity 工程**：`export_unity_project(outputDirectory=...)`
   - **仅提取主资源文件（贴图/音频/模型/文本）**：`export_primary_content(outputDirectory=...)`
3. 轮询 `get_job_status(jobId=...)` 直至完成，必要时用 `get_logs(minLevel="warning")` 检查导出期警告与错误。
4. 任务全部结束后，如需释放大工程内存可调用 `reset_session`。

## 四、常见场景推荐配置组合

| 使用场景 | 推荐设置（`update_settings`） | 导出工具 |
| --- | --- | --- |
| 尽量可打开的 Unity 工程复原 | `scriptContentLevel="Level2"`、`scriptExportMode="Hybrid"`、`shaderExportMode="Dummy"`、`spriteExportMode="Yaml"`、`imageExportFormat="Png"`、`audioExportFormat="Default"` | `export_unity_project` |
| 仅美术/音频素材提取 | `imageExportFormat="Png"`、`audioExportFormat="PreferWav"`（或 `Default`）、`spriteExportMode="Texture2D"` | `export_primary_content` |
| 避免 StreamingAssets 导致的加载报错 | `streamingAssetsMode="Ignore"`（需在 `load_game` 前设置） | 重新 `load_game` |
| 仅快速结构分析（跳过反编译开销） | `scriptContentLevel="Level0"` 或 `Level1`（需在 `load_game` 前设置） | 仅调用只读查询工具 |

## 五、常见问题排查速查

1. **`load_game` 报缺失程序集或大量 `MonoScript` 缺失**：
   - 检查传入路径是否为完整游戏根目录（而不仅是单个 `.assets` 或 `.bundle` 文件）；Mono 游戏需要 `Managed/` 目录，IL2CPP 游戏需要 `GameAssembly.dll`（或 `libil2cpp.so`）与 `global-metadata.dat`。
2. **部分 AssetBundle 出现在 `list_failed_files`**：
   - 调 `get_failed_file_details` 查看堆栈；若出现魔数不匹配、压缩流异常，说明目标游戏可能对 AssetBundle 做了自定义加密或偏移魔改，需先解密再加载。
3. **导出后材质发粉（Shader 丢失）**：
   - 检查 `shaderExportMode`（默认 `Dummy` 仅生成占位 Shader，可在 Unity 中替换或按需尝试 `Decompile`/`Disassembly`，但复杂变体仍可能需手工修复）。
4. **修改了 Import/Processing 设置但未生效**：
   - `update_settings` 返回 `reloadRecommended: true` 时，说明改动的参数作用于加载/处理阶段，必须重新调用 `load_game` 才会生效。
