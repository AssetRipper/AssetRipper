using AssetRipper.Assets;
using AssetRipper.Assets.Collections;
using AssetRipper.Assets.Metadata;
using AssetRipper.Import.Logging;
using AssetRipper.Import.Structure.Assembly;
using AssetRipper.Import.Structure.Assembly.Serializable;
using AssetRipper.SourceGenerated.Classes.ClassID_114;
using AssetRipper.SourceGenerated.Classes.ClassID_115;
using AssetRipper.SourceGenerated.Classes.ClassID_21;
using AssetRipper.SourceGenerated.Classes.ClassID_28;
using AssetRipper.SourceGenerated.Classes.ClassID_49;
using AssetRipper.SourceGenerated.Extensions;
using AssetRipper.SourceGenerated.Subclasses.UnityTexEnv;

namespace AssetRipper.Processing.Spine;

/// <summary>
/// Moves Spine asset groups that have no original location into a common directory.
/// </summary>
/// <remarks>
/// AssetRipper falls back to type directories (Assets/TextAsset, Assets/Texture2D,
/// Assets/Material, Assets/MonoBehaviour) for assets without an original path. Spine
/// resources need the skeleton, atlas, materials and atlas page textures in the same
/// directory, otherwise the spine-unity editor importer creates replacements on import.
/// </remarks>
public sealed class SpineAssetGroupingProcessor : IAssetProcessor
{
	public const string TargetDirectory = "Assets/Spine";

	private const string SkeletonDataScriptNamespace = "Spine.Unity";
	private const string SkeletonDataScriptClass = "SkeletonDataAsset";
	private const string SkeletonDataNameSuffix = "_SkeletonData";
	private const string SkeletonTextAssetSuffix = ".skel";
	private const string AtlasTextAssetSuffix = ".atlas";
	private const string MainTexturePropertyName = "_MainTex";

	public void Process(GameData gameData)
	{
		Logger.Info(LogCategory.Processing, "Processing Spine asset groups");

		List<IMonoBehaviour> monoBehaviours = new();
		List<ITextAsset> locationlessTextAssets = new();
		Dictionary<string, List<ITexture2D>> locationlessTextures = new(StringComparer.OrdinalIgnoreCase);

		foreach (IUnityObjectBase asset in gameData.GameBundle.FetchAssets())
		{
			switch (asset)
			{
				case IMonoBehaviour monoBehaviour:
					monoBehaviours.Add(monoBehaviour);
					break;
				case ITextAsset textAsset when IsLocationless(textAsset):
					locationlessTextAssets.Add(textAsset);
					break;
				case ITexture2D texture when IsLocationless(texture):
					string name = texture.GetBestName();
					if (name.Length > 0)
					{
						if (!locationlessTextures.TryGetValue(name, out List<ITexture2D>? list))
						{
							list = new List<ITexture2D>();
							locationlessTextures.Add(name, list);
						}
						list.Add(texture);
					}
					break;
			}
		}

		int groupedCount = 0;
		int skippedLocatedCount = 0;
		int unresolvedPageCount = 0;
		int skippedNoStructureCount = 0;

		foreach (IMonoBehaviour skeletonDataAsset in monoBehaviours)
		{
			if (!IsSkeletonDataAsset(skeletonDataAsset))
			{
				continue;
			}

			if (!IsLocationless(skeletonDataAsset))
			{
				skippedLocatedCount++;
				continue;
			}

			SerializableStructure? structure = skeletonDataAsset.LoadStructure();
			if (structure is null)
			{
				skippedNoStructureCount++;
				Logger.Warning(LogCategory.Processing, $"Spine skeleton '{skeletonDataAsset.GetBestName()}' has no readable structure; skipping grouping.");
				continue;
			}

			HashSet<IUnityObjectBase> members = new();
			members.Add(skeletonDataAsset);

			if (structure.TryGetField("skeletonJSON", out SerializableValue skeletonJsonField))
			{
				AddResolvedAsset(members, skeletonDataAsset, skeletonJsonField.AsPPtr);
			}

			if (structure.TryGetField("atlasAssets", out SerializableValue atlasAssetsField))
			{
				foreach (IPPtr atlasPointer in EnumeratePointers(atlasAssetsField))
				{
					IUnityObjectBase? atlasAsset = ResolveAsset(skeletonDataAsset, atlasPointer);
					if (atlasAsset is null)
					{
						continue;
					}

					members.Add(atlasAsset);
					if (atlasAsset is IMonoBehaviour atlasBehaviour)
					{
						CollectAtlasMembers(atlasBehaviour, members, locationlessTextures, ref unresolvedPageCount);
					}
				}
			}

			string baseName = GetSkeletonDataBaseName(skeletonDataAsset);
			if (baseName.Length > 0)
			{
				string skeletonTextAssetName = baseName + SkeletonTextAssetSuffix;
				string atlasTextAssetName = baseName + AtlasTextAssetSuffix;
				foreach (ITextAsset textAsset in locationlessTextAssets)
				{
					if (members.Contains(textAsset))
					{
						continue;
					}

					string name = textAsset.GetBestName();
					if (string.Equals(name, skeletonTextAssetName, StringComparison.OrdinalIgnoreCase)
						|| string.Equals(name, atlasTextAssetName, StringComparison.OrdinalIgnoreCase))
					{
						members.Add(textAsset);
					}
				}
			}

			bool movedAny = false;
			foreach (IUnityObjectBase member in members)
			{
				if (IsLocationless(member))
				{
					member.OverrideDirectory = TargetDirectory;
					movedAny = true;
				}
			}

			if (movedAny)
			{
				groupedCount++;
			}
		}

		Logger.Info(LogCategory.Processing, $"Grouped {groupedCount} Spine asset groups into '{TargetDirectory}'. Skipped {skippedLocatedCount} located groups.");
		if (skippedNoStructureCount > 0)
		{
			Logger.Warning(LogCategory.Processing, $"Skipped {skippedNoStructureCount} Spine skeleton assets without readable structure.");
		}
		if (unresolvedPageCount > 0)
		{
			Logger.Warning(LogCategory.Processing, $"{unresolvedPageCount} Spine atlas page textures could not be matched.");
		}
	}

