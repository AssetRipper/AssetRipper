using AssetRipper.Assets;
using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.IO.Files;
using AssetRipper.IO.Files.ResourceFiles;
using System.Globalization;

namespace AssetRipper.MCP.Core;

/// <summary>
/// Compact, LLM-friendly string addressing for AssetRipper hierarchy:
/// - BundlePath:   "/" (root GameBundle) or "0/2/1"
/// - CollectionId: "/:3" or "0/2:3"
/// - AssetId:      "/:3#123456" or "0/2:3#-98765"
/// - ResourceId:   "/@0" or "0/2@1"
/// - FailedFileId: "/!0" or "0/2!1"
/// </summary>
public static class AssetAddressing
{
	public static string GetBundlePath(Bundle bundle)
	{
		Stack<int> indices = new();
		Bundle current = bundle;
		while (current.Parent is not null)
		{
			int idx = IndexOfReference(current.Parent.Bundles, current);
			if (idx < 0)
			{
				throw new InvalidOperationException($"Bundle '{current.Name}' was not found in its parent.");
			}
			indices.Push(idx);
			current = current.Parent;
		}

		return indices.Count == 0 ? "/" : string.Join('/', indices);
	}

	public static string GetCollectionId(AssetCollection collection)
	{
		string bundlePath = GetBundlePath(collection.Bundle);
		int index = IndexOfReference(collection.Bundle.Collections, collection);
		if (index < 0)
		{
			throw new InvalidOperationException($"Collection '{collection.Name}' was not found in its bundle.");
		}
		return $"{bundlePath}:{index}";
	}

	public static string GetAssetId(IUnityObjectBase asset)
	{
		return $"{GetCollectionId(asset.Collection)}#{asset.PathID.ToString(CultureInfo.InvariantCulture)}";
	}

	public static string GetAssetId(string collectionId, long pathId)
	{
		return $"{collectionId}#{pathId.ToString(CultureInfo.InvariantCulture)}";
	}

	public static string GetResourceId(Bundle bundle, int index)
	{
		return $"{GetBundlePath(bundle)}@{index}";
	}

	public static string GetFailedFileId(Bundle bundle, int index)
	{
		return $"{GetBundlePath(bundle)}!{index}";
	}

