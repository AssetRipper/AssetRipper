using AssetRipper.Assets;
using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.IO.Files;
using AssetRipper.IO.Files.ResourceFiles;
using AssetRipper.MCP.Core;
using AssetRipper.MCP.Models;
using AssetRipper.Processing;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace AssetRipper.MCP.Tools;

[McpServerToolType]
public sealed class BrowseAndSearchTools(RipperSession session)
{
	[McpServerTool(Name = "get_game_summary", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Game Summary")]
	[Description("Returns high-level statistics of the currently loaded Unity game: Unity versions, ScriptingBackend, bundle/collection/scene/asset/resource/failed-file counts, and top asset classes.")]
	public GameSummaryDto GetGameSummary(
		[Description("Maximum number of top asset classes to include in distribution (1-100, default 25).")]
		int topClasses = 25)
	{
		GameData gameData = session.RequireLoaded();
		topClasses = Math.Clamp(topClasses, 1, 100);

		int bundleCount = 0;
		int resourceCount = 0;
		int failedCount = 0;
		CountBundleTree(gameData.GameBundle, ref bundleCount, ref resourceCount, ref failedCount);

		int collectionCount = 0;
		int totalAssets = 0;
		HashSet<string> versions = new(StringComparer.Ordinal);
		Dictionary<string, int> classCounts = new(StringComparer.Ordinal);

		foreach (AssetCollection collection in gameData.GameBundle.FetchAssetCollections())
		{
			collectionCount++;
			if (collection.Version != default)
			{
				versions.Add(collection.Version.ToString());
			}

			foreach (IUnityObjectBase asset in collection)
			{
				totalAssets++;
				string cn = asset.ClassName;
				classCounts[cn] = classCounts.TryGetValue(cn, out int current) ? current + 1 : 1;
			}
		}

		List<ClassCountDto> top = classCounts
			.OrderByDescending(kv => kv.Value)
			.ThenBy(kv => kv.Key, StringComparer.Ordinal)
			.Take(topClasses)
			.Select(kv => new ClassCountDto(kv.Key, kv.Value))
			.ToList();

		return new GameSummaryDto(
			session.LoadedPaths,
			gameData.AssemblyManager.ScriptingBackend.ToString(),
			gameData.AssemblyManager.IsSet,
			gameData.AssemblyManager.GetAssemblies().Count(),
			bundleCount,
			collectionCount,
			gameData.GameBundle.Scenes.Count(),
			totalAssets,
			resourceCount,
			failedCount,
			versions.OrderBy(v => v, StringComparer.Ordinal).ToList(),
			top);
	}

	[McpServerTool(Name = "list_bundles", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "List Bundle Contents")]
	[Description("Inspects a bundle node (default root '/') and returns paginated child bundles, collections, resources, and failed files.")]
	public BundleDetailDto ListBundles(
		[Description("Bundle path such as '/' (root) or '0/2'. Defaults to '/'.")]
		string bundlePath = "/",
		[Description("Pagination offset applied to each child section (default 0).")]
		int offset = 0,
		[Description("Pagination limit applied to each child section (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		if (!AssetAddressing.TryResolveBundle(gameData.GameBundle, bundlePath, out Bundle? bundle))
		{
			throw new ArgumentException($"Bundle path '{bundlePath}' could not be resolved.", nameof(bundlePath));
		}

		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		string normalizedPath = AssetAddressing.GetBundlePath(bundle);
		string? parentPath = bundle.Parent is null ? null : AssetAddressing.GetBundlePath(bundle.Parent);

		List<BundleChildDto> childBundles = bundle.Bundles
			.Select((child, idx) => new BundleChildDto(
				normalizedPath == "/" ? idx.ToString() : $"{normalizedPath}/{idx}",
				child.Name,
				child.Bundles.Count,
				child.Collections.Count,
				child.Resources.Count,
				child.FailedFiles.Count))
			.Skip(offset)
			.Take(limit)
			.ToList();

		List<CollectionSummaryDto> collections = bundle.Collections
			.Select((col, idx) => new CollectionSummaryDto(
				$"{normalizedPath}:{idx}",
				col.Name,
				normalizedPath,
				bundle.Name,
				col.Version.ToString(),
				col.Count,
				col.IsScene,
				col.Scene?.Name))
			.Skip(offset)
			.Take(limit)
			.ToList();

		List<ResourceSummaryDto> resources = bundle.Resources
			.Select((res, idx) => new ResourceSummaryDto(
				$"{normalizedPath}@{idx}",
				res.Name,
				normalizedPath,
				res.FilePath))
			.Skip(offset)
			.Take(limit)
			.ToList();

		List<FailedFileSummaryDto> failedFiles = bundle.FailedFiles
			.Select((ff, idx) => new FailedFileSummaryDto(
				$"{normalizedPath}!{idx}",
				ff.NameFixed,
				normalizedPath,
				ff.FilePath,
				ExtractFirstLine(ff.StackTrace)))
			.Skip(offset)
			.Take(limit)
			.ToList();

		return new BundleDetailDto(
			normalizedPath,
			parentPath,
			bundle.Name,
			bundle.Bundles.Count,
			bundle.Collections.Count,
			bundle.Resources.Count,
			bundle.FailedFiles.Count,
			offset,
			limit,
			childBundles,
			collections,
			resources,
			failedFiles);
	}

	[McpServerTool(Name = "list_collections", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "List Collections")]
	[Description("Lists all asset collections across the loaded game with optional name/scene filters and pagination.")]
	public PagedResultDto<CollectionSummaryDto> ListCollections(
		[Description("Optional case-insensitive substring filter on collection or bundle name.")]
		string? nameQuery = null,
		[Description("Optional filter: true for scene collections only, false for non-scene collections only.")]
		bool? isScene = null,
		[Description("If true, exclude empty collections (default false).")]
		bool nonEmptyOnly = false,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		List<CollectionSummaryDto> all = [];
		foreach (AssetCollection col in gameData.GameBundle.FetchAssetCollections())
		{
			if (nonEmptyOnly && col.Count == 0)
			{
				continue;
			}
			if (isScene.HasValue && col.IsScene != isScene.Value)
			{
				continue;
			}
			if (!string.IsNullOrWhiteSpace(nameQuery))
			{
				string q = nameQuery.Trim();
				if (!col.Name.Contains(q, StringComparison.OrdinalIgnoreCase) &&
					!col.Bundle.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
			}

			string bundlePath = AssetAddressing.GetBundlePath(col.Bundle);
			all.Add(new CollectionSummaryDto(
				AssetAddressing.GetCollectionId(col),
				col.Name,
				bundlePath,
				col.Bundle.Name,
				col.Version.ToString(),
				col.Count,
				col.IsScene,
				col.Scene?.Name));
		}

		all.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
		List<CollectionSummaryDto> page = all.Skip(offset).Take(limit).ToList();
		return new PagedResultDto<CollectionSummaryDto>(all.Count, offset, limit, offset + page.Count < all.Count, page);
	}

	[McpServerTool(Name = "list_scenes", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "List Scenes")]
	[Description("Lists Unity scenes detected in the loaded game along with their asset collection IDs.")]
	public PagedResultDto<SceneSummaryDto> ListScenes(
		[Description("Optional case-insensitive substring filter on scene name or path.")]
		string? nameQuery = null,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		IEnumerable<SceneDefinition> scenes = gameData.GameBundle.Scenes;
		if (!string.IsNullOrWhiteSpace(nameQuery))
		{
			string q = nameQuery.Trim();
			scenes = scenes.Where(s =>
				s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
				s.Path.Contains(q, StringComparison.OrdinalIgnoreCase));
		}

		List<SceneSummaryDto> all = scenes
			.Select(s => new SceneSummaryDto(
				s.Name,
				s.Path,
				s.GUID.ToString(),
				s.Collections.Select(AssetAddressing.GetCollectionId).ToList()))
			.ToList();

		List<SceneSummaryDto> page = all.Skip(offset).Take(limit).ToList();
		return new PagedResultDto<SceneSummaryDto>(all.Count, offset, limit, offset + page.Count < all.Count, page);
	}

	[McpServerTool(Name = "list_failed_files", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "List Failed Files")]
	[Description("Lists all files that failed to load during game import, with error summaries and failedFileId for inspecting full stack traces.")]
	public PagedResultDto<FailedFileSummaryDto> ListFailedFiles(
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		List<FailedFileSummaryDto> all = [];
		CollectFailedFiles(gameData.GameBundle, all);

		List<FailedFileSummaryDto> page = all.Skip(offset).Take(limit).ToList();
		return new PagedResultDto<FailedFileSummaryDto>(all.Count, offset, limit, offset + page.Count < all.Count, page);
	}

	[McpServerTool(Name = "get_failed_file_details", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Failed File Details")]
	[Description("Returns the full exception stack trace for a failed file identified by failedFileId.")]
	public FailedFileDetailDto GetFailedFileDetails(
		[Description("Failed file ID in '<bundlePath>!<idx>' format (from list_failed_files).")]
		string failedFileId)
	{
		GameData gameData = session.RequireLoaded();
		if (!AssetAddressing.TryResolveFailedFile(gameData.GameBundle, failedFileId, out FailedFile? file))
		{
			throw new ArgumentException($"Failed file '{failedFileId}' could not be resolved.", nameof(failedFileId));
		}

		string bundlePath = AssetAddressing.TryParseFailedFileId(failedFileId, out int[] bundleIndices, out _) && bundleIndices.Length > 0
			? string.Join('/', bundleIndices)
			: "/";

		return new FailedFileDetailDto(
			failedFileId,
			file.NameFixed,
			bundlePath,
			file.FilePath,
			file.StackTrace);
	}

	[McpServerTool(Name = "list_resources", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "List Resource Files")]
	[Description("Lists raw ResourceFile entries (.resS / .resource etc.) across loaded bundles with pagination.")]
	public PagedResultDto<ResourceSummaryDto> ListResources(
		[Description("Optional case-insensitive substring filter on resource name.")]
		string? nameQuery = null,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		List<ResourceSummaryDto> all = [];
		CollectResources(gameData.GameBundle, nameQuery?.Trim(), all);

		List<ResourceSummaryDto> page = all.Skip(offset).Take(limit).ToList();
		return new PagedResultDto<ResourceSummaryDto>(all.Count, offset, limit, offset + page.Count < all.Count, page);
	}

	[McpServerTool(Name = "extract_resource_file", ReadOnly = false, Idempotent = false, Destructive = false, OpenWorld = false, Title = "Extract Resource File")]
	[Description("Writes a raw ResourceFile (identified by resourceId) to disk and returns the output file path and byte length.")]
	public ExtractedFileResultDto ExtractResourceFile(
		[Description("Resource ID in '<bundlePath>@<idx>' format (from list_resources).")]
		string resourceId,
		[Description("Optional destination file or directory path. Defaults to a temporary folder.")]
		string? outputPath = null)
	{
		GameData gameData = session.RequireLoaded();
		if (!AssetAddressing.TryResolveResource(gameData.GameBundle, resourceId, out ResourceFile? resource))
		{
			throw new ArgumentException($"Resource '{resourceId}' could not be resolved.", nameof(resourceId));
		}

		byte[] bytes = resource.ToByteArray();
		string filePath = AssetExtractor.ResolveOutputFilePath(outputPath, resource.Name);
		File.WriteAllBytes(filePath, bytes);

		string ext = Path.GetExtension(resource.Name).TrimStart('.');
		return new ExtractedFileResultDto(
			resourceId,
			"resource",
			string.IsNullOrEmpty(ext) ? "bin" : ext,
			"application/octet-stream",
			bytes.LongLength,
			filePath,
			null,
			null);
	}

	[McpServerTool(Name = "list_collection_assets", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "List Collection Assets")]
	[Description("Lists assets inside a specific collection with optional className and name filters and pagination.")]
	public PagedResultDto<AssetSummaryDto> ListCollectionAssets(
		[Description("Collection ID in '<bundlePath>:<idx>' format (e.g. '/:0').")]
		string collectionId,
		[Description("Optional case-insensitive filter on ClassName (e.g. 'Texture2D', 'MonoBehaviour', 'GameObject').")]
		string? className = null,
		[Description("Optional case-insensitive substring filter on asset name or original path.")]
		string? nameQuery = null,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		if (!AssetAddressing.TryResolveCollection(gameData.GameBundle, collectionId, out AssetCollection? collection))
		{
			throw new ArgumentException($"Collection '{collectionId}' could not be resolved.", nameof(collectionId));
		}

		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);
		string normalizedCollectionId = AssetAddressing.GetCollectionId(collection);
		string? cls = string.IsNullOrWhiteSpace(className) ? null : className.Trim();
		string? q = string.IsNullOrWhiteSpace(nameQuery) ? null : nameQuery.Trim();

		List<AssetSummaryDto> matched = [];
		foreach (IUnityObjectBase asset in collection)
		{
			if (cls is not null && !asset.ClassName.Equals(cls, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			string bestName = asset.GetBestName();
			if (q is not null &&
				!bestName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
				(asset.OriginalPath is null || !asset.OriginalPath.Contains(q, StringComparison.OrdinalIgnoreCase)))
			{
				continue;
			}

			matched.Add(ToAssetSummary(asset, normalizedCollectionId, bestName));
		}

		List<AssetSummaryDto> page = matched.Skip(offset).Take(limit).ToList();
		return new PagedResultDto<AssetSummaryDto>(matched.Count, offset, limit, offset + page.Count < matched.Count, page);
	}

	[McpServerTool(Name = "search_assets", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Search Assets")]
	[Description("Searches assets across the loaded game with flexible filters (nameQuery, className, classId, collectionId, bundleName, assetBundleName, originalPathQuery) and strict pagination.")]
	public PagedResultDto<AssetSummaryDto> SearchAssets(
		[Description("Optional case-insensitive substring filter matching asset name or original path.")]
		string? nameQuery = null,
		[Description("Optional case-insensitive exact ClassName filter (e.g. 'Texture2D', 'AudioClip', 'Shader', 'TextAsset', 'Material', 'Mesh', 'PrefabInstance').")]
		string? className = null,
		[Description("Optional exact Unity ClassID filter (e.g. 28 for Texture2D, 114 for MonoBehaviour).")]
		int? classId = null,
		[Description("Optional collectionId to restrict search scope.")]
		string? collectionId = null,
		[Description("Optional case-insensitive substring filter on containing bundle name.")]
		string? bundleName = null,
		[Description("Optional case-insensitive substring filter on Unity AssetBundleName tag.")]
		string? assetBundleName = null,
		[Description("Optional case-insensitive substring filter on OriginalPath.")]
		string? originalPathQuery = null,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		string? qName = string.IsNullOrWhiteSpace(nameQuery) ? null : nameQuery.Trim();
		string? qClass = string.IsNullOrWhiteSpace(className) ? null : className.Trim();
		string? qBundle = string.IsNullOrWhiteSpace(bundleName) ? null : bundleName.Trim();
		string? qAssetBundle = string.IsNullOrWhiteSpace(assetBundleName) ? null : assetBundleName.Trim();
		string? qOrigPath = string.IsNullOrWhiteSpace(originalPathQuery) ? null : originalPathQuery.Trim();

		IEnumerable<AssetCollection> collections;
		if (!string.IsNullOrWhiteSpace(collectionId))
		{
			if (!AssetAddressing.TryResolveCollection(gameData.GameBundle, collectionId, out AssetCollection? single))
			{
				throw new ArgumentException($"Collection '{collectionId}' could not be resolved.", nameof(collectionId));
			}
			collections = [single];
		}
		else
		{
			collections = gameData.GameBundle.FetchAssetCollections();
		}

		int totalMatched = 0;
		List<AssetSummaryDto> page = new(limit);

		foreach (AssetCollection col in collections)
		{
			if (qBundle is not null && !col.Bundle.Name.Contains(qBundle, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			string colId = AssetAddressing.GetCollectionId(col);
			foreach (IUnityObjectBase asset in col)
			{
				if (classId.HasValue && asset.ClassID != classId.Value)
				{
					continue;
				}
				if (qClass is not null && !asset.ClassName.Equals(qClass, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if (qAssetBundle is not null &&
					(string.IsNullOrEmpty(asset.AssetBundleName) || !asset.AssetBundleName.Contains(qAssetBundle, StringComparison.OrdinalIgnoreCase)))
				{
					continue;
				}
				if (qOrigPath is not null &&
					(string.IsNullOrEmpty(asset.OriginalPath) || !asset.OriginalPath.Contains(qOrigPath, StringComparison.OrdinalIgnoreCase)))
				{
					continue;
				}

				string bestName = asset.GetBestName();
				if (qName is not null &&
					!bestName.Contains(qName, StringComparison.OrdinalIgnoreCase) &&
					(asset.OriginalPath is null || !asset.OriginalPath.Contains(qName, StringComparison.OrdinalIgnoreCase)))
				{
					continue;
				}

				if (totalMatched >= offset && page.Count < limit)
				{
					page.Add(ToAssetSummary(asset, colId, bestName));
				}
				totalMatched++;
			}
		}

		return new PagedResultDto<AssetSummaryDto>(totalMatched, offset, limit, offset + page.Count < totalMatched, page);
	}

	private static AssetSummaryDto ToAssetSummary(IUnityObjectBase asset, string collectionId, string bestName)
	{
		return new AssetSummaryDto(
			AssetAddressing.GetAssetId(collectionId, asset.PathID),
			collectionId,
			asset.Collection.Name,
			asset.PathID,
			asset.ClassID,
			asset.ClassName,
			bestName,
			asset.OriginalPath,
			string.IsNullOrEmpty(asset.AssetBundleName) ? null : asset.AssetBundleName);
	}

	private static void CountBundleTree(Bundle bundle, ref int bundleCount, ref int resourceCount, ref int failedCount)
	{
		bundleCount++;
		resourceCount += bundle.Resources.Count;
		failedCount += bundle.FailedFiles.Count;
		foreach (Bundle child in bundle.Bundles)
		{
			CountBundleTree(child, ref bundleCount, ref resourceCount, ref failedCount);
		}
	}

	private static void CollectFailedFiles(Bundle bundle, List<FailedFileSummaryDto> output)
	{
		string bundlePath = AssetAddressing.GetBundlePath(bundle);
		for (int i = 0; i < bundle.FailedFiles.Count; i++)
		{
			FailedFile ff = bundle.FailedFiles[i];
			output.Add(new FailedFileSummaryDto(
				$"{bundlePath}!{i}",
				ff.NameFixed,
				bundlePath,
				ff.FilePath,
				ExtractFirstLine(ff.StackTrace)));
		}

		foreach (Bundle child in bundle.Bundles)
		{
			CollectFailedFiles(child, output);
		}
	}

	private static void CollectResources(Bundle bundle, string? nameQuery, List<ResourceSummaryDto> output)
	{
		string bundlePath = AssetAddressing.GetBundlePath(bundle);
		for (int i = 0; i < bundle.Resources.Count; i++)
		{
			ResourceFile res = bundle.Resources[i];
			if (!string.IsNullOrWhiteSpace(nameQuery) &&
				!res.Name.Contains(nameQuery, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			output.Add(new ResourceSummaryDto(
				$"{bundlePath}@{i}",
				res.Name,
				bundlePath,
				res.FilePath));
		}

		foreach (Bundle child in bundle.Bundles)
		{
			CollectResources(child, nameQuery, output);
		}
	}

	private static string ExtractFirstLine(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return string.Empty;
		}
		int idx = text.IndexOfAny(['\r', '\n']);
		string line = idx >= 0 ? text[..idx] : text;
		return line.Length > 240 ? line[..240] + "..." : line;
	}
}
