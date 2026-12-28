using AssetRipper.Assets.Bundles;
using AssetRipper.Assets.Collections;
using AssetRipper.Export.Configuration;
using AssetRipper.Export.UnityProjects;
using AssetRipper.Import.Structure.Assembly.Managers;
using AssetRipper.IO.Files;
using AssetRipper.Primitives;
using AssetRipper.Processing;
using AssetRipper.Processing.Textures;
using AssetRipper.SourceGenerated.Classes.ClassID_28;
using AssetRipper.SourceGenerated.Extensions;

namespace AssetRipper.Export.Tests;

internal class TexturePlaceholderTests
{
	private const string PngPath = "/output/ExportedProject/Assets/Texture2D/Texture2D.png";
	private const string MetaPath = PngPath + ".meta";

	[Test]
	public async Task TextureWithoutImageDataGetsPlaceholder()
	{
		VirtualFileSystem fileSystem = new();
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		ITexture2D texture = collection.CreateTexture2D();
		new SpriteProcessor().Process(CreateGameData(collection));

		Export(fileSystem, collection);

		await Assert.That(fileSystem.File.Exists(PngPath)).IsTrue();
		await Assert.That(fileSystem.File.ReadAllBytes(PngPath).Length).IsGreaterThan(0);
		await Assert.That(fileSystem.File.Exists(MetaPath)).IsTrue();
		await Assert.That(texture.Width_C28).IsEqualTo(0);

		string meta = fileSystem.File.ReadAllText(MetaPath);
		await Assert.That(meta).Contains("isReadable: 1");
		await Assert.That(meta).Contains("textureCompression: 0");
		await Assert.That(meta).Contains("textureType: 10");
		await Assert.That(meta).Contains("sRGBTexture: 0");
	}

	[Test]
	public async Task PlaceholderCanBeDisabled()
	{
		VirtualFileSystem fileSystem = new();
		ProcessedAssetCollection collection = AssetCreator.CreateCollection(UnityVersion.V_2022);
		collection.CreateTexture2D();
		new SpriteProcessor().Process(CreateGameData(collection));

		Export(fileSystem, collection, settings => settings.ExportSettings.ExportTexturePlaceholders = false);

		await Assert.That(fileSystem.File.Exists(PngPath)).IsFalse();
		await Assert.That(fileSystem.File.Exists(MetaPath)).IsFalse();
	}

	private static void Export(VirtualFileSystem fileSystem, ProcessedAssetCollection collection, Action<FullConfiguration>? configure = null)
	{
		FullConfiguration settings = new();
		configure?.Invoke(settings);
		new ExportHandler(settings).Export(CreateGameData(collection), "/output", fileSystem);
	}

	private static GameData CreateGameData(ProcessedAssetCollection collection)
	{
		return new((GameBundle)collection.Bundle, collection.Version, new BaseManager(_ => { }), null);
	}
}