	public static bool TryParseBundlePath(string? bundlePath, out int[] indices)
	{
		if (string.IsNullOrWhiteSpace(bundlePath))
		{
			indices = [];
			return true;
		}

		string trimmed = bundlePath.Trim();
		if (trimmed == "/")
		{
			indices = [];
			return true;
		}

		trimmed = trimmed.Trim('/');
		if (trimmed.Length == 0)
		{
			indices = [];
			return true;
		}

		string[] parts = trimmed.Split('/', StringSplitOptions.None);
		int[] result = new int[parts.Length];
		for (int i = 0; i < parts.Length; i++)
		{
			if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) || parsed < 0)
			{
				indices = [];
				return false;
			}
			result[i] = parsed;
		}

		indices = result;
		return true;
	}

	public static bool TryParseCollectionId(string? collectionId, out int[] bundleIndices, out int collectionIndex)
	{
		bundleIndices = [];
		collectionIndex = -1;
		if (string.IsNullOrWhiteSpace(collectionId))
		{
			return false;
		}

		string trimmed = collectionId.Trim();
		int colon = trimmed.LastIndexOf(':');
		if (colon < 0)
		{
			return false;
		}

		string bundlePart = trimmed[..colon];
		string indexPart = trimmed[(colon + 1)..];
		if (!TryParseBundlePath(bundlePart, out bundleIndices))
		{
			return false;
		}

		return int.TryParse(indexPart, NumberStyles.None, CultureInfo.InvariantCulture, out collectionIndex) && collectionIndex >= 0;
	}

	public static bool TryParseAssetId(string? assetId, out int[] bundleIndices, out int collectionIndex, out long pathId)
	{
		bundleIndices = [];
		collectionIndex = -1;
		pathId = 0;
		if (string.IsNullOrWhiteSpace(assetId))
		{
			return false;
		}

		string trimmed = assetId.Trim();
		int hash = trimmed.LastIndexOf('#');
		if (hash < 0)
		{
			return false;
		}

		string collectionPart = trimmed[..hash];
		string pathIdPart = trimmed[(hash + 1)..];
		if (!TryParseCollectionId(collectionPart, out bundleIndices, out collectionIndex))
		{
			return false;
		}

		return long.TryParse(pathIdPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out pathId);
	}

	public static bool TryParseResourceId(string? resourceId, out int[] bundleIndices, out int resourceIndex)
	{
		return TryParseBundleChildId(resourceId, '@', out bundleIndices, out resourceIndex);
	}

	public static bool TryParseFailedFileId(string? failedFileId, out int[] bundleIndices, out int failedFileIndex)
	{
		return TryParseBundleChildId(failedFileId, '!', out bundleIndices, out failedFileIndex);
	}

	private static bool TryParseBundleChildId(string? id, char separator, out int[] bundleIndices, out int childIndex)
	{
		bundleIndices = [];
		childIndex = -1;
		if (string.IsNullOrWhiteSpace(id))
		{
			return false;
		}

		string trimmed = id.Trim();
		int sepIndex = trimmed.LastIndexOf(separator);
		if (sepIndex < 0)
		{
			return false;
		}

		string bundlePart = trimmed[..sepIndex];
		string indexPart = trimmed[(sepIndex + 1)..];
		if (!TryParseBundlePath(bundlePart, out bundleIndices))
		{
			return false;
		}

		return int.TryParse(indexPart, NumberStyles.None, CultureInfo.InvariantCulture, out childIndex) && childIndex >= 0;
	}

	public static bool TryResolveBundle(GameBundle root, string? bundlePath, [NotNullWhen(true)] out Bundle? bundle)
	{
		bundle = null;
		if (!TryParseBundlePath(bundlePath, out int[] indices))
		{
			return false;
		}

		Bundle current = root;
		foreach (int idx in indices)
		{
			if (idx < 0 || idx >= current.Bundles.Count)
			{
				return false;
			}
			current = current.Bundles[idx];
		}

		bundle = current;
		return true;
	}

	public static bool TryResolveCollection(GameBundle root, string? collectionId, [NotNullWhen(true)] out AssetCollection? collection)
	{
		collection = null;
		if (!TryParseCollectionId(collectionId, out int[] bundleIndices, out int collectionIndex))
		{
			return false;
		}

		Bundle? bundle = ResolveBundleByIndices(root, bundleIndices);
		if (bundle is null || collectionIndex < 0 || collectionIndex >= bundle.Collections.Count)
		{
			return false;
		}

		collection = bundle.Collections[collectionIndex];
		return true;
	}

	public static bool TryResolveAsset(GameBundle root, string? assetId, [NotNullWhen(true)] out IUnityObjectBase? asset)
	{
		asset = null;
		if (!TryParseAssetId(assetId, out int[] bundleIndices, out int collectionIndex, out long pathId))
		{
			return false;
		}

		Bundle? bundle = ResolveBundleByIndices(root, bundleIndices);
		if (bundle is null || collectionIndex < 0 || collectionIndex >= bundle.Collections.Count)
		{
			return false;
		}

		AssetCollection collection = bundle.Collections[collectionIndex];
		return collection.Assets.TryGetValue(pathId, out asset);
	}

	public static bool TryResolveResource(GameBundle root, string? resourceId, [NotNullWhen(true)] out ResourceFile? resource)
	{
		resource = null;
		if (!TryParseResourceId(resourceId, out int[] bundleIndices, out int resourceIndex))
		{
			return false;
		}

		Bundle? bundle = ResolveBundleByIndices(root, bundleIndices);
		if (bundle is null || resourceIndex < 0 || resourceIndex >= bundle.Resources.Count)
		{
			return false;
		}

		resource = bundle.Resources[resourceIndex];
		return true;
	}

	public static bool TryResolveFailedFile(GameBundle root, string? failedFileId, [NotNullWhen(true)] out FailedFile? failedFile)
	{
		failedFile = null;
		if (!TryParseFailedFileId(failedFileId, out int[] bundleIndices, out int failedFileIndex))
		{
			return false;
		}

		Bundle? bundle = ResolveBundleByIndices(root, bundleIndices);
		if (bundle is null || failedFileIndex < 0 || failedFileIndex >= bundle.FailedFiles.Count)
		{
			return false;
		}

		failedFile = bundle.FailedFiles[failedFileIndex];
		return true;
	}

	private static Bundle? ResolveBundleByIndices(GameBundle root, int[] indices)
	{
		Bundle current = root;
		foreach (int idx in indices)
		{
			if (idx < 0 || idx >= current.Bundles.Count)
			{
				return null;
			}
			current = current.Bundles[idx];
		}
		return current;
	}

	private static int IndexOfReference<T>(IReadOnlyList<T> list, T item) where T : class
	{
		for (int i = 0; i < list.Count; i++)
		{
			if (ReferenceEquals(list[i], item))
			{
				return i;
			}
		}
		return -1;
	}
}