	private static void CollectAtlasMembers(
		IMonoBehaviour atlasAsset,
		HashSet<IUnityObjectBase> members,
		Dictionary<string, List<ITexture2D>> locationlessTextures,
		ref int unresolvedPageCount)
	{
		SerializableStructure? structure = atlasAsset.LoadStructure();
		if (structure is null)
		{
			Logger.Warning(LogCategory.Processing, $"Spine atlas asset '{atlasAsset.GetBestName()}' has no readable structure.");
			return;
		}

		ITextAsset? atlasTextAsset = null;
		if (structure.TryGetField("atlasFile", out SerializableValue atlasFileField))
		{
			IUnityObjectBase? atlasFileAsset = ResolveAsset(atlasAsset, atlasFileField.AsPPtr);
			if (atlasFileAsset is not null)
			{
				members.Add(atlasFileAsset);
				atlasTextAsset = atlasFileAsset as ITextAsset;
			}
		}

		List<ITexture2D> materialTextures = new();
		if (structure.TryGetField("materials", out SerializableValue materialsField))
		{
			foreach (IPPtr materialPointer in EnumeratePointers(materialsField))
			{
				IUnityObjectBase? materialAsset = ResolveAsset(atlasAsset, materialPointer);
				if (materialAsset is null)
				{
					continue;
				}

				members.Add(materialAsset);
				if (materialAsset is IMaterial material
					&& material.TryGetTextureProperty(MainTexturePropertyName, out IUnityTexEnv? texEnv)
					&& texEnv.Texture.TryGetAsset(material.Collection) is ITexture2D texture)
				{
					members.Add(texture);
					materialTextures.Add(texture);
				}
			}
		}

		if (atlasTextAsset is null || atlasTextAsset.Script_C49.IsEmpty)
		{
			return;
		}

		foreach (string pageName in ParseAtlasPageNames(atlasTextAsset.Script_C49.String))
		{
			ITexture2D? pageTexture = FindPageTexture(pageName, materialTextures, locationlessTextures);
			if (pageTexture is null)
			{
				unresolvedPageCount++;
				Logger.Warning(LogCategory.Processing, $"Spine atlas '{atlasAsset.GetBestName()}' references missing page texture '{pageName}'.");
			}
			else
			{
				members.Add(pageTexture);
			}
		}
	}

