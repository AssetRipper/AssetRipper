using AssetRipper.Assets;
using AssetRipper.Assets.Generics;
using AssetRipper.Export.Configuration;
using AssetRipper.Export.UnityProjects.Project;
using AssetRipper.Processing.Textures;
using AssetRipper.SourceGenerated;
using AssetRipper.SourceGenerated.Classes.ClassID_1006;
using AssetRipper.SourceGenerated.Classes.ClassID_213;
using AssetRipper.SourceGenerated.Classes.ClassID_28;
using AssetRipper.SourceGenerated.Classes.ClassID_687078895;
using AssetRipper.SourceGenerated.Enums;
using AssetRipper.SourceGenerated.Extensions;
using AssetRipper.SourceGenerated.Subclasses.SpriteMetaData;
using System.Diagnostics;

namespace AssetRipper.Export.UnityProjects.Textures;

public class TextureExportCollection : AssetsExportCollection<ITexture2D>
{
	public TextureExportCollection(TextureAssetExporter assetExporter, SpriteInformationObject spriteInformationObject, bool exportSprites)
		: base(IsEmptyFontAtlas(spriteInformationObject) ? EmptyFontAtlasExporter : assetExporter, spriteInformationObject.Texture)
	{
		m_exportSprites = exportSprites;

		if (exportSprites && spriteInformationObject.Sprites.Count > 0)
		{
			foreach ((ISprite? sprite, ISpriteAtlas? _) in spriteInformationObject.Sprites)
			{
				Debug.Assert(sprite.TryGetTexture() == Asset);
				AddAsset(sprite);
			}
		}
		AddAsset(spriteInformationObject);
	}

	protected override IUnityObjectBase CreateImporter(IExportContainer container)
	{
		if (AssetExporter is TextureAssetExporter)
		{
			ITextureImporter importer = ImporterFactory.GenerateTextureImporter(container, Asset);
			AddSprites(container, importer, ((SpriteInformationObject?)Asset.MainAsset)!.Sprites);
			return importer;
		}
		return base.CreateImporter(container);
	}

	protected override bool ExportInner(IExportContainer container, string filePath, string dirPath, FileSystem fileSystem)
	{
		return AssetExporter.Export(container, Asset, filePath, fileSystem);
	}

	protected override string GetExportExtension(IUnityObjectBase asset)
	{
		return AssetExporter is TextureAssetExporter exporter
			? asset.GetTextureExtension(exporter.PreferOriginalTextureExtension, exporter.ImageExportFormat)
			: AssetExtension;
	}

	private static bool IsEmptyFontAtlas(SpriteInformationObject spriteInformationObject)
	{
		ITexture2D texture = spriteInformationObject.Texture;
		// Unity can populate a native 0x0 font atlas later. It cannot be stored as a PNG.
		return spriteInformationObject.Sprites.Count == 0
			&& texture is
			{
				Width_C28: 0,
				Height_C28: 0,
				MipCount_C28: 1,
				ImageCount_C28: 1,
				Format_C28E: TextureFormat.Alpha8 or TextureFormat.RGBA32,
				ImageData_C28.Length: 0,
				PlatformBlob_C28.Length: 0,
				StreamData_C28: null or { Path.Data.Length: 0, Size: 0 },
			}
			&& texture.CompleteImageSize == 0
			&& (texture.StreamData_C28?.GetOffset() ?? 0) == 0
			&& (texture.Name.String == "Font Texture" || texture.Name.String.EndsWith(" SDF Atlas", StringComparison.Ordinal));
	}

	protected override long GenerateExportID(IUnityObjectBase asset)
	{
		long exportID = ExportIdHandler.GetMainExportID(asset, m_nextExportID);
		m_nextExportID += 2;
		return exportID;
	}

