using AssetRipper.Assets;
using AssetRipper.Assets.Metadata;
using AssetRipper.MCP.Core;
using AssetRipper.MCP.Models;
using AssetRipper.Processing;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace AssetRipper.MCP.Tools;

[McpServerToolType]
public sealed class DependencyTools(RipperSession session)
{
	[McpServerTool(Name = "get_asset_dependencies", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Asset Dependencies")]
	[Description("Returns paginated forward dependencies referenced by a given asset (including missing references).")]
	public PagedResultDto<DependencyEntryDto> GetAssetDependencies(
		[Description("Asset ID in '<collectionId>#<pathId>' format.")]
		string assetId,
		[Description("If true, only return broken/missing dependencies (default false).")]
		bool onlyMissing = false,
		[Description("Optional case-insensitive target ClassName filter.")]
		string? targetClassName = null,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		if (!AssetAddressing.TryResolveAsset(gameData.GameBundle, assetId, out IUnityObjectBase? asset))
		{
			throw new ArgumentException($"Asset '{assetId}' could not be resolved.", nameof(assetId));
		}

		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		List<DependencyEntryDto> all = [];
		foreach ((string fieldPath, PPtr pptr) in asset.FetchDependencies())
		{
			if (pptr.IsNull)
			{
				continue;
			}

			IUnityObjectBase? target = asset.Collection.TryGetAsset(pptr);
			bool isMissing = target is null;
			if (onlyMissing && !isMissing)
			{
				continue;
			}

			if (!string.IsNullOrWhiteSpace(targetClassName))
			{
				if (target is null || !target.ClassName.Equals(targetClassName.Trim(), StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
			}

			all.Add(new DependencyEntryDto(
				fieldPath,
				isMissing,
				target is null ? null : AssetAddressing.GetAssetId(target),
				target?.ClassName,
				target?.GetBestName(),
				target is null ? null : AssetAddressing.GetCollectionId(target.Collection)));
		}

		List<DependencyEntryDto> page = all.Skip(offset).Take(limit).ToList();
		return new PagedResultDto<DependencyEntryDto>(all.Count, offset, limit, offset + page.Count < all.Count, page);
	}

	[McpServerTool(Name = "get_asset_referencers", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, Title = "Get Asset Referencers")]
	[Description("Returns paginated reverse references (assets that depend on the target asset). Builds and caches a reverse dependency index on first call for the current loaded session.")]
	public PagedResultDto<ReferencerEntryDto> GetAssetReferencers(
		[Description("Target Asset ID in '<collectionId>#<pathId>' format.")]
		string assetId,
		[Description("Optional case-insensitive filter on referencer ClassName.")]
		string? sourceClassName = null,
		[Description("Pagination offset (default 0).")]
		int offset = 0,
		[Description("Pagination limit (1-200, default 50).")]
		int limit = 50)
	{
		GameData gameData = session.RequireLoaded();
		if (!AssetAddressing.TryResolveAsset(gameData.GameBundle, assetId, out IUnityObjectBase? target))
		{
			throw new ArgumentException($"Asset '{assetId}' could not be resolved.", nameof(assetId));
		}

		offset = Math.Max(0, offset);
		limit = Math.Clamp(limit, 1, 200);

		IReadOnlyList<ReverseReferenceEntry> rawRefs = session.GetReferencers(target);
		IEnumerable<ReverseReferenceEntry> filtered = rawRefs;
		if (!string.IsNullOrWhiteSpace(sourceClassName))
		{
			string cls = sourceClassName.Trim();
			filtered = filtered.Where(r => r.SourceAsset.ClassName.Equals(cls, StringComparison.OrdinalIgnoreCase));
		}

		List<ReverseReferenceEntry> matched = filtered.ToList();
		List<ReferencerEntryDto> page = matched
			.Skip(offset)
			.Take(limit)
			.Select(r => new ReferencerEntryDto(
				r.FieldPath,
				AssetAddressing.GetAssetId(r.SourceAsset),
				r.SourceAsset.ClassName,
				r.SourceAsset.GetBestName(),
				AssetAddressing.GetCollectionId(r.SourceAsset.Collection)))
			.ToList();

		return new PagedResultDto<ReferencerEntryDto>(matched.Count, offset, limit, offset + page.Count < matched.Count, page);
	}
}
