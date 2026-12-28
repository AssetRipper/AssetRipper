# AssetRipper.MCP 使用与接入指南

`AssetRipper.MCP` 是本仓库新增的独立 stdio MCP Server 控制台项目（位于 [Source/AssetRipper.MCP](file:///d:/AssetRipperFork/Source/AssetRipper.MCP)），用于让 AI Agent 直接、安全、结构化地调用 AssetRipper 完成 Unity 游戏解包、资产检索、单资产提取（含纹理内联看图）、正反向依赖追踪、程序集与脚本映射分析以及全量导出。

## 为什么采用独立 stdio 项目？

- **零上游侵入**：不修改 `AssetRipper.GUI.Web` 与核心解析库，仅在 `AssetRipper.slnx` 中注册新增项目，后续同步上游 `upstream/master` 几乎无合并冲突。
- **免端口、自动启停**：由 AI 客户端通过标准输入输出（stdio）按需拉起与回收，无需手动管理监听端口或浏览器弹窗。
- **严格隔离 stdout**：启动时将 `Console.Out` 重定向至 `stderr`，所有 AssetRipper 及第三方库日志仅写入 `stderr` 和内存环形缓冲，确保 JSON-RPC 帧流绝对纯净。
- **纯异步任务引擎**：加载与导出等长耗时操作一律立即返回 `jobId`，通过 `get_job_status` 轮询阶段进度与日志，彻底规避 MCP 客户端单次调用超时。

## 环境要求与构建

### 环境要求
- [.NET 11 SDK](https://dotnet.microsoft.com/)（与仓库 `Source/Directory.Build.props` 中的 `net11.0` 对齐）

### 开发构建
```powershell
dotnet build Source/AssetRipper.MCP/AssetRipper.MCP.csproj
```

### 发布为可直接调用的可执行文件（推荐用于 MCP 客户端）
```powershell
dotnet publish Source/AssetRipper.MCP/AssetRipper.MCP.csproj -c Release -o dist/AssetRipper.MCP
```
发布完成后，可执行文件位于 `dist/AssetRipper.MCP/AssetRipper.MCP.exe`（Windows）或 `dist/AssetRipper.MCP/AssetRipper.MCP`（Linux/macOS），冷启动快，无需每次走 `dotnet run` 编译检查。

### 运行单元测试
```powershell
dotnet test --project Source/AssetRipper.MCP.Tests/AssetRipper.MCP.Tests.csproj
```

## AI 客户端 MCP 配置示例

### 方式一：使用发布后的可执行文件（推荐）
```json
{
  "mcpServers": {
    "assetripper": {
      "command": "D:\\AssetRipperFork\\dist\\AssetRipper.MCP\\AssetRipper.MCP.exe",
      "args": []
    }
  }
}
```

### 方式二：开发期直接通过 `dotnet run` 启动
```json
{
  "mcpServers": {
    "assetripper": {
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "D:\\AssetRipperFork\\Source\\AssetRipper.MCP\\AssetRipper.MCP.csproj",
        "--no-build"
      ]
    }
  }
}
```

## 配套 Agent Skill

仓库内已同步提供配套中文 Skill：[skills/assetripper/SKILL.md](file:///d:/AssetRipperFork/skills/assetripper/SKILL.md)。
如需在支持 Agent Skill 的工具中使用，可将 `skills/assetripper` 目录复制或软链接到对应工具的 skills 目录中。

## 完整工具清单（共 34 个）

### 1. 会话与异步任务（7 个）
| 工具名 | 说明 | 执行方式 |
| --- | --- | --- |
| `get_server_info` | 查看 AssetRipper/MCP 版本、加载状态、当前运行任务与寻址规则 | 同步只读 |
| `load_game` | 加载一个或多个 Unity 游戏目录/文件/APK/Bundle | **异步（返回 `jobId`）** |
| `reset_session` | 卸载当前游戏数据并释放内存 | 同步 |
| `get_job_status` | 查询指定或最近任务的执行状态、阶段消息、耗时、结果与最新日志 | 同步只读 |
| `list_jobs` | 列出最近的历史与当前任务 | 同步只读 |
| `cancel_job` | 请求取消运行中或排队中的任务 | 同步 |
| `get_logs` | 按级别、关键词或序列号查询内存环形日志缓冲 | 同步只读 |

### 2. 结构浏览与检索（10 个）
| 工具名 | 说明 |
| --- | --- |
| `get_game_summary` | 获取 Unity 版本、ScriptingBackend、各级数量及 Top 资产类型分布 |
| `list_bundles` | 查看指定 Bundle 下的子 Bundle、Collections、Resources、FailedFiles（分页） |
| `list_collections` | 扁平列出所有资产集合，支持名称/场景/非空过滤与分页 |
| `list_scenes` | 列出已识别场景及其包含的 `collectionId`（分页） |
| `list_failed_files` | 列出所有加载失败的文件及错误首行摘要（分页） |
| `get_failed_file_details` | 查看指定失败文件的完整异常堆栈 |
| `list_resources` | 列出原始流式资源文件（`.resS`/`.resource` 等，分页） |
| `extract_resource_file` | 将单个原始 `ResourceFile` 落盘提取 |
| `list_collection_assets` | 分页列出指定集合内的资产（支持类型与名称过滤） |
| `search_assets` | 全工程多维度搜索资产（名称、ClassName、ClassID、集合、Bundle、AssetBundleName、原始路径） |

### 3. 单资产检视、文本读取与精确提取（6 个）
| 工具名 | 说明 |
| --- | --- |
| `get_asset_info` | 获取单资产完整元信息、关键引用、类型专属属性及支持的提取能力列表 |
| `get_asset_yaml` | 序列化单资产为 Unity YAML（支持 `offset`/`maxChars` 分段截断与可选 `outputPath` 落盘） |
| `get_asset_json` | 序列化单资产为 JSON（支持分段截断与可选落盘） |
| `get_asset_text` | 读取 TextAsset / Shader / MonoScript 文本（支持分段截断与可选落盘） |
| `extract_asset` | 单资产精确落盘提取（贴图、音频/WAV、Mesh `.glb`、字体、视频、文本、原始二进制、YAML/JSON） |
| `get_texture_image` | 纹理/精灵/地形高度图解码为图片，支持落盘与可选 `inlineImage=true` 内联返回 MCP 图像块 |

### 4. 依赖关系分析（2 个）
| 工具名 | 说明 |
| --- | --- |
| `get_asset_dependencies` | 查询单资产的正向依赖（支持 `onlyMissing=true` 排查断链，分页） |
| `get_asset_referencers` | 查询单资产的反向引用（首次调用自动构建并缓存反向索引，分页） |

### 5. 程序集与脚本映射（4 个）
| 工具名 | 说明 |
| --- | --- |
| `get_assembly_summary` | 查看 `ScriptingBackend` 与已加载托管程序集列表（分页） |
| `list_assembly_types` | 按程序集、类型名、基类名检索托管类型定义（分页） |
| `list_monoscripts` | 列出所有 `MonoScript` 及其程序集解析状态（支持 `onlyMissing=true`） |
| `find_monobehaviours_by_script` | 按脚本 ID/类名/命名空间/程序集或缺失状态定位所有 `MonoBehaviour` 实例及所属 GameObject/Scene |

### 6. 配置管理与全量导出（5 个）
| 工具名 | 说明 | 执行方式 |
| --- | --- | --- |
| `get_settings` | 获取全部 Import/Processing/Export 设置及枚举可选值 | 同步只读 |
| `update_settings` | 增量更新配置项（可选择持久化至 `AssetRipper.Settings.json`） | 同步 |
| `reset_settings` | 恢复全部配置为默认值 | 同步 |
| `export_unity_project` | 导出完整 Unity 工程（沿用原生覆盖行为与基础系统目录检查） | **异步（返回 `jobId`）** |
| `export_primary_content` | 导出主资源文件（沿用原生覆盖行为与基础系统目录检查） | **异步（返回 `jobId`）** |

## 分支维护与同步上游建议

本 Fork 保留 `master` 分支纯净对应上游 `AssetRipper/AssetRipper`，所有 MCP 相关开发位于 `feat/mcp` 分支。后续需要同步上游更新时：

```powershell
git fetch upstream
git checkout master
git merge --ff-only upstream/master
git push origin master

git checkout feat/mcp
git rebase master
```
