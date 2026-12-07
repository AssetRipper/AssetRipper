using AssetRipper.Assets;
using AssetRipper.Export.UnityProjects.Project;
using AssetRipper.SourceGenerated.Classes.ClassID_213;
using AssetRipper.SourceGenerated.Classes.ClassID_28;
using AssetRipper.SourceGenerated.Classes.ClassID_687078895;
using AssetRipper.SourceGenerated.Extensions;

namespace AssetRipper.Export.UnityProjects.Textures;

/// <summary>
/// Exports sprites as YAML assets.
/// </summary>
public sealed class YamlSpriteExporter : YamlExporterBase
{
	private const string ResourcesFolderName = "Resources";

	public override bool TryCreateCollection(IUnityObjectBase asset, [NotNullWhen(true)] out IExportCollection? exportCollection)
	{
		exportCollection = asset switch
		{
			ISprite sprite => CreateCollection(sprite),
			ISpriteAtlas => EmptyExportCollection.Instance,
			_ => null,
		};
		return exportCollection is not null;
	}

	private AssetExportCollection<ISprite> CreateCollection(ISprite sprite)
	{
		MoveOutOfTextureResourcePath(sprite);
		return new AssetExportCollection<ISprite>(this, sprite);
	}

	/// <summary>
	/// Keeps a sprite from sharing a Resources path with its texture.
	/// </summary>
	/// <remarks>
	/// A sprite listed under the same Resources path as its texture was a sub-asset of that texture in the original project.
	/// Written as a separate file next to the texture, it becomes a second main asset at that path,
	/// so an untyped <c>Resources.Load</c> can return the sprite where the game expects the texture.
	/// The sprite is moved to a folder outside Resources that keeps the rest of its path.
	/// References to it are unaffected because they use its guid.
	/// </remarks>
	private static void MoveOutOfTextureResourcePath(ISprite sprite)
	{
		if (sprite.OverrideDirectory is not null || sprite.OverrideName is not null)
		{
			return;
		}

		string? spritePath = sprite.OriginalPath;
		ITexture2D? texture = sprite.TryGetTexture();
		if (spritePath is null || texture is null || !string.Equals(spritePath, texture.OriginalPath, StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		if (TryGetPathInsideResources(sprite.OriginalDirectory, out string? pathInsideResources))
		{
			sprite.OverrideDirectory = pathInsideResources.Length == 0
				? $"Assets/{sprite.ClassName}"
				: $"Assets/{sprite.ClassName}/{pathInsideResources}";
		}
	}

	/// <summary>
	/// Gets the part of a directory after its last Resources folder.
	/// </summary>
	/// <returns>True if the directory is inside a Resources folder.</returns>
	private static bool TryGetPathInsideResources(string? directory, [NotNullWhen(true)] out string? pathInsideResources)
	{
		if (directory is null)
		{
			pathInsideResources = null;
			return false;
		}

		string[] folders = directory.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
		int resourcesIndex = Array.FindLastIndex(folders, folder => folder.Equals(ResourcesFolderName, StringComparison.OrdinalIgnoreCase));
		if (resourcesIndex < 0)
		{
			pathInsideResources = null;
			return false;
		}

		pathInsideResources = string.Join('/', folders[(resourcesIndex + 1)..]);
		return true;
	}
}