	private void AddSprites(IExportContainer container, ITextureImporter importer, IReadOnlyDictionary<ISprite, ISpriteAtlas?>? textureSpriteInformation)
	{
		if (textureSpriteInformation == null || textureSpriteInformation.Count == 0)
		{
			importer.SpriteModeE = SpriteImportMode.Single;
			importer.SpriteExtrude = 1;
			importer.SpriteMeshType = (int)SpriteMeshType.FullRect;//See pull request #306
			importer.Alignment = (int)SpriteAlignment.Center;
			if (importer.Has_SpritePivot())
			{
				importer.SpritePivot.SetValues(0.5f, 0.5f);
			}
			importer.SpritePixelsToUnits = 100.0f;
		}
		else if (textureSpriteInformation.Count == 1)
		{
			ISprite sprite = textureSpriteInformation.Keys.First();
			ITexture2D texture = Asset;
			if (sprite.Rect == sprite.RD.TextureRect && sprite.Name == texture.Name)
			{
				importer.SpriteModeE = SpriteImportMode.Single;
			}
			else
			{
				importer.SpriteModeE = SpriteImportMode.Multiple;
				importer.TextureTypeE = TextureImporterType.Sprite;
			}
			importer.SpriteExtrude = sprite.Extrude;
			importer.SpriteMeshType = (int)sprite.RD.MeshType;
			importer.Alignment = (int)SpriteAlignment.Custom;
			if (importer.Has_SpritePivot() && sprite.Has_Pivot())
			{
				importer.SpritePivot.CopyValues(sprite.Pivot);
			}
			if (importer.Has_SpriteBorder() && sprite.Has_Border())
			{
				importer.SpriteBorder.CopyValues(sprite.Border);
			}
			importer.SpritePixelsToUnits = sprite.PixelsToUnits;
			importer.TextureTypeE = TextureImporterType.Sprite;
			if (m_exportSprites)
			{
				AddSpriteSheet(container, importer, textureSpriteInformation);
				AddIDToName(container, importer, textureSpriteInformation);
			}
		}
		else
		{
			ISprite sprite = textureSpriteInformation.Keys.First();
			importer.TextureTypeE = TextureImporterType.Sprite;
			importer.SpriteModeE = SpriteImportMode.Multiple;
			importer.SpriteExtrude = sprite.Extrude;
			importer.SpriteMeshType = (int)sprite.RD.MeshType;
			importer.Alignment = (int)SpriteAlignment.Center;
			if (importer.Has_SpritePivot())
			{
				importer.SpritePivot.SetValues(0.5f, 0.5f);
			}
			importer.SpritePixelsToUnits = sprite.PixelsToUnits;
			importer.TextureTypeE = TextureImporterType.Sprite;
			if (m_exportSprites)
			{
				AddSpriteSheet(container, importer, textureSpriteInformation);
				AddIDToName(container, importer, textureSpriteInformation);
			}
		}
	}

	private void AddSpriteSheet(IExportContainer container, ITextureImporter importer, IReadOnlyDictionary<ISprite, ISpriteAtlas?> textureSpriteInformation)
	{
		if (!importer.Has_SpriteSheet())
		{
		}
		else if (importer.SpriteModeE == SpriteImportMode.Single)
		{
			KeyValuePair<ISprite, ISpriteAtlas?> kvp = textureSpriteInformation.First();
			ISpriteMetaData smeta = SpriteMetaData.Create(kvp.Key.Collection.Version);
			smeta.FillSpriteMetaData(kvp.Key, kvp.Value);
			importer.SpriteSheet.CopyFromSpriteMetaData(smeta);
		}
		else
		{
			Debug.Assert(importer.SpriteModeE == SpriteImportMode.Multiple);
			AccessListBase<ISpriteMetaData> spriteSheetSprites = importer.SpriteSheet.Sprites;
			foreach (KeyValuePair<ISprite, ISpriteAtlas?> kvp in textureSpriteInformation)
			{
				ISpriteMetaData smeta = spriteSheetSprites.AddNew();
				smeta.FillSpriteMetaData(kvp.Key, kvp.Value);
				if (smeta.Has_InternalID())
				{
					smeta.InternalID = GetExportID(container, kvp.Key);
				}
			}
		}
	}

	private void AddIDToName(IExportContainer container, ITextureImporter importer, IReadOnlyDictionary<ISprite, ISpriteAtlas?> textureSpriteInformation)
	{
		if (importer.SpriteModeE == SpriteImportMode.Multiple)
		{
			if (importer.Has_InternalIDToNameTable())
			{
				foreach (ISprite sprite in textureSpriteInformation.Keys)
				{
					AssetPair<AssetPair<int, long>, Utf8String> pair = importer.InternalIDToNameTable.AddNew();
					pair.Key.Key = (int)ClassIDType.Sprite;
					pair.Key.Value = GetExportID(container, sprite);
					pair.Value = sprite.Name;
				}
			}
			else if (importer.Has_FileIDToRecycleName_AssetDictionary_Int64_Utf8String())
			{
				foreach (ISprite sprite in textureSpriteInformation.Keys)
				{
					long exportID = GetExportID(container, sprite);
					importer.FileIDToRecycleName_AssetDictionary_Int64_Utf8String.Add(exportID, sprite.Name);
				}
			}
			else if (importer.Has_FileIDToRecycleName_AssetDictionary_Int32_Utf8String())
			{
				foreach (ISprite sprite in textureSpriteInformation.Keys)
				{
					long exportID = GetExportID(container, sprite);
					importer.FileIDToRecycleName_AssetDictionary_Int32_Utf8String.Add((int)exportID, sprite.Name);
				}
			}
		}
	}

	private static readonly DefaultYamlExporter EmptyFontAtlasExporter = new();

	/// <summary>
	/// If exportSprites is false, we do not generate sprite sheet into texture importer,
	/// yet we still need the sprites to properly set other texture importer settings.
	/// </summary>
	private readonly bool m_exportSprites;
	private uint m_nextExportID = 0;
}
