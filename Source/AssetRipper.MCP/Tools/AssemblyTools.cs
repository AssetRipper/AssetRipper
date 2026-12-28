using AsmResolver.DotNet;
using AssetRipper.Assets;
using AssetRipper.Assets.Collections;
using AssetRipper.Import.Structure.Assembly;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.MCP.Core;
using AssetRipper.MCP.Models;
using AssetRipper.Processing;
using AssetRipper.Processing.Prefabs;
using AssetRipper.SourceGenerated.Classes.ClassID_1;
using AssetRipper.SourceGenerated.Classes.ClassID_114;
using AssetRipper.SourceGenerated.Classes.ClassID_115;
using AssetRipper.SourceGenerated.Extensions;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace AssetRipper.MCP.Tools;

[McpServerToolType]
public sealed class AssemblyTools(RipperSession session)
{
	[McpServerTool(Name = "get_assembly_summary", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Assembly Summary")]
	[Description("Returns the detected Unity ScriptingBackend (Mono/IL2CPP/Unknown) and a paginated list of loaded managed assemblies.")]
	public AssemblyOverviewDto GetAssemblySummary(
		[Description("Optional case-insensitive substring filter on assembly name.")]
		string? nameFilter = null,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		IAssemblyManager manager = gameData.AssemblyManager;
		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		IEnumerable<AssemblyDefinition> assemblies = manager.GetAssemblies();
		if (!string.IsNullOrWhiteSpace(nameFilter))
		{
			string q = nameFilter.Trim();
			assemblies = assemblies.Where(a => (a.Name?.Value ?? string.Empty).Contains(q, StringComparison.OrdinalIgnoreCase));
		}

		List<AssemblyDefinition> ordered = assemblies
			.OrderBy(a => a.Name?.Value ?? string.Empty, StringComparer.OrdinalIgnoreCase)
			.ToList();

		List<AssemblySummaryItemDto> page = ordered
			.Skip(offset)
			.Take(limit)
			.Select(a => new AssemblySummaryItemDto(
				a.Name?.Value ?? string.Empty,
				a.Version.ToString(),
				a.Modules.Sum(m => m.TopLevelTypes.Count),
				a.Modules.Count))
			.ToList();

		return new AssemblyOverviewDto(
			manager.ScriptingBackend.ToString(),
			manager.IsSet,
			ordered.Count,
			offset,
			limit,
			offset + page.Count < ordered.Count,
			page);
	}

	[McpServerTool(Name = "list_assembly_types", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "List Assembly Types")]
	[Description("Lists top-level types inside a specific loaded managed assembly (or across all assemblies if assemblyName is omitted), with namespace/name filtering and pagination.")]
	public PagedResultDto<AssemblyTypeItemDto> ListAssemblyTypes(
		[Description("Optional assembly name (e.g. 'Assembly-CSharp', without .dll). Omit to search across all assemblies.")]
		string? assemblyName = null,
		[Description("Optional case-insensitive substring filter on full type name (Namespace.TypeName).")]
		string? typeFilter = null,
		[Description("Optional case-insensitive substring filter on base type name (e.g. 'MonoBehaviour', 'ScriptableObject').")]
		string? baseTypeFilter = null,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		IAssemblyManager manager = gameData.AssemblyManager;
		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		string? asmFilter = string.IsNullOrWhiteSpace(assemblyName) ? null : assemblyName.Trim();
		if (asmFilter is not null && asmFilter.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
		{
			asmFilter = asmFilter[..^4];
		}

		List<AssemblyTypeItemDto> matched = [];
		foreach (AssemblyDefinition asm in manager.GetAssemblies())
		{
			string asmName = asm.Name?.Value ?? string.Empty;
			if (asmFilter is not null && !asmName.Equals(asmFilter, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			foreach (ModuleDefinition module in asm.Modules)
			{
				foreach (TypeDefinition type in module.TopLevelTypes)
				{
					string typeName = type.Name?.Value ?? string.Empty;
					if (typeName == "<Module>")
					{
						continue;
					}

					string ns = type.Namespace?.Value ?? string.Empty;
					string fullName = string.IsNullOrEmpty(ns) ? typeName : $"{ns}.{typeName}";
					string? baseTypeName = type.BaseType?.FullName;

					if (!string.IsNullOrWhiteSpace(typeFilter) &&
						!fullName.Contains(typeFilter.Trim(), StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}

					if (!string.IsNullOrWhiteSpace(baseTypeFilter) &&
						(baseTypeName is null || !baseTypeName.Contains(baseTypeFilter.Trim(), StringComparison.OrdinalIgnoreCase)))
					{
						continue;
					}

					matched.Add(new AssemblyTypeItemDto(
						asmName,
						ns,
						typeName,
						fullName,
						baseTypeName,
						type.IsPublic,
						type.IsValueType,
						type.IsEnum,
						type.IsInterface,
						type.Fields.Count,
						type.Methods.Count));
				}
			}
		}

		matched.Sort((a, b) => string.Compare(a.FullName, b.FullName, StringComparison.OrdinalIgnoreCase));
		List<AssemblyTypeItemDto> page = matched.Skip(offset).Take(limit).ToList();
		return new PagedResultDto<AssemblyTypeItemDto>(matched.Count, offset, limit, offset + page.Count < matched.Count, page);
	}

	[McpServerTool(Name = "list_monoscripts", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "List MonoScripts")]
	[Description("Lists MonoScript assets in the loaded game along with whether each script resolves in loaded assemblies. Useful for diagnosing Missing Script issues.")]
	public PagedResultDto<MonoScriptItemDto> ListMonoScripts(
		[Description("Optional case-insensitive substring filter matching assembly, namespace, or class name.")]
		string? query = null,
		[Description("If true, only return MonoScripts missing from loaded assemblies (default false).")]
		bool onlyMissing = false,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		IAssemblyManager manager = gameData.AssemblyManager;
		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		List<MonoScriptItemDto> matched = [];
		foreach (AssetCollection collection in gameData.GameBundle.FetchAssetCollections())
		{
			string collectionId = AssetAddressing.GetCollectionId(collection);
			foreach (IUnityObjectBase asset in collection)
			{
				if (asset is not IMonoScript ms)
				{
					continue;
				}

				bool isPresent = ms.IsScriptPresents(manager);
				if (onlyMissing && isPresent)
				{
					continue;
				}

				string asm = ms.AssemblyName;
				string ns = ms.Namespace;
				string cls = ms.ClassName_R;

				if (!string.IsNullOrWhiteSpace(query))
				{
					string q = query.Trim();
					if (!asm.Contains(q, StringComparison.OrdinalIgnoreCase) &&
						!ns.Contains(q, StringComparison.OrdinalIgnoreCase) &&
						!cls.Contains(q, StringComparison.OrdinalIgnoreCase) &&
						!ms.GetBestName().Contains(q, StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
				}

				bool isValid = manager.IsValid(ms.GetScriptID(manager));
				matched.Add(new MonoScriptItemDto(
					AssetAddressing.GetAssetId(collectionId, ms.PathID),
					ms.GetBestName(),
					asm,
					ns,
					cls,
					isPresent,
					isValid,
					collectionId));
			}
		}

		matched.Sort((a, b) => string.Compare(a.ClassName, b.ClassName, StringComparison.OrdinalIgnoreCase));
		List<MonoScriptItemDto> page = matched.Skip(offset).Take(limit).ToList();
		return new PagedResultDto<MonoScriptItemDto>(matched.Count, offset, limit, offset + page.Count < matched.Count, page);
	}

	[McpServerTool(Name = "find_monobehaviours_by_script", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Find MonoBehaviours by Script")]
	[Description("Finds MonoBehaviour component/ScriptableObject instances matching a MonoScript assetId, script class name, namespace, or assembly name (or missing script when onlyMissingScript=true).")]
	public PagedResultDto<MonoBehaviourInstanceDto> FindMonoBehavioursByScript(
		[Description("Optional exact MonoScript assetId ('<collectionId>#<pathId>').")]
		string? monoScriptAssetId = null,
		[Description("Optional case-insensitive substring filter on script class name.")]
		string? className = null,
		[Description("Optional case-insensitive substring filter on script namespace.")]
		string? scriptNamespace = null,
		[Description("Optional case-insensitive substring filter on script assembly name.")]
		string? assemblyName = null,
		[Description("If true, find MonoBehaviours whose Script reference is missing/null (default false).")]
		bool onlyMissingScript = false,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		IMonoScript? exactScript = null;
		if (!string.IsNullOrWhiteSpace(monoScriptAssetId))
		{
			if (!AssetAddressing.TryResolveAsset(gameData.GameBundle, monoScriptAssetId, out IUnityObjectBase? resolved) || resolved is not IMonoScript ms)
			{
				throw new ArgumentException($"'{monoScriptAssetId}' is not a valid MonoScript assetId.", nameof(monoScriptAssetId));
			}
			exactScript = ms;
		}

		List<MonoBehaviourInstanceDto> matched = [];
		foreach (AssetCollection collection in gameData.GameBundle.FetchAssetCollections())
		{
			string collectionId = AssetAddressing.GetCollectionId(collection);
			foreach (IUnityObjectBase asset in collection)
			{
				if (asset is not IMonoBehaviour mb)
				{
					continue;
				}

				IMonoScript? script = mb.ScriptP;
				if (onlyMissingScript)
				{
					if (script is not null)
					{
						continue;
					}
				}
				else
				{
					if (exactScript is not null && !ReferenceEquals(script, exactScript))
					{
						continue;
					}
					if (!string.IsNullOrWhiteSpace(className) &&
						(script is null || !script.ClassName_R.String.Contains(className.Trim(), StringComparison.OrdinalIgnoreCase)))
					{
						continue;
					}
					if (!string.IsNullOrWhiteSpace(scriptNamespace) &&
						(script is null || !script.Namespace.String.Contains(scriptNamespace.Trim(), StringComparison.OrdinalIgnoreCase)))
					{
						continue;
					}
					if (!string.IsNullOrWhiteSpace(assemblyName) &&
						(script is null || !script.AssemblyName.String.Contains(assemblyName.Trim(), StringComparison.OrdinalIgnoreCase)))
					{
						continue;
					}
				}

				IGameObject? go = mb.GameObject_C2P;
				string? sceneName = mb.MainAsset is SceneHierarchyObject sho ? sho.Scene.Name : null;

				matched.Add(new MonoBehaviourInstanceDto(
					AssetAddressing.GetAssetId(collectionId, mb.PathID),
					mb.GetBestName(),
					collectionId,
					go is null ? null : AssetAddressing.GetAssetId(go),
					go?.GetBestName(),
					sceneName,
					script is null ? null : AssetAddressing.GetAssetId(script),
					script?.AssemblyName,
					script?.Namespace,
					script?.ClassName_R));
			}
		}

		List<MonoBehaviourInstanceDto> page = matched.Skip(offset).Take(limit).ToList();
		return new PagedResultDto<MonoBehaviourInstanceDto>(matched.Count, offset, limit, offset + page.Count < matched.Count, page);
	}
}