	private static ITexture2D? FindPageTexture(
		string pageName,
		List<ITexture2D> materialTextures,
		Dictionary<string, List<ITexture2D>> locationlessTextures)
	{
		string stem = GetFileNameWithoutExtension(pageName);

		foreach (ITexture2D texture in materialTextures)
		{
			string textureName = texture.GetBestName();
			if (string.Equals(textureName, stem, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(textureName, pageName, StringComparison.OrdinalIgnoreCase))
			{
				return texture;
			}
		}

		if (locationlessTextures.TryGetValue(stem, out List<ITexture2D>? candidates) && candidates.Count > 0)
		{
			if (candidates.Count > 1)
			{
				Logger.Warning(LogCategory.Processing, $"Multiple locationless textures match Spine atlas page '{pageName}'; using the first one.");
			}
			return candidates[0];
		}

		if (locationlessTextures.TryGetValue(pageName, out candidates) && candidates.Count > 0)
		{
			return candidates[0];
		}

		return null;
	}

	public static List<string> ParseAtlasPageNames(string atlasText)
	{
		List<string> pageNames = new();
		string normalized = atlasText.Replace("\r\n", "\n").Replace('\r', '\n');
		string[] lines = normalized.Split('\n');
		for (int i = 0; i < lines.Length; i++)
		{
			string trimmed = lines[i].Trim();
			if (trimmed.Length == 0 || trimmed.Contains(':'))
			{
				continue;
			}

			if (IsPageHeader(lines, i))
			{
				pageNames.Add(trimmed);
			}
		}
		return pageNames;
	}

	/// <summary>
	/// Spine atlas page headers are followed by a <c>size:</c> line.
	/// </summary>
	private static bool IsPageHeader(string[] lines, int index)
	{
		for (int i = index + 1; i < lines.Length; i++)
		{
			string next = lines[i].Trim();
			if (next.Length == 0)
			{
				continue;
			}
			return next.StartsWith("size:", StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private static string GetFileNameWithoutExtension(string fileName)
	{
		int index = fileName.LastIndexOf('.');
		return index > 0 ? fileName[..index] : fileName;
	}

	private static string GetSkeletonDataBaseName(IUnityObjectBase skeletonDataAsset)
	{
		string name = skeletonDataAsset.GetBestName();
		if (name.EndsWith(SkeletonDataNameSuffix, StringComparison.Ordinal))
		{
			return name[..^SkeletonDataNameSuffix.Length];
		}
		if (name.EndsWith(SkeletonDataNameSuffix, StringComparison.OrdinalIgnoreCase))
		{
			return name[..^SkeletonDataNameSuffix.Length];
		}
		return string.Empty;
	}

	private static bool IsSkeletonDataAsset(IMonoBehaviour monoBehaviour)
	{
		if (monoBehaviour.TryGetScript(out IMonoScript? script))
		{
			if (string.Equals(script.Namespace.String, SkeletonDataScriptNamespace, StringComparison.Ordinal)
				&& string.Equals(script.ClassName_R.String, SkeletonDataScriptClass, StringComparison.Ordinal))
			{
				return true;
			}
		}
		string name = monoBehaviour.GetBestName();
		return name.EndsWith(SkeletonDataNameSuffix, StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsLocationless(IUnityObjectBase asset)
	{
		return asset.OriginalDirectory is null && asset.OverrideDirectory is null;
	}

	private static IUnityObjectBase? ResolveAsset(IUnityObjectBase owner, IPPtr pointer)
	{
		if (IsNullPointer(pointer))
		{
			return null;
		}
		return owner.Collection.TryGetAsset(pointer.FileID, pointer.PathID, out IUnityObjectBase? asset) ? asset : null;
	}

	private static void AddResolvedAsset(HashSet<IUnityObjectBase> members, IUnityObjectBase owner, IPPtr pointer)
	{
		IUnityObjectBase? asset = ResolveAsset(owner, pointer);
		if (asset is not null)
		{
			members.Add(asset);
		}
	}

	private static bool IsNullPointer(IPPtr pointer)
	{
		return pointer.FileID == 0 && pointer.PathID == 0;
	}

	private static IEnumerable<IPPtr> EnumeratePointers(SerializableValue value)
	{
		bool foundArrayItem = false;
		foreach (IUnityAssetBase item in value.AsAssetArray)
		{
			if (item is IPPtr pointer)
			{
				foundArrayItem = true;
				if (!IsNullPointer(pointer))
				{
					yield return pointer;
				}
			}
		}

		if (!foundArrayItem)
		{
			IPPtr pointer = value.AsPPtr;
			if (!IsNullPointer(pointer))
			{
				yield return pointer;
			}
		}
	}
}
